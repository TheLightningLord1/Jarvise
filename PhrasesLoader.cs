using System;
using System.IO;
using System.Text.Json;

namespace MyJarvis.Configuration
{
    public static class PhrasesLoader
    {
        public static string DefaultPath =>
            Path.Combine(AppContext.BaseDirectory, "phrases.json");

        /// <summary>
        /// Пытается загрузить конфиг. Возвращает null при ошибке (файл не найден, битый JSON и т.д.)
        /// — вызывающий код сам решает, что делать (Program.cs просто завершает работу с понятным сообщением).
        /// </summary>
        public static PhrasesConfig? Load(string path, out string? error)
        {
            error = null;
            try
            {
                string json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<PhrasesConfig>(json);
                if (loaded == null)
                {
                    error = "Файл прочитан, но десериализация вернула пусто.";
                    return null;
                }
                return loaded;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }
    }
}
