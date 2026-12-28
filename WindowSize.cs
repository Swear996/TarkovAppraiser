// Tarkov Appraiser 2.7
using System.Text.Json;

namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  Size of the settings window: remembered between openings (window-size.json in the settings folder)
// ------------------------------------------------------------
static class WindowSize
{
    static string FilePath => Path.Combine(SettingsStore.Dir, "window-size.json");

    sealed record Saved(int Width, int Height);

    public static Size Load(Size fallback, Size min)
    {
        try
        {
            if (!File.Exists(FilePath)) return fallback;
            var s = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FilePath));
            if (s == null || s.Width <= 0 || s.Height <= 0) return fallback;
            // never smaller than the minimum and never bigger than the screen
            var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            return new Size(Math.Clamp(s.Width, min.Width, Math.Max(min.Width, wa.Width)),
                            Math.Clamp(s.Height, min.Height, Math.Max(min.Height, wa.Height)));
        }
        catch (Exception ex)
        {
            Log.Write("Window size: " + ex.Message);
            return fallback;
        }
    }

    public static void Save(Size size)
    {
        try
        {
            if (size.Width <= 0 || size.Height <= 0) return;
            Directory.CreateDirectory(SettingsStore.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Saved(size.Width, size.Height)));
        }
        catch (Exception ex) { Log.Write("Window size: " + ex.Message); }
    }
}
