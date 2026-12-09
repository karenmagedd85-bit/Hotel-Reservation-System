using System;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using HotelSystem.Core;

namespace HotelSystem
{
    internal static class UserStore
    {
        public static string? Validate(string username, string password)
        {
            const string sql = @"
                SELECT PasswordHash, Role
                FROM dbo.AppUsers
                WHERE Username = @Username
                  AND IsActive = 1;";

            using var connection = new SqlConnection(Db.ConnectionString);
            using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Username", SqlDbType.NVarChar, 100).Value = username;

            connection.Open();
            using var reader = command.ExecuteReader();

            if (!reader.Read() || reader.IsDBNull(reader.GetOrdinal("PasswordHash")))
                return null;

            byte[] savedHash = (byte[])reader["PasswordHash"];
            byte[] enteredHash = SHA256.HashData(Encoding.Unicode.GetBytes(password));

            if (!CryptographicOperations.FixedTimeEquals(savedHash, enteredHash))
                return null;

            string role = Convert.ToString(reader["Role"]) ?? string.Empty;
            if (role != Session.AdminRole && role != Session.ReceptionistRole)
                return null;

            return role;
        }
    }
}