#pragma warning disable CA1416

using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace MyJarvis.Computer
{
    public class WindowController
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        /// <summary>Заголовок активного окна — полезно для vision-сценариев в Phase 8 ("почему ошибка в VS Code").</summary>
        public string GetActiveWindowTitle()
        {
            var handle = GetForegroundWindow();
            var sb = new StringBuilder(256);
            GetWindowText(handle, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>Имя процесса активного окна (например "Code" для VS Code).</summary>
        public string GetActiveProcessName()
        {
            var handle = GetForegroundWindow();
            GetWindowThreadProcessId(handle, out uint pid);
            try
            {
                using var proc = Process.GetProcessById((int)pid);
                return proc.ProcessName;
            }
            catch
            {
                return "";
            }
        }

        /// <summary>
        /// Закрывает приложение по имени процесса (без .exe), сначала аккуратно (CloseMainWindow),
        /// затем принудительно, если за 2 секунды не закрылось.
        /// </summary>
        public bool CloseApplication(string processName)
        {
            var processes = Process.GetProcessesByName(processName);
            if (processes.Length == 0)
                return false;

            foreach (var proc in processes)
            {
                try
                {
                    if (!proc.CloseMainWindow())
                    {
                        proc.Kill();
                    }
                    else if (!proc.WaitForExit(2000))
                    {
                        proc.Kill();
                    }
                }
                catch
                {
                    // процесс мог уже закрыться сам между Get и Close — не критично
                }
            }
            return true;
        }
    }
}
