using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    public class GetActiveWindowTool : IJarvisTool
    {
        public string Name => "GetActiveWindow";
        public string Description => "Возвращает заголовок и имя процесса активного окна. Аргументы не требуются.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private readonly WindowController _window;

        public GetActiveWindowTool(WindowController window) => _window = window;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            string title = _window.GetActiveWindowTitle();
            string process = _window.GetActiveProcessName();
            return Task.FromResult(ToolResult.Ok($"Активное окно: '{title}' (процесс: {process})."));
        }
    }
}
