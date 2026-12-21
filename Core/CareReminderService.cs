using System;
using System.Timers;
using MyJarvis.Configuration;
using MyJarvis.Security;
using MyJarvis.Voice;

namespace MyJarvis.Core
{
    /// <summary>
    /// Оживляет блок "care" из phrases.json. Раз в CareCheckIntervalMinutes проверяет,
    /// сколько времени прошло с последней голосовой активности пользователя; если это больше
    /// CareIdleThresholdMinutes — с вероятностью CareChancePercent озвучивает случайную заботливую фразу.
    ///
    /// Важная честная оговорка: "активность" здесь — это последнее распознанное произнесение голосом,
    /// а не реальный трекинг активности мыши/клавиатуры (для этого нужны системные хуки, которых здесь нет).
    /// То есть это приближение: "пользователь давно не обращался к Джарвису", а не "давно не был за компом".
    /// </summary>
    public class CareReminderService : IDisposable
    {
        private readonly PhrasesConfig _phrases;
        private readonly SpeechSynthesizerService _speech;
        private readonly ConversationManager _conversation;
        private readonly ConfirmationManager _confirmation;
        private readonly Random _rnd = new();
        private readonly System.Timers.Timer _timer;

        private readonly TimeSpan _idleThreshold;
        private readonly int _chancePercent;
        private readonly bool _enabled;

        private DateTime _lastActivityUtc = DateTime.UtcNow;

        public CareReminderService(
            PhrasesConfig phrases,
            SpeechSynthesizerService speech,
            ConversationManager conversation,
            ConfirmationManager confirmation,
            bool enabled,
            int checkIntervalMinutes,
            int idleThresholdMinutes,
            int chancePercent)
        {
            _phrases = phrases;
            _speech = speech;
            _conversation = conversation;
            _confirmation = confirmation;
            _enabled = enabled && phrases.Care.Length > 0;
            _idleThreshold = TimeSpan.FromMinutes(idleThresholdMinutes);
            _chancePercent = chancePercent;

            _timer = new System.Timers.Timer(TimeSpan.FromMinutes(Math.Max(1, checkIntervalMinutes)).TotalMilliseconds)
            {
                AutoReset = true
            };
            _timer.Elapsed += (s, e) => CheckAndMaybeSpeak();
        }

        /// <summary>Вызывать на каждую распознанную голосовую реплику — сбрасывает отсчёт простоя.</summary>
        public void NotifyActivity() => _lastActivityUtc = DateTime.UtcNow;

        public void Start()
        {
            if (_enabled) _timer.Start();
        }

        private void CheckAndMaybeSpeak()
        {
            if (!_enabled) return;

            // Не мешаем, если Джарвис сейчас занят (говорит, слушает команду, ждёт подтверждения да/нет).
            if (_conversation.State != JarvisState.Sleeping) return;
            if (_confirmation.IsWaiting) return;

            if (DateTime.UtcNow - _lastActivityUtc < _idleThreshold) return;

            if (_rnd.Next(100) >= _chancePercent) return; // не каждый раз — иначе будет навязчиво

            string phrase = _phrases.Care[_rnd.Next(_phrases.Care.Length)];
            Console.WriteLine($"[Забота] {phrase}");
            _speech.Say(new[] { phrase });

            // Не нагонять повторно сразу же — отсчёт простоя начинается заново.
            _lastActivityUtc = DateTime.UtcNow;
        }

        public void Dispose() => _timer.Dispose();
    }
}
