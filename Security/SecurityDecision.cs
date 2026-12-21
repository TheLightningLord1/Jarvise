namespace MyJarvis.Security
{
    /// <summary>
    /// Allow — выполняется сразу (Low/Medium).
    /// RequireConfirmation — нужно спросить пользователя голосом (High).
    /// Deny — запрещено безусловно, даже с подтверждением (Critical).
    /// </summary>
    public enum SecurityDecision
    {
        Allow,
        RequireConfirmation,
        Deny
    }
}
