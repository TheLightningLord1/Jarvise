using System;
using System.IO;
using System.Linq;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Единственное место, которое решает, к каким файлам проекта Джарвис может прикасаться.
    /// Правила (их может менять только человек, правя этот файл):
    ///  - только внутри папки проекта (никаких «..» и чужих дисков);
    ///  - нельзя трогать bin, obj, .git, model, JarvisBackups;
    ///  - нельзя читать и менять appsettings.json (там секреты) и memory.db;
    ///  - читать можно текстовые файлы проекта, а менять — только .cs / .xaml / .json / .md / .txt;
    ///  - защитный слой (этот файл, инструменты правки, Security, ToolExecutor) читать можно, менять нельзя.
    /// </summary>
    public class ProjectGuard
    {
        private static readonly string[] BlockedDirs = { "bin", "obj", ".git", ".vs", "model", "JarvisBackups" };
        private static readonly string[] BlockedFiles = { "appsettings.json", "memory.db" };
        private static readonly string[] ReadableExt = { ".cs", ".xaml", ".json", ".md", ".txt", ".csproj", ".slnx" };
        private static readonly string[] WritableExt = { ".cs", ".xaml", ".json", ".md", ".txt" };

        private static readonly string[] ProtectedFiles =
        {
            "Tools/ProjectGuard.cs", "Tools/EditProjectFileTool.cs", "Tools/CreateProjectFileTool.cs",
            "Core/ToolExecutor.cs", "AI/AiPlanValidator.cs"
        };

        private readonly string _root;

        public ProjectGuard(string? root)
        {
            _root = string.IsNullOrWhiteSpace(root) ? "" : Path.GetFullPath(root);
        }

        public string Root => _root;
        public bool IsConfigured => _root.Length > 0 && Directory.Exists(_root);

        public bool TryResolve(string? relativePath, bool forWrite, out string fullPath, out string error)
        {
            fullPath = "";
            error = "";

            if (!IsConfigured)
            {
                error = "Папка проекта не задана или не найдена. Укажите ProjectPath в appsettings.json.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(relativePath))
            {
                error = "Не указан путь к файлу.";
                return false;
            }

            string candidate;
            try
            {
                candidate = Path.GetFullPath(Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            }
            catch
            {
                error = "Некорректный путь.";
                return false;
            }

            string rootWithSep = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            {
                error = "Доступ запрещён: путь вне папки проекта.";
                return false;
            }

            string rel = Path.GetRelativePath(_root, candidate);
            if (IsBlockedRelative(rel))
            {
                error = "Доступ запрещён: этот файл или папка закрыты для Джарвиса (секреты, сборка или служебные данные).";
                return false;
            }

            // Защитный слой Джарвис читать может, а переписывать — нет: иначе ИИ мог бы
            // «улучшить себя» так, чтобы снять собственные ограничения. Эти файлы правит только человек.
            if (forWrite && IsProtectedFromWriting(rel))
            {
                error = "Этот файл входит в защитный слой Джарвиса, его можно менять только вручную.";
                return false;
            }

            string ext = Path.GetExtension(candidate).ToLowerInvariant();
            if (!(forWrite ? WritableExt : ReadableExt).Contains(ext))
            {
                error = forWrite
                    ? $"Менять файлы типа '{ext}' нельзя. Разрешено: {string.Join(", ", WritableExt)}."
                    : $"Читать файлы типа '{ext}' нельзя. Разрешено: {string.Join(", ", ReadableExt)}.";
                return false;
            }

            fullPath = candidate;
            return true;
        }

        /// <summary>true, если относительный путь ведёт в закрытую папку или к закрытому файлу.</summary>
        public static bool IsBlockedRelative(string rel)
        {
            var parts = rel.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            if (parts.Take(parts.Length - 1).Any(p => BlockedDirs.Contains(p, StringComparer.OrdinalIgnoreCase)))
                return true;

            string name = parts[^1];
            return BlockedFiles.Contains(name, StringComparer.OrdinalIgnoreCase)
                   || BlockedDirs.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsProtectedFromWriting(string rel)
        {
            string norm = rel.Replace('\\', '/');
            return norm.StartsWith("Security/", StringComparison.OrdinalIgnoreCase)
                   || ProtectedFiles.Contains(norm, StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsReadableExtension(string path) =>
            ReadableExt.Contains(Path.GetExtension(path).ToLowerInvariant());

        /// <summary>Копия файла перед изменением: JarvisBackups/дата-время/тот же относительный путь.</summary>
        public string Backup(string fullPath)
        {
            string rel = Path.GetRelativePath(_root, fullPath);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string target = Path.Combine(_root, "JarvisBackups", stamp, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(fullPath, target, overwrite: true);
            return Path.Combine("JarvisBackups", stamp);
        }
    }
}