#pragma warning disable CA1416

using djarvis.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyJarvis.AI;
using MyJarvis.Computer;
using MyJarvis.Configuration;
using MyJarvis.Core;
using MyJarvis.Memory;
using MyJarvis.Security;
using MyJarvis.Tools;
using MyJarvis.Utils;
using MyJarvis.Vision;
using MyJarvis.Voice;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

namespace MyJarvis
{
    /// <summary>
    /// Логика 1:1 перенесена из старого Program.cs. Единственные функциональные отличия:
    /// - вместо Console.ReadLine() в конце — обычный WPF message loop (окно живёт, пока его не закроют через трей);
    /// - Console.Out перенаправлен в MainWindow.AppendLog, поэтому все существующие Console.WriteLine
    ///   по всему проекту автоматически видны в UI без единой правки тех файлов;
    /// - статус (Sleeping/Listening/Processing/Speaking) теперь также подсвечивается индикатором в окне.
    /// </summary>
    public partial class App : System.Windows.Application
    {
        private SpeechRecognizerService? _recognizer;
        private ConversationManager? _conversation;
        private ConfirmationManager? _confirmationManager;
        private CareReminderService? _careReminder;
        private SpeechSynthesizerService? _speech;
        private PhrasesConfig? _phrases;
        private MainWindow? _window;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _window = new MainWindow();

            // Всё, что раньше шло в Console.WriteLine по всему проекту, теперь дублируется в UI-лог окна.
            Console.SetOut(new UiTextWriter(line => _window.AppendLogThreadSafe(line)));

            _window.OnMuteToggle = isMuted =>
            {
                if (isMuted) _recognizer?.StopListening();
                else _recognizer?.StartListening();
            };
            _window.OnExitRequested = Shutdown;

            _window.Show();

            try
            {
                StartJarvis();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ОШИБКА ЗАПУСКА: {ex.Message}");
                System.Windows.MessageBox.Show(ex.Message, "Джарвис — ошибка запуска",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartJarvis()
        {
            Console.WriteLine("=== ДЖАРВИС v10.0 (WPF, трей, индикатор статуса) ===");
            Console.WriteLine("Загрузка конфигурации...");

            // 1. Configuration: appsettings.json + переопределение переменными окружения.
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
                .AddEnvironmentVariables(prefix: "JARVIS_")
                .Build();

            var settings = new JarvisSettings();
            configuration.GetSection("Jarvis").Bind(settings);

            // 2. phrases.json
            var phrases = PhrasesLoader.Load(PhrasesLoader.DefaultPath, out var loadError);
            if (phrases == null)
            {
                Console.WriteLine($"ОШИБКА: не удалось загрузить '{PhrasesLoader.DefaultPath}'. {loadError}");
                return;
            }
            _phrases = phrases;

            // 3. Секреты — только из переменных окружения.
            string? apiKey = Environment.GetEnvironmentVariable("JARVIS_AI_API_KEY");

            if (string.IsNullOrWhiteSpace(settings.LiteRouterApiKey) && !string.IsNullOrWhiteSpace(apiKey))
                settings.LiteRouterApiKey = apiKey;

            // Папка с исходниками Джарвиса для режима наставника. Если не задана — папка выше ModelPath.
            string projectRoot = settings.ProjectPath;
            if (string.IsNullOrWhiteSpace(projectRoot) && !string.IsNullOrWhiteSpace(settings.ModelPath))
                projectRoot = Path.GetDirectoryName(settings.ModelPath.TrimEnd('\\', '/')) ?? "";
            var projectGuard = new ProjectGuard(projectRoot);
            Console.WriteLine(projectGuard.IsConfigured
                ? $"[Проект] Режим наставника работает с папкой: {projectGuard.Root}"
                : "[Проект] Папка проекта не найдена — укажите ProjectPath в appsettings.json.");

            // 4. DI-контейнер — без изменений по сравнению со старым Program.cs.
            var services = new ServiceCollection();

            services.AddSingleton(settings);
            services.AddSingleton(phrases);

            services.AddSingleton(new SpeechSynthesizerService(settings.TtsRate, settings.TtsVolume));
            services.AddSingleton(new MemoryManager(Path.Combine(AppContext.BaseDirectory, "memory.db")));

            services.AddSingleton<SecurityManager>();
            services.AddSingleton<ConfirmationManager>(sp =>
                new ConfirmationManager { ConfirmationTimeoutSeconds = settings.ConfirmationTimeoutSeconds });

            services.AddSingleton<CommandRouter>(sp => new CommandRouter(
    sp.GetRequiredService<PhrasesConfig>(),
    sp.GetRequiredService<SpeechSynthesizerService>(),
    sp.GetRequiredService<MemoryManager>(),
    sp.GetRequiredService<ConfirmationManager>(),
    sp.GetRequiredService<ConversationManager>(),
    sp.GetRequiredService<WindowController>(),
    sp.GetRequiredService<MovieWatchlistService>(),
    sp.GetRequiredService<GameWatchlistService>(),
            settings.GameStoreSearchUrlTemplate));

        services.AddSingleton<MouseController>();
            services.AddSingleton<KeyboardController>();
            services.AddSingleton<WindowController>();
            services.AddSingleton<ScreenshotService>();
            services.AddSingleton(sp => new MovieWatchlistService(settings.WatchlistPath));
            services.AddSingleton(sp => new GameWatchlistService(settings.GamesListPath));

            services.AddSingleton<ToolRegistry>(sp =>
            {
                var registry = new ToolRegistry();
                var memory = sp.GetRequiredService<MemoryManager>();
                registry.Register(new OpenApplicationTool());
                registry.Register(new OpenUrlTool());
                registry.Register(new SearchWebTool());
                registry.Register(new GetTimeTool());
                registry.Register(new CreateNoteTool(memory));
                registry.Register(new ShutdownComputerTool());
                registry.Register(new MouseTool(sp.GetRequiredService<MouseController>()));
                registry.Register(new KeyboardTool(sp.GetRequiredService<KeyboardController>()));
                registry.Register(new CloseApplicationTool(sp.GetRequiredService<WindowController>()));
                registry.Register(new GetActiveWindowTool(sp.GetRequiredService<WindowController>()));
                registry.Register(new OpenFileTool());
                registry.Register(new OpenFolderTool());
                registry.Register(new ListProjectFilesTool(projectGuard));
                registry.Register(new ReadProjectFileTool(projectGuard));
                registry.Register(new EditProjectFileTool(projectGuard));
                registry.Register(new CreateProjectFileTool(projectGuard));
                return registry;
            });

            services.AddSingleton<ToolExecutor>();
            services.AddSingleton(sp => new ConversationContext(settings.ConversationHistoryMaxTurns));

            services.AddSingleton<CareReminderService>(sp => new CareReminderService(
                sp.GetRequiredService<PhrasesConfig>(),
                sp.GetRequiredService<SpeechSynthesizerService>(),
                sp.GetRequiredService<ConversationManager>(),
                sp.GetRequiredService<ConfirmationManager>(),
                settings.CareEnabled,
                settings.CareCheckIntervalMinutes,
                settings.CareIdleThresholdMinutes,
                settings.CareChancePercent));

            bool cloudEnabled = settings.EnableCloudAI && !string.IsNullOrWhiteSpace(settings.LiteRouterApiKey);

            IAiProvider aiProvider = new OpenAiLiteRouter(settings.LiteRouterApiKey, settings.CloudModel, settings.LiteRouterBaseUrl);
            services.AddSingleton<IAiProvider>(aiProvider);
            services.AddSingleton<RequestRouter>(sp => new RequestRouter(
                sp.GetRequiredService<CommandRouter>(),
                cloudEnabled ? sp.GetRequiredService<IAiProvider>() : null,
                sp.GetRequiredService<ToolRegistry>(),
                sp.GetRequiredService<ToolExecutor>(),
                sp.GetRequiredService<ConversationContext>(),
                sp.GetRequiredService<SpeechSynthesizerService>(),
                sp.GetRequiredService<ScreenshotService>(),
                sp.GetRequiredService<ConversationManager>(),
    sp.GetRequiredService<MemoryManager>()));

            services.AddSingleton<ConversationManager>(sp => new ConversationManager(settings.WakeWord)
            {
                Mode = Enum.TryParse<DialogueMode>(settings.DialogueMode, ignoreCase: true, out var mode)
                    ? mode
                    : DialogueMode.SingleCommand,
                ConversationTimeoutSeconds = settings.ConversationTimeoutSeconds
            });

            var provider = services.BuildServiceProvider();
            // Текстовый ввод из окна: тот же pipeline, что и у голоса, только без слова «Джарвис».
            _window!.OnTextSubmitted = typed =>
            {
                string text = typed.ToLowerInvariant();
                careReminder.NotifyActivity();

                if (confirmationManager.IsWaiting)
                {
                    confirmationManager.HandleVoiceResponse(text, speech);
                    return;
                }

                conversation.SetProcessing();
                _window.SetStatus("Думаю...", "#FFEE58");

                _ = Task.Run(async () =>
                {
                    try { await requestRouter.HandleAsync(text); }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[КРИТИЧЕСКАЯ ОШИБКА] {ex.Message}");
                        speech.Say(new[] { "Сэр, произошла ошибка при выполнении команды." });
                    }
                    finally { conversation.OnCommandHandled(); }
                });
            };
            // 5. Распознавание речи.
            SpeechRecognizerService recognizer;
            try
            {
                recognizer = new SpeechRecognizerService(settings.ModelPath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ОШИБКА: {ex.Message}");
                return;
            }
            _recognizer = recognizer;

            var speech = provider.GetRequiredService<SpeechSynthesizerService>();
            _speech = speech;

            // Защита от акустической обратной связи + обновление индикатора "Говорю".
            speech.SpeakStarted += () =>
            {
                recognizer.StopListening();
                _window!.SetStatus("Говорю...", "#4FC3F7");
            };
            speech.SpeakFinished += () =>
            {
                recognizer.StartListening();
            };

            var memoryManager = provider.GetRequiredService<MemoryManager>();
            var conversation = provider.GetRequiredService<ConversationManager>();
            _conversation = conversation;
            var confirmationManager = provider.GetRequiredService<ConfirmationManager>();
            _confirmationManager = confirmationManager;
            var requestRouter = provider.GetRequiredService<RequestRouter>();
            var careReminder = provider.GetRequiredService<CareReminderService>();
            _careReminder = careReminder;
            // Текстовый ввод из окна: тот же pipeline, что и у голоса, только без слова «Джарвис».
            _window!.OnTextSubmitted = typed =>
            {
                string text = typed.ToLowerInvariant();
                careReminder.NotifyActivity();

                if (confirmationManager.IsWaiting)
                {
                    confirmationManager.HandleVoiceResponse(text, speech);
                    return;
                }

                conversation.SetProcessing();
                _window.SetStatus("Думаю...", "#FFEE58");

                _ = Task.Run(async () =>
                {
                    try { await requestRouter.HandleAsync(text); }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[КРИТИЧЕСКАЯ ОШИБКА] {ex.Message}");
                        speech.Say(new[] { "Сэр, произошла ошибка при выполнении команды." });
                    }
                    finally { conversation.OnCommandHandled(); }
                });
            };

            Console.WriteLine(cloudEnabled
    ? $"[AI] Облачный интеллект включён (LiteRouter, модель: {settings.CloudModel})."
    : "[AI] Облачный интеллект выключен (не указан LiteRouterApiKey в appsettings.json или отключено в конфиге).");

            speech.ListInstalledVoices();

            string oldNotesPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "заметки_джарвиса.txt");
            memoryManager.MigrateOldNotesFile(oldNotesPath);

            // Индикатор статуса синхронизирован с реальным состоянием ConversationManager.
            conversation.WokeUp += () =>
            {
                Console.WriteLine("[Джарвис] Активирован по голосу!");
                _window!.SetStatus("Слушаю...", "#66BB6A");
            };
            conversation.WentToSleep += () =>
            {
                Console.WriteLine("[Джарвис] Перешёл в режим ожидания.");
                _window!.SetStatus("Спит", "#808080");
            };

            Console.WriteLine("Модель загружена. Говорите команды!");
            speech.Say(phrases.Greeting);

            careReminder.Start();
            Console.WriteLine(settings.CareEnabled
                ? $"[Забота] Включена: простой {settings.CareIdleThresholdMinutes} мин, шанс {settings.CareChancePercent}%."
                : "[Забота] Выключена в конфиге.");

            // 6. Голосовой pipeline — логика идентична консольной версии.
            recognizer.TextRecognized += rawText =>
            {
                Console.WriteLine($"[Услышал]: {rawText}");
                careReminder.NotifyActivity();

                if (confirmationManager.IsWaiting)
                {
                    _window!.SetStatus("Жду подтверждения (да/нет)...", "#FFA726");
                    confirmationManager.HandleVoiceResponse(rawText, speech);
                    return;
                }

                var (cleanedText, shouldProcess) = conversation.Ingest(rawText);
                if (!shouldProcess)
                    return;

                conversation.SetProcessing();
                _window!.SetStatus("Думаю...", "#FFEE58");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await requestRouter.HandleAsync(cleanedText);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[КРИТИЧЕСКАЯ ОШИБКА] {ex.Message}");
                        speech.Say(new[] { "Сэр, произошла ошибка при выполнении команды." });
                    }
                    finally
                    {
                        conversation.OnCommandHandled();
                    }
                });
            };

            recognizer.StartListening();
            Console.WriteLine("Слушаю... (закрытие окна сворачивает в трей, приложение продолжает работать)");
            Console.WriteLine($"Скажите «{settings.WakeWord}», чтобы начать разговор.");

            _window!.SetStatus("Спит", "#808080");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _speech?.Say(_phrases?.Farewell ?? Array.Empty<string>());

            _recognizer?.StopListening();
            _recognizer?.Dispose();
            _conversation?.Dispose();
            _confirmationManager?.Dispose();
            _careReminder?.Dispose();

            base.OnExit(e);
        }
    }
}
