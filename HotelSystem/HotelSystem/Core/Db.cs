using Microsoft.Data.SqlClient;

namespace HotelSystem.Core
{
    internal static class Db
    {
        public static string ConnectionString =
            @"Server=localhost\SQLEXPRESS;Database=HotelSystemDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }
}