using System.IO.Compression;
using System.Text;
using NMSE.Models;

namespace NMSE.Core;

/// <summary>Compressed checkpoints for a single open save. Account files have their own lifetime.</summary>
internal sealed class SessionHistory
{
    private sealed record Entry(string Title, byte[] Bytes);
    private readonly List<Entry> _entries = [];
    private JsonObject? _owner;
    internal int Index { get; private set; } = -1;
    internal int Count => _entries.Count;
    internal string Title(int index) => _entries[index].Title;
    internal bool Owns(JsonObject save) => ReferenceEquals(save, _owner);

    internal void Start(JsonObject save, string title)
    {
        _entries.Clear();
        Index = -1;
        _owner = save;
        Record(save, title);
    }

    internal void Record(JsonObject save, string title)
    {
        if (!Owns(save)) return;
        using var buffer = new MemoryStream();
        using (var stream = new DeflateStream(buffer, CompressionLevel.Fastest, true))
            stream.Write(Encoding.UTF8.GetBytes(JsonParser.Serialize(save, false, skipReverseMapping: true)));
        var bytes = buffer.ToArray();
        if (Index >= 0 && bytes.AsSpan().SequenceEqual(_entries[Index].Bytes)) return;
        _entries.RemoveRange(Index + 1, Count - Index - 1);
        _entries.Add(new($"{DateTime.Now:HH:mm:ss}   {title}", bytes));
        while (Count > 2 && (Count > 31 || _entries.Sum(e => (long)e.Bytes.Length) > 96 * 1024 * 1024))
            _entries.RemoveAt(0);
        Index = Count - 1;
    }

    internal JsonObject Read(int index)
    {
        using var stream = new DeflateStream(new MemoryStream(_entries[index].Bytes), CompressionMode.Decompress);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return (JsonObject)JsonParser.ParseValue(reader.ReadToEnd())!;
    }

    internal void Restore(JsonObject save, int index)
    {
        if (!Owns(save) || index < 0 || index >= Count || index == Index) return;
        var state = Read(index);
        // Keep the original root, mapping and registered context transforms.
        save.Clear();
        foreach (var key in state.Names()) save.Set(key, state.Get(key));
        Index = index;
    }
}
