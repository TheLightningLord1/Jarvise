using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MyJarvis.Core
{
    public record WatchItem(string Category, string Title);

    /// <summary>
    /// Читает текстовый список с опциональными заголовками категорий (строки вида "## Аниме").
    /// Всё между заголовками относится к последней встреченной категории; до первого заголовка — "Без категории".
    /// Поддерживает исключение уже просмотренных тайтлов при случайном выборе.
    /// </summary>
    public abstract class WatchlistFileService
    {
        private readonly string _filePath;
        private readonly Random _rnd = new();

        protected WatchlistFileService(string filePath)
        {
            _filePath = filePath;
        }

        public bool FileExists => File.Exists(_filePath);
        public string FilePath => _filePath;

        public List<WatchItem> GetAll()
        {
            if (!FileExists) return new List<WatchItem>();

            var result = new List<WatchItem>();
            string currentCategory = "Без категории";

            foreach (var raw in File.ReadAllLines(_filePath))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                if (line.StartsWith("##"))
                {
                    currentCategory = line.TrimStart('#').Trim();
                    continue;
                }
                if (line.StartsWith("#")) continue; // обычный комментарий

                result.Add(new WatchItem(currentCategory, line));
            }
            return result;
        }

        /// <summary>
        /// Случайный элемент. category — необязательный фильтр (регистронезависимо, частичное совпадение).
        /// exclude — набор названий, которые нужно пропустить (например, уже просмотренные).
        /// </summary>
        public string? GetRandom(string? category = null, IEnumerable<string>? exclude = null)
        {
            var excludeSet = new HashSet<string>(exclude ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            var pool = GetAll()
                .Where(i => category == null || i.Category.Contains(category, StringComparison.OrdinalIgnoreCase))
                .Where(i => !excludeSet.Contains(i.Title))
                .ToList();

            return pool.Count == 0 ? null : pool[_rnd.Next(pool.Count)].Title;
        }
    }

    public class MovieWatchlistService : WatchlistFileService
    {
        public MovieWatchlistService(string filePath) : base(filePath) { }
    }

    public class GameWatchlistService : WatchlistFileService
    {
        public GameWatchlistService(string filePath) : base(filePath) { }
    }
}