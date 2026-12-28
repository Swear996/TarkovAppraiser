// Tarkov Appraiser 2.7
namespace TarkovPriceOverlay;

public sealed record ChangelogEntry(string Version, string Date, string[] Items);

// ------------------------------------------------------------
//  Changelog shown in Settings > About and used as the GitHub release notes.
//  For EVERY update: add a NEW entry at the TOP, update Current and <Version> in the .csproj.
//  Translations of the lines go into Lang.Changelog.cs (key = the English line).
//  Versions count up with one digit after the point: 1.0, 1.1 ... 1.9, then 2.0.
//  Keep it short and written for players: what is new or better, not how it works inside.
// ------------------------------------------------------------
public static class Changelog
{
    public const string Current = "2.7";

    public static readonly ChangelogEntry[] Entries =
    {
        new("2.7", "2026-12-28", new[]
        {
            "More reliable data: tarkov.dev switched off its old server - Tarkov Appraiser now only uses the data files that tarkov.dev recommends.",
            "Backup: if tarkov.dev does not answer, prices and item facts come from a copy on the Tarkov Appraiser server. Without internet the saved prices are used as before.",
            "Pictures and links: every item has its picture, and \"Open on tarkov.dev\" / \"Open in the wiki\" go straight to the right page."
        }),
        new("2.6", "2026-12-28", new[]
        {
            "New languages: the program is now also in Russian, Spanish, Portuguese (Brazil), Polish, French and Chinese - click the flag at the top right.",
            "Better German: clearer and more consistent wording everywhere.",
            "Language menu: the flag at the top right opens a list of all languages - also in the welcome window and on the website."
        }),
        new("2.5", "2026-12-26", new[]
        {
            "Automatic game mode: PvP, PvE or Season is picked by itself - read from the game's own log file. On by default.",
            "Game mode in the tray menu: right-click the tray icon to switch between Automatic, PvP, PvE and Season.",
            "Price trend: a green / red arrow next to the flea price shows the change of the last 48 hours. Can be switched off under Overlay.",
            "Resizable settings: drag an edge or corner - the size is remembered. Double-click the top bar to maximize.",
            "Language flags: pick the program language with the flags at the top right - also in the welcome window and on the website.",
            "Tidier settings: the prices come first on the General page, Appearance moved below Statistics.",
            "What's new: this window shows once after every update."
        }),
        new("2.3", "2026-12-26", new[]
        {
            "Season prices: Settings > General > Game mode now has PvP, PvE and Season. Season uses the prices, barters and crafts of the seasonal market.",
            "At the start of a season tarkov.dev needs a while to scan the new flea market - until then the price box says \"Flea: no Season prices yet\" and shows the trader prices."
        }),
        new("2.2", "2026-12-13", new[]
        {
            "The anonymous usage counter now also sends the program version, so the author can see how many already use the newest version (see FAQ: what does Tarkov Appraiser send?)."
        }),
        new("2.1", "2026-12-13", new[]
        {
            "The \"Online: X Users\" number is no longer shown in the settings and on the website. The anonymous counter behind it stays (see FAQ: what does Tarkov Appraiser send?)."
        }),
        new("2.0", "2026-10-20", new[]
        {
            "Much better at low resolutions: similar names (M855 / M856, MP-155 / MP-153, 25- / 20-round magazines) are told apart, and names are recognized even when every reading misses a word.",
            "Stack count: a single round counts as 1, numbers with a 0 (60, 80) are read, and clearly read numbers are learned - at 1080p the program learns the digits by itself.",
            "Durability (e.g. 112/150) is read on the item under the mouse again.",
            "Windows follow the Windows scaling - no more tiny windows on big or high-resolution screens. Maximized, the settings sit centered.",
            "Smaller fixes: no more panel edges taken for a tooltip, wider message windows instead of a lonely last word, the name next to the logo is no longer cut off, clearer page icons."
        }),
        new("1.8", "2026-10-18", new[]
        {
            "New error window: after an unexpected error you can send a report with one click or copy the details. If the program had to close, it offers the report at the next start.",
            "Tarkov Appraiser is now open source under the MIT license.",
            "The message \"already running\" now matches the look of the program.",
            "Welcome window: choose English or German at the top right; \"Let's go\" now opens the settings.",
            "The settings window no longer stays on top of other programs like the Explorer or the browser.",
            "The GitHub button in the settings now shows the GitHub logo."
        }),
        new("1.7", "2026-10-18", new[]
        {
            "Now runs on .NET 10 (support for .NET 8 ends in November 2026). Please install the .NET 10 Desktop Runtime if Windows asks for it: dotnet.microsoft.com/download/dotnet/10.0",
            "Fixed an error message when the program was closed while the settings window was open.",
            "After an update the settings window opens again like at a normal start (unless \"Start minimized\" is on)."
        }),
        new("1.6", "2026-10-18", new[]
        {
            "New update popup at startup: \"New Update Available\" with \"Download Now\" or \"Skip\" - Download Now installs it and restarts, your settings stay.",
            "New website button next to the GitHub button in the settings."
        }),
        new("1.5", "2026-10-18", new[]
        {
            "Updates are shown in the settings window too: \"Update to v…\" under the menu and an Updates card on the About page.",
            "New button \"Check for updates\" on the About page.",
            "Versions are shown as \"1.5\" instead of \"v1.5\"."
        }),
        new("1.4", "2026-10-18", new[]
        {
            "New Statistics page: value checked over all raids, best raid, most valuable finds and most checked items.",
            "Valuable loot stands out: the price box is framed in its tier color (can be switched off under Loot Tiers).",
            "Crafts show the real station (e.g. Workbench 2, Medstation 1) instead of \"Hideout\"."
        }),
        new("1.3", "2026-10-17", new[]
        {
            "The recommendation at the bottom of the price box suggests a barter or craft when it brings more than selling (e.g. \"Craft: Workbench 2 → VOG-17 ×8  +16,028 ₽\")."
        }),
        new("1.2", "2026-10-17", new[]
        {
            "Price box: labels end with a colon (Flea:, Therapist:, Craft: ...)."
        }),
        new("1.1", "2026-10-17", new[]
        {
            "New logo.",
            "\"Flea: banned\" and similar notes line up with the price rows."
        }),
        new("1.0", "2026-10-17", new[]
        {
            "Prices at a glance: hover an item and press F8 - or switch on the automatic mode and just rest the mouse on it.",
            "Flea market (lowest, 24h average, after fee), best trader and where you get more - plus barter and craft tips.",
            "Loot tiers color prices from junk to legendary; ammo is ranked by how good it is (penetration).",
            "Ammo values, armor class, keys with their map - stack counts, armor durability and key uses are read right from the game.",
            "Arrange the price box in the live preview, compact mode, themes and colors.",
            "History of checked items and a raid total, also as a movable list in game (Alt+F8).",
            "FAQ, PvP and PvE prices, many game languages, English and German interface, updates with one click."
        })
    };
}
