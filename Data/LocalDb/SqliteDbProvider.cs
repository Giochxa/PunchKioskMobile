using Microsoft.Maui.Storage;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace PunchKioskMobile.Data.LocalDb
{
    public static class SqliteDbProvider
    {
        private const string DatabaseFileName = "punchkiosk.db3";

        public static string GetDatabasePath()
        {
            // ✅ Always writable on Android, Windows, iOS
            var folder = FileSystem.AppDataDirectory;

            // Make sure directory exists
            Directory.CreateDirectory(folder);

            var fullPath = Path.Combine(folder, DatabaseFileName);
            return fullPath;
        }

        public static DbContextOptions<AppDbContext> GetOptions()
        {
            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionsBuilder.UseSqlite($"Data Source={GetDatabasePath()}");
            return optionsBuilder.Options;
        }
    }
}
