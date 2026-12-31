using NMSE.Models;

namespace NMSE.Core;

/// <summary>A look the user saved under a name.</summary>
/// <param name="Kind"><see cref="AppearancePresets.Multitool"/> or <see cref="AppearancePresets.Starship"/>.</param>
/// <param name="TypeName">Editor type name; several multi-tool types share one model.</param>
/// <param name="IsLarge">Body shape of a multi-tool.</param>
/// <param name="OldColours">Legacy colour switch of a ship.</param>
/// <param name="Customisation">Parts and paint of a ship.</param>
internal sealed record FavouriteLook(string Name, string Kind, string Filename, string Seed, string TypeName,
    bool? IsLarge = null, bool? OldColours = null, JsonObject? Customisation = null);

/// <summary>
/// Saved looks. They are kept in a file of their own next to the settings, so they outlive the save,
/// work across slots and survive program updates.
/// </summary>
internal sealed class FavouriteLooks
{
    internal const string FileName = "Favourite Looks.json";
    private readonly string _path;
    private readonly List<FavouriteLook> _all;

    internal FavouriteLooks(string folder)
    {
        _path = Path.Combine(folder, FileName);
        _all = File.Exists(_path) ? Parse(File.ReadAllText(_path)) : [];
    }

    internal IReadOnlyList<FavouriteLook> All => _all;

    internal FavouriteLook? Find(string kind, string name) =>
        _all.Find(l => l.Kind == kind && l.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));

    /// <summary>Saves a look. One of the same kind and name is replaced.</summary>
    internal void Add(FavouriteLook look)
    {
        var old = Find(look.Kind, look.Name);
        Store(_all.Where(l => l != old).Append(look).ToList());
    }

    internal void Remove(FavouriteLook look) => Store(_all.Where(l => l != look).ToList());

    /// <summary>The list in memory changes only after the file was written.</summary>
    private void Store(List<FavouriteLook> looks)
    {
        var array = new JsonArray();
        foreach (var look in looks)
        {
            var o = new JsonObject();
            o.Add("Name", look.Name);
            o.Add("Kind", look.Kind);
            o.Add("Filename", look.Filename);
            o.Add("Seed", look.Seed);
            o.Add("TypeName", look.TypeName);
            if (look.IsLarge != null) o.Add("IsLarge", look.IsLarge.Value);
            if (look.OldColours != null) o.Add("OldColours", look.OldColours.Value);
            if (look.Customisation != null) o.Add("Customisation", look.Customisation.DeepClone());
            array.Add(o);
        }
        var root = new JsonObject();
        root.Add("Looks", array);
        string temporary = _path + ".tmp";
        File.WriteAllText(temporary, root.ToFormattedString());
        File.Move(temporary, _path, overwrite: true);
        _all.Clear();
        _all.AddRange(looks);
    }

    private static List<FavouriteLook> Parse(string text)
    {
        var result = new List<FavouriteLook>();
        var looks = JsonParser.ParseObject(text).GetArray("Looks");
        for (int i = 0; i < (looks?.Length ?? 0); i++)
        {
            if (looks!.Get(i) is not JsonObject o) continue;
            if (o.Get("Name") is not string name || o.Get("Kind") is not string kind
                || o.Get("Filename") is not string file || o.Get("Seed") is not string seed) continue;
            result.Add(new FavouriteLook(name, kind, file, seed, o.Get("TypeName") as string ?? "",
                o.Get("IsLarge") as bool?, o.Get("OldColours") as bool?, o.GetObject("Customisation")));
        }
        return result;
    }
}
