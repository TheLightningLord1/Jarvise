using System.Collections.Generic;
using MyJarvis.AI;
using MyJarvis.Security;

namespace MyJarvis.Core
{
    public class ConversationContext
    {
        private readonly List<ConversationTurn> _turns = new();
        private readonly int _maxTurns;

        public ConversationContext(int maxTurns = 10)
        {
            _maxTurns = maxTurns;
        }

        public void AddUser(string text) => Add("user", PrivacyFilter.Redact(text));
        public void AddAssistant(string text) => Add("assistant", text);

        // Прочитанные файлы бывают огромными. Свежие записи храним целиком (модель с ними работает прямо сейчас),
        // а старые длинные сжимаем, иначе история разрастётся и каждый запрос станет медленным и дорогим.
        private const int KeepFullLastEntries = 4;
        private const int ShrinkAboveChars = 1500;
        private const int ShrinkToChars = 600;

        private void Add(string role, string text)
        {
            _turns.Add(new ConversationTurn(role, text));
            while (_turns.Count > _maxTurns)
                _turns.RemoveAt(0);

            for (int i = 0; i < _turns.Count - KeepFullLastEntries; i++)
            {
                var turn = _turns[i];
                if (turn.Content != null && turn.Content.Length > ShrinkAboveChars)
                    _turns[i] = new ConversationTurn(turn.Role, turn.Content.Substring(0, ShrinkToChars) + "\n[...старый длинный текст сокращён]");
            }
        }

        public IReadOnlyList<ConversationTurn> GetHistory() => _turns;

        public void Clear() => _turns.Clear();
    }
}