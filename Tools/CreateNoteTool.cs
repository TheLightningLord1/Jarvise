using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyJarvis.Memory;

namespace MyJarvis.Tools
{
    public class CreateNoteTool : IJarvisTool
    {
        public string Name => "CreateNote";
        public string Description => "Сохраняет заметку в постоянную память. Параметр: text.";
        public RiskLevel RiskLevel => RiskLevel.Low;

        private readonly MemoryManager _memory;

        public CreateNoteTool(MemoryManager memory)
        {
            _memory = memory;
        }

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            if (!arguments.TryGetValue("text", out var textObj) || string.IsNullOrWhiteSpace(textObj?.ToString()))
                return Task.FromResult(ToolResult.Fail("Не указан параметр 'text'."));

            string text = textObj!.ToString()!;
            _memory.Add(MemoryType.Note, "note", text);
            return Task.FromResult(ToolResult.Ok($"Заметка сохранена: {text}"));
        }
    }
}
