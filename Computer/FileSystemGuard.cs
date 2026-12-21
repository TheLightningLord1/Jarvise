using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MyJarvis.Computer
{
    /// <summary>
    /// Защита от path traversal и доступа к произвольным файлам (п.48-49 ТЗ).
    /// По умолчанию разрешены только Desktop и Documents — это НЕ настраивается облачным AI,
    /// расширять список может только человек, меняя код здесь.
    /// </summary>
    public static class FileSystemGuard
    {
        private static readonly List<string> AllowedDirectories = new()
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };

        public static bool IsPathAllowed(string path)
        {
            try
            {
                string fullPath = Path.GetFullPath(path);
                return AllowedDirectories.Any(dir =>
                    fullPath.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false; // любой некорректный путь — не разрешён, безопасный дефолт
            }
        }
    }
}
