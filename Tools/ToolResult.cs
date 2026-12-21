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
        public bool NeedsFollowUp { get; set; } // true — модель должна увидеть результат и ответить по нему

        public static ToolResult Ok(string m) => new() { Success = true, Message = m };
        public static ToolResult Data(string m) => new() { Success = true, Message = m, NeedsFollowUp = true };
        public static ToolResult Fail(string m) => new() { Success = false, Message = m };
    }
}
