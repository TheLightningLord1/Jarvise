using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Всё, что облачная модель может "попросить сделать", обязано быть реализовано как IJarvisTool
    /// и зарегистрировано в ToolRegistry. AI никогда не генерирует и не выполняет произвольный код —
    /// только выбирает имя зарегистрированного инструмента и передаёт ему аргументы.
    /// </summary>
    public interface IJarvisTool
    {
        string Name { get; }
        string Description { get; }
        RiskLevel RiskLevel { get; }

        Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken);

        /// <summary>
        /// Фраза для голосового подтверждения опасного шага. По умолчанию — общее описание инструмента;
        /// инструменты, которые что-то меняют, переопределяют её и называют конкретный файл.
        /// </summary>
        string DescribeCall(Dictionary<string, object> arguments) => Description;

        /// <summary>
        /// Что именно произойдёт — показывается в окне ДО вопроса «подтвердите?».
        /// Пустая строка — показывать нечего.
        /// </summary>
        string Preview(Dictionary<string, object> arguments) => "";
    }
}