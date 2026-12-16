using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MyJarvis.AI
{
    public class AiPlan
    {
        [JsonPropertyName("type")] public string Type { get; set; } = "message"; // "message" | "plan"
        [JsonPropertyName("message")] public string Message { get; set; } = "";
        [JsonPropertyName("actions")] public List<AiAction> Actions { get; set; } = new();
    }

    public class AiAction
    {
        [JsonPropertyName("tool")] public string Tool { get; set; } = "";
        [JsonPropertyName("arguments")] public Dictionary<string, object> Arguments { get; set; } = new();
    }
}
