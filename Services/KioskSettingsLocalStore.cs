using System.Text.Json;
using Microsoft.Maui.Storage;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Services;

public static class KioskSettingsLocalStore
{
    private const string FileName = "kiosk_idle_note_local.json";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private static string FilePath => Path.Combine(FileSystem.AppDataDirectory, FileName);

    public static async Task SaveAsync(KioskSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        await File.WriteAllTextAsync(FilePath, json);
    }

    public static async Task<KioskSettings?> LoadAsync()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;

            var json = await File.ReadAllTextAsync(FilePath);
            return JsonSerializer.Deserialize<KioskSettings>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public static Task ClearAsync()
    {
        try
        {
            if (File.Exists(FilePath))
                File.Delete(FilePath);
        }
        catch
        {
            // Local cache cleanup should never block kiosk use.
        }

        return Task.CompletedTask;
    }
}
