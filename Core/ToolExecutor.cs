using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.AI;
using MyJarvis.Security;
using MyJarvis.Tools;
using MyJarvis.Voice;

namespace MyJarvis.Core
{
    /// <summary>
    /// Единственное место, где структурированный план от облачного AI превращается в реальные действия.
    /// Phase 6: High-risk шаги больше не отклоняются автоматически — ToolExecutor запрашивает
    /// голосовое подтверждение через ConfirmationManager и ждёт ответа "да"/"нет", прежде чем продолжить.
    /// Critical по-прежнему запрещён безусловно — подтверждение его не разблокирует (п.13 ТЗ).
    /// </summary>
    public class ToolExecutor
    {
        private readonly ToolRegistry _registry;
        private readonly SecurityManager _security;
        private readonly ConfirmationManager _confirmation;
        private readonly SpeechSynthesizerService _speech;

        public ToolExecutor(
            ToolRegistry registry,
            SecurityManager security,
            ConfirmationManager confirmation,
            SpeechSynthesizerService speech)
        {
            _registry = registry;
            _security = security;
            _confirmation = confirmation;
            _speech = speech;
        }

        public async Task<List<ToolResult>> ExecutePlanAsync(AiPlan plan, CancellationToken cancellationToken = default)
        {
            var results = new List<ToolResult>();

            foreach (var action in plan.Actions)
            {
                var tool = _registry.Get(action.Tool);

                if (tool == null)
                {
                    results.Add(ToolResult.Fail($"Инструмент '{action.Tool}' не зарегистрирован — запрос отклонён."));
                    continue;
                }

                var decision = _security.Evaluate(tool.RiskLevel);

                if (decision == SecurityDecision.Deny)
                {
                    results.Add(ToolResult.Fail(
                        $"Инструмент '{action.Tool}' имеет критический уровень риска и запрещён безусловно."));
                    continue;
                }

                if (decision == SecurityDecision.RequireConfirmation)
                {
                    // Сначала показываем в окне, что именно изменится, потом спрашиваем.
                    string preview = tool.Preview(action.Arguments);
                    if (!string.IsNullOrWhiteSpace(preview))
                        Console.WriteLine("[Предпросмотр]\n" + preview);

                    string question = $"Сэр, подтвердите действие: {tool.DescribeCall(action.Arguments)}";
                    bool confirmed = await _confirmation.RequestConfirmationAsync(question, _speech);

                    if (!confirmed)
                    {
                        results.Add(ToolResult.Fail($"Пользователь не подтвердил выполнение '{action.Tool}'."));
                        _speech.Say(new[] { "Хорошо, отменяю.", "Понял, не буду это выполнять." });
                        break; // отказ от опасного шага — не продолжаем план вслепую
                    }
                }

                try
                {
                    var result = await tool.ExecuteAsync(action.Arguments, cancellationToken);
                    results.Add(result);

                    if (!result.Success)
                        break;
                }
                catch (Exception ex)
                {
                    results.Add(ToolResult.Fail($"Ошибка при выполнении '{action.Tool}': {ex.Message}"));
                    break;
                }
            }

            return results;
        }
    }
}
