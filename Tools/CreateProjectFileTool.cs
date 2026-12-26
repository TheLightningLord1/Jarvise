using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>Создаёт НОВЫЙ файл в проекте. Уже существующий файл не трогает (для этого есть EditProjectFile).</summary>
    public class CreateProjectFileTool : IJarvisTool
    {
        public string Name => "CreateProjectFile";
        public string Description => "Создаёт новый файл в проекте Джарвиса. Параметры: path (относительный путь, например 'Tools/MyTool.cs'), content (полный текст файла).";
        public RiskLevel RiskLevel => RiskLevel.High;

        private readonly ProjectGuard _guard;

        public CreateProjectFileTool(ProjectGuard guard) => _guard = guard;

        public string DescribeCall(Dictionary<string, object> arguments) =>
            $"создать новый файл {Get(arguments, "path")} в проекте Джарвиса";

        public string Preview(Dictionary<string, object> arguments)
        {
            string content = Get(arguments, "content");
            if (content.Length > 1500) content = content.Substring(0, 1500) + "\n[...обрезано в предпросмотре]";
            return $"Новый файл: {Get(arguments, "path")}\n--- СОДЕРЖИМОЕ ---\n{content}";
        }

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            string path = Get(arguments, "path");
            string content = Get(arguments, "content");

            if (!_guard.TryResolve(path, forWrite: true, out string full, out string error))
                return Task.FromResult(ToolResult.Fail(error));
            if (File.Exists(full))
                return Task.FromResult(ToolResult.Fail($"Файл '{path}' уже существует. Чтобы изменить его, используй EditProjectFile."));
            if (string.IsNullOrWhiteSpace(content))
                return Task.FromResult(ToolResult.Fail("Не указан content — текст нового файла."));

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, content.Replace("\r\n", "\n").Replace("\n", Environment.NewLine), new UTF8Encoding(true));
                return Task.FromResult(ToolResult.Data(
                    $"Файл {path} создан. Если это новый класс, не забудьте зарегистрировать его (например, в App.xaml.cs) и пересобрать проект."));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось создать файл: {ex.Message}"));
            }
        }

        private static string Get(Dictionary<string, object> args, string key) =>
            args.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";
    }
}
