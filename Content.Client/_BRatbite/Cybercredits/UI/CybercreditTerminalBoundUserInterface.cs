using Content.Shared._BRatbite.Cybercredits;
using Robust.Client.UserInterface;

namespace Content.Client._BRatbite.Cybercredits.UI;

public sealed class CybercreditTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CybercreditTerminalWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CybercreditTerminalWindow>();
        _window.OnWithdraw += amount => SendMessage(new CybercreditWithdrawMessage(amount));
    }
}
