// Tarkov Appraiser 2.7
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  Anonymous usage counter: only the author sees how many people use the program (nothing is shown in it).
//  Every 10 minutes the program sends an anonymous signal to a small counter (Cloudflare Worker):
//  only a random ID that was created once on this PC and the program version - no name, no game data.
//  The counter keeps no IP addresses; IDs are deleted after 8 days (only daily totals are kept).
// ------------------------------------------------------------
static class Online
{
    internal const string Url = "https://tarkov-appraiser-online.nicoruethrich.workers.dev";
    static readonly TimeSpan Every = TimeSpan.FromMinutes(10);

    static System.Threading.Timer? _timer;

    public static void Start()
    {
        if (_timer != null) return;
        _timer = new System.Threading.Timer(_ => _ = PingAsync(), null, TimeSpan.FromSeconds(5), Every);
    }

    static string Id()
    {
        string path = Path.Combine(SettingsStore.Dir, "client-id.txt");
        try
        {
            if (File.Exists(path))
            {
                string id = File.ReadAllText(path).Trim();
                if (id.Length == 32 && id.All(Uri.IsHexDigit)) return id.ToLowerInvariant();
            }
            string fresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            Directory.CreateDirectory(SettingsStore.Dir);
            File.WriteAllText(path, fresh);
            return fresh;
        }
        catch
        {
            return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        }
    }

    static async Task PingAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var resp = await TarkovApi.Http.PostAsJsonAsync(Url + "/ping", new { id = Id(), v = Changelog.Current }, cts.Token);
        }
        catch (Exception ex)
        {
            Log.Write("Usage counter: " + ex.Message);
        }
    }
}
