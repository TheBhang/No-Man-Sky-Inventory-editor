using NMSE.Core;
using NMSE.Models;
using Xunit;

namespace NMSE.Tests;

public class MissionAndRepaintTests
{
    private static MissionLine Line(string id) => MissionLogic.Lines.Single(l => l.Id == id);

    private static string Row(string id, string progress = "-1", int seed = 0, int data = 0) =>
        "{\"Mission\":\"" + id + "\",\"Progress\":" + progress + ",\"Seed\":" + seed + ",\"Data\":" + data
        + ",\"Stat\":0,\"Participants\":[{\"UA\":0}]}";

    private static JsonObject State(params string[] rows) => JsonObject.Parse(
        "{\"MissionProgress\":[" + string.Join(",", rows) + "],\"CurrentMissionID\":\"^WATERSTORY2\","
        + "\"KnownTech\":[],\"HasDiscoveredPurpleSystems\":false}");

    private static JsonObject Mission(JsonObject state, string id)
    {
        var rows = state.GetArray("MissionProgress")!;
        return Enumerable.Range(0, rows.Length).Select(rows.GetObject).Single(r => r.GetString("Mission") == id);
    }

    [Fact]
    public void Lines_HaveUniqueStepsAndKnownRequirements()
    {
        var steps = MissionLogic.Lines.SelectMany(l => l.Steps).ToList();
        Assert.Equal(steps.Count, steps.Select(s => s.Id).Distinct().Count());
        Assert.All(steps, s => Assert.True(s.Final >= 0, s.Id));
        Assert.All(MissionLogic.Lines.SelectMany(l => l.Requires), id => Assert.Contains(MissionLogic.Lines, l => l.Id == id));
    }

    [Fact]
    public void Finish_SetsProgress_AddsMissingRows_AndLeavesOthersAlone()
    {
        var state = State(Row("^OTHER"), Row("^WATERSTORY1", "11", data: 7), Row("^WATERSTORY2", "3", data: 5));

        Assert.Equal(4, MissionLogic.Finish(state, Line("dreams")));

        Assert.Equal(5, MissionLogic.CountDone(state, Line("dreams")));
        Assert.Equal(7, Mission(state, "^WATERSTORY1").GetInt("Data"));
        Assert.Equal(0, Mission(state, "^WATERSTORY2").GetInt("Data"));
        Assert.Equal(38, Mission(state, "^WATERSTORY5").GetInt("Progress"));
        Assert.Equal(1, Mission(state, "^WATERSTORY5").GetArray("Participants")!.Length);
        Assert.Equal(-1, Mission(state, "^OTHER").GetInt("Progress"));
        Assert.Equal("^", state.GetString("CurrentMissionID"));
        Assert.Equal(0, MissionLogic.Finish(state, Line("dreams")));
    }

    [Fact]
    public void Finish_NeverLowersProgress()
    {
        var state = State(Row("^OTHER"), Row("^WATERSTORY1", "99"));
        MissionLogic.Finish(state, Line("dreams"));
        Assert.Equal(99, Mission(state, "^WATERSTORY1").GetInt("Progress"));
    }

    [Fact]
    public void Finish_WithoutRowToCopy_ChangesNothing()
    {
        var state = State(Row("^WATERSTORY1", "3"));
        string before = state.ToString();
        Assert.Equal(0, MissionLogic.Finish(state, Line("dreams")));
        Assert.Equal(before, state.ToString());
    }

    [Fact]
    public void PurpleSystems_OpenOnlyAfterRequiredLines()
    {
        var state = State(Row("^OTHER"));
        Assert.Equal(0, MissionLogic.Finish(state, Line("ism")));
        Assert.False(state.GetBool("HasDiscoveredPurpleSystems"));

        foreach (string id in new[] { "artemis", "atlas", "twr", "ism" })
            Assert.True(MissionLogic.Finish(state, Line(id)) > 0, id);

        Assert.True(state.GetBool("HasDiscoveredPurpleSystems"));
        Assert.Equal("^HDRIVEBOOST4", state.GetArray("KnownTech")!.GetString(0));
    }

    [Fact]
    public void UnknownStorage_IsLeftAlone()
    {
        foreach (var rows in new[]
                 {
                     new[] { Row("^OTHER"), Row("^WATERSTORY1", "2", seed: 5) },
                     [Row("^OTHER"), Row("^WATERSTORY1", "2"), Row("^WATERSTORY1", "3")],
                     [Row("^OTHER"), Row("^WATERSTORY1", "1.5")],
                 })
        {
            var state = State(rows);
            string before = state.ToString();
            Assert.True(MissionLogic.IsLocked(state, Line("dreams")));
            Assert.Equal(0, MissionLogic.Finish(state, Line("dreams")));
            Assert.Equal(0, MissionLogic.Reset(state, Line("dreams")));
            Assert.Equal(before, state.ToString());
        }
    }

    [Fact]
    public void Reset_MakesLineNotStarted_ButKeepsRetiredMissions()
    {
        var state = State(Row("^WATERSTORY1", "11", data: 4), Row("^WATERSTORY2", "2147483647"), Row("^OTHER", "5"));
        Assert.Equal(1, MissionLogic.Reset(state, Line("dreams")));
        Assert.Equal(-1, Mission(state, "^WATERSTORY1").GetInt("Progress"));
        Assert.Equal(0, Mission(state, "^WATERSTORY1").GetInt("Data"));
        Assert.Equal(int.MaxValue, Mission(state, "^WATERSTORY2").GetInt("Progress"));
        Assert.Equal(5, Mission(state, "^OTHER").GetInt("Progress"));
    }

    private static JsonObject Base(params (string Id, string UserData)[] parts) => JsonObject.Parse(
        "{\"Objects\":[" + string.Join(",", parts.Select(p => "{\"ObjectID\":\"^" + p.Id + "\",\"UserData\":" + p.UserData + "}")) + "]}");

    private static long[] Colours(JsonObject baseObj)
    {
        var parts = baseObj.GetArray("Objects")!;
        return Enumerable.Range(0, parts.Length).Select(i => parts.GetObject(i).GetLong("UserData")).ToArray();
    }

    [Fact]
    public void Repaint_ChangesOnlyColourByte()
    {
        var baseObj = Base(("B_HAB_B", "50331757"), ("B_COK_D", "1546188226560099"));
        Assert.Equal(2, BaseRepaintLogic.Repaint(baseObj, "corvette", null, 103));
        Assert.Equal([(3L << 24) + 103, 1546188226560099 - 99 + 103], Colours(baseObj));
    }

    [Fact]
    public void Repaint_CanTargetOneColour_AndSkipsOtherParts()
    {
        var baseObj = Base(("T_WALL", "42"), ("T_DOOR1", "45"), ("MAINROOM", "0"), ("U_POWERLINE", "0"), ("T_FLOOR", "3"), ("FRE_ROOM_IND", "51"));
        Assert.Equal(1, BaseRepaintLogic.Repaint(baseObj, "timber", 42, 47));
        Assert.Equal([47, 45, 0, 0, 3, 51], Colours(baseObj));
        Assert.Equal(["legacy", "timber"], BaseRepaintLogic.GetGroups(baseObj).Select(g => g.Id));
    }

    [Fact]
    public void Repaint_RefusesColourOfAnotherKind()
    {
        var baseObj = Base(("T_WALL", "42"));
        Assert.Equal(0, BaseRepaintLogic.Repaint(baseObj, "timber", null, 99));
        Assert.Equal([42], Colours(baseObj));
    }
}
