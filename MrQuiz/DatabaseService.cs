using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;

namespace MrQuiz.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(string connectionString)
        {
            _connectionString = connectionString;
        }
        public void EnsurePlayerAccount(long chatId, string username)
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();

            string checkSql = "SELECT COUNT(*) FROM Players WHERE ChatId = @chatId";
            using var checkCmd = new MySqlCommand(checkSql, conn);
            checkCmd.Parameters.AddWithValue("@chatId", chatId);

            int count = Convert.ToInt32(checkCmd.ExecuteScalar());

            if (count == 0)
            {
                string insertSql = "INSERT INTO Players (ChatId, Username, CreatedAt) VALUES (@chatId, @username, NOW())";
                using var insertCmd = new MySqlCommand(insertSql, conn);
                insertCmd.Parameters.AddWithValue("@chatId", chatId);
                insertCmd.Parameters.AddWithValue("@username", username);
                insertCmd.ExecuteNonQuery();
                Console.WriteLine($"Новый аккаунт для {username} ({chatId}) успешно создан.");
            }
            else
                Console.WriteLine($"Игрок {username} ({chatId}) уже существует.");
        }
        public void TestConnection()
        {
            using var conn = new MySqlConnection(_connectionString);
            conn.Open();
            Console.WriteLine("Подключение к базе данных восстановлено");
        }
    }
}
