using MyJarvis.Tools;

namespace MyJarvis.Security
{
    /// <summary>
    /// Единая точка принятия решения по риску (п.12-13 ТЗ). И ToolExecutor (для облачных планов),
    /// и CommandRouter (для локальных команд вроде shutdown) обязаны спрашивать это
    /// перед выполнением чего-либо потенциально опасного — сам инструмент не решает, разрешён ли он.
    /// </summary>
    public class SecurityManager
    {
        public SecurityDecision Evaluate(RiskLevel risk) => risk switch
        {
            RiskLevel.Low => SecurityDecision.Allow,
            RiskLevel.Medium => SecurityDecision.Allow,
            RiskLevel.High => SecurityDecision.RequireConfirmation,
            RiskLevel.Critical => SecurityDecision.Deny,
            _ => SecurityDecision.Deny // неизвестный риск — безопасный дефолт: запретить
        };
    }
}
