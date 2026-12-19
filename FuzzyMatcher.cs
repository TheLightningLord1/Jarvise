using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MyJarvis.Utils
{
    /// <summary>
    /// Локальное (без облака) нечёткое сопоставление голосовой фразы с ключевыми словами команды.
    /// Решает две разные проблемы:
    /// 1) синонимы глаголов ("запусти"/"включи"/"открой" — должны считаться одним и тем же);
    /// 2) "мусорные" слова и опечатки/окончания ("-ка", "плиз", "браузера" вместо "браузер").
    /// НЕ понимает смысл — это эвристика, а не языковая модель, поэтому иногда будет промахиваться
    /// на непредвиденных формулировках. Для таких случаев по-прежнему есть fallback в облако.
    /// </summary>
    public static class FuzzyMatcher
    {
        private static readonly HashSet<string> FillerWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "ка", "мне", "пожалуйста", "плиз", "пожалуй", "ну", "давай", "же", "то", "как-то", "бы"
        };

        // Группы синонимов — при нормализации все слова из группы заменяются на первое (канонiczное).
        private static readonly List<string[]> SynonymGroups = new()
        {
            new[] { "открой", "запусти", "включи", "активируй", "заведи", "стартани", "врубани", "подними" },
            new[] { "закрой", "выключи", "заверши", "убей", "прибей" },
            new[] { "найди", "поищи", "погугли", "загугли", "поиск" },
        };

        private static readonly Dictionary<string, string> SynonymMap = BuildSynonymMap();

        private static Dictionary<string, string> BuildSynonymMap()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in SynonymGroups)
                foreach (var word in group)
                    map[word] = group[0];
            return map;
        }

        /// <summary>Нормализует фразу: нижний регистр, убирает пунктуацию, дефисы-суффиксы, мусорные слова, синонимы.</summary>
        private static List<string> Normalize(string text)
        {
            string cleaned = Regex.Replace(text.ToLowerInvariant(), @"[^а-яё\s\-]", " ");
            var rawTokens = cleaned.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);

            var result = new List<string>();
            foreach (var token in rawTokens)
            {
                if (FillerWords.Contains(token)) continue;
                result.Add(SynonymMap.TryGetValue(token, out var canon) ? canon : token);
            }
            return result;
        }

        /// <summary>Классическое расстояние Левенштейна — допуск на опечатки/окончания слов.</summary>
        private static int Levenshtein(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;

            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            return d[a.Length, b.Length];
        }

        private static bool WordsMatch(string a, string b)
        {
            if (a == b) return true;
            if (a.Length >= 4 && b.Length >= 4 && (a.Contains(b) || b.Contains(a))) return true; // окончания слов
            int maxLen = Math.Max(a.Length, b.Length);
            int allowedDistance = maxLen <= 4 ? 1 : 2;
            return Levenshtein(a, b) <= allowedDistance;
        }

        /// <summary>
        /// true, если normalized(text) содержит достаточно слов из normalized(keyword) — с учётом синонимов/опечаток.
        /// threshold — доля слов ключевика, которые обязаны найтись (по умолчанию 70%).
        /// </summary>
        public static bool IsFuzzyMatch(string text, string keyword, double threshold = 0.7)
        {
            var textWords = Normalize(text);
            var keywordWords = Normalize(keyword);
            if (keywordWords.Count == 0) return false;

            int matched = keywordWords.Count(kw => textWords.Any(tw => WordsMatch(tw, kw)));
            return (double)matched / keywordWords.Count >= threshold;
        }
    }
}