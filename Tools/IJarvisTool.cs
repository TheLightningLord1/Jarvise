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
    }
}
