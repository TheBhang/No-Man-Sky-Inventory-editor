using NMSE.Core;
using NMSE.Core.Utilities;
using NMSE.Data;

namespace NMSE.Tests;

public class AppearancePresetsTests
{
    private static string Resources()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Resources", "json", AppearancePresets.FileName)))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "Resources");
    }

    [Fact]
    public void EveryPreset_HasNamePictureKnownModelAndValidSeed()
    {
        string resources = Resources();
        var presets = AppearancePresets.Load(Path.Combine(resources, "json", AppearancePresets.FileName));
        var database = new GameItemDatabase();
        Assert.True(database.LoadItemsFromJsonDirectory(Path.Combine(resources, "json")));

        Assert.Equal(113, presets.Count);
        Assert.Equal(presets.Count, presets.Select(p => p.ProductId).Distinct().Count());
        foreach (var p in presets)
        {
            var item = database.GetItem(p.ProductId);
            Assert.True(item != null, p.ProductId);
            Assert.True(File.Exists(Path.Combine(resources, "images", item!.Icon)), item.Icon);
            Assert.Equal(p.Seed, SeedHelper.NormalizeSeed(p.Seed), ignoreCase: true);
            if (p.Kind == AppearancePresets.Multitool)
            {
                string type = AppearancePresets.ToolTypeName(p);
                Assert.Equal(p.Filename, MultitoolLogic.ToolTypes.Single(t => t.Name == type).Filename);
            }
            else
            {
                Assert.Equal(AppearancePresets.Starship, p.Kind);
                Assert.Equal(p.Filename, StarshipLogic.LookupFilenameForType(AppearancePresets.ShipTypeName(p)));
            }
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsNothing() =>
        Assert.Empty(AppearancePresets.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
}
