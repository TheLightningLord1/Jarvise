using System;
using System.Threading.Tasks;
using System.Timers;
using MyJarvis.Voice;

namespace MyJarvis.Security
{
    /// <summary>
    /// Реализует диалог "Сэр, подтвердите X?" → "Да"/"Нет" (п.14 ТЗ).
    /// Пока ожидание активно (IsWaiting == true), голосовой pipeline в Program.cs
    /// должен направлять ВСЁ услышанное сюда, а не в обычный CommandRouter/RequestRouter —
    /// пользователю не нужно повторно говорить "Джарвис" и не должна выполниться никакая другая команда,
    /// пока висит неотвеченный опасный запрос.
    /// </summary>
    public class ConfirmationManager : IDisposable
    {
        public bool IsWaiting { get; private set; }

        public int ConfirmationTimeoutSeconds { get; set; } = 15;

        private TaskCompletionSource<bool>? _pendingConfirmation;
        private readonly System.Timers.Timer _timeoutTimer;

        private static readonly string[] YesWords = { "да", "ага", "подтверждаю", "конечно", "давай" };
        private static readonly string[] NoWords = { "нет", "не надо", "отмена", "отменить", "не нужно" };

        public ConfirmationManager()
        {
            _timeoutTimer = new System.Timers.Timer { AutoReset = false };
            _timeoutTimer.Elapsed += (s, e) => Resolve(false, timedOut: true);
        }

        /// <summary>
        /// Задаёт вопрос голосом и асинхронно ждёт ответа "да"/"нет" из голосового pipeline
        /// (через HandleVoiceResponse) либо истечения таймаута (тогда результат — false, отказ).
        /// </summary>
        public Task<bool> RequestConfirmationAsync(string question, SpeechSynthesizerService speech)
        {
            if (IsWaiting)
            {
                // Уже есть незакрытый запрос — не должно происходить при правильной работе pipeline,
                // но на всякий случай не теряем предыдущий: отклоняем новый запрос сразу.
                return Task.FromResult(false);
            }

            _pendingConfirmation = new TaskCompletionSource<bool>();
            IsWaiting = true;

            speech.Say(new[] { question });

            _timeoutTimer.Interval = ConfirmationTimeoutSeconds * 1000;
            _timeoutTimer.Start();

            return _pendingConfirmation.Task;
        }

        /// <summary>
        /// Вызывается голосовым pipeline на КАЖДОЕ распознанное произнесение, пока IsWaiting == true.
        /// Возвращает true, если фраза была потреблена как ответ на подтверждение
        /// (даже если это было непонятное "что?", а не да/нет — pipeline не должен обрабатывать её дальше).
        /// </summary>
        public bool HandleVoiceResponse(string text, SpeechSynthesizerService speech)
        {
            if (!IsWaiting || _pendingConfirmation == null)
                return false;

            bool isYes = Array.Exists(YesWords, w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
            bool isNo = Array.Exists(NoWords, w => text.Contains(w, StringComparison.OrdinalIgnoreCase));

            if (isYes)
            {
                Resolve(true);
                return true;
            }

            if (isNo)
            {
                Resolve(false);
                return true;
            }

            // Не поняли ответ — переспрашиваем, но продолжаем ждать (таймер не сбрасываем специально,
            // чтобы нельзя было бесконечно "путать" систему и держать её в подвешенном состоянии).
            speech.Say(new[] { "Пожалуйста, ответьте да или нет.", "Не понял, да или нет?" });
            return true;
        }

        private void Resolve(bool confirmed, bool timedOut = false)
        {
            if (!IsWaiting || _pendingConfirmation == null) return;

            _timeoutTimer.Stop();
            IsWaiting = false;

            var tcs = _pendingConfirmation;
            _pendingConfirmation = null;

            tcs.TrySetResult(confirmed);
        }

        public void Dispose() => _timeoutTimer.Dispose();
    }
}
