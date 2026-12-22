namespace MyJarvis.Configuration
{
    /// <summary>
    /// Централизованная конфигурация (п.36 ТЗ). Секреты (API-ключ) сюда НЕ попадают —
    /// они по-прежнему читаются только из переменных окружения (см. Program.cs).
    /// </summary>
    public class JarvisSettings
    {
        public string WatchlistPath { get; set; } = "";
        public string GamesListPath { get; set; } = "";
        public string WakeWord { get; set; } = "джарвис";
        public string GameStoreSearchUrlTemplate { get; set; } = "https://rutracker.org/forum/index.php";
        public string DialogueMode { get; set; } = "SingleCommand"; // "SingleCommand" | "Conversation"
        public int ConversationTimeoutSeconds { get; set; } = 20;
        public int ConfirmationTimeoutSeconds { get; set; } = 15;
        public string ModelPath { get; set; } = "";

        // Папка с исходниками самого Джарвиса — с ней работает режим наставника.
        // Если пусто, берётся папка, в которой лежит ModelPath.
        public string ProjectPath { get; set; } = "";

        public bool EnableCloudAI { get; set; } = true;
        public string CloudModel { get; set; } = "";
        public string LiteRouterApiKey { get; set; } = "";
        public string LiteRouterBaseUrl { get; set; } = "https://api.literouter.com/v1";
        public string LiteRouterImagesUrl { get; set; } = "https://image.literouter.com";
        public int TtsRate { get; set; } = 0;
        public int TtsVolume { get; set; } = 100;
        public int ConversationHistoryMaxTurns { get; set; } = 10;
        public int MaxPlanIterations { get; set; } = 4;

        // Care Reminder (проактивная забота)
        public bool CareEnabled { get; set; } = true;
        public int CareCheckIntervalMinutes { get; set; } = 5;
        public int CareIdleThresholdMinutes { get; set; } = 45;
        public int CareChancePercent { get; set; } = 30;
    }
}namespace MyJarvis.Configuration
{
    /// <summary>
    /// Централизованная конфигурация (п.36 ТЗ). Секреты (API-ключ) сюда НЕ попадают —
    /// они по-прежнему читаются только из переменных окружения (см. Program.cs).
    /// </summary>
    public class JarvisSettings
    {
        public string WatchlistPath { get; set; } = "";
        public string GamesListPath { get; set; } = "";
        public string WakeWord { get; set; } = "джарвис";
        public string GameStoreSearchUrlTemplate { get; set; } = "https://rutracker.org/forum/index.php";
        public string DialogueMode { get; set; } = "SingleCommand"; // "SingleCommand" | "Conversation"
        public int ConversationTimeoutSeconds { get; set; } = 20;
        public int ConfirmationTimeoutSeconds { get; set; } = 15;
        public string ModelPath { get; set; } = "";

        // Папка с исходниками самого Джарвиса — с ней работает режим наставника.
        // Если пусто, берётся папка, в которой лежит ModelPath.
        public string ProjectPath { get; set; } = "";

        public bool EnableCloudAI { get; set; } = true;
        public string CloudModel { get; set; } = "";
        public string LiteRouterApiKey { get; set; } = "";
        public string LiteRouterBaseUrl { get; set; } = "https://api.literouter.com/v1";
        public string LiteRouterImagesUrl { get; set; } = "https://image.literouter.com";
        public int TtsRate { get; set; } = 0;
        public int TtsVolume { get; set; } = 100;
        public int ConversationHistoryMaxTurns { get; set; } = 10;
        public int MaxPlanIterations { get; set; } = 4;

        // Care Reminder (проактивная забота)
        public bool CareEnabled { get; set; } = true;
        public int CareCheckIntervalMinutes { get; set; } = 5;
        public int CareIdleThresholdMinutes { get; set; } = 45;
        public int CareChancePercent { get; set; } = 30;
    }
}