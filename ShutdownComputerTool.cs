using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MyJarvis.Tools
{
    /// <summary>
    /// High risk. Пока (до Phase 6 / SecurityManager) ToolExecutor просто отказывает в выполнении
    /// High-risk инструментов, вызванных облачным AI, и просит сказать команду голосом напрямую.
    /// Это временная, но соответствующая ТЗ п.13 мера: "High требует подтверждение пользователя" —
    /// подтверждения ещё нет, поэтому безопасный дефолт — отказ, а не автоматическое выполнение.
    /// </summary>
    public class ShutdownComputerTool : IJarvisTool
    {
        public string Name => "ShutdownComputer";
        public string Description => "Выключает компьютер через 30 секунд. Требует подтверждения пользователя.";
        public RiskLevel RiskLevel => RiskLevel.High;

        public Task<ToolResult> ExecuteAsync(Dictionary<string, object> arguments, CancellationToken cancellationToken)
        {
            Process.Start("shutdown", "/s /t 30");
            return Task.FromResult(ToolResult.Ok("Компьютер будет выключен через 30 секунд."));
        }
    }
}
