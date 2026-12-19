namespace MyJarvis.Tools
{
    /// <summary>
    /// Единый формат результата любого инструмента — облачная модель получает его обратно,
    /// чтобы понять, успешно ли выполнился шаг плана, и скорректировать план при ошибке.
    /// </summary>
    public class ToolResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";

        public static ToolResult Ok(string message) => new ToolResult { Success = true, Message = message };
        public static ToolResult Fail(string message) => new ToolResult { Success = false, Message = message };
    }
}
