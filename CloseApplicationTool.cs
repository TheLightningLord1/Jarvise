using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    public class CloseApplicationTool : IJarvisTool
    {
        public string Name => "CloseApplication";
        public string Description => "Закрывает приложение по имени процесса (без .exe), например 'firefox', 'notepad'. Параметр: processName.";
        public RiskLevel RiskLevel => RiskLevel.Medium;

        private readonly WindowController _window;

        public CloseApplicationTool(WindowController window) => _window = window;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("processName", out var nameObj) || string.IsNullOrWhiteSpace(nameObj?.ToString()))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'processName'."));

            string name = nameObj!.ToString()!;
            bool closed = _window.CloseApplication(name);

            return Task.FromResult(closed
                ? ToolResult.Ok($"Приложение '{name}' закрыто.")
                : ToolResult.Fail($"Процесс '{name}' не найден среди запущенных."));
        }
    }
}
