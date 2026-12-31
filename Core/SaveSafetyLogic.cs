using System.Diagnostics;
using System.Globalization;
using NMSE.Models;

namespace NMSE.Core;

/// <summary>One difference between the save on disk and the save about to be written.</summary>
/// <param name="Path">Readable path of the changed value.</param>
/// <param name="Before">Value on disk, or empty when the value is new.</param>
/// <param name="After">Value to be written, or empty when the value is removed.</param>
internal sealed record SaveChange(string Path, string Before, string After);

/// <summary>Checks that run around a save: is the game running, and what is about to change.</summary>
internal static class SaveSafetyLogic
{
    /// <summary>Process name of the game on Windows (Steam, GOG and Xbox / Game Pass).</summary>
    internal const string GameProcessName = "NMS";

    private const int MaxValueLength = 80;

    /// <summary>Returns true while No Man's Sky is running.</summary>
    internal static bool IsGameRunning()
    {
        var processes = Process.GetProcessesByName(GameProcessName);
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    /// <summary>
    /// Compares two saves. At most <paramref name="limit"/> differences are returned, while
    /// <paramref name="total"/> always holds the full count.
    /// </summary>
    internal static List<SaveChange> Compare(JsonObject before, JsonObject after, int limit, out int total)
    {
        var changes = new List<SaveChange>();
        total = 0;
        CompareObjects("", before, after, changes, limit, ref total);
        return changes;
    }

    private static void CompareObjects(string path, JsonObject before, JsonObject after,
        List<SaveChange> changes, int limit, ref int total)
    {
        foreach (string name in before.Names())
        {
            string child = path.Length == 0 ? name : path + "." + name;
            if (after.Contains(name))
                CompareValues(child, before.Get(name), after.Get(name), changes, limit, ref total);
            else
                Report(child, Describe(before.Get(name)), "", changes, limit, ref total);
        }

        foreach (string name in after.Names())
        {
            if (before.Contains(name)) continue;
            Report(path.Length == 0 ? name : path + "." + name, "", Describe(after.Get(name)), changes, limit, ref total);
        }
    }

    private static void CompareValues(string path, object? before, object? after,
        List<SaveChange> changes, int limit, ref int total)
    {
        if (before is JsonObject beforeObject && after is JsonObject afterObject)
        {
            CompareObjects(path, beforeObject, afterObject, changes, limit, ref total);
            return;
        }

        if (before is JsonArray beforeArray && after is JsonArray afterArray)
        {
            // Index-by-index comparison of lists of different length would report every
            // shifted entry, so a changed length is reported once.
            if (beforeArray.Length != afterArray.Length)
            {
                Report(path, Describe(beforeArray), Describe(afterArray), changes, limit, ref total);
                return;
            }

            for (int i = 0; i < beforeArray.Length; i++)
            {
                CompareValues(path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]",
                    beforeArray.Get(i), afterArray.Get(i), changes, limit, ref total);
            }
            return;
        }

        if (!ScalarEquals(before, after))
            Report(path, Describe(before), Describe(after), changes, limit, ref total);
    }

    private static bool ScalarEquals(object? before, object? after)
    {
        if (Equals(before, after)) return true;
        if (before == null || after == null) return false;
        if (before is JsonObject or JsonArray || after is JsonObject or JsonArray) return false;

        // The same number may be held as raw text on one side and as a double on the other.
        if (before is RawDouble or double or float || after is RawDouble or double or float)
        {
            string left = Serialize(before), right = Serialize(after);
            return left == right
                || (double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out double a)
                    && double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out double b)
                    && a.Equals(b));
        }

        return Serialize(before) == Serialize(after);
    }

    /// <summary>Writes a scalar exactly as the save serializer does.</summary>
    private static string Serialize(object? value)
    {
        var wrapper = new JsonArray();
        wrapper.Add(value);
        string text = wrapper.ToString();
        return text.Length >= 2 ? text[1..^1] : text;
    }

    private static string Describe(object? value)
    {
        string text = value switch
        {
            JsonArray array => "[" + array.Length.ToString(CultureInfo.InvariantCulture) + "]",
            JsonObject => "{…}",
            _ => Serialize(value)
        };
        return text.Length <= MaxValueLength ? text : text[..MaxValueLength] + "…";
    }

    private static void Report(string path, string before, string after,
        List<SaveChange> changes, int limit, ref int total)
    {
        total++;
        if (changes.Count < limit) changes.Add(new SaveChange(path, before, after));
    }
}
