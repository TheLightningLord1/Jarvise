using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>Показывает, какие файлы есть в проекте Джарвиса (только разрешённые, без bin/obj/model/секретов).</summary>
    public class ListProjectFilesTool : IJarvisTool
    {
        public string Name => "ListProjectFiles";
        public string Description => "Показывает список файлов исходного кода проекта Джарвиса (относительные пути). Аргументы не требуются.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private const int MaxFiles = 200;
        private readonly ProjectGuard _guard;

        public ListProjectFilesTool(ProjectGuard guard) => _guard = guard;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!_guard.IsConfigured)
                return Task.FromResult(ToolResult.Fail("Папка проекта не задана. Укажите ProjectPath в appsettings.json."));

            try
            {
                var files = new List<string>();
                var pending = new Stack<string>();
                pending.Push(_guard.Root);

                // Обходим папки сами и сразу пропускаем закрытые (bin на несколько гигабайт, obj, .git, model),
                // а не перечисляем всё подряд и фильтруем потом — так список строится мгновенно.
                while (pending.Count > 0 && files.Count < MaxFiles)
                {
                    string dir = pending.Pop();

                    foreach (string sub in Directory.EnumerateDirectories(dir))
                    {
                        string relDir = Path.GetRelativePath(_guard.Root, sub);
                        if (!ProjectGuard.IsBlockedRelative(relDir))
                            pending.Push(sub);
                    }

                    foreach (string file in Directory.EnumerateFiles(dir))
                    {
                        string rel = Path.GetRelativePath(_guard.Root, file);
                        if (!ProjectGuard.IsBlockedRelative(rel) && ProjectGuard.IsReadableExtension(rel))
                            files.Add(rel);
                        if (files.Count >= MaxFiles) break;
                    }
                }

                files.Sort(StringComparer.OrdinalIgnoreCase);

                return Task.FromResult(ToolResult.Data(
                    files.Count == 0
                        ? "В папке проекта не найдено подходящих файлов."
                        : "Файлы проекта:\n" + string.Join("\n", files)));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolResult.Fail($"Не удалось получить список файлов: {ex.Message}"));
            }
        }
    }
}