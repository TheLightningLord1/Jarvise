using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MyJarvis.Computer;
using MyJarvis.Configuration;
using MyJarvis.Memory;
using MyJarvis.Security;
using MyJarvis.Voice;
using MyJarvis.Utils;

namespace MyJarvis.Core
{
    public class CommandRouter
    {
        private readonly PhrasesConfig _phrases;
        private readonly SpeechSynthesizerService _speech;
        private readonly MemoryManager _memory;
        private readonly ConfirmationManager _confirmation;
        private readonly ConversationManager _conversation;
        private readonly WindowController _window;
        private readonly MovieWatchlistService _movies;
        private readonly GameWatchlistService _games;
        private readonly string _gameStoreUrlTemplate;

        public CommandRouter(
            PhrasesConfig phrases,
            SpeechSynthesizerService speech,
            MemoryManager memory,
            ConfirmationManager confirmation,
            ConversationManager conversation,
            WindowController window,
            MovieWatchlistService movies,
GameWatchlistService games,
string gameStoreUrlTemplate)
        {
            _phrases = phrases;
            _speech = speech;
            _memory = memory;
            _confirmation = confirmation;
            _conversation = conversation;
            _window = window;
            _movies = movies;
            _games = games;
            _gameStoreUrlTemplate = gameStoreUrlTemplate;
        } 
        
private static bool Any(string text, string[] keywords)
    {
        // Сначала точное совпадение (быстрее и надёжнее) — если сработало, дальше не идём.
        if (keywords.Any(k => text.Contains(k))) return true;

        // Fallback: нечёткое совпадение (синонимы, опечатки, лишние слова) — всё ещё локально, без облака.
        return keywords.Any(k => FuzzyMatcher.IsFuzzyMatch(text, k));
    }

    /// <summary>
    /// Возвращает true, если команда была найдена и обработана (даже если это "не понял" внутри самой команды).
    /// Возвращает false, если ни одна команда не подошла — вызывающий код решает, что делать (например, озвучить Unknown).
    /// </summary>
    public bool TryHandle(string text)
        {
            var cmd = _phrases.Commands
    .Where(c => c.Enabled)
    .Select(c => (c, score: Score(text, c.Keywords)))
    .Where(x => x.score > 0)
    .OrderByDescending(x => x.score)
    .Select(x => x.c)
    .FirstOrDefault();

            if (cmd == null)
                return false;

            switch (cmd.Action)
            {
                case "start":
                    if (string.IsNullOrEmpty(cmd.Args))
                        Process.Start(cmd.Path);
                    else
                        Process.Start(cmd.Path, cmd.Args);
                    _speech.Say(cmd.Responses);
                    break;

                case "time":
                    string time = DateTime.Now.ToString("HH:mm");
                    _speech.Say(cmd.Responses, timeValue: time);
                    Console.WriteLine($"[Время] {time}");
                    break;

                case "note_add":
                    HandleNoteAdd(text, cmd);
                    break;

                case "note_show":
                    HandleNoteShow(cmd);
                    break;

                case "search":
                    HandleSearch(text, cmd);
                    break;

                case "reminder":
                    HandleReminder(text, cmd);
                    break;

                case "remember_pref":
                    HandleRememberPref(text, cmd);
                    break;

                case "recall_pref":
                    HandleRecallPref(cmd);
                    break;

                case "open_pref_app":
                    HandleOpenPrefApp(cmd);
                    break;

                case "close_app":
                    HandleCloseApp(cmd);
                    break;

                case "list_capabilities":
                    HandleListCapabilities();
                    break;

                case "shutdown":
                    HandleShutdown(cmd);
                    break;

                case "cancel_shutdown":
                    _speech.Say(cmd.Responses);
                    Process.Start("shutdown", "/a");
                    break;

                case "conversation_mode_on":
                    _conversation.Mode = DialogueMode.Conversation;
                    _speech.Say(cmd.Responses);
                    break;

                case "conversation_mode_off":
                    _conversation.Mode = DialogueMode.SingleCommand;
                    _speech.Say(cmd.Responses);
                    break;

                default:
                    _speech.Say(_phrases.Unknown);
                    break;
                case "random_watch":
                    HandleRandomWatch(cmd);
                    break;

                case "open_current_watch":
                    HandleOpenCurrentWatch(cmd);
                    break;

                case "set_watching":
                    HandleSetWatching(text, cmd);
                    break;

                case "recall_watching":
                    HandleRecallWatching(cmd);
                    break;

                case "random_game":
                    HandleRandomGame(cmd);
                    break;

                case "show_watchlist":
                    HandleShowList(_movies, cmd);
                    break;

                case "show_gameslist":
                    HandleShowList(_games, cmd);
                    break;

                case "mark_watched":
                    HandleMarkWatched(cmd);
                    break;

                case "rate_watch":
                    HandleRateWatch(cmd);
                    break;

                case "open_current_game":
                    HandleOpenCurrentGame(cmd);
                    break;

                          }

            return true;
        }

        public void SayUnknown() => _speech.Say(_phrases.Unknown);

        /// <summary>
        /// Phase 6: выключение больше не выполняется мгновенно. Запрашиваем подтверждение голосом
        /// через ConfirmationManager и только при явном "да" реально вызываем shutdown (п.14, п.54 ТЗ).
        /// Confirmation асинхронный (ждёт следующей голосовой реплики) — запускаем в фоне (fire-and-forget),
        /// чтобы не блокировать TryHandle; голосовой pipeline в Program.cs сам направит ответ пользователя сюда.
        /// </summary>
        private void HandleShutdown(CommandDef cmd)
        {
            _ = Task.Run(async () =>
            {
                bool confirmed = await _confirmation.RequestConfirmationAsync(
                    "Сэр, подтвердите выключение компьютера.", _speech);

                if (confirmed)
                {
                    _speech.Say(cmd.Responses);
                    Process.Start("shutdown", "/s /t 30");
                }
                else
                {
                    _speech.Say(new[] { "Хорошо, выключение отменено.", "Понял, оставляю компьютер включённым." });
                }
            });
        }

        private void HandleNoteAdd(string text, CommandDef cmd)
        {
            string note = text;
            foreach (var word in cmd.Keywords)
                note = note.Replace(word, "").Trim();

            if (string.IsNullOrWhiteSpace(note))
            {
                _speech.Say(new[] { "Что именно записать, сэр?", "Не расслышал, что нужно запомнить." });
                return;
            }

            _memory.Add(MemoryType.Note, "note", note);
            _speech.Say(cmd.Responses, note: note);
            Console.WriteLine($"[Заметка] Сохранено в память: {note}");
        }

        private void HandleNoteShow(CommandDef cmd)
        {
            var notes = _memory.GetAll(MemoryType.Note);

            if (notes.Count == 0)
            {
                _speech.Say(new[] { "У вас пока нет заметок, сэр.", "Заметок пока нет." });
                return;
            }

            _speech.Say(cmd.Responses);

            // Реальный визуальный доступ к заметкам: выгружаем текущее содержимое SQLite
            // в текстовый файл на рабочем столе и открываем его в блокноте — так пользователь
            // сразу видит, что именно сохранилось, а не только верит консольному логу сервера.
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string exportPath = Path.Combine(desktop, "заметки_джарвиса.txt");

            var lines = notes.Select(n => $"[{n.CreatedAt:dd.MM.yyyy HH:mm}] {n.Value}");
            File.WriteAllLines(exportPath, lines);

            try
            {
                Process.Start("notepad.exe", exportPath);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Заметки] Не удалось открыть блокнот: {ex.Message}");
            }

            Console.WriteLine("=== Заметки ===");
            foreach (var n in notes)
                Console.WriteLine($"[{n.CreatedAt:dd.MM.yyyy HH:mm}] {n.Value}");
            Console.WriteLine("===============");
        }

        /// <summary>
        /// «Джарвис, запомни, что мой основной браузер — Firefox».
        /// Разбираем фразу на ключ/значение по разделителю "это"/"—"/"-" и сохраняем как UserPreference.
        /// Если разделитель не найден — сохраняем как обычный Fact с текстом целиком (не даём информации потеряться).
        /// </summary>
        private void HandleRememberPref(string text, CommandDef cmd)
        {
            string payload = text;
            foreach (var word in cmd.Keywords)
                payload = payload.Replace(word, "").Trim();
            payload = payload.Trim(',', ' ', '.', '—', '-');

            if (string.IsNullOrWhiteSpace(payload))
            {
                _speech.Say(new[] { "Что именно запомнить, сэр?", "Не расслышал, что нужно сохранить." });
                return;
            }

            string[] separators = { " это ", " - ", " — " };
            string? key = null, value = null;

            foreach (var sep in separators)
            {
                int idx = payload.IndexOf(sep, StringComparison.OrdinalIgnoreCase);
                if (idx > 0)
                {
                    key = payload.Substring(0, idx).Trim();
                    value = payload.Substring(idx + sep.Length).Trim();
                    break;
                }
            }

            if (key != null && value != null)
            {
                _memory.Set(MemoryType.UserPreference, key, value);
                _speech.Say(cmd.Responses, note: $"{key} — {value}");
                Console.WriteLine($"[Память] Предпочтение сохранено: {key} = {value}");
            }
            else
            {
                // Разделитель не найден — не выбрасываем сказанное, сохраняем как факт целиком.
                _memory.Add(MemoryType.Fact, "fact", payload);
                _speech.Say(cmd.Responses, note: payload);
                Console.WriteLine($"[Память] Факт сохранён: {payload}");
            }
        }

        /// <summary>
        /// «Джарвис, какой у меня браузер» — cmd.Args задаёт ключ памяти, который нужно прочитать
        /// (настраивается в phrases.json, см. пример команды recall_browser).
        /// </summary>
        private void HandleRecallPref(CommandDef cmd)
        {
            string key = cmd.Args;
            string? value = _memory.Get(MemoryType.UserPreference, key);

            if (value == null)
            {
                _speech.Say(new[] { $"Я пока не знаю значение для «{key}», сэр.", "Такого я ещё не запоминал." });
                return;
            }

            _speech.Say(cmd.Responses, note: value);
        }

        /// <summary>
        /// «Джарвис, открой мой основной браузер» — запускает приложение, путь к которому
        /// хранится в памяти под ключом cmd.Args (например MainBrowser).
        /// </summary>
        private void HandleOpenPrefApp(CommandDef cmd)
        {
            string key = cmd.Args;
            string? value = _memory.Get(MemoryType.UserPreference, key);

            if (value == null)
            {
                _speech.Say(new[] { $"Я не знаю, что открывать — «{key}» ещё не задано, сэр.", "Сначала скажите, что запомнить для этого." });
                return;
            }

            try
            {
                Process.Start(value);
                _speech.Say(cmd.Responses, note: value);
            }
            catch (Exception ex)
            {
                _speech.Say(new[] { "Не получилось это открыть, сэр.", "Что-то пошло не так при запуске." });
                Console.WriteLine($"[Ошибка] Не удалось запустить '{value}': {ex.Message}");
            }
        }

        /// <summary>
        /// Закрывает приложение по имени процесса, заданному в cmd.Args (например "firefox", "telegram").
        /// Использует уже готовый WindowController.CloseApplication (тот же, что доступен облачному AI
        /// через CloseApplicationTool) — офлайн-путь к той же функциональности.
        /// </summary>
        private void HandleCloseApp(CommandDef cmd)
        {
            if (string.IsNullOrWhiteSpace(cmd.Args))
            {
                _speech.Say(new[] { "Не указано, что закрывать, сэр." });
                return;
            }

            bool closed = _window.CloseApplication(cmd.Args);
            _speech.Say(closed
                ? cmd.Responses
                : new[] { $"Не нашёл запущенного '{cmd.Args}', сэр.", "Похоже, это приложение и так не запущено." });
        }

        /// <summary>
        /// «Джарвис, что ты умеешь» — собирает краткий обзор доступных команд прямо из phrases.json,
        /// а не хранит статичный текст, который придётся вручную обновлять при каждой новой команде.
        /// </summary>
        private void HandleListCapabilities()
        {
            var apps = _phrases.Commands
                .Where(c => c.Action == "start" && c.Enabled)
                .Select(c => c.Id)
                .Distinct()
                .ToList();

            string appsList = apps.Count > 0 ? string.Join(", ", apps) : "пока ничего не настроено";

            string message =
                $"Я умею открывать приложения: {appsList}. " +
                "Также веду заметки, запоминаю ваши предпочтения, ставлю напоминания, ищу в интернете, " +
                "закрываю приложения по команде, и слежу за выключением компьютера с подтверждением. " +
                "Для всего остального — просто спросите, я подключу облачный интеллект, сэр.";

            _speech.Say(new[] { message });
        }

        /// <summary>
        /// Phase-улучшение: после поиска в интернете Джарвис не ждёт таймаут разговора,
        /// а сразу уходит в сон — по твоему запросу, чтобы не "висеть" молча после поиска.
        /// </summary>
        private void HandleSearch(string text, CommandDef cmd)
        {
            string query = text;
            foreach (var word in cmd.Keywords)
                query = query.Replace(word, "").Trim();

            if (string.IsNullOrWhiteSpace(query))
            {
                _speech.Say(new[] { "Что именно найти, сэр?", "Не расслышал запрос." });
                return;
            }

            string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
            Process.Start(@"C:\Program Files\Mozilla Firefox\firefox.exe", url);
            _speech.Say(cmd.Responses);
            Console.WriteLine($"[Поиск] Запрос: {query}");

            _conversation.ForceSleep();
        }

        private void HandleReminder(string text, CommandDef cmd)
        {
            var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)\s*(минут|мин|минуты)");
            if (!match.Success)
            {
                _speech.Say(new[] { "Скажите, через сколько минут напомнить.", "Не расслышал время." });
                return;
            }

            int minutes = int.Parse(match.Groups[1].Value);
            string reminderText = text.Substring(text.IndexOf(match.Value, StringComparison.Ordinal) + match.Value.Length).Trim();

            if (string.IsNullOrWhiteSpace(reminderText))
            {
                _speech.Say(new[] { "А напомнить про что, сэр?", "Не понял, что именно нужно запомнить." });
                return;
            }

            System.Threading.Tasks.Task.Run(async () =>
            {
                await System.Threading.Tasks.Task.Delay(minutes * 60 * 1000);
                _speech.Say(new[] { $"Напоминаю: {reminderText}" });
            });

            _speech.Say(cmd.Responses);
            Console.WriteLine($"[Напоминание] Через {minutes} мин: {reminderText}");
        }

        private void HandleRandomWatch(CommandDef cmd)
        {
            // cmd.Args задаёт категорию ("аниме", "сериалы" и т.д.) — пусто, если фильтр не нужен.
            string? category = string.IsNullOrWhiteSpace(cmd.Args) ? null : cmd.Args;

            var watched = _memory.GetAll(MemoryType.Watched).Select(e => e.Value);
            var pick = _movies.GetRandom(category, watched);

            if (pick == null)
            {
                _speech.Say(new[] { "Ничего подходящего не нашёл, сэр — либо список пуст, либо всё уже просмотрено." });
                return;
            }

            _memory.Set(MemoryType.UserPreference, "текущий просмотр", pick);
            _speech.Say(cmd.Responses, note: pick);
        }

        private void HandleOpenCurrentWatch(CommandDef cmd)
        {
            string? title = _memory.Get(MemoryType.UserPreference, "текущий просмотр");
            if (title == null)
            {
                _speech.Say(new[] { "Вы ещё не выбрали, что смотреть, сэр." });
                return;
            }

            string url = $"https://www.google.com/search?q={Uri.EscapeDataString(title + " смотреть онлайн")}";
            Process.Start(@"C:\Program Files\Mozilla Firefox\firefox.exe", url);
            _speech.Say(cmd.Responses, note: title);
            _conversation.ForceSleep();
        }

        private void HandleSetWatching(string text, CommandDef cmd)
        {
            string title = text;
            foreach (var w in cmd.Keywords) title = title.Replace(w, "").Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                _speech.Say(new[] { "Что именно вы смотрите, сэр?" });
                return;
            }

            _memory.Set(MemoryType.UserPreference, "текущий просмотр", title);
            _speech.Say(cmd.Responses, note: title);
        }

        private void HandleRecallWatching(CommandDef cmd)
        {
            string? title = _memory.Get(MemoryType.UserPreference, "текущий просмотр");
            _speech.Say(title == null ? new[] { "Вы ничего не отметили, сэр." } : cmd.Responses, note: title);
        }

        /// <summary>«Джарвис, посмотрено» — помечает текущий выбор как просмотренный, чтобы больше не предлагался.</summary>
        private void HandleMarkWatched(CommandDef cmd)
        {
            string? title = _memory.Get(MemoryType.UserPreference, "текущий просмотр");
            if (title == null)
            {
                _speech.Say(new[] { "Не понял, что именно отметить, сэр." });
                return;
            }

            _memory.Add(MemoryType.Watched, "watched", title);
            _speech.Say(cmd.Responses, note: title);
        }

        /// <summary>«Джарвис, мне понравилось» / «не понравилось» — cmd.Args = "liked" | "disliked".</summary>
        private void HandleRateWatch(CommandDef cmd)
        {
            string? title = _memory.Get(MemoryType.UserPreference, "текущий просмотр");
            if (title == null)
            {
                _speech.Say(new[] { "Не понял, что вы оцениваете, сэр." });
                return;
            }

            _memory.Add(MemoryType.Rating, cmd.Args, title); // cmd.Args: "liked" или "disliked"
            _speech.Say(cmd.Responses, note: title);
        }

        private void HandleRandomGame(CommandDef cmd)
        {
            var pick = _games.GetRandom();
            if (pick == null)
            {
                _speech.Say(new[] { "Список игр пуст, сэр." });
                return;
            }

            _memory.Set(MemoryType.UserPreference, "текущая игра", pick);
            _speech.Say(cmd.Responses, note: pick);
        }

        /// <summary>Открывает поиск в Steam (легальный магазин) по последней предложенной игре.</summary>
        private void HandleOpenCurrentGame(CommandDef cmd)
        {
            string? title = _memory.Get(MemoryType.UserPreference, "текущая игра");
            if (title == null)
            {
                _speech.Say(new[] { "Вы ещё не выбрали игру, сэр." });
                return;
            }

            string url = string.Format(_gameStoreUrlTemplate, Uri.EscapeDataString(title));
            Process.Start(@"C:\Program Files\Mozilla Firefox\firefox.exe", url);
            _speech.Say(cmd.Responses, note: title);
            _conversation.ForceSleep();
        }

        private void HandleShowList(WatchlistFileService list, CommandDef cmd)
        {
            if (!list.FileExists)
            {
                _speech.Say(new[] { "Файл со списком не найден, сэр." });
                return;
            }
            Process.Start("notepad.exe", list.FilePath);
            _speech.Say(cmd.Responses);
        }
        private static bool ContainsWord(string text, string keyword)
        {
            if (keyword.Contains(' ') || keyword.Length > 4)
                return text.Contains(keyword, StringComparison.OrdinalIgnoreCase);
            return System.Text.RegularExpressions.Regex.IsMatch(
                text, $@"(?<![а-яёa-z0-9]){System.Text.RegularExpressions.Regex.Escape(keyword)}(?![а-яёa-z0-9])",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        private static int Score(string text, string[] keywords)
        {
            int best = 0;
            foreach (var k in keywords)
                if (ContainsWord(text, k)) best = Math.Max(best, k.Length);
            if (best > 0) return best;
            return keywords.Any(k => FuzzyMatcher.IsFuzzyMatch(text, k)) ? 1 : 0;
        }
    }
}
