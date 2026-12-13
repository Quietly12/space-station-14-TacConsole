using System.Linq;
using Content.Shared._Starlight.Grudges;
using Content.Shared.ActionBlocker;
using Content.Shared.Ghost;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._Starlight.Grudges;

public sealed partial class GrudgeBookSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const GrudgeBookUiKey UiKey = GrudgeBookUiKey.Key;
    private const string ClientUi = "GrudgeBookBoundUserInterface";

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<GrudgeTargetComponent>(UiKey, subs =>
        {
            subs.Event<GrudgeBookRequestMessage>(OnRequest);
            subs.Event<GrudgeBookSubmitMessage>(OnSubmit);
            subs.Event<GrudgeBookForgiveMessage>(OnForgive);
        });
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<MindContainerComponent> target, ref GetVerbsEvent<InteractionVerb> args)
    {
        var user = args.User;
        if (!CanRead(user, target) || !TryGetTargetMind(target, out _))
        {
            return;
        }

        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("grudge-book-view"),
            Act = () => OpenBook(target, user),
        });
    }

    private void OpenBook(EntityUid target, EntityUid user)
    {
        if (!CanRead(user, target) || !TryGetTargetMind(target, out _))
            return;

        EnsureComp<GrudgeTargetComponent>(target);
        if (!_ui.HasUi(target, UiKey))
            _ui.SetUi(target, UiKey, new InterfaceData(ClientUi, interactionRange: 0f));

        _ui.TryOpenUi(target, UiKey, user);
    }

    [SubscribeLocalEvent]
    private void OnUiMessageAttempt(ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey is GrudgeBookUiKey && args.Message is OpenBoundInterfaceMessage &&
            (!CanRead(args.Actor, args.Target) || !TryGetTargetMind(args.Target, out _) ||
             !HasComp<GrudgeTargetComponent>(args.Target)))
        {
            args.Cancel();
        }
    }

    private void OnRequest(EntityUid target, GrudgeTargetComponent component, GrudgeBookRequestMessage args)
    {
        if (!TryAccessBook(args.Actor, target, out var mindId, out _))
            return;

        TryComp<GrudgeRecordComponent>(mindId, out var record);
        SendEntries(target, args.Actor, record);
    }

    private void OnSubmit(EntityUid target, GrudgeTargetComponent component, GrudgeBookSubmitMessage args)
    {
        if (!TryAccessBook(args.Actor, target, out var mindId, out var authorId))
            return;

        if (args.Text is not { Length: > 0 and <= GrudgeBookLimits.MaxEntryLength } text ||
            string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        TryComp<GrudgeRecordComponent>(mindId, out var record);
        if (record != null && record.LastSubmissions.TryGetValue(authorId, out var accepted) && accepted == args.SubmissionId)
        {
            SendEntries(target, args.Actor, record, accepted);
            return;
        }

        var authorName = Identity.Name(args.Actor, EntityManager);
        if (args.AmendsEntryId is { } entryId)
        {
            var entry = record?.Entries.Find(entry => entry.Id == entryId && !entry.Forgiven);
            if (record == null || entry == null)
            {
                SendEntries(target, args.Actor, record);
                return;
            }

            entry.Redress.Add(new GrudgeRedressNote(authorName, text.Trim()));
        }
        else
        {
            record ??= EnsureComp<GrudgeRecordComponent>(mindId);
            record.Entries.Add(new RecordedGrudge(record.NextEntryId++, authorId, authorName, text.Trim()));
            UpdateIcon(target, record.Entries.Count(entry => !entry.Forgiven));
        }

        record.LastSubmissions[authorId] = args.SubmissionId;
        RefreshBook(target, record, args.Actor, args.SubmissionId);
    }

    private void OnForgive(EntityUid target, GrudgeTargetComponent component, GrudgeBookForgiveMessage args)
    {
        if (!TryAccessBook(args.Actor, target, out var mindId, out var authorId) ||
            !TryComp<GrudgeRecordComponent>(mindId, out var record))
        {
            return;
        }

        var index = record.Entries.FindIndex(entry =>
            entry.Id == args.EntryId && entry.AuthorId == authorId && !entry.Forgiven);
        if (index < 0)
            return;

        record.Entries[index] = record.Entries[index] with { Forgiven = true };
        UpdateIcon(target, record.Entries.Count(entry => !entry.Forgiven));
        RefreshBook(target, record);
    }

    private bool TryAccessBook(EntityUid user, EntityUid target, out EntityUid mindId, out NetUserId authorId)
    {
        if (TryGetTargetMind(target, out mindId) && CanRead(user, target) &&
            TryComp<ActorComponent>(user, out var actor))
        {
            authorId = actor.PlayerSession.UserId;
            return true;
        }

        _ui.CloseUi(target, UiKey, user);
        authorId = default;
        return false;
    }

    private void RefreshBook(EntityUid target, GrudgeRecordComponent record,
        EntityUid? submittedBy = null, Guid? acceptedSubmission = null)
    {
        foreach (var viewer in _ui.GetActors(target, UiKey).ToArray())
        {
            if (CanRead(viewer, target))
                SendEntries(target, viewer, record, viewer == submittedBy ? acceptedSubmission : null);
            else
                _ui.CloseUi(target, UiKey, viewer);
        }
    }

    private void SendEntries(EntityUid target, EntityUid viewer, GrudgeRecordComponent? record, Guid? acceptedSubmission = null)
    {
        // Expose each viewer's permissions without sending author account IDs.
        if (!TryComp<ActorComponent>(viewer, out var actor))
            return;

        var viewerId = actor.PlayerSession.UserId;
        var entries = record?.Entries.Select(entry => new GrudgeEntry(
            entry.Id, entry.Author, entry.Text, entry.Forgiven,
            !entry.Forgiven && entry.AuthorId == viewerId, entry.Redress.ToArray())).ToArray() ?? [];
        var targetName = Identity.Name(target, EntityManager, viewer);
        var message = new GrudgeBookEntriesMessage(targetName, entries, acceptedSubmission);
        _ui.ServerSendUiMessage(target, UiKey, message, viewer);
    }

    private bool CanUseBook(EntityUid user, EntityUid target)
    {
        return user != target && HasComp<GrudgeBookComponent>(user) && HasComp<ActorComponent>(user);
    }

    private bool CanRead(EntityUid user, EntityUid target)
    {
        return CanUseBook(user, target) &&
            _actionBlocker.CanInteract(user, target) &&
            _interaction.InRangeAndAccessible(user, target, range: 0f);
    }

    private bool TryGetTargetMind(EntityUid target, out EntityUid mindId)
    {
        return _mind.TryGetMind(target, out mindId, out var mind) &&
            mind.OwnedEntity == target &&
            !HasComp<GhostComponent>(target);
    }

    [SubscribeLocalEvent]
    private void OnMindAdded(Entity<GrudgeRecordComponent> mind, ref MindGotAddedEvent args)
    {
        if (!HasComp<GhostComponent>(args.Container))
            UpdateIcon(args.Container, mind.Comp.Entries.Count(entry => !entry.Forgiven));
    }

    [SubscribeLocalEvent]
    private void OnMindRemoved(Entity<GrudgeTargetComponent> target, ref MindRemovedMessage args)
    {
        _ui.CloseUi(target.Owner, UiKey);
        RemComp<GrudgeTargetComponent>(target);
    }

    private void UpdateIcon(EntityUid target, int count)
    {
        EnsureComp<StatusIconComponent>(target);
        var icon = EnsureComp<GrudgeTargetComponent>(target);
        var tier = Math.Min(count, GrudgeBookLimits.IconTiers);
        if (icon.Tier == tier)
            return;

        icon.Tier = tier;
        Dirty(target, icon);
    }

    [SubscribeLocalEvent]
    private void OnIconStateAttempt(Entity<GrudgeTargetComponent> target, ref ComponentGetStateAttemptEvent args)
    {
        args.Cancelled = !HasComp<GrudgeBookComponent>(args.Player?.AttachedEntity);
    }

    [SubscribeLocalEvent]
    private void OnDwarfAttached(Entity<GrudgeBookComponent> dwarf, ref PlayerAttachedEvent args)
    {
        // An existing PVS entity might have omitted its icon state before the viewer became a dwarf.
        var icons = AllEntityQuery<GrudgeTargetComponent>();
        while (icons.MoveNext(out var target, out var icon))
            Dirty(target, icon);
    }
}
