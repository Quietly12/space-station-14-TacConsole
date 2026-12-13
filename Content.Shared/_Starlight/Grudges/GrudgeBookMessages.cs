using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Grudges;

public static class GrudgeBookLimits
{
    public const int MaxEntryLength = 256;
    public const int IconTiers = 5;
}

[Serializable, NetSerializable]
public enum GrudgeBookUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed record GrudgeRedressNote(string Author, string Text);

[Serializable, NetSerializable]
public sealed record GrudgeEntry(int Id, string Author, string Text, bool Forgiven, bool CanForgive, GrudgeRedressNote[] Redress);

[Serializable, NetSerializable]
public sealed class GrudgeBookRequestMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class GrudgeBookSubmitMessage(string text, Guid submissionId, int? amendsEntryId = null) : BoundUserInterfaceMessage
{
    public readonly string Text = text;
    public readonly Guid SubmissionId = submissionId;
    public readonly int? AmendsEntryId = amendsEntryId;
}

[Serializable, NetSerializable]
public sealed class GrudgeBookForgiveMessage(int entryId) : BoundUserInterfaceMessage
{
    public readonly int EntryId = entryId;
}

[Serializable, NetSerializable]
public sealed class GrudgeBookEntriesMessage(string targetName, GrudgeEntry[] entries, Guid? acceptedSubmission = null)
    : BoundUserInterfaceMessage
{
    public readonly string TargetName = targetName;
    public readonly GrudgeEntry[] Entries = entries;
    public readonly Guid? AcceptedSubmission = acceptedSubmission;
}
