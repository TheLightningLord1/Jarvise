namespace MyJarvis.Core
{
    /// <summary>
    /// Состояния Джарвиса. Полноценный EXECUTING/WAITING_FOR_CONFIRMATION
    /// подключим на фазе с SecurityManager — сейчас нужны базовые состояния
    /// для нормального диалогового режима (Phase 2).
    /// </summary>
    public enum JarvisState
    {
        Sleeping,
        Listening,
        Processing,
        Speaking,
        WaitingForConfirmation
    }

    /// <summary>
    /// Режим диалога: одна команда за раз, либо продолжительный разговор с таймаутом.
    /// </summary>
    public enum DialogueMode
    {
        SingleCommand,
        Conversation
    }
}
