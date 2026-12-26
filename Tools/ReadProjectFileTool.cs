using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>Читает файл проекта, чтобы Джарвис смотрел на настоящий код, а не выдумывал его.</summary>
    public class ReadProjectFileTool : IJarvisTool
    {
        public string Name => "ReadProjectFile";
        public string Description => "Читает файл исходного кода проекта Джарвиса. Параметр: path — относительный путь, например 'Core/RequestRouter.cs'.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private const int MaxChars = 24000;
        private readonly ProjectGuard _guard;

        public ReadProjectFileTool(ProjectGuard guard) => _guard = guard;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            arguments.TryGetValue("path", out var pathObj);
            if (!_guard.TryResolve(pathObj?.ToString(), forWrite: false, out string full, out string error))
                return Task.FromResult(ToolResult.Fail(error));

            if (!File.Exists(full))
                return Task.FromResult(ToolResult.Fail($"Файл '{pathObj}' не найден. Сначала вызови ListProjectFiles."));

            try
            {
                string text = File.ReadAllText(full);
                string note = "";
                if (text.Length > MaxChars)
                {
                    text = text.Substring(0, MaxChars);
                    note = $"\n[...файл длиннее {MaxChars} символов, показано только начало]";
                }
                return Task.FromResult(ToolResult.Data($"Содержимое {pathObj}:\n{text}{note}"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось прочитать файл: {ex.Message}"));
            }
        }
    }
}