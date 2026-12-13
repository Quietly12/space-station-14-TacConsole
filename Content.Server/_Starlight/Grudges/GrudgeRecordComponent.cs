using Content.Shared._Starlight.Grudges;
using Robust.Shared.Network;

namespace Content.Server._Starlight.Grudges;

/// <summary>
/// Round-local entries stored on a character's mind so they follow body transfers.
/// </summary>
[RegisterComponent]
public sealed partial class GrudgeRecordComponent : Component
{
    public readonly List<RecordedGrudge> Entries = new();
    public readonly Dictionary<NetUserId, Guid> LastSubmissions = new();
    public int NextEntryId;
}

public sealed record RecordedGrudge(int Id, NetUserId AuthorId, string Author, string Text, bool Forgiven = false)
{
    public readonly List<GrudgeRedressNote> Redress = new();
}
