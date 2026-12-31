using System.Text.Json;
using System.Text.RegularExpressions;
using NMSE.Core;
using NMSE.Data;
using NMSE.IO;
using NMSE.Models;
using Xunit;

namespace NMSE.Tests;

/// <summary>Tests for the checks around saving, leftover teleports and the Czech UI table.</summary>
public class SaveSafetyTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveCopy_VerifiesAndNeverOverwritesExistingFile(bool compress)
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string path = Path.Combine(directory, "copy.hg");
            var original = JsonObject.Parse("""{"A":1}""");
            SaveFileManager.SaveCopy(path, original, null, compress);
            Assert.Throws<IOException>(() => SaveFileManager.SaveCopy(path, JsonObject.Parse("""{"A":2}"""), null, compress));
            Assert.Equal(1, SaveFileManager.LoadSaveFile(path).GetInt("A"));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public void Compare_IdenticalSaves_ReportsNothing()
    {
        const string json = """{"A":1,"B":[1.50,2],"C":{"D":"x","E":null}}""";
        Assert.Empty(SaveSafetyLogic.Compare(JsonObject.Parse(json), JsonObject.Parse(json), 10, out int total));
        Assert.Equal(0, total);
    }

    [Fact]
    public void Compare_ReportsChangedAddedRemovedAndResized()
    {
        var before = JsonObject.Parse("""{"Units":5,"Gone":1,"List":[1,2],"Same":[{"N":"a"}]}""");
        var after = JsonObject.Parse("""{"Units":9,"New":2,"List":[1],"Same":[{"N":"b"}]}""");

        var changes = SaveSafetyLogic.Compare(before, after, 10, out int total);

        Assert.Equal(5, total);
        Assert.Contains(new SaveChange("Units", "5", "9"), changes);
        Assert.Contains(new SaveChange("Gone", "1", ""), changes);
        Assert.Contains(new SaveChange("New", "", "2"), changes);
        Assert.Contains(new SaveChange("List", "[2]", "[1]"), changes);
        Assert.Contains(new SaveChange("Same[0].N", "\"a\"", "\"b\""), changes);
    }

    [Fact]
    public void Compare_SameNumberInAnotherForm_IsNotAChange()
    {
        var before = JsonObject.Parse("""{"V":1.50}""");
        var after = JsonObject.Parse("""{"V":0.0}""");
        after.Set("V", 1.5);
        Assert.Empty(SaveSafetyLogic.Compare(before, after, 10, out _));
    }

    [Fact]
    public void Compare_LargeSeedsDifferingByOne_AreAChange()
    {
        var before = JsonObject.Parse("""{"S":9007199254740992}""");
        var after = JsonObject.Parse("""{"S":9007199254740993}""");
        Assert.Single(SaveSafetyLogic.Compare(before, after, 10, out _));
    }

    [Fact]
    public void Compare_LimitsListButCountsAll()
    {
        var before = JsonObject.Parse("""{"L":[1,2,3]}""");
        var after = JsonObject.Parse("""{"L":[4,5,6]}""");
        Assert.Equal(2, SaveSafetyLogic.Compare(before, after, 2, out int total).Count);
        Assert.Equal(3, total);
    }

    private static string Endpoint(string type, string name, int system) =>
        "{\"UniverseAddress\":{\"RealityIndex\":0,\"GalacticAddress\":{\"VoxelX\":1383,\"VoxelY\":4,\"VoxelZ\":-1123,\"SolarSystemIndex\":"
        + system + ",\"PlanetIndex\":2}},\"TeleporterType\":\"" + type + "\",\"Name\":\"" + name + "\"}";

    private static JsonObject State(string baseAddress) => JsonObject.Parse(
        "{\"PersistentPlayerBases\":[{\"GalacticAddress\":" + baseAddress + ",\"Name\":\"Home\"}],\"TeleportEndpoints\":["
        + string.Join(",", Endpoint("Base", "Renamed", 72), Endpoint("Base", "Home", 9),
            Endpoint("Base", "Old", 10), Endpoint("Spacestation", "Station", 11)) + "]}");

    [Theory]
    [InlineData("\"0x20480004B9D567\"")]
    [InlineData("9086364171228519")]
    public void Teleports_OnlyBaseWithoutAddressOrNameMatch_IsLeftover(string address)
    {
        Assert.Equal(0x20480004B9D567ul, 9086364171228519ul);
        var state = State(address);

        var leftover = BaseTeleportLogic.FindLeftover(state);

        Assert.Equal("Old", Assert.Single(leftover).Name);
        Assert.Equal(1, BaseTeleportLogic.Remove(state, leftover));
        Assert.Equal(3, state.GetArray("TeleportEndpoints")!.Length);
        Assert.Empty(BaseTeleportLogic.FindLeftover(state));
    }

    [Fact]
    public void Teleports_UnreadableBaseAddress_OffersNothing()
    {
        Assert.Empty(BaseTeleportLogic.FindLeftover(State("\"bad\"")));
    }

    [Fact]
    public void SaveToFile_ReplacesExistingFile_AndLeavesNoTempFile()
    {
        string dir = Directory.CreateTempSubdirectory("nmse-safe").FullName;
        try
        {
            string path = Path.Combine(dir, "save.hg");
            SaveFileManager.SaveToFile(path, JsonObject.Parse("""{"A":1}"""));
            SaveFileManager.SaveToFile(path, JsonObject.Parse("""{"A":2}"""));
            Assert.Equal(2, SaveFileManager.LoadSaveFile(path).GetInt("A"));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(dir)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void FailedVerification_KeepsPreviousFile_AndLeavesNoTempFile()
    {
        string dir = Directory.CreateTempSubdirectory("nmse-safe").FullName;
        try
        {
            string path = Path.Combine(dir, "save.hg");
            File.WriteAllText(path, "previous");
            Assert.Throws<SaveVerificationException>(() => SaveFileManager.WriteFileAtomically(path, [1, 2, 3], temporary =>
            {
                Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(temporary));
                Assert.Equal("previous", File.ReadAllText(path));
                throw new SaveVerificationException();
            }));
            Assert.Equal("previous", File.ReadAllText(path));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(dir)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VerifiedSave_ReplacesExistingFile(bool compress)
    {
        string dir = Directory.CreateTempSubdirectory("nmse-safe").FullName;
        try
        {
            string path = Path.Combine(dir, "save.hg");
            File.WriteAllText(path, "previous");
            SaveFileManager.SaveToFile(path, JsonObject.Parse("""{"A":2,"B":[1.5,"x"]}"""), compress, verify: true);
            Assert.Equal(2, SaveFileManager.LoadSaveFile(path).GetInt("A"));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(dir)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Czech_KeysAndPlaceholdersMatchEnglish()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "NMSE.csproj"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        Dictionary<string, string> Read(string tag) => JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(dir, "Resources", "ui", "lang", tag + ".json")))!;
        static string Placeholders(string s) => string.Join(",", Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).Distinct().Order());

        var english = Read("en-GB");
        foreach (var (key, value) in Read("cs-CZ"))
        {
            Assert.True(english.TryGetValue(key, out string? source), key);
            Assert.Equal(Placeholders(source), Placeholders(value));
        }
        Assert.Equal("en-GB", LocalisationService.GameLanguageFor("cs-CZ"));
        Assert.Equal("fr-FR", LocalisationService.GameLanguageFor("fr-FR"));
    }
}
