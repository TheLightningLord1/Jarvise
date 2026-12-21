using System;
using System.Timers;
using MyJarvis.Memory;
using MyJarvis.Voice;

namespace MyJarvis.Core
{
    /// <summary>Раз в минуту проверяет ReminderManager и озвучивает то, что подошло по времени.</summary>
    public class ReminderScheduler : IDisposable
    {
        private readonly ReminderManager _reminders;
        private readonly SpeechSynthesizerService _speech;
        private readonly System.Timers.Timer _timer;

        public ReminderScheduler(ReminderManager reminders, SpeechSynthesizerService speech)
        {
            _reminders = reminders;
            _speech = speech;
            _timer = new System.Timers.Timer(60_000) { AutoReset = true };
            _timer.Elapsed += (s, e) => CheckDue();
        }

        public void Start() => _timer.Start();

        private void CheckDue()
        {
            var due = _reminders.PopDue(DateTime.UtcNow);
            foreach (var r in due)
            {
                Console.WriteLine($"[Напоминание] {r.Text}");
                _speech.Say(new[] { $"Напоминаю, сэр: {r.Text}" });
            }
        }

        public void Dispose() => _timer.Dispose();
    }
}