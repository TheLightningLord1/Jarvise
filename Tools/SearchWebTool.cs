using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    public class SearchWebTool : IJarvisTool
    {
        public string Name => "SearchWeb";
        public string Description => "Открывает поиск Google по заданному запросу. Параметр: query.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private const string BrowserPath = @"C:\Program Files\Mozilla Firefox\firefox.exe";

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("query", out var queryObj) || string.IsNullOrWhiteSpace(queryObj?.ToString()))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'query'."));

            string query = queryObj!.ToString()!;
            string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";

            try
            {
                Process.Start(BrowserPath, url);
                return Task.FromResult(ToolResult.Ok($"Открыт поиск по запросу: {query}"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось выполнить поиск: {ex.Message}"));
            }
        }
    }
}
