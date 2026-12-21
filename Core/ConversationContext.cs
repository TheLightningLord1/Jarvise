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

        private void Add(string role, string text)
        {
            _turns.Add(new ConversationTurn(role, text));
            while (_turns.Count > _maxTurns)
                _turns.RemoveAt(0);
        }

        public IReadOnlyList<ConversationTurn> GetHistory() => _turns;

        public void Clear() => _turns.Clear();
    }
}
