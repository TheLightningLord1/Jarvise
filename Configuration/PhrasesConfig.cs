using System;
using System.Text.Json.Serialization;

namespace MyJarvis.Configuration
{
    /// <summary>
    /// Корневая структура phrases.json.
    /// Полностью обратно совместима со старым форматом файла.
    /// </summary>
    public class PhrasesConfig
    {
        [JsonPropertyName("greeting")] public string[] Greeting { get; set; } = Array.Empty<string>();
        [JsonPropertyName("farewell")] public string[] Farewell { get; set; } = Array.Empty<string>();
        [JsonPropertyName("unknown")] public string[] Unknown { get; set; } = Array.Empty<string>();
        [JsonPropertyName("care")] public string[] Care { get; set; } = Array.Empty<string>();
        [JsonPropertyName("commands")] public CommandDef[] Commands { get; set; } = Array.Empty<CommandDef>();
    }

    /// <summary>
    /// Описание одной команды. Старые поля не тронуты — старый JSON продолжает работать без изменений.
    /// Новые поля (RiskLevel, RequiresConfirmation и т.д.) можно добавлять позже — они опциональны.
    /// </summary>
    public class CommandDef
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("keywords")] public string[] Keywords { get; set; } = Array.Empty<string>();
        [JsonPropertyName("action")] public string Action { get; set; } = "";
        [JsonPropertyName("path")] public string Path { get; set; } = "";
        [JsonPropertyName("args")] public string Args { get; set; } = "";
        [JsonPropertyName("responses")] public string[] Responses { get; set; } = Array.Empty<string>();

        // Задел на будущие фазы (Security/Phase 6) — необязательные поля, старый JSON их просто не заполняет.
        [JsonPropertyName("requiresConfirmation")] public bool RequiresConfirmation { get; set; } = false;
        [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    }
}
