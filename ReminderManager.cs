using System;
using MyJarvis.Memory;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace MyJarvis.Memory
{
    public class ReminderRecord
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
        public string Type { get; set; } = "once"; // "once" | "daily"
        public DateTime? TriggerAtUtc { get; set; }   // для "once"
        public TimeSpan? DailyTime { get; set; }        // для "daily" (время суток)
        public DateTime? LastFiredDateUtc { get; set; } // чтобы daily не срабатывал дважды за день
        public bool Active { get; set; } = true;
    }

    /// <summary>
    /// Напоминания в отдельной таблице того же memory.db. В отличие от старой реализации
    /// (Task.Delay в оперативной памяти), переживают перезапуск программы — восстанавливаются при старте.
    /// </summary>
    public class ReminderManager
    {
        private readonly string _connectionString;

        public ReminderManager(string dbPath)
        {
            _connectionString = $"Data Source={dbPath}";
            EnsureCreated();
        }

        private void EnsureCreated()
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS Reminders (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Text TEXT NOT NULL,
                    Type TEXT NOT NULL,
                    TriggerAtUtc TEXT NULL,
                    DailyTimeMinutes INTEGER NULL,
                    LastFiredDateUtc TEXT NULL,
                    Active INTEGER NOT NULL DEFAULT 1
                );";
            cmd.ExecuteNonQuery();
        }

        public void AddOnce(DateTime triggerAtUtc, string text)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO Reminders (Text, Type, TriggerAtUtc, Active) VALUES ($t, 'once', $at, 1)";
            cmd.Parameters.AddWithValue("$t", text);
            cmd.Parameters.AddWithValue("$at", triggerAtUtc.ToString("O"));
            cmd.ExecuteNonQuery();
        }

        public void AddDaily(TimeSpan dailyTime, string text)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO Reminders (Text, Type, DailyTimeMinutes, Active) VALUES ($t, 'daily', $m, 1)";
            cmd.Parameters.AddWithValue("$t", text);
            cmd.Parameters.AddWithValue("$m", (int)dailyTime.TotalMinutes);
            cmd.ExecuteNonQuery();
        }

        /// <summary>Возвращает напоминания, которые пора озвучить прямо сейчас, и помечает их обработанными.</summary>
        public List<ReminderRecord> PopDue(DateTime nowUtc)
        {
            var due = new List<ReminderRecord>();
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();

            var selectCmd = conn.CreateCommand();
            selectCmd.CommandText = "SELECT Id, Text, Type, TriggerAtUtc, DailyTimeMinutes, LastFiredDateUtc FROM Reminders WHERE Active = 1";
            using var reader = selectCmd.ExecuteReader();

            var toFireOnce = new List<int>();
            var toUpdateDaily = new List<(int id, DateTime today)>();

            while (reader.Read())
            {
                int id = reader.GetInt32(0);
                string text = reader.GetString(1);
                string type = reader.GetString(2);

                if (type == "once")
                {
                    if (reader.IsDBNull(3)) continue;
                    var at = DateTime.Parse(reader.GetString(3));
                    if (at <= nowUtc)
                    {
                        due.Add(new ReminderRecord { Id = id, Text = text, Type = "once" });
                        toFireOnce.Add(id);
                    }
                }
                else if (type == "daily")
                {
                    if (reader.IsDBNull(4)) continue;
                    int minutes = reader.GetInt32(4);
                    var todayTrigger = nowUtc.Date.AddMinutes(minutes);

                    DateTime? lastFired = reader.IsDBNull(5) ? null : DateTime.Parse(reader.GetString(5));
                    bool alreadyFiredToday = lastFired.HasValue && lastFired.Value.Date == nowUtc.Date;

                    if (nowUtc >= todayTrigger && !alreadyFiredToday)
                    {
                        due.Add(new ReminderRecord { Id = id, Text = text, Type = "daily" });
                        toUpdateDaily.Add((id, nowUtc.Date));
                    }
                }
            }
            reader.Close();

            foreach (var id in toFireOnce)
            {
                var upd = conn.CreateCommand();
                upd.CommandText = "UPDATE Reminders SET Active = 0 WHERE Id = $id";
                upd.Parameters.AddWithValue("$id", id);
                upd.ExecuteNonQuery();
            }
            foreach (var (id, today) in toUpdateDaily)
            {
                var upd = conn.CreateCommand();
                upd.CommandText = "UPDATE Reminders SET LastFiredDateUtc = $d WHERE Id = $id";
                upd.Parameters.AddWithValue("$d", today.ToString("O"));
                upd.Parameters.AddWithValue("$id", id);
                upd.ExecuteNonQuery();
            }

            return due;
        }
    }
}