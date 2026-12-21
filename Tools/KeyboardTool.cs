using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    public class KeyboardTool : IJarvisTool
    {
        public string Name => "KeyboardControl";
        public string Description => "Вводит текст или нажимает клавиши. Параметры: action ('type'|'press_key'|'hotkey'), " +
                                      "text (для 'type'), key (для 'press_key'), keys — массив строк (для 'hotkey', напр. ['ctrl','s']).";
        public RiskLevel RiskLevel => RiskLevel.Medium;

        private readonly KeyboardController _keyboard;

        public KeyboardTool(KeyboardController keyboard) => _keyboard = keyboard;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("action", out var actionObj))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'action'."));

            string action = actionObj.ToString()?.ToLower() ?? "";

            switch (action)
            {
                case "type":
                    if (!arguments.TryGetValue("text", out var textObj) || string.IsNullOrEmpty(textObj?.ToString()))
                        return Task.FromResult(ToolResult.Fail("Не указан параметр 'text'."));
                    _keyboard.TypeText(textObj!.ToString()!);
                    return Task.FromResult(ToolResult.Ok("Текст введён."));

                case "press_key":
                    if (!arguments.TryGetValue("key", out var keyObj))
                        return Task.FromResult(ToolResult.Fail("Не указан параметр 'key'."));
                    bool pressed = _keyboard.PressKey(keyObj.ToString() ?? "");
                    return Task.FromResult(pressed
                        ? ToolResult.Ok($"Нажата клавиша '{keyObj}'.")
                        : ToolResult.Fail($"Неизвестная клавиша '{keyObj}'."));

                case "hotkey":
                    if (!arguments.TryGetValue("keys", out var keysObj))
                        return Task.FromResult(ToolResult.Fail("Не указан параметр 'keys'."));

                    var keys = ExtractStringList(keysObj);
                    bool ok = _keyboard.PressHotkey(keys);
                    return Task.FromResult(ok
                        ? ToolResult.Ok($"Выполнена комбинация: {string.Join("+", keys)}.")
                        : ToolResult.Fail("Не удалось разобрать комбинацию клавиш."));

                default:
                    return Task.FromResult(ToolResult.Fail($"Неизвестное действие '{action}'."));
            }
        }

        /// <summary>Модель может прислать keys как JsonElement-массив или как список object — приводим к строкам.</summary>
        private static List<string> ExtractStringList(object keysObj)
        {
            if (keysObj is System.Text.Json.JsonElement je && je.ValueKind == System.Text.Json.JsonValueKind.Array)
                return je.EnumerateArray().Select(e => e.GetString() ?? "").ToList();

            if (keysObj is IEnumerable<object> list)
                return list.Select(o => o.ToString() ?? "").ToList();

            return new List<string> { keysObj.ToString() ?? "" };
        }
    }
}
