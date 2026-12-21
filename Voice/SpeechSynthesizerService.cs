#pragma warning disable CA1416

using System;
using System.Linq;
using System.Speech.Synthesis;

namespace MyJarvis.Voice
{
    /// <summary>
    /// Вся работа с TTS: выбор голоса, произнесение случайной фразы из набора,
    /// подстановка {time}/{note} и т.п. плейсхолдеров.
    /// </summary>
    public class SpeechSynthesizerService
    {
        private readonly SpeechSynthesizer _synth = new SpeechSynthesizer();
        private readonly Random _rnd = new Random();

        public SpeechSynthesizerService(int rate = 0, int volume = 100)
        {
            SelectBestRussianVoice();
            _synth.Rate = rate;
            _synth.Volume = volume;
        }

        private void SelectBestRussianVoice()
        {
            var voices = _synth.GetInstalledVoices()
                .Where(v => v.VoiceInfo.Culture.Name.StartsWith("ru") && v.Enabled)
                .ToList();

            if (voices.Count == 0)
            {
                Console.WriteLine("⚠️ Русские голоса не найдены!");
                return;
            }

            var bestVoice =
                voices.FirstOrDefault(v => v.VoiceInfo.Name.Contains("Pavel")) ??
                voices.FirstOrDefault(v => v.VoiceInfo.Name.Contains("Dmitry")) ??
                voices.FirstOrDefault(v => v.VoiceInfo.Gender == VoiceGender.Male) ??
                voices.First();

            _synth.SelectVoice(bestVoice.VoiceInfo.Name);
            Console.WriteLine($"✅ Выбран голос: {bestVoice.VoiceInfo.Name}");
        }

        public void ListInstalledVoices()
        {
            Console.WriteLine("=== Доступные голоса ===");
            foreach (var voice in _synth.GetInstalledVoices())
                Console.WriteLine($"  {voice.VoiceInfo.Name} ({voice.VoiceInfo.Culture})");
            Console.WriteLine("========================");
        }

        /// <summary>
        /// Вызывается перед началом произнесения фразы (до _synth.Speak).
        /// Program.cs подписывается на это, чтобы приостановить микрофон — иначе
        /// колонки "накормят" Vosk собственным голосом Джарвиса, и он начнёт слышать сам себя.
        /// </summary>
        public event Action? SpeakStarted;

        /// <summary>Вызывается сразу после того, как фраза была произнесена (речь закончилась).</summary>
        public event Action? SpeakFinished;

        /// <summary>
        /// Произносит случайную фразу из набора. Поддерживает {time} и {note} плейсхолдеры.
        /// </summary>
        public void Say(string[] variants, string? timeValue = null, string? note = null)
        {
            if (variants == null || variants.Length == 0) return;

            string phrase = variants[_rnd.Next(variants.Length)];
            if (timeValue != null) phrase = phrase.Replace("{time}", timeValue);
            if (note != null) phrase = phrase.Replace("{note}", note);

            Console.WriteLine($"[Джарвис]: {phrase}");

            SpeakStarted?.Invoke();
            _synth.Speak(phrase); // блокирующий вызов — микрофон должен быть выключен именно на это время
            SpeakFinished?.Invoke();
        }

        /// <summary>Немедленно прерывает текущую речь (задел под будущую команду "Джарвис, стоп").</summary>
        public void StopSpeaking() => _synth.SpeakAsyncCancelAll();
    }
}
