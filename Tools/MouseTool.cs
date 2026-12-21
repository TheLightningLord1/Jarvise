using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Medium risk (п.13 ТЗ: "управление мышью" — Medium). SecurityManager пропускает Medium
    /// без подтверждения, но при желании это легко ужесточить до High в одном месте — SecurityManager.
    /// </summary>
    public class MouseTool : IJarvisTool
    {
        public string Name => "MouseControl";
        public string Description => "Управляет мышью. Параметры: action ('move'|'click'|'click_at'), " +
                                      "x, y (для move/click_at), button ('left'|'right'|'middle', опционально).";
        public RiskLevel RiskLevel => RiskLevel.Medium;

        private readonly MouseController _mouse;

        public MouseTool(MouseController mouse) => _mouse = mouse;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("action", out var actionObj))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'action'."));

            string action = actionObj.ToString()?.ToLower() ?? "";
            var button = ParseButton(arguments);

            switch (action)
            {
                case "move":
                    if (!TryGetXY(arguments, out int mx, out int my))
                        return Task.FromResult(ToolResult.Fail("Не указаны x/y для 'move'."));
                    _mouse.MoveTo(mx, my);
                    return Task.FromResult(ToolResult.Ok($"Курсор перемещён в ({mx},{my})."));

                case "click":
                    _mouse.Click(button);
                    return Task.FromResult(ToolResult.Ok($"Клик ({button})."));

                case "click_at":
                    if (!TryGetXY(arguments, out int cx, out int cy))
                        return Task.FromResult(ToolResult.Fail("Не указаны x/y для 'click_at'."));
                    _mouse.ClickAt(cx, cy, button);
                    return Task.FromResult(ToolResult.Ok($"Клик ({button}) в точке ({cx},{cy})."));

                default:
                    return Task.FromResult(ToolResult.Fail($"Неизвестное действие '{action}'."));
            }
        }

        private static bool TryGetXY(Dictionary<string, object> args, out int x, out int y)
        {
            x = y = 0;
            return args.TryGetValue("x", out var xo) && int.TryParse(xo.ToString(), out x) &&
                   args.TryGetValue("y", out var yo) && int.TryParse(yo.ToString(), out y);
        }

        private static MouseButton ParseButton(Dictionary<string, object> args)
        {
            if (!args.TryGetValue("button", out var b)) return MouseButton.Left;
            return b.ToString()?.ToLower() switch
            {
                "right" => MouseButton.Right,
                "middle" => MouseButton.Middle,
                _ => MouseButton.Left
            };
        }
    }
}
