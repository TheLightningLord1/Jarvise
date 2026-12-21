using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Открывает известное приложение по логическому имени (не по произвольному пути!).
    /// AI не может передать сюда произвольный путь к файлу — только один из зарегистрированных алиасов,
    /// это и есть защита от "AI, открой C:\Users\...\passwords.txt" (см. п.12 ТЗ).
    /// </summary>
    public class OpenApplicationTool : IJarvisTool
    {
        public string Name => "OpenApplication";
        public string Description => "Открывает известное приложение по имени. Допустимые значения application: " +
                                      "firefox, calculator, notepad, telegram.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        // Whitelist — единственный источник правды о том, что можно запускать.
        private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["firefox"] = @"C:\Program Files\Mozilla Firefox\firefox.exe",
            ["calculator"] = "calc.exe",
            ["calc"] = "calc.exe",
            ["notepad"] = "notepad.exe",
            ["telegram"] = "telegram.exe"
        };

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("application", out var appObj))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'application'."));

            string app = appObj.ToString() ?? "";

            if (!Aliases.TryGetValue(app, out var path))
                return Task.FromResult(ToolResult.Fail($"Приложение '{app}' не в списке разрешённых."));

            try
            {
                Process.Start(path);
                return Task.FromResult(ToolResult.Ok($"Приложение '{app}' запущено."));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось запустить '{app}': {ex.Message}"));
            }
        }
    }
}
