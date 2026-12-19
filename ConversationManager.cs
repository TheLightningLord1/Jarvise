using System;
using System.Timers;

namespace MyJarvis.Core
{
    /// <summary>
    /// Заменяет старый одиночный bool isAwake.
    /// Держит состояние Джарвиса и следит за таймаутом диалога:
    /// после последней успешной команды Джарвис не засыпает мгновенно,
    /// а ждёт ConversationTimeoutSeconds, позволяя продолжать разговор без повторного "Джарвис".
    /// </summary>
    public class ConversationManager : IDisposable
    {
        public JarvisState State { get; private set; } = JarvisState.Sleeping;
        public DialogueMode Mode { get; set; } = DialogueMode.Conversation;

        public int ConversationTimeoutSeconds { get; set; } = 20;

        private readonly System.Timers.Timer _timeoutTimer;
        private readonly string _wakeWord;

        // Слова, которыми пользователь может сам "усыпить" Джарвиса раньше таймаута.
        private static readonly string[] SleepPhrases =
        {
            "отбой", "спать", "до свидания джарвис", "хватит джарвис"
        };

        public event Action? WentToSleep;
        public event Action? WokeUp;

        public ConversationManager(string wakeWord = "джарвис")
        {
            _wakeWord = wakeWord;
            _timeoutTimer = new System.Timers.Timer();
            _timeoutTimer.AutoReset = false;
            _timeoutTimer.Elapsed += (s, e) => GoToSleep();
        }

        /// <summary>
        /// Обрабатывает входящую фразу на предмет wake word / sleep-команд.
        /// Возвращает очищенный от wake word текст и флаг "стоит ли вообще обрабатывать команду".
        /// </summary>
        public (string cleanedText, bool shouldProcess) Ingest(string rawText)
        {
            string text = rawText;
            bool hasWakeWord = text.Contains(_wakeWord, StringComparison.OrdinalIgnoreCase);

            // Явная команда на сон работает в любом состоянии.
            foreach (var phrase in SleepPhrases)
            {
                if (text.Contains(phrase, StringComparison.OrdinalIgnoreCase))
                {
                    GoToSleep();
                    return (text, false);
                }
            }

            if (State == JarvisState.Sleeping)
            {
                if (!hasWakeWord)
                    return (text, false); // игнорируем всё, что не адресовано Джарвису

                WakeUp();
            }

            if (hasWakeWord)
            {
                text = text.Replace(_wakeWord, "", StringComparison.OrdinalIgnoreCase).Trim();
            }

            // Любая реплика в разговоре продлевает таймаут
            RestartTimeout();

            return (text, true);
        }

        /// <summary>
        /// Вызывать после того, как команда обработана.
        /// В режиме SingleCommand — сразу засыпаем.
        /// В режиме Conversation — остаёмся LISTENING и ждём таймаут.
        /// Если состояние уже переведено в Sleeping явным вызовом ForceSleep() (например,
        /// после поиска в интернете) — не перезаписываем это обратно на Listening.
        /// </summary>
        public void OnCommandHandled()
        {
            if (State == JarvisState.Sleeping)
                return; // уже усыплён явно — уважаем это решение, не продлеваем разговор

            if (Mode == DialogueMode.SingleCommand)
            {
                GoToSleep();
            }
            else
            {
                State = JarvisState.Listening;
                RestartTimeout();
            }
        }

        /// <summary>
        /// Немедленно усыпляет Джарвиса, игнорируя обычную логику Conversation-таймаута.
        /// Используется, например, после поиска в интернете — по требованию не ждать 20 секунд молча.
        /// </summary>
        public void ForceSleep() => GoToSleep();

        public void SetProcessing() => State = JarvisState.Processing;
        public void SetSpeaking() => State = JarvisState.Speaking;

        private void WakeUp()
        {
            State = JarvisState.Listening;
            WokeUp?.Invoke();
        }

        private void GoToSleep()
        {
            _timeoutTimer.Stop();
            if (State != JarvisState.Sleeping)
            {
                State = JarvisState.Sleeping;
                WentToSleep?.Invoke();
            }
        }

        private void RestartTimeout()
        {
            _timeoutTimer.Stop();
            _timeoutTimer.Interval = ConversationTimeoutSeconds * 1000;
            _timeoutTimer.Start();
        }

        public void Dispose()
        {
            _timeoutTimer.Dispose();
        }
    }
}
