// Tarkov Appraiser 2.5
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  Game mode from the game's own log files (PvP / PvE / Season)
//  Tarkov writes a line like "...|Info|application|Session mode: Pve" into its application log
//  (Regular = PvP, Pve, PvpSeason = Season). Only these text files are read - never the game itself.
//  The log folder is next to EscapeFromTarkov.exe ("Logs"); without a running game the install folder
//  from the registry or the default folder is used, and the mode of the last session counts.
// ------------------------------------------------------------
static class GameModeWatcher
{
    public static event Action<string>? Detected;   // "regular" | "pve" | "pvp-season", on the UI thread
    public static string? Current { get; private set; }

    static System.Windows.Forms.Timer? _timer;
    static string? _file;    // application log that is followed
    static long _pos;        // read up to here
    static string? _logsDir;
    static DateTime _nextDirSearch = DateTime.MinValue;
    static bool _busy;

    static readonly Regex ModeLine = new(@"\|application\|Session mode:\s*(\w+)", RegexOptions.Compiled);

    public static void Start()
    {
        if (_timer != null) return;
        _timer = new System.Windows.Forms.Timer { Interval = 5000 };
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
        _ = TickAsync();
    }

    // "Regular" -> "regular", "Pve" -> "pve", "PvpSeason" -> "pvp-season"
    public static string? Map(string logValue) => logValue.ToLowerInvariant() switch
    {
        "regular" or "pvp" => "regular",
        "pve" => "pve",
        "pvpseason" or "season" => "pvp-season",
        _ => null
    };

    // last mode named in a piece of log text (null = none)
    public static string? LastModeIn(string text)
    {
        string? mode = null;
        foreach (Match m in ModeLine.Matches(text))
            mode = Map(m.Groups[1].Value) ?? mode;
        return mode;
    }

    static async Task TickAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string? mode = await Task.Run(ReadNewMode);
            if (mode != null && mode != Current)
            {
                Current = mode;
                Log.Write("Game mode from the game log: " + mode);
                Detected?.Invoke(mode);
            }
        }
        catch (Exception ex) { Log.Write("Game mode watcher: " + ex.Message); }
        finally { _busy = false; }
    }

    static string? ReadNewMode()
    {
        if (_logsDir == null || DateTime.UtcNow >= _nextDirSearch)
        {
            _logsDir = FindLogsDir() ?? _logsDir;
            _nextDirSearch = DateTime.UtcNow.AddSeconds(_logsDir == null ? 30 : 120);
        }
        if (_logsDir == null || !Directory.Exists(_logsDir)) return null;

        // newest application log (one folder per game start: Logs\log_2026.12.16_9-44-50_<version>\...)
        string? newest = Directory.EnumerateFiles(_logsDir, "*application*.log", SearchOption.AllDirectories)
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .FirstOrDefault()?.FullName;
        if (newest == null) return null;
        if (!string.Equals(newest, _file, StringComparison.OrdinalIgnoreCase)) { _file = newest; _pos = 0; }

        using var fs = new FileStream(newest, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length < _pos) _pos = 0;              // a new file with the same name
        if (fs.Length == _pos) return null;
        fs.Seek(_pos, SeekOrigin.Begin);
        using var reader = new StreamReader(fs, Encoding.UTF8, true, 64 * 1024, leaveOpen: true);
        string text = reader.ReadToEnd();
        // keep an unfinished last line for the next read
        int cut = text.LastIndexOf('\n');
        if (cut < 0) return null;
        _pos += Encoding.UTF8.GetByteCount(text.AsSpan(0, cut + 1));
        return LastModeIn(text[..(cut + 1)]);
    }

    // ---- where the logs are ----
    static string? FindLogsDir()
    {
        // 1. next to the running game
        foreach (var p in Process.GetProcessesByName("EscapeFromTarkov"))
        {
            using (p)
            {
                string? exe = ExePath(p.Id);
                if (exe == null) continue;
                string dir = Path.Combine(Path.GetDirectoryName(exe) ?? "", "Logs");
                if (Directory.Exists(dir)) return dir;
            }
        }
        // 2. install folder from the registry (BSG launcher)
        foreach (var key in new[]
        {
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\EscapeFromTarkov",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\EscapeFromTarkov"
        })
        {
            try
            {
                using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(key);
                if (k?.GetValue("InstallLocation") is string loc && loc.Length > 0)
                    foreach (var dir in new[] { Path.Combine(loc, "Logs"), Path.Combine(loc, "build", "Logs") })
                        if (Directory.Exists(dir)) return dir;
            }
            catch { }
        }
        // 3. default folders
        foreach (var dir in new[]
        {
            @"C:\Battlestate Games\EFT\Logs",
            @"C:\Battlestate Games\Escape from Tarkov\Logs",
            @"C:\Program Files (x86)\Steam\steamapps\common\Escape from Tarkov\build\Logs"
        })
            if (Directory.Exists(dir)) return dir;
        return null;
    }

    // path of the game's exe without opening the process for reading (works next to the anti-cheat)
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    static string? ExePath(int pid)
    {
        IntPtr h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString(0, size) : null;
        }
        finally { CloseHandle(h); }
    }
}
