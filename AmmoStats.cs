// Tarkov Appraiser 2.7
using System.Text;
using System.Text.Json;

namespace TarkovPriceOverlay;

// ------------------------------------------------------------
//  Ammo values (penetration, damage, armor damage). They come with the price list (json.tarkov.dev)
//  and are saved, so they are there right away on the next start - also without internet.
// ------------------------------------------------------------
static class AmmoStats
{
    public sealed record Stats(int Damage, int Penetration, int ArmorDamage, int Pellets);

    static volatile Dictionary<string, Stats> _map = new();

    // raised (on the calling thread) when new values are available, so the preview can redraw
    public static event Action? Loaded;

    public static Stats? Get(string id) =>
        id.Length > 0 && _map.TryGetValue(id, out var s) ? s : null;

    static string CacheFile(string mode) => Path.Combine(SettingsStore.Dir, $"ammo-{mode}.json");

    static string ModeOf(AppSettings s) => s.GameMode == "pve" ? "pve" : "regular";

    // the values saved by the last price download, right away
    public static async Task LoadAsync(AppSettings s)
    {
        try
        {
            string file = CacheFile(ModeOf(s));
            if (File.Exists(file)) Merge(Parse(await File.ReadAllTextAsync(file)));
        }
        catch (Exception ex)
        {
            Log.Write("Ammo values (saved): " + ex.Message);
        }
    }

    // saves the values of the price list (same layout as older versions used, so their saved files still work)
    public static void Save(AppSettings s, Dictionary<string, Stats> values)
    {
        if (values.Count == 0) return;
        try
        {
            var ammo = values.Select(kv => new
            {
                item = new { id = kv.Key },
                damage = kv.Value.Damage,
                penetrationPower = kv.Value.Penetration,
                armorDamage = kv.Value.ArmorDamage,
                projectileCount = kv.Value.Pellets
            });
            Directory.CreateDirectory(SettingsStore.Dir);
            File.WriteAllText(CacheFile(ModeOf(s)), JsonSerializer.Serialize(new { data = new { ammo } }));
        }
        catch (Exception ex)
        {
            Log.Write("Could not save the ammo values: " + ex.Message);
        }
    }

    // values from the price list itself (json.tarkov.dev sends them with the ammo items)
    public static void Merge(Dictionary<string, Stats> values)
    {
        if (values.Count == 0) return;
        var map = new Dictionary<string, Stats>(_map);
        foreach (var (id, st) in values) map[id] = st;
        _map = map;
        Loaded?.Invoke();
    }

    // ammo values inside an item of the price list ("properties"), null when it is no ammo
    public static Stats? FromItem(JsonElement item)
    {
        if (!item.TryGetProperty("properties", out var p) || p.ValueKind != JsonValueKind.Object) return null;
        if (!p.TryGetProperty("penetrationPower", out _) || !p.TryGetProperty("damage", out _)) return null;
        return new Stats(Int(p, "damage"), Int(p, "penetrationPower"), Int(p, "armorDamage"), Math.Max(1, Int(p, "projectileCount")));
    }

    static Dictionary<string, Stats> Parse(string raw)
    {
        var map = new Dictionary<string, Stats>();
        using var doc = JsonDocument.Parse(raw);
        if (!doc.RootElement.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("ammo", out var list) || list.ValueKind != JsonValueKind.Array)
            return map;
        foreach (var a in list.EnumerateArray())
        {
            if (!a.TryGetProperty("item", out var item) || !item.TryGetProperty("id", out var idEl) ||
                idEl.ValueKind != JsonValueKind.String) continue;
            map[idEl.GetString()!] = new Stats(Int(a, "damage"), Int(a, "penetrationPower"),
                                               Int(a, "armorDamage"), Math.Max(1, Int(a, "projectileCount")));
        }
        return map;
    }

    static int Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? (v.TryGetInt32(out int i) ? i : (int)Math.Round(v.GetDouble()))
            : 0;
}
