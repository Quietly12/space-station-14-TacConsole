using Content.Shared._Starlight.Grudges;
using Robust.Client.UserInterface;

namespace Content.Client._Starlight.Grudges;

public sealed class GrudgeBookBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GrudgeBookWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GrudgeBookWindow>();
        _window.OnSubmitted += message => SendMessage(message);
        _window.OnForgiven += id => SendMessage(new GrudgeBookForgiveMessage(id));
        SendMessage(new GrudgeBookRequestMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (message is GrudgeBookEntriesMessage entries)
            _window?.UpdateEntries(entries);
    }
}
