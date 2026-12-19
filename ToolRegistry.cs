using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MyJarvis.Tools
{
    /// <summary>
    /// Единственное место, откуда AI может узнать, какие инструменты вообще существуют.
    /// Если инструмент не зарегистрирован здесь — AI физически не может его вызвать,
    /// как бы ни сформулировал план (ToolExecutor отклонит неизвестное имя).
    /// </summary>
    public class ToolRegistry
    {
        private readonly Dictionary<string, IJarvisTool> _tools = new();

        public void Register(IJarvisTool tool) => _tools[tool.Name] = tool;

        public IJarvisTool? Get(string name) => _tools.TryGetValue(name, out var tool) ? tool : null;

        public IEnumerable<IJarvisTool> All => _tools.Values;

        /// <summary>
        /// Человекочитаемое описание всех инструментов — вставляется в системный промпт облачной модели,
        /// чтобы она знала полный и единственный список того, что может "попросить" выполнить.
        /// </summary>
        public string DescribeAllForPrompt()
        {
            var sb = new StringBuilder();
            foreach (var tool in _tools.Values)
            {
                sb.AppendLine($"- {tool.Name} (риск: {tool.RiskLevel}): {tool.Description}");
            }
            return sb.ToString();
        }
    }
}
