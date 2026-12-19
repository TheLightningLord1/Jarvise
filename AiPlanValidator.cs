using System.Linq;
using MyJarvis.Tools;

namespace MyJarvis.AI
{
    public static class AiPlanValidator
    {
        public static (bool isValid, string? error) Validate(AiPlan? plan, ToolRegistry registry)
        {
            if (plan == null)
                return (false, "Модель вернула пустой или невалидный JSON.");

            if (plan.Type != "message" && plan.Type != "plan")
                return (false, $"Неизвестный тип ответа: '{plan.Type}'.");

            if (plan.Type == "message")
                return (true, null); // просто текстовый ответ, без действий — валиден

            if (plan.Actions == null || plan.Actions.Count == 0)
                return (false, "Тип 'plan' указан, но список actions пуст.");

            foreach (var action in plan.Actions)
            {
                if (string.IsNullOrWhiteSpace(action.Tool))
                    return (false, "Найден action без имени инструмента.");

                if (registry.Get(action.Tool) == null)
                    return (false, $"Инструмент '{action.Tool}' не существует в ToolRegistry.");
            }

            return (true, null);
        }
    }
}
