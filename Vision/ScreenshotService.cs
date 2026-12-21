#pragma warning disable CA1416

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace MyJarvis.Vision
{
    /// <summary>
    /// Захватывает экран в PNG-байты прямо в памяти — файл на диск НИКОГДА не пишется (п.24 ТЗ:
    /// "по умолчанию screenshot не хранить"). Байты живут ровно до конца одного вызова CloudAI
    /// и затем становятся мусором для GC — это строже, чем "temp-файл + удалить после", и надёжнее,
    /// потому что не зависит от того, не забыли ли мы вызвать File.Delete при исключении.
    /// </summary>
    public class ScreenshotService
    {
        public byte[] CaptureScreenPng()
        {
            var bounds = GetVirtualScreenBounds();

            using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);
            }

            using var ms = new MemoryStream();
            bitmap.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }

        private static Rectangle GetVirtualScreenBounds()
        {
            // Учитывает конфигурацию с несколькими мониторами.
            return new Rectangle(
                SystemInformation_VirtualScreenLeft(),
                SystemInformation_VirtualScreenTop(),
                SystemInformation_VirtualScreenWidth(),
                SystemInformation_VirtualScreenHeight());
        }

        // Обёртки вместо прямой зависимости от System.Windows.Forms.SystemInformation
        // (не тянем WinForms целиком ради 4 чисел) — используем P/Invoke к user32.
        private static int SystemInformation_VirtualScreenLeft() => GetSystemMetrics(76);   // SM_XVIRTUALSCREEN
        private static int SystemInformation_VirtualScreenTop() => GetSystemMetrics(77);    // SM_YVIRTUALSCREEN
        private static int SystemInformation_VirtualScreenWidth() => GetSystemMetrics(78);  // SM_CXVIRTUALSCREEN
        private static int SystemInformation_VirtualScreenHeight() => GetSystemMetrics(79); // SM_CYVIRTUALSCREEN

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
    }
}
