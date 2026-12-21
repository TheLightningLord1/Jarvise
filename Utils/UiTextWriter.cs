using System;
using System.Text;

namespace MyJarvis.Utils
{
    /// <summary>
    /// Перехватывает Console.Out и параллельно шлёт каждую строку в UI (через переданный callback).
    /// Благодаря этому ВСЕ существующие Console.WriteLine по всему проекту (Core/, AI/, Tools/ и т.д.)
    /// автоматически начинают отображаться в окне — без единой правки тех файлов.
    /// </summary>
    public class UiTextWriter : System.IO.TextWriter
    {
        private readonly Action<string> _onLine;
        private readonly StringBuilder _buffer = new();

        public UiTextWriter(Action<string> onLine)
        {
            _onLine = onLine;
        }

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value)
        {
            if (value == '\n')
            {
                string line = _buffer.ToString().TrimEnd('\r');
                _buffer.Clear();
                _onLine(line);
            }
            else
            {
                _buffer.Append(value);
            }
        }

        public override void Write(string? value)
        {
            if (string.IsNullOrEmpty(value)) return;
            foreach (char c in value) Write(c);
        }
    }
}
