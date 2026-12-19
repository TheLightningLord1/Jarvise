using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Computer;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Открывает файл ТОЛЬКО если он находится в AllowedDirectories (Desktop/Documents, см. FileSystemGuard).
    /// Это прямая защита от "AI, открой C:\Users\...\passwords.txt" (сценарий из п.12 ТЗ).
    /// </summary>
    public class OpenFileTool : IJarvisTool
    {
        public string Name => "OpenFile";
        public string Description => "Открывает файл в приложении по умолчанию. Разрешено только в папках Desktop/Documents. Параметр: path.";
        public RiskLevel RiskLevel => RiskLevel.Medium;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("path", out var pathObj) || string.IsNullOrWhiteSpace(pathObj?.ToString()))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'path'."));

            string path = pathObj!.ToString()!;

            if (!FileSystemGuard.IsPathAllowed(path))
                return Task.FromResult(ToolResult.Fail("Доступ запрещён: путь вне разрешённых директорий (Desktop/Documents)."));

            if (!File.Exists(path))
                return Task.FromResult(ToolResult.Fail($"Файл '{path}' не найден."));

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                return Task.FromResult(ToolResult.Ok($"Файл открыт: {path}"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось открыть файл: {ex.Message}"));
            }
        }
    }
}
