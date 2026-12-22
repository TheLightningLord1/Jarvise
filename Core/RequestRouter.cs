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
    /// User → (переключатель режима) → CommandRouter (LOCAL) → Vision-триггер (screenshot) → Cloud AI
    /// → AiPlanValidator → ToolExecutor → результат шага обратно AI для коррекции → повтор, пока не завершится
    /// или не исчерпан лимит.
    /// Локальные команды ВСЕГДА пробуются первыми и никогда не уходят в облако (п.8 ТЗ) —
    /// кроме режима наставника, где всё идёт через ИИ (см. ниже).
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

        // Режим наставника: Джарвис учит и вместе с пользователем читает/правит код проекта.
        // Хранится в памяти, поэтому переживает перезапуск программы.
        private bool _teacherMode;
        private const string ModeKey = "режим джарвиса";

        private static readonly string[] InternetToolNames = { "SearchWeb", "OpenUrl" };

        // Сколько раз ИИ может скорректировать план / получить результат шага, прежде чем мы остановимся
        // (защита от бесконечного цикла). Чтение файла + правка + проверка — это уже несколько кругов.
        private const int MaxPlanIterations = 6;

        // Голосом читаем только короткое. Всё, что длиннее, уходит в окно.
        private const int MaxSpokenChars = 350;

        private static readonly string[] VisionTriggers =
        {
            "посмотри на экран", "что у меня на экране", "что происходит на экране",
            "почему ошибка", "что не так на экране", "взгляни на экран"
        };

        // Важно: «выключающие» фразы проверяются первыми, потому что «выключи режим учителя»
        // содержит в себе «режим учителя».
        private static readonly string[] TeacherOffPhrases =
        {
            "обычный режим", "выключи режим учителя", "выключи режим наставника",
            "выключи обучение", "хватит учиться"
        };
        private static readonly string[] TeacherOnPhrases =
        {
            "режим учителя", "режим наставника", "режим программиста",
            "включи обучение", "давай учиться"
        };

        private const string SystemPromptTemplate = @"
Ты — JARVIS, голосовой помощник и напарник пользователя. Говори по-русски, обращайся «сэр».
Твои ответы ОЗВУЧИВАЮТСЯ голосом, поэтому поле message — максимум 2–3 коротких предложения, без списков, markdown, эмодзи и кода.
Всё длинное (код, пошаговые объяснения, списки) клади в необязательное поле display: оно показывается в окне и не озвучивается.
Отвечай ТОЛЬКО валидным JSON, без пояснений вокруг, без ```markdown``` оболочки.

Формат ответа — один из двух:

1) Просто ответ без действий:
{{""type"": ""message"", ""message"": ""короткий текст для озвучки"", ""display"": ""необязательно: подробности или код для окна""}}

2) План действий через инструменты:
{{""type"": ""plan"", ""message"": ""короткий комментарий пользователю"", ""display"": ""необязательно"", ""actions"": [
  {{""tool"": ""ИмяИнструмента"", ""arguments"": {{ ""параметр"": ""значение"" }} }}
]}}

Тебе ЗАПРЕЩЕНО просить выполнить что-либо, кроме следующих зарегистрированных инструментов:
{0}

Инструменты ListProjectFiles, ReadProjectFile, EditProjectFile и CreateProjectFile работают с исходным кодом самого Джарвиса.
Используй их, когда пользователь просит посмотреть, объяснить, исправить или улучшить код проекта. Содержимое файлов не выдумывай — сначала прочитай его.

Если после выполнения плана тебе придёт сообщение с результатами шагов (успех/ошибка/прочитанные данные) —
это значит план уже частично выполнен. Проанализируй результаты:
- если всё получилось и больше ничего делать не нужно — верни type=""message"" с итоговым комментарием;
- если шаг провалился и это можно исправить другим способом — верни новый type=""plan"" с исправленными actions;
- не повторяй уже успешно выполненные действия заново.

Если ни один инструмент не подходит и нужен просто ответ (объяснение, вопрос по программированию и т.п.) — используй тип ""message"".
Никогда не придумывай инструменты, которых нет в списке выше.
";

        private const string TeacherPrompt = @"

РЕЖИМ НАСТАВНИКА ВКЛЮЧЁН.
Пользователь — Кирилл. Он учит C# с нуля и пишет своего ассистента Джарвиса (проект, с которым ты работаешь). Ты — его личный наставник и напарник по программированию.
Правила:
1. Объясняй просто, как новичку. Новый термин вводи одной фразой пояснения.
2. Двигайся маленькими шагами: один шаг за ответ. После шага спроси, понятно ли, или дай мини-задание.
3. Поле message — короткая реплика для озвучки (1–2 предложения, без кода). Код, пошаговые объяснения и списки — в поле display.
4. Чтобы посмотреть проект, используй ListProjectFiles и ReadProjectFile. Перед предложением правок прочитай нужный файл целиком.
5. Менять проект можно только через EditProjectFile (заменить один фрагмент) и CreateProjectFile (новый файл). Сначала объясни в display, что и зачем меняешь, и только потом вызывай инструмент. Каждое изменение пользователь подтверждает вручную.
6. oldText в EditProjectFile должен в точности совпадать с текстом файла и встречаться в нём один раз. Меняй как можно меньше за один раз; одна правка — одна цель.
7. Ты не умеешь собирать и запускать проект. После правки скажи, что нужно пересобрать и перезапустить программу и проверить результат, и что копия старого файла лежит в папке JarvisBackups.
8. Секреты (ключи, пароли, appsettings.json) не трогай и не показывай.
9. В конце шага коротко напиши в display, чему пользователь научился, и предложи следующий шаг.";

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

            _teacherMode = _memory.Get(MemoryType.UserPreference, ModeKey) == "teacher";
        }

        public async Task HandleAsync(string text)
        {
            // 0. Переключатель режима наставника.
            if (TrySwitchMode(text))
                return;

            // 1. Локальные команды — всегда первыми, никогда не уходят в облако.
            //    В режиме наставника они на паузе: иначе слова вроде «найди» или «посчитай» в обычном
            //    вопросе по программированию запускали бы поиск или калькулятор вместо ответа ИИ.
            if (!_teacherMode && _localRouter.TryHandle(text))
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

        private bool TrySwitchMode(string text)
        {
            string t = text.ToLowerInvariant();

            if (TeacherOffPhrases.Any(p => t.Contains(p)))
            {
                SetTeacherMode(false);
                _speech.Say(new[] { "Обычный режим, сэр. Локальные команды снова работают." });
                return true;
            }

            if (TeacherOnPhrases.Any(p => t.Contains(p)))
            {
                SetTeacherMode(true);
                string note = _aiProvider == null ? " Но облачный интеллект сейчас не подключён, поэтому учить я пока не смогу." : "";
                _speech.Say(new[]
                {
                    "Режим наставника включён, сэр. Все ваши слова теперь идут через интеллект, а локальные команды на паузе. " +
                    "Чтобы вернуться, скажите: обычный режим." + note
                });
                return true;
            }

            return false;
        }

        private void SetTeacherMode(bool on)
        {
            _teacherMode = on;
            _memory.Set(MemoryType.UserPreference, ModeKey, on ? "teacher" : "normal");
            Console.WriteLine($"[Режим] {(on ? "Наставник" : "Обычный")}");
        }

        private string BuildSystemPrompt()
        {
            string prompt = string.Format(SystemPromptTemplate, _toolRegistry.DescribeAllForPrompt())
                            + BuildTasteContext()
                            + $"\n\nСейчас: {DateTime.Now:dddd, dd MMMM yyyy, HH:mm}."
                            + BuildMemoryContext();

            if (_teacherMode)
                prompt += TeacherPrompt;

            return prompt;
        }

        private string BuildMemoryContext()
        {
            var prefs = _memory.GetAll(MemoryType.UserPreference).Select(e => $"{e.Key}: {e.Value}");
            var facts = _memory.GetAll(MemoryType.Fact).Select(e => e.Value).TakeLast(10);
            var all = prefs.Concat(facts).ToList();
            return all.Count == 0 ? "" : "\nЧто известно о пользователе: " + string.Join("; ", all) + ".";
        }

        private async Task HandleVisionRequestAsync(string question)
        {
            try
            {
                Console.WriteLine("[Vision] Делаю скриншот экрана...");
                byte[] imageBytes = _screenshot.CaptureScreenPng();

                var plan = await _aiProvider!.GenerateWithImageAsync(VisionSystemPrompt, PrivacyFilter.Redact(question), imageBytes);
                // imageBytes выходит из области видимости здесь — нигде не сохранён на диск (п.24 ТЗ).

                Deliver(plan);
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
                string systemPrompt = BuildSystemPrompt();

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

                    string remembered = plan.Message ?? "";
                    if (!string.IsNullOrWhiteSpace(plan.Display))
                        remembered += "\n[Показано в окне]: " + Truncate(plan.Display, 1500);
                    _context.AddAssistant(remembered);

                    if (plan.Type == "message")
                    {
                        Deliver(plan);
                        if (usedInternet) _conversation.ForceSleep();
                        return;
                    }

                    // plan.Type == "plan"
                    if (plan.Actions.Any(a => InternetToolNames.Contains(a.Tool)))
                        usedInternet = true;

                    Deliver(plan);
                    var results = await _toolExecutor.ExecutePlanAsync(plan);

                    bool allSucceeded = results.Count > 0 && results.All(r => r.Success);
                    bool needsFollowUp = results.Any(r => r.NeedsFollowUp); // например, прочитанный файл: модель должна его увидеть
                    LogResults(results);

                    iteration++;
                    if ((allSucceeded && !needsFollowUp) || iteration >= MaxPlanIterations)
                    {
                        if (!allSucceeded)
                            _speech.Say(new[] { "Сэр, не всё удалось выполнить, но дальнейшие попытки исчерпаны." });
                        else if (needsFollowUp)
                            _speech.Say(new[] { "Сэр, я достиг лимита шагов за один раз. Скажите «продолжай», и я двинусь дальше." });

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

        /// <summary>
        /// Показывает подробности в окне и озвучивает только короткую часть.
        /// Если модель всё же прислала длинный текст или код в message — читаем вслух только первое предложение.
        /// </summary>
        private void Deliver(AiPlan plan)
        {
            string spoken = (plan.Message ?? "").Trim();
            string display = (plan.Display ?? "").Trim();

            if (spoken.Length > MaxSpokenChars || spoken.Contains("```"))
            {
                display = display.Length == 0 ? spoken : display + "\n\n" + spoken;
                spoken = FirstSentence(spoken) + " Подробности в окне.";
            }

            if (display.Length > 0)
                Console.WriteLine("[Подробности]\n" + display);

            if (spoken.Length > 0)
                _speech.Say(new[] { spoken });
        }

        private static string FirstSentence(string text)
        {
            int limit = Math.Min(text.Length, 200);
            for (int i = 10; i < limit; i++)
            {
                if (text[i] == '.' || text[i] == '!' || text[i] == '?')
                    return text.Substring(0, i + 1);
            }
            return "Сэр, ответ получился длинным.";
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max) + "…";

        private static void LogResults(System.Collections.Generic.List<ToolResult> results)
        {
            foreach (var result in results)
            {
                // Прочитанные файлы в окно не выводим целиком — они нужны модели, а не пользователю.
                string shown = result.NeedsFollowUp ? Truncate(result.Message, 200) : result.Message;
                Console.WriteLine(result.Success ? $"[Tool][OK] {shown}" : $"[Tool][FAIL] {shown}");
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