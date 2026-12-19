using System;
using System.IO;
using System.Text.Json;
using NAudio.Wave;
using Vosk;

namespace MyJarvis.Voice
{
    /// <summary>
    /// Инкапсулирует Vosk-модель, распознаватель и захват звука с микрофона.
    /// Program.cs больше не работает с Vosk/NAudio напрямую.
    /// </summary>
    public class SpeechRecognizerService : IDisposable
    {
        public bool IsMuted { get; private set; }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            if (muted) StopListening();
            else StartListening();
        }

        private readonly Model _model;
        private readonly VoskRecognizer _recognizer;
        private readonly WaveInEvent _waveIn;

        public event Action<string>? TextRecognized;

        public SpeechRecognizerService(string modelPath)
        {
            if (!Directory.Exists(modelPath))
                throw new DirectoryNotFoundException($"Папка модели '{modelPath}' не найдена!");

            Vosk.Vosk.SetLogLevel(0);

            _model = new Model(modelPath);
            _recognizer = new VoskRecognizer(_model, 16000.0f);

            _waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(16000, 1) // 16kHz моно — то, что нужно Vosk
            };

            _waveIn.DataAvailable += OnDataAvailable;
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            if (!_recognizer.AcceptWaveform(e.Buffer, e.BytesRecorded))
                return;

            string jsonResult = _recognizer.Result();
            var doc = JsonDocument.Parse(jsonResult);
            string text = doc.RootElement.GetProperty("text").GetString() ?? "";

            if (!string.IsNullOrWhiteSpace(text))
                TextRecognized?.Invoke(text.ToLower());
        }

        private bool _isListening;
        private readonly object _lock = new object();

        public void StartListening()
        {
            if (IsMuted) return;

            lock (_lock)
            {
                if (_isListening) return;
                _waveIn.StartRecording();
                _isListening = true;
            }
        }

        public void StopListening()
        {
            lock (_lock)
            {
                if (!_isListening) return;
                _waveIn.StopRecording();
                _isListening = false;
            }
        }

        public void Dispose()
        {
            _waveIn.Dispose();
            _recognizer.Dispose();
            _model.Dispose();
        }
    }
}
