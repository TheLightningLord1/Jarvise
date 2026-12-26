using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Заменяет ОДИН фрагмент в файле проекта. Намеренно не «перезаписать файл целиком»:
    /// если модель ошибётся или оборвёт ответ, пострадает только один кусок, а не весь файл.
    /// Перед каждым изменением делается копия в JarvisBackups. Всегда требует подтверждения (High).
    /// </summary>
    public class EditProjectFileTool : IJarvisTool
    {
        public string Name => "EditProjectFile";
        public string Description => "Заменяет один фрагмент текста в файле проекта. Параметры: path (относительный путь), " +
                                      "oldText (точный существующий фрагмент, встречается в файле ровно один раз), newText (чем заменить).";
        public RiskLevel RiskLevel => RiskLevel.High;

        private readonly ProjectGuard _guard;

        public EditProjectFileTool(ProjectGuard guard) => _guard = guard;

        public string DescribeCall(Dictionary<string, object> arguments) =>
            $"изменить файл {Get(arguments, "path")} в проекте Джарвиса";

        public string Preview(Dictionary<string, object> arguments) =>
            $"Файл: {Get(arguments, "path")}\n--- БЫЛО ---\n{Cut(Get(arguments, "oldText"))}\n--- СТАНЕТ ---\n{Cut(Get(arguments, "newText"))}";

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            string path = Get(arguments, "path");
            string oldText = Get(arguments, "oldText");
            string newText = Get(arguments, "newText");

            if (!_guard.TryResolve(path, forWrite: true, out string full, out string error))
                return Task.FromResult(ToolResult.Fail(error));
            if (!File.Exists(full))
                return Task.FromResult(ToolResult.Fail($"Файл '{path}' не найден. Для нового файла используй CreateProjectFile."));
            if (string.IsNullOrEmpty(oldText))
                return Task.FromResult(ToolResult.Fail("Не указан oldText — какой фрагмент заменить."));

            try
            {
                // Читаем байты, чтобы сохранить кодировку (BOM) и переводы строк как были.
                byte[] bytes = File.ReadAllBytes(full);
                bool hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                int skip = hasBom ? 3 : 0;
                string raw = new UTF8Encoding(false).GetString(bytes, skip, bytes.Length - skip);

                bool crlf = raw.Contains("\r\n");
                string content = raw.Replace("\r\n", "\n");
                oldText = oldText.Replace("\r\n", "\n");
                newText = newText.Replace("\r\n", "\n");

                int count = CountOccurrences(content, oldText);
                if (count == 0)
                    return Task.FromResult(ToolResult.Fail(
                        "Фрагмент oldText не найден в файле. Он должен совпадать символ в символ (включая отступы). Перечитай файл через ReadProjectFile."));
                if (count > 1)
                    return Task.FromResult(ToolResult.Fail(
                        $"Фрагмент oldText встречается {count} раз. Возьми фрагмент подлиннее, чтобы он был уникальным."));

                string backupDir = _guard.Backup(full);

                int index = content.IndexOf(oldText, StringComparison.Ordinal);
                string updated = content.Remove(index, oldText.Length).Insert(index, newText);
                if (crlf) updated = updated.Replace("\n", "\r\n");

                File.WriteAllText(full, updated, new UTF8Encoding(hasBom));

                return Task.FromResult(ToolResult.Data(
                    $"Файл {path} изменён. Копия старой версии: {backupDir}. Чтобы изменение заработало, пересоберите и перезапустите проект."));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось изменить файл: {ex.Message}"));
            }
        }

        private static int CountOccurrences(string text, string part)
        {
            int count = 0, pos = 0;
            while ((pos = text.IndexOf(part, pos, StringComparison.Ordinal)) >= 0)
            {
                count++;
                pos += part.Length;
            }
            return count;
        }

        private static string Get(Dictionary<string, object> args, string key) =>
            args.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";

        private static string Cut(string s) => s.Length <= 800 ? s : s.Substring(0, 800) + "\n[...обрезано в предпросмотре]";
    }
}