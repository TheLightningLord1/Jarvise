using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    public class GetTimeTool : IJarvisTool
    {
        public string Name => "GetTime";
        public string Description => "Возвращает текущее время. Аргументы не требуются.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            string time = DateTime.Now.ToString("HH:mm");
            return Task.FromResult(ToolResult.Ok($"Сейчас {time}."));
        }
    }
}
