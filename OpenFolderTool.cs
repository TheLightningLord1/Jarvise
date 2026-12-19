using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    public class OpenFolderTool : IJarvisTool
    {
        public string Name => "OpenFolder";
        public string Description => "Открывает папку в проводнике. Разрешено только Desktop/Documents. Параметр: path.";
        public RiskLevel RiskLevel => RiskLevel.Medium;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("path", out var pathObj) || string.IsNullOrWhiteSpace(pathObj?.ToString()))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'path'."));

            string path = pathObj!.ToString()!;

            if (!FileSystemGuard.IsPathAllowed(path))
                return Task.FromResult(ToolResult.Fail("Доступ запрещён: путь вне разрешённых директорий (Desktop/Documents)."));

            if (!Directory.Exists(path))
                return Task.FromResult(ToolResult.Fail($"Папка '{path}' не найдена."));

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
                return Task.FromResult(ToolResult.Ok($"Папка открыта: {path}"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось открыть папку: {ex.Message}"));
            }
        }
    }
}
