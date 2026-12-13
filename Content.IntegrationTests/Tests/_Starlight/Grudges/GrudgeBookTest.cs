#nullable enable
using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Client._Starlight.Grudges;
using Content.Client.StatusIcon;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Starlight.Grudges;
using Content.Server.Mind;
using Content.Server.Verbs;
using Content.Shared._Starlight.Grudges;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Content.Shared.Stunnable;
using NUnit.Framework;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Starlight.Grudges;

public sealed class GrudgeBookTest : InteractionTest
{
    protected override string PlayerPrototype => "MobDwarf";

    [Test]
    public async Task GrudgesFollowTheCharacterAndAreSharedByDwarvenViewers()
    {
        var initialBody = await SpawnTarget("MobHuman");
        var replacementBody = await Spawn("MobHuman");
        var secondDwarf = await Spawn("MobDwarf", PlayerCoords);
        var neoDwarf = await Spawn("MobNeoDwarf", PlayerCoords);
        var longName = new string('W', 32);
        EntityUid mind = default;

        await Server.WaitPost(() =>
        {
            var minds = SEntMan.System<MindSystem>();
            mind = minds.CreateMind(null, "Grudge target");
            SEntMan.System<MetaDataSystem>().SetEntityName(ToServer(initialBody), longName);
            var target = ToServer(initialBody);
            minds.TransferTo(mind, target);
            Transform.SetCoordinates(target, SEntMan.GetCoordinates(PlayerCoords).Offset(new Vector2(5, 0)));
            Assert.That(SEntMan.System<SharedInteractionSystem>().InRangeAndAccessible(SPlayer, target), Is.False);
        });

        await OpenBook(initialBody, SPlayer, longName, expectNameShrink: true);
        await Server.WaitPost(() => SEntMan.AddComponent<StunnedComponent>(SPlayer));

        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var draft = window.FindControl<LineEdit>("Draft");
            Assert.That(window.FindControl<Label>("Prompt").Visible, Is.False);
            draft.SetText("Grudge 1", invokeEvent: true);
            draft.ForceSubmitText();
        });
        await RunTicks(15);
        await Server.WaitPost(() =>
        {
            Assert.That(SEntMan.HasComponent<GrudgeRecordComponent>(mind), Is.False);
            SEntMan.RemoveComponent<StunnedComponent>(SPlayer);
        });
        await RunSeconds(2.5f);
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var draft = window.FindControl<LineEdit>("Draft");
            Assert.That(draft.Text, Is.EqualTo("Grudge 1"));
            Assert.That(window.FindControl<Button>("Submit").Disabled, Is.False);
            draft.ForceSubmitText();
        });
        await RunTicks(15);
        await AssertBook(initialBody, 1, 1);
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            Assert.That(window.FindControl<LineEdit>("Draft").Text, Is.Empty);
        });

        Button forgive = default!;
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var entries = window.FindControl<BoxContainer>("Entries");
            var row = entries.Children.OfType<BoxContainer>().Single();
            Assert.That(((RichTextLabel) row.GetChild(0)).GetFormattedMessage()!.ToString(), Is.EqualTo("Grudge 1"));
            var byline = (BoxContainer) row.GetChild(1);
            Assert.That(byline.Children.OfType<Label>().Single().Text,
                Does.StartWith(Loc.GetString("grudge-book-author", ("author", "")).Trim()));
            var actions = byline.Children.OfType<Button>().ToArray();
            Assert.That(actions.Select(button => button.Text), Is.EqualTo(new[]
            {
                Loc.GetString("grudge-book-redress"),
                Loc.GetString("grudge-book-forgive"),
            }));
            forgive = actions[1];
        });
        await ClickBookButton(forgive);
        await RunTicks(15);
        await AssertBook(initialBody, 1, 0);
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var entries = window.FindControl<BoxContainer>("Entries");
            var row = entries.Children.OfType<BoxContainer>().Single();
            var heading = row.Children.OfType<BoxContainer>().Single();
            Assert.That(heading.Children.OfType<Button>(), Is.Empty);
            Assert.That(heading.Children.OfType<Label>().Any(label =>
                label.Text == Loc.GetString("grudge-book-forgiven")), Is.True);
            var grudgeText = row.Children.OfType<RichTextLabel>().Single();
            Assert.That(grudgeText.Nodes.Any(node => node.Name == GrudgeStrikeTag.TagName), Is.True);
        });

        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookSubmitMessage("Late note", Guid.NewGuid(), 0), initialBody);
        await Server.WaitPost(() => Assert.That(
            SEntMan.GetComponent<GrudgeRecordComponent>(mind).Entries[0].Redress, Is.Empty));

        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookSubmitMessage("Rewritten grudge", Guid.NewGuid()), initialBody);
        await AssertBook(initialBody, 2, 1);

        const int existingRetributionNotes = 100;
        await Server.WaitPost(() =>
        {
            var minds = SEntMan.System<MindSystem>();
            var record = SEntMan.GetComponent<GrudgeRecordComponent>(mind);
            var separateGrudge = new RecordedGrudge(record.NextEntryId++,
                new NetUserId(Guid.NewGuid()), "Another dwarf", "A separate grudge");
            for (var i = 0; i < existingRetributionNotes; i++)
                separateGrudge.Redress.Add(new GrudgeRedressNote("Another dwarf", "An earlier note."));

            record.Entries.Add(separateGrudge);
            var replacement = ToServer(replacementBody);
            SEntMan.System<MetaDataSystem>().SetEntityName(replacement, "Grudge target");
            minds.TransferTo(mind, replacement);
            Assert.That(SEntMan.HasComponent<GrudgeTargetComponent>(ToServer(initialBody)), Is.False);
            Server.PlayerMan.SetAttachedEntity(ServerSession, ToServer(secondDwarf));
        });
        await RunTicks(15);

        await OpenBook(replacementBody, ToServer(secondDwarf), "Grudge target");
        await AssertBook(replacementBody, 3, 2);
        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookForgiveMessage(2), replacementBody);
        await AssertBook(replacementBody, 3, 2);

        // Any dwarf can record redress on another dwarf's grudge.
        const string savedGrudge = "Unsubmitted grudge";
        Button recordRedress = default!;
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var row = window.FindControl<BoxContainer>("Entries").Children.OfType<BoxContainer>().First();
            recordRedress = row.Children.OfType<BoxContainer>().Single().Children.OfType<Button>().Single();
            Assert.That(recordRedress.Text, Is.EqualTo(Loc.GetString("grudge-book-redress")));
            Assert.That(recordRedress.Disabled, Is.False);
            Assert.That(recordRedress.StyleBoxOverride, Is.TypeOf<StyleBoxFlat>());
            Assert.That(recordRedress.Stylesheet, Is.Null);
            Assert.That(recordRedress.Label.FontColorOverride, Is.Not.Null);
            var draft = window.FindControl<LineEdit>("Draft");
            Assert.That(draft.Stylesheet, Is.Null);
            Assert.That(draft.StyleBoxOverride, Is.TypeOf<StyleBoxFlat>());
            TypeInDraft(draft, savedGrudge);
        });
        await ClickBookButton(recordRedress);
        const string redressText = "Returned the missing wrench.";
        Guid submissionId = default;
        Button submitRedress = default!;
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var draft = window.FindControl<LineEdit>("Draft");
            Assert.That(draft.VisibleInTree, Is.True);
            Assert.That(draft.Text, Is.Empty);
            Assert.That(draft.HasKeyboardFocus(), Is.True);
            submitRedress = window.FindControl<Button>("Submit");
            Assert.That(submitRedress.Text, Is.EqualTo(Loc.GetString("grudge-book-redress")));
            Assert.That(submitRedress.Disabled, Is.True);
            Assert.That(submitRedress.Label.FontColorOverride, Is.EqualTo(Color.FromHex("#FFF6DE")));
            Assert.That(submitRedress.Label.ActualModulateSelf, Is.EqualTo(Color.White));
            var prompt = window.FindControl<Label>("Prompt");
            Assert.That(prompt.Visible, Is.True);
            Assert.That(prompt.Text, Is.EqualTo(Loc.GetString("grudge-book-redress-heading", ("target", "Grudge target"))));
            window.OnSubmitted += message => submissionId = message.SubmissionId;
            TypeInDraft(draft, redressText);
            Assert.That(submitRedress.Disabled, Is.False);
            Assert.That(submitRedress.StyleBoxOverride, Is.TypeOf<StyleBoxFlat>());
            Assert.That(submitRedress.Stylesheet, Is.Null);
            Assert.That(submitRedress.Label.FontColorOverride, Is.EqualTo(recordRedress.Label.FontColorOverride));
        });
        await ClickBookButton(submitRedress);
        await RunTicks(15);
        await AssertBook(replacementBody, 3, 2);
        Assert.That(submissionId, Is.Not.EqualTo(Guid.Empty));
        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookSubmitMessage(redressText, submissionId, 2), replacementBody);
        await Server.WaitPost(() =>
        {
            var notes = SEntMan.GetComponent<GrudgeRecordComponent>(mind).Entries[2].Redress;
            Assert.That(notes, Has.Count.EqualTo(existingRetributionNotes + 1));
            Assert.That(notes[^1].Text, Is.EqualTo(redressText));
        });
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            Assert.That(window.FindControl<LineEdit>("Draft").Text, Is.Empty);
            var row = window.FindControl<BoxContainer>("Entries").Children.OfType<BoxContainer>().First();
            Assert.That(row.Children.OfType<RichTextLabel>().Any(label => label.GetMessage()!.Contains(redressText)), Is.True);
            var scroll = window.FindControl<ScrollContainer>("GrudgeScroll");
            Assert.That(scroll.Children.OfType<VScrollBar>().Single().Visible, Is.True);
            scroll.VScroll = 32;
            Assert.That(scroll.VScroll, Is.GreaterThan(0));
            scroll.VScroll = 0;
        });

        Button back = default!;
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            back = window.FindControl<Button>("Back");
        });
        await ClickBookButton(back);
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            Assert.That(window.FindControl<LineEdit>("Draft").Text, Is.EqualTo(savedGrudge));
        });

        // The same player can forgive their own grudge after swapping dwarf bodies.
        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookForgiveMessage(1), replacementBody);
        await AssertBook(replacementBody, 3, 1);

        const int additionalGrudges = 100;
        await CloseBui(GrudgeBookUiKey.Key, replacementBody);
        await Server.WaitPost(() =>
        {
            var record = SEntMan.GetComponent<GrudgeRecordComponent>(mind);
            for (var i = 0; i < additionalGrudges; i++)
            {
                record.Entries.Add(new RecordedGrudge(record.NextEntryId++,
                    new NetUserId(System.Guid.NewGuid()), "Another dwarf", "Another active grudge"));
            }
        });

        await OpenBook(replacementBody, ToServer(secondDwarf), "Grudge target");
        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookSubmitMessage("Another grudge after forgiveness", Guid.NewGuid()), replacementBody);
        await AssertBook(replacementBody, 4 + additionalGrudges, 2 + additionalGrudges);
        var secondSubmissionId = Guid.Empty;
        const string secondGrudge = "A second active grudge";
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var draft = window.FindControl<LineEdit>("Draft");
            draft.SetText(secondGrudge, invokeEvent: true);
            Assert.That(window.FindControl<Button>("Submit").Disabled, Is.False);
            window.OnSubmitted += message => secondSubmissionId = message.SubmissionId;
            draft.ForceSubmitText();
        });
        await RunTicks(15);
        await AssertBook(replacementBody, 5 + additionalGrudges, 3 + additionalGrudges);
        Assert.That(secondSubmissionId, Is.Not.EqualTo(Guid.Empty));
        await SendBui(GrudgeBookUiKey.Key, new GrudgeBookSubmitMessage(secondGrudge, secondSubmissionId), replacementBody);
        await AssertBook(replacementBody, 5 + additionalGrudges, 3 + additionalGrudges);
        await Server.WaitPost(() =>
        {
            var entries = SEntMan.GetComponent<GrudgeRecordComponent>(mind).Entries;
            Assert.That(entries.Count(entry => entry.AuthorId == ServerSession.UserId && !entry.Forgiven), Is.EqualTo(2));
            Assert.That(entries[0].Id, Is.Zero);
            Assert.That(entries[0].Forgiven, Is.True);
        });

        await Server.WaitPost(() =>
        {
            var viewer = ToServer(neoDwarf);
            Server.PlayerMan.SetAttachedEntity(ServerSession, viewer);
            var verbs = SEntMan.System<VerbSystem>().GetLocalVerbs(ToServer(replacementBody), viewer, typeof(InteractionVerb));
            Assert.That(verbs.Any(verb => verb.Text == Loc.GetString("grudge-book-view")), Is.False);
            Assert.That(SUiSys.TryOpenUi(ToServer(replacementBody), GrudgeBookUiKey.Key, viewer), Is.False);
        });
        await RunTicks(15);

        await Client.WaitPost(() =>
        {
            var target = ToClient(replacementBody);
            Assert.That(CUiSys.TryGetOpenUi(target, GrudgeBookUiKey.Key, out _), Is.False);
            Assert.That(CEntMan.System<StatusIconSystem>().GetStatusIcons(target)
                .Any(icon => icon.Icon is SpriteSpecifier.Rsi sprite && sprite.RsiPath.Filename == "grudge_icons.rsi"), Is.False);
        });
    }

    private void TypeInDraft(LineEdit draft, string text)
    {
        Assert.That(UiMan.MouseGetControl(CenterOf(draft)), Is.SameAs(draft));
        Assert.That(draft.KeyboardFocusOnClick, Is.True);
        draft.GrabKeyboardFocus();
        Assert.That(draft.HasKeyboardFocus(), Is.True);
        draft.InsertAtCursor(text);
        Assert.That(draft.Text, Is.EqualTo(text));
    }

    private async Task ClickBookButton(Button button)
    {
        await Client.WaitPost(() =>
            Assert.That(UiMan.MouseGetControl(CenterOf(button)), Is.SameAs(button)));
        await ClickControl(button);
    }

    private static ScreenCoordinates CenterOf(Control control)
        => new(control.GlobalPixelPosition + control.PixelSize / 2, control.Window?.Id ?? default);

    private async Task OpenBook(NetEntity target, EntityUid viewer, string targetName, bool expectNameShrink = false)
    {
        await Server.WaitPost(() =>
        {
            var verbs = SEntMan.System<VerbSystem>().GetLocalVerbs(ToServer(target), viewer, typeof(InteractionVerb));
            var verb = verbs.Single(verb => verb.Text == Loc.GetString("grudge-book-view"));
            Assert.That(verb.Disabled, Is.False);
            verb.Act!();
        });
        await RunTicks(15);

        await Client.WaitPost(() =>
        {
            Assert.That(CUiSys.TryGetOpenUi(ToClient(target), GrudgeBookUiKey.Key, out _), Is.True);
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            var art = window.FindControl<TextureRect>("BookArt");
            var rules = window.FindControl<BoxContainer>("RulesPage");
            var grudges = window.FindControl<BoxContainer>("GrudgesPage");
            Assert.That(art.Texture, Is.Not.Null);
            Assert.That(rules.Size.X, Is.GreaterThan(0));
            Assert.That(rules.Position.X + rules.Size.X, Is.LessThan(grudges.Position.X));
            Assert.That(grudges.Position.X + grudges.Size.X, Is.LessThanOrEqualTo(art.Size.X));
            Assert.That(rules.Children.OfType<Label>().Single().Text, Is.EqualTo(Loc.GetString("grudge-book-rules-heading")));
            Assert.That(window.FindControl<BoxContainer>("Rules").ChildCount, Is.EqualTo(3));

            var heading = window.FindControl<Label>("TargetHeading");
            var name = window.FindControl<RichTextLabel>("TargetName");
            Assert.That(heading.Text, Is.EqualTo(Loc.GetString("grudge-book-target-heading")));
            Assert.That(name.GetFormattedMessage()!.ToString(), Is.EqualTo(targetName));
            Assert.That(name.Position.Y, Is.GreaterThanOrEqualTo(heading.Position.Y + heading.Size.Y));
            Assert.That(name.DesiredSize.X, Is.LessThanOrEqualTo(name.Size.X + 1));
            Assert.That(name.TryGetStyleProperty<VectorFont>(Label.StylePropertyFont, out var font), Is.True);
            Assert.That(font!.Size, expectNameShrink ? Is.LessThan(20) : Is.EqualTo(20));
            Assert.That(name.PixelSize.Y, Is.GreaterThanOrEqualTo(font.GetHeight(name.UIScale)));
        });
    }

    private async Task AssertBook(NetEntity target, int count, int active)
    {
        await Client.WaitPost(() =>
        {
            var window = UiMan.WindowRoot.Children.OfType<GrudgeBookWindow>().Single();
            Assert.That(window.FindControl<BoxContainer>("Entries").ChildCount, Is.EqualTo(count));
            var icon = CEntMan.GetComponent<GrudgeTargetComponent>(ToClient(target));
            Assert.That(icon.Tier, Is.EqualTo(System.Math.Min(active, GrudgeBookLimits.IconTiers)));
        });
    }
}
