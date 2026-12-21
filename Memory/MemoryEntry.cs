using System;

namespace MyJarvis.Memory
{
    public enum MemoryType
    {
        UserPreference,
        Fact,
        Note,
        Reminder,
        Watched,
        Rating
    }

    public class MemoryEntry
    {
        public int Id { get; set; }
        public MemoryType Type { get; set; }
        public string Key { get; set; } = "";
        public string Value { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}