using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using WinForms = System.Windows.Forms;
using System.Drawing;

namespace MyJarvis
{
    /// <summary>
    /// Визуальная оболочка вокруг того же самого голосового pipeline, что раньше работал в консоли.
    /// Вся бизнес-логика (Core/, AI/, Tools/, Voice/, Memory/, Security/) не изменилась ни на строку —
    /// это окно только показывает статус и лог, реальную работу по-прежнему делает App.xaml.cs.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<string> _logLines = new();
        private WinForms.NotifyIcon? _trayIcon;
        private bool _isMuted;
        private bool _allowRealClose; // true только когда явно выбрали "Выход" из трея

        /// <summary>Вызывается из App.xaml.cs, когда нужно реально выключить/включить микрофон.</summary>
        public Action<bool>? OnMuteToggle;

        /// <summary>Вызывается при настоящем закрытии приложения (через трей "Выход").</summary>
        public Action? OnExitRequested;

        public MainWindow()
        {
            InitializeComponent();
            LogList.ItemsSource = _logLines;
            SetupTrayIcon();
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = SystemIcons.Application, // можно заменить на свою .ico позже
                Visible = true,
                Text = "Джарвис"
            };

            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Открыть", null, (s, e) => ShowFromTray());
            menu.Items.Add("Выход", null, (s, e) => ExitApplication());
            _trayIcon.ContextMenuStrip = menu;

            _trayIcon.DoubleClick += (s, e) => ShowFromTray();
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void ExitApplication()
        {
            _allowRealClose = true;
            OnExitRequested?.Invoke();
            _trayIcon!.Visible = false;
            System.Windows.Application.Current.Shutdown();
        }

        /// <summary>Свернуть в трей вместо закрытия — приложение продолжает слушать микрофон в фоне.</summary>
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowRealClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }

        /// <summary>Добавляет строку в UI-лог. Вызывается из UiTextWriter — уже гарантированно в UI-потоке.</summary>
        public void AppendLog(string line)
        {
            _logLines.Add(line);
            if (_logLines.Count > 500)
                _logLines.RemoveAt(0); // не даём логу расти бесконечно

            if (_logLines.Count > 0)
                LogList.ScrollIntoView(_logLines[^1]);
        }

        /// <summary>
        /// Обновляет цветной индикатор и текст статуса. Вызывается из событий ConversationManager/
        /// SpeechSynthesizerService — эти события могут прийти из фонового потока, поэтому здесь Dispatcher.
        /// </summary>
        public void SetStatus(string text, string colorHex)
        {
            Dispatcher.Invoke(() =>
            {
                StatusText.Text = text;
                StatusDot.Fill = (SolidColorBrush)new BrushConverter().ConvertFromString(colorHex)!;
            });
        }

        public void AppendLogThreadSafe(string line) => Dispatcher.Invoke(() => AppendLog(line));

        private void MuteButton_Click(object sender, RoutedEventArgs e)
        {
            _isMuted = !_isMuted;
            MuteButton.Content = _isMuted ? "🔇 Включить микрофон" : "🎤 Выключить микрофон";
            OnMuteToggle?.Invoke(_isMuted);
        }

        private void ClearLogButton_Click(object sender, RoutedEventArgs e) => _logLines.Clear();
    }
}
