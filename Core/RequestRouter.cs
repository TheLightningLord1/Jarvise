using System;
using System.Linq;
using System.Threading.Tasks;
using MyJarvis.AI;
using MyJarvis.Security;
using MyJarvis.Tools;
using MyJarvis.Vision;
using MyJarvis.Voice;
using MyJarvis.Memory;

namespace MyJarvis.Core
{
    /// <summary>
    /// Pipeline из п.31 ТЗ:
    /// User → CommandRouter (LOCAL) → Vision-триггер (screenshot) → Cloud AI → AiPlanValidator → ToolExecutor
    /// → (Phase 9) результат шага обратно AI для коррекции → повтор, пока не завершится или не исчерпан лимит.
    /// Локальные команды ВСЕГДА пробуются первыми и никогда не уходят в облако (п.8 ТЗ).
    /// </summary>
    public class RequestRouter
    {
        private readonly CommandRouter _localRouter;
        private readonly IAiProvider? _aiProvider;
        private readonly ToolRegistry _toolRegistry;
        private readonly ToolExecutor _toolExecutor;
        private readonly ConversationContext _context;
        private readonly SpeechSynthesizerService _speech;
        private readonly ScreenshotService _screenshot;
        private readonly ConversationManager _conversation;
        private readonly MemoryManager _memory;

        private static readonly string[] InternetToolNames = { "SearchWeb", "OpenUrl" };

        // Phase 9: сколько раз AI может скорректировать план после неудачного/промежуточного шага,
        // прежде чем мы остановимся и просто сообщим пользователю текущий статус (защита от бесконечного цикла).
        private const int MaxPlanIterations = 4;

        private static readonly string[] VisionTriggers =
        {
            "посмотри на экран", "что у меня на экране", "что происходит на экране",
            "почему ошибка", "что не так на экране", "взгляни на экран"
        };
        
        private const string SystemPromptTemplate = @"
Ты — JARVIS, локальный голосовой помощник пользователя на русском языке.
Отвечай ТОЛЬКО валидным JSON, без пояснений вокруг, без ```markdown``` оболочки.

Формат ответа — один из двух:

1) Просто ответ без действий:
{{""type"": ""message"", ""message"": ""текст ответа пользователю""}}

2) План действий через инструменты:
{{""type"": ""plan"", ""message"": ""короткий комментарий пользователю"", ""actions"": [
  {{""tool"": ""ИмяИнструмента"", ""arguments"": {{ ""параметр"": ""значение"" }} }}
]}}

Тебе ЗАПРЕЩЕНО просить выполнить что-либо, кроме следующих зарегистрированных инструментов:
{0}

Если после выполнения плана тебе придёт сообщение с результатами шагов (успех/ошибка) —
это значит план уже частично выполнен. Проанализируй результаты:
- если всё получилось и больше ничего делать не нужно — верни type=""message"" с итоговым комментарием;
- если шаг провалился и это можно исправить другим способом — верни новый type=""plan"" с исправленными actions;
- не повторяй уже успешно выполненные действия заново.

Если ни один инструмент не подходит и нужен просто ответ (объяснение, вопрос по программированию и т.п.) — используй тип ""message"".
Никогда не придумывай инструменты, которых нет в списке выше.
";
        string extra = $"\n\nСейчас: {DateTime.Now:dddd, dd MMMM yyyy, HH:mm}.{BuildMemoryContext()}";
        string systemPrompt = string.Format(SystemPromptTemplate, _toolRegistry.DescribeAllForPrompt())
                              + BuildTasteContext() + extra;

        private string BuildMemoryContext()
        {
            var prefs = _memory.GetAll(MemoryType.UserPreference).Select(e => $"{e.Key}: {e.Value}");
            var facts = _memory.GetAll(MemoryType.Fact).Select(e => e.Value).TakeLast(10);
            var all = prefs.Concat(facts).ToList();
            return all.Count == 0 ? "" : "\nЧто известно о пользователе: " + string.Join("; ", all) + ".";
        }

        private const string VisionSystemPrompt =
            "Ты — JARVIS, локальный голосовой помощник. Тебе передан скриншот экрана пользователя. " +
            "Кратко и по делу ответь на вопрос пользователя на русском языке простым текстом (не JSON). " +
            "Если видишь ошибку в коде или интерфейсе — укажи, в чём проблема и как её исправить.";

        public RequestRouter(
            CommandRouter localRouter,
            IAiProvider? aiProvider,
            ToolRegistry toolRegistry,
            ToolExecutor toolExecutor,
            ConversationContext context,
            SpeechSynthesizerService speech,
            ScreenshotService screenshot,
            ConversationManager conversation,
            MemoryManager memory)
        {
            _localRouter = localRouter;
            _aiProvider = aiProvider;
            _toolRegistry = toolRegistry;
            _toolExecutor = toolExecutor;
            _context = context;
            _speech = speech;
            _screenshot = screenshot;
            _conversation = conversation;
            _memory = memory;
        }

        public async Task HandleAsync(string text)
        {
            // 1. Локальные команды — всегда первыми, никогда не уходят в облако.
            if (_localRouter.TryHandle(text))
                return;

            if (_aiProvider == null)
            {
                _localRouter.SayUnknown();
                Console.WriteLine("[Router] Облачный AI недоступен (нет ключа) — команда не распознана локально.");
                return;
            }

            // 2. Vision-триггер (Phase 8) — проверяем раньше обычного облачного пути,
            // т.к. это отдельный сценарий (изображение, а не текстовый план).
            if (VisionTriggers.Any(t => text.Contains(t, StringComparison.OrdinalIgnoreCase)))
            {
                await HandleVisionRequestAsync(text);
                return;
            }

            // 3. Обычный облачный путь с итеративной самокоррекцией (Phase 9).
            await HandleCloudRequestAsync(text);
        }

        private async Task HandleVisionRequestAsync(string question)
        {
            try
            {
                Console.WriteLine("[Vision] Делаю скриншот экрана...");
                byte[] imageBytes = _screenshot.CaptureScreenPng();

                var plan = await _aiProvider!.GenerateWithImageAsync(VisionSystemPrompt, PrivacyFilter.Redact(question), imageBytes);
                // imageBytes выходит из области видимости здесь — нигде не сохранён на диск (п.24 ТЗ).

                _speech.Say(new[] { plan.Message });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Vision][ОШИБКА] {ex.Message}");
                _speech.Say(new[] { "Сэр, не получилось проанализировать экран. Облачный модуль недоступен." });
            }
        }

        private async Task HandleCloudRequestAsync(string text)
        {
            try
            {
                string tasteContext = BuildTasteContext();
                string systemPrompt = string.Format(SystemPromptTemplate, _toolRegistry.DescribeAllForPrompt()) + tasteContext;

                string safeText = PrivacyFilter.Redact(text);
                _context.AddUser(safeText);
                var plan = await _aiProvider!.GenerateAsync(systemPrompt, _context.GetHistory(), safeText);

                int iteration = 0;
                bool usedInternet = false;

                while (true)
                {
                    var (isValid, error) = AiPlanValidator.Validate(plan, _toolRegistry);
                    if (!isValid)
                    {
                        Console.WriteLine($"[AI][ОШИБКА ВАЛИДАЦИИ] {error}");
                        _speech.Say(new[] { "Сэр, я не смог сформировать безопасный план для этой команды." });
                        return;
                    }

                    _context.AddAssistant(plan.Message);

                    if (plan.Type == "message")
                    {
                        _speech.Say(new[] { plan.Message });
                        if (usedInternet) _conversation.ForceSleep();
                        return;
                    }

                    // plan.Type == "plan"
                    if (plan.Actions.Any(a => InternetToolNames.Contains(a.Tool)))
                        usedInternet = true;

                    _speech.Say(new[] { plan.Message });
                    var results = await _toolExecutor.ExecutePlanAsync(plan);

                    bool allSucceeded = results.Count > 0 && results.All(r => r.Success);
                    LogResults(results);

                    iteration++;
                    if (allSucceeded || iteration >= MaxPlanIterations)
                    {
                        if (!allSucceeded)
                        {
                            _speech.Say(new[] { "Сэр, не всё удалось выполнить, но дальнейшие попытки исчерпаны." });
                        }
                        if (usedInternet) _conversation.ForceSleep();
                        return;
                    }

                    // Phase 9: отправляем результаты обратно модели, чтобы она могла скорректировать план,
                    // а не просто рапортовать об ошибке пользователю (п.21-22 ТЗ).
                    string statusMessage = BuildStatusMessage(results);
                    _context.AddUser(statusMessage);
                    plan = await _aiProvider.GenerateAsync(systemPrompt, _context.GetHistory(), statusMessage);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AI][ОШИБКА] {ex.Message}");
                _speech.Say(new[] { "Сэр, облачный интеллект сейчас недоступен. Локальные функции продолжают работать." });
            }
        }

        private static void LogResults(System.Collections.Generic.List<ToolResult> results)
        {
            foreach (var result in results)
            {
                Console.WriteLine(result.Success
                    ? $"[Tool][OK] {result.Message}"
                    : $"[Tool][FAIL] {result.Message}");
            }
        }
        private string BuildTasteContext()
        {
            var liked = _memory.GetAll(MemoryType.Rating).Where(e => e.Key == "liked").Select(e => e.Value).Distinct().Take(10).ToList();
            var disliked = _memory.GetAll(MemoryType.Rating).Where(e => e.Key == "disliked").Select(e => e.Value).Distinct().Take(10).ToList();

            if (liked.Count == 0 && disliked.Count == 0) return "";

            var sb = new System.Text.StringBuilder("\n\nВкусы пользователя (используй это, если спросят порекомендовать что-то похожее):");
            if (liked.Count > 0) sb.Append($"\nНравится: {string.Join(", ", liked)}.");
            if (disliked.Count > 0) sb.Append($"\nНе нравится: {string.Join(", ", disliked)}.");
            return sb.ToString();
        }
        private static string BuildStatusMessage(System.Collections.Generic.List<ToolResult> results)
        {
            var lines = results.Select((r, i) => $"{i + 1}. {(r.Success ? "Успех" : "Ошибка")}: {r.Message}");
            return "Результаты выполнения предыдущего плана:\n" + string.Join("\n", lines) +
                   "\n\nПродолжи выполнение задачи с учётом этих результатов, либо заверши, если всё готово.";
        }
    }
}
