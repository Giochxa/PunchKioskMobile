using Microsoft.Maui.Storage;
using System;
using System.IO;
using System.Threading.Tasks;

namespace PunchKioskMobile.Services
{
    public class FileService : IFileService
    {
        public async Task<string> SaveImageAsync(Stream stream, string fileName)
        {
            try
            {
                string directory = FileSystem.AppDataDirectory;
                Directory.CreateDirectory(directory);

                string filePath = Path.Combine(directory, fileName);

                using var fileStream = File.Create(filePath);
                await stream.CopyToAsync(fileStream);

                return filePath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FileService Error] {ex}");
                throw new IOException("Failed to save image", ex);
            }
        }
    }
}
