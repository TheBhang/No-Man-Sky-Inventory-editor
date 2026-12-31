using System.Text.Json;

namespace NMSE.Core;

/// <summary>A ready-made look (model and seed) that has an exact picture among the item icons.</summary>
/// <param name="ProductId">Item that carries the name and the icon.</param>
/// <param name="Kind">"Multitool" or "Starship".</param>
/// <param name="Filename">Model scene resource.</param>
/// <param name="Seed">Generation seed.</param>
/// <param name="WeaponClass">Weapon class from the game's reward table (0 pistol, 1 rifle, ...).</param>
internal sealed record AppearancePreset(string ProductId, string Kind, string Filename, string Seed, int? WeaponClass = null);

/// <summary>
/// Loads the looks offered in the appearance gallery. The data comes from the game's own
/// reward table: expedition, platform and Twitch rewards with a fixed model and seed.
/// </summary>
internal static class AppearancePresets
{
    internal const string FileName = "Appearance Presets.json";
    internal const string Multitool = "Multitool";
    internal const string Starship = "Starship";

    private static IReadOnlyList<AppearancePreset>? _all;

    internal static IReadOnlyList<AppearancePreset> All =>
        _all ??= Load(Path.Combine(AppContext.BaseDirectory, "Resources", "json", FileName));

    internal static IReadOnlyList<AppearancePreset> Load(string path)
    {
        var result = new List<AppearancePreset>();
        if (!File.Exists(path)) return result;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                int? weaponClass = e.TryGetProperty("WeaponClass", out var wc) ? wc.GetInt32() : null;
                result.Add(new AppearancePreset(
                    e.GetProperty("ProductId").GetString()!, e.GetProperty("Kind").GetString()!,
                    e.GetProperty("Filename").GetString()!, e.GetProperty("Seed").GetString()!, weaponClass));
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or KeyNotFoundException or InvalidOperationException)
        {
            return Array.Empty<AppearancePreset>();
        }
        return result;
    }

    /// <summary>Editor type name of a multi-tool preset.</summary>
    internal static string ToolTypeName(AppearancePreset preset)
    {
        string? unique = MultitoolLogic.ToolTypes
            .Where(t => !t.Filename.Equals(MultitoolLogic.ToolTypes[0].Filename, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(t => t.Filename.Equals(preset.Filename, StringComparison.OrdinalIgnoreCase)).Name;
        return unique ?? preset.WeaponClass switch
        {
            1 => "Rifle",
            2 => "Experimental",
            3 => "Alien",
            _ => "Standard",
        };
    }

    /// <summary>Editor type name of a starship preset.</summary>
    internal static string ShipTypeName(AppearancePreset preset) => StarshipLogic.LookupShipTypeName(preset.Filename);
}
