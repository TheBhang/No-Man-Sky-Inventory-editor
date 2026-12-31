using NMSE.Models;

namespace NMSE.Core;

/// <summary>A base teleport destination that no longer matches a base in the save.</summary>
/// <param name="Endpoint">The entry in <c>TeleportEndpoints</c>.</param>
/// <param name="Name">Name shown in the teleporter list.</param>
/// <param name="PortalCode">Portal code of the destination.</param>
internal sealed record LeftoverTeleport(JsonObject Endpoint, string Name, string PortalCode);

/// <summary>
/// Finds teleport destinations left behind by deleted bases. The save does not say whose base a
/// destination belongs to, so another player's base looks the same: callers must let the user choose.
/// </summary>
internal static class BaseTeleportLogic
{
    /// <summary>Returns base destinations whose address and name match no base in the save.</summary>
    internal static List<LeftoverTeleport> FindLeftover(JsonObject playerState)
    {
        var result = new List<LeftoverTeleport>();
        var endpoints = playerState.GetArray("TeleportEndpoints");
        var bases = playerState.GetArray("PersistentPlayerBases");
        if (endpoints == null || bases == null) return result;

        var addresses = new HashSet<ulong>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < bases.Length; i++)
        {
            if (bases.Get(i) is not JsonObject baseObj) continue;
            // An address that cannot be read could belong to any destination: offer nothing.
            if (!SpaceStationLogic.TryGetPackedData(baseObj, "GalacticAddress", out ulong address, out _))
                return result;
            addresses.Add(address);
            if (baseObj.GetString("Name") is { Length: > 0 } name) names.Add(name);
        }

        for (int i = 0; i < endpoints.Length; i++)
        {
            if (endpoints.Get(i) is not JsonObject endpoint) continue;
            if (endpoint.Get("TeleporterType") as string != "Base") continue;
            if (!TryPackAddress(endpoint.GetObject("UniverseAddress"), out ulong address)) continue;

            string name = endpoint.GetString("Name") ?? "";
            if (addresses.Contains(address) || names.Contains(name)) continue;
            result.Add(new LeftoverTeleport(endpoint, name, SpaceStationLogic.AddressToPortalCode(address)));
        }
        return result;
    }

    /// <summary>Removes exactly the given entries and returns how many were removed.</summary>
    internal static int Remove(JsonObject playerState, IReadOnlyCollection<LeftoverTeleport> teleports)
    {
        var endpoints = playerState.GetArray("TeleportEndpoints");
        if (endpoints == null) return 0;

        int removed = 0;
        for (int i = endpoints.Length - 1; i >= 0; i--)
        {
            object? entry = endpoints.Get(i);
            if (!teleports.Any(t => ReferenceEquals(t.Endpoint, entry))) continue;
            endpoints.RemoveAt(i);
            removed++;
        }
        return removed;
    }

    /// <summary>Packs an expanded universe address into the form used by bases.</summary>
    internal static bool TryPackAddress(JsonObject? universeAddress, out ulong packed)
    {
        packed = 0;
        var address = universeAddress?.GetObject("GalacticAddress");
        if (universeAddress == null || address == null) return false;

        string[] keys = ["VoxelX", "VoxelY", "VoxelZ", "SolarSystemIndex", "PlanetIndex"];
        if (!universeAddress.Contains("RealityIndex") || keys.Any(key => !address.Contains(key))) return false;

        packed = ((ulong)(address.GetInt("PlanetIndex") & 0xF) << 52)
            | ((ulong)(address.GetInt("SolarSystemIndex") & 0xFFF) << 40)
            | ((ulong)(universeAddress.GetInt("RealityIndex") & 0xFF) << 32)
            | ((ulong)(address.GetInt("VoxelY") & 0xFF) << 24)
            | ((ulong)(address.GetInt("VoxelZ") & 0xFFF) << 12)
            | (uint)(address.GetInt("VoxelX") & 0xFFF);
        return true;
    }
}
