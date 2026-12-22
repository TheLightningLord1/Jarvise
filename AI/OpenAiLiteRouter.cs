using MyJarvis.AI;
using System.Collections.Generic;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic;

namespace djarvis.AI
{
    public class OpenAiLiteRouter : IAiProvider
    {
        private DateTime _lastRequestAt = DateTime.MinValue;
        private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(3);
        private readonly HttpClient _http;
        private readonly string _model;
        private readonly string _endpoint;
        public OpenAiLiteRouter(string apiKey, string model, string baseUrl)
        {
            _model = model;
            _endpoint = baseUrl.TrimEnd('/') + "/chat/completions";
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12 | System.Net.SecurityProtocolType.Tls13;
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
     }
        public async Task<AiPlan> GenerateAsync(string systemPrompt, IReadOnlyList<ConversationTurn> history,
    string userMessage, CancellationToken cancellationToken = default)
        {
            var messages = new List<object> { new { role = "system", content = systemPrompt } };
            foreach (var turn in history)
                messages.Add(new { role = turn.Role, content = turn.Content });
            return await SendAsync(messages, cancellationToken);
        }
        public async Task<AiPlan> GenerateWithImageAsync(
            string systemPrompt,
            string question,
            byte[] imageBytes,
            string mediaType = "image/png",
            CancellationToken cancellationToken = default)
        {
            string dataUrl = $"data:{mediaType};base64,{Convert.ToBase64String(imageBytes)}";

            var messages = new List<object>
            {
                new { role = "system", content = systemPrompt },
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "text", text = question },
                        new { type = "image_url", image_url = new { url = dataUrl } }
                    }
                }
            };

            return await SendAsync(messages, cancellationToken);
        }

        private async Task<AiPlan> SendAsync(List<object> messages, CancellationToken ct)
        {
            var body = new { model = _model, temperature = 0.4, messages };

            var wait = _lastRequestAt + MinInterval - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, ct);
            _lastRequestAt = DateTime.UtcNow;

            try
            {
                var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                var response = await _http.PostAsync(_endpoint, content, ct);
                string responseBody = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[AI][ОШИБКА] API вернул {(int)response.StatusCode}: {responseBody}");
                    return MessagePlan("Сэр, облачный интеллект сейчас недоступен. Локальные функции продолжают работать.");
                }

                using var doc = JsonDocument.Parse(responseBody);
                string text = doc.RootElement.GetProperty("choices")[0]
                                 .GetProperty("message").GetProperty("content").GetString() ?? "";

                return ParsePlan(text);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AI][ОШИБКА] {ex.Message} | {ex.InnerException?.Message}");
                return MessagePlan("Сэр, не удалось связаться с облачным интеллектом.");
            }
        }

        private static string CleanJson(string s)
        {
            s = s.Trim();
            if (s.StartsWith("```"))
            {
                int first = s.IndexOf('\n');
                int last = s.LastIndexOf("```");
                if (first >= 0 && last > first) s = s.Substring(first + 1, last - first - 1).Trim();
            }
            return s;
        }
        private static AiPlan MessagePlan(string text)
    => new AiPlan { Type = "message", Message = text };

        private static AiPlan ParsePlan(string rawText)
        {
            string json = CleanJson(rawText);

            // Две попытки: как есть, затем с починкой «сырых» переносов строк внутри строк JSON.
            // Бесплатные модели часто пишут многострочный код прямо в JSON, не экранируя переносы.
            foreach (string candidate in new[] { json, EscapeControlCharsInStrings(json) })
            {
                try
                {
                    var plan = JsonSerializer.Deserialize<AiPlan>(candidate);
                    if (plan != null && (plan.Type == "message" || plan.Type == "plan"))
                        return plan;
                }
                catch (JsonException)
                {
                    // попробуем следующий вариант
                }
            }

            string trimmed = rawText.Trim();

            // Похоже на сломанный JSON — не читаем вслух фигурные скобки, а показываем сырой текст в окне.
            if (trimmed.StartsWith("{"))
                return new AiPlan
                {
                    Type = "message",
                    Message = "Сэр, ответ пришёл в неправильном формате. Попробуйте повторить запрос.",
                    Display = trimmed
                };

            // Если модель написала обычный текст вместо JSON, просто озвучиваем его как сообщение.
            // Так Джарвис не замолчит, даже если бесплатная модель плохо держит формат.
            return MessagePlan(trimmed);
        }

        /// <summary>Заменяет настоящие переносы строк и табуляции внутри JSON-строк на \n, \r, \t.</summary>
        private static string EscapeControlCharsInStrings(string s)
        {
            var sb = new StringBuilder(s.Length + 32);
            bool inString = false, escaped = false;

            foreach (char c in s)
            {
                if (inString)
                {
                    if (escaped) { sb.Append(c); escaped = false; continue; }
                    if (c == '\\') { sb.Append(c); escaped = true; continue; }
                    if (c == '"') { sb.Append(c); inString = false; continue; }
                    if (c == '\n') { sb.Append("\\n"); continue; }
                    if (c == '\r') { sb.Append("\\r"); continue; }
                    if (c == '\t') { sb.Append("\\t"); continue; }
                    sb.Append(c);
                }
                else
                {
                    if (c == '"') inString = true;
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}