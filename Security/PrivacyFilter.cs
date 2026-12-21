using System.Text.RegularExpressions;

namespace MyJarvis.Security
{
    /// <summary>
    /// Последний рубеж перед отправкой чего-либо в облако (п.15-16 ТЗ).
    /// Даже если пользователь случайно продиктует API-ключ или пароль — это не должно улететь наружу.
    /// Правила — простые regex; при необходимости расширяются без изменения вызывающего кода.
    /// </summary>
    public static class PrivacyFilter
    {
        // Типичные форматы API-ключей: sk-..., ключи вида длинных base64/hex-строк после "ключ"/"key"/"token".
        private static readonly Regex ApiKeyPattern = new(
            @"\b(sk|pk|api|key|token)[-_][A-Za-z0-9]{8,}\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex EmailPattern = new(
            @"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled);

        // "пароль <что угодно до конца слова/фразы>" — грубая эвристика, лучше перебдеть.
        private static readonly Regex PasswordPattern = new(
            @"(пароль|password)[\s:]+\S+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Длинные подряд идущие цифры (16+) — похоже на номер карты/счёта.
        private static readonly Regex LongDigitSequencePattern = new(
            @"\b\d{13,19}\b",
            RegexOptions.Compiled);

        public static string Redact(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            string result = text;
            result = ApiKeyPattern.Replace(result, "[REDACTED_API_KEY]");
            result = PasswordPattern.Replace(result, "[REDACTED_PASSWORD]");
            result = EmailPattern.Replace(result, "[REDACTED_EMAIL]");
            result = LongDigitSequencePattern.Replace(result, "[REDACTED_NUMBER]");
            return result;
        }
    }
}
