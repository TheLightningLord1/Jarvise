using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace MyJarvis.Memory
{
    public class MemoryManager
    {
        private readonly string _connectionString;

        public MemoryManager(string? dbPath = null)
        {
            dbPath ??= Path.Combine(AppContext.BaseDirectory, "memory.db");
            _connectionString = $"Data Source={dbPath}";
            Init();
        }

        private void Init()
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS Memory (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Type TEXT NOT NULL,
                    Key TEXT NOT NULL DEFAULT '',
                    Value TEXT NOT NULL,
                    CreatedAt TEXT NOT NULL
                );";
            cmd.ExecuteNonQuery();
        }

        // Одно значение на ключ: если ключ уже есть, обновляем (например, любимый браузер)
        public void Set(MemoryType type, string key, string value)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();

            var update = conn.CreateCommand();
            update.CommandText = "UPDATE Memory SET Value = $v, CreatedAt = $d WHERE Type = $t AND Key = $k";
            update.Parameters.AddWithValue("$v", value);
            update.Parameters.AddWithValue("$d", DateTime.Now.ToString("o"));
            update.Parameters.AddWithValue("$t", type.ToString());
            update.Parameters.AddWithValue("$k", key);

            if (update.ExecuteNonQuery() == 0)
                Insert(conn, type, key, value);
        }

        public string? Get(MemoryType type, string key)
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Value FROM Memory WHERE Type = $t AND Key = $k ORDER BY Id DESC LIMIT 1";
            cmd.Parameters.AddWithValue("$t", type.ToString());
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }

        // Добавление записей подряд (заметки, оценки, список просмотренного)
        public void Add(MemoryType type, string value, string key = "")
        {
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            Insert(conn, type, key, value);
        }

        public List<MemoryEntry> GetAll(MemoryType type)
        {
            var result = new List<MemoryEntry>();
            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Key, Value, CreatedAt FROM Memory WHERE Type = $t ORDER BY Id";
            cmd.Parameters.AddWithValue("$t", type.ToString());

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new MemoryEntry
                {
                    Id = reader.GetInt32(0),
                    Type = type,
                    Key = reader.GetString(1),
                    Value = reader.GetString(2),
                    CreatedAt = DateTime.TryParse(reader.GetString(3), out var d) ? d : DateTime.Now
                });
            }
            return result;
        }

        // Перенос старых заметок из текстового файла (один раз)
        public void MigrateOldNotesFile(string path)
        {
            if (!File.Exists(path)) return;
            foreach (var line in File.ReadAllLines(path))
                if (!string.IsNullOrWhiteSpace(line))
                    Add(MemoryType.Note, line.Trim());

            File.Move(path, path + ".migrated", overwrite: true);
        }

        private static void Insert(SqliteConnection conn, MemoryType type, string key, string value)
        {
            var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO Memory (Type, Key, Value, CreatedAt) VALUES ($t, $k, $v, $d)";
            cmd.Parameters.AddWithValue("$t", type.ToString());
            cmd.Parameters.AddWithValue("$k", key);
            cmd.Parameters.AddWithValue("$v", value);
            cmd.Parameters.AddWithValue("$d", DateTime.Now.ToString("o"));
            cmd.ExecuteNonQuery();
        }
    }
}
