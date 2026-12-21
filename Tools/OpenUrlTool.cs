using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>Открывает URL в Firefox. Только http/https — никаких file:// или произвольных схем.</summary>
    public class OpenUrlTool : IJarvisTool
    {
        public string Name => "OpenUrl";
        public string Description => "Открывает указанный URL (http/https) в браузере. Параметр: url.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private const string BrowserPath = @"C:\Program Files\Mozilla Firefox\firefox.exe";

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("url", out var urlObj))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'url'."));

            string url = urlObj.ToString() ?? "";

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return Task.FromResult(ToolResult.Fail("Разрешены только http/https ссылки."));
            }

            try
            {
                Process.Start(BrowserPath, url);
                return Task.FromResult(ToolResult.Ok($"Открыт URL: {url}"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось открыть URL: {ex.Message}"));
            }
        }
    }
}
