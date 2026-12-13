using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Grudges;

/// <summary>
/// Grants access to the shared Book of Grudges and its status icons.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GrudgeBookComponent : Component;

/// <summary>
/// Tracks a character with a grudge UI and replicates their display tier to dwarves.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GrudgeTargetComponent : Component
{
    public override bool SessionSpecific => true;

    [AutoNetworkedField]
    public int Tier;
}
