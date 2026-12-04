using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Plugin.Maui.Audio;

namespace PunchKioskMobile.Services
{
    public static class SoundService
    {
        private static IAudioManager? _audioManager;
        private static readonly List<IAudioPlayer> ActivePlayers = new();
        private static readonly object ActivePlayersLock = new();

        private static IAudioManager AudioManager =>
            _audioManager ??= ServiceHelper.GetService<IAudioManager>();

        private static async Task<bool> TryPlayAsync(string fileName)
        {
            try
            {
                var player = AudioManager.CreatePlayer(await FileSystem.OpenAppPackageFileAsync(fileName));
                player.Volume = 1.0;

                lock (ActivePlayersLock)
                {
                    ActivePlayers.Add(player);
                }

                player.Play();
                _ = ReleasePlayerAfterPlaybackAsync(player);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SoundService] Play error: {ex.Message}");
                return false;
            }
        }

        private static async Task ReleasePlayerAfterPlaybackAsync(IAudioPlayer player)
        {
            try
            {
                var waitMs = Math.Max(2000, (int)Math.Ceiling(player.Duration * 1000) + 750);
                await Task.Delay(waitMs);
            }
            catch
            {
                await Task.Delay(4000);
            }
            finally
            {
                lock (ActivePlayersLock)
                {
                    ActivePlayers.Remove(player);
                }

                (player as IDisposable)?.Dispose();
            }
        }

        public static async Task PlaySuccessAsync() => await TryPlayAsync("success.mp3");
        public static async Task PlayErrorAsync() => await TryPlayAsync("error.mp3");

        public static async Task PlayBirthdayAsync()
        {
            if (!await TryPlayAsync("birthday.mp3"))
                await PlaySuccessAsync();
        }

        public static async Task PlayNoteAsync()
        {
            if (!await TryPlayAsync("note.mp3"))
                await PlaySuccessAsync();
        }
    }
}
