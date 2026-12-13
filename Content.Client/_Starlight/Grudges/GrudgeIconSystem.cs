using Content.Shared._Starlight.Grudges;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.Player;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.Grudges;

public sealed partial class GrudgeIconSystem : EntitySystem
{
    [Dependency] private IPlayerManager _players = default!;

    private static readonly ResPath IconSheet = new("/Textures/_Starlight/Interface/Misc/grudge_icons.rsi");
    private static readonly StatusIconData[] Icons =
    [
        CreateIcon("gold"),
        CreateIcon("orange-red"),
        CreateIcon("deep-red"),
        CreateIcon("dark-crimson"),
        CreateIcon("very-dark-red"),
    ];

    [SubscribeLocalEvent]
    private void OnGetIcons(Entity<GrudgeTargetComponent> target, ref GetStatusIconsEvent args)
    {
        var index = target.Comp.Tier - 1;
        if (index < 0 || index >= Icons.Length || !HasComp<GrudgeBookComponent>(_players.LocalEntity))
            return;

        args.StatusIcons.Add(Icons[index]);
    }

    private static StatusIconData CreateIcon(string state)
    {
        return new StatusIconData
        {
            Icon = new SpriteSpecifier.Rsi(IconSheet, state),
            VisibleToGhosts = false,
        };
    }
}
