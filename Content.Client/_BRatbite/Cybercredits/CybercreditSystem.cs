using Content.Shared._BRatbite.Cybercredits;
using Content.Shared.GameTicking;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Client._BRatbite.Cybercredits;

public sealed partial class CybercreditSystem : EntitySystem
{
    [Dependency] private readonly IPlayerManager _player = default!;

    public int Available { get; private set; }
    public int CapLeft { get; private set; }
    public int BringIn { get; private set; }

    public int MaxBringIn => Math.Max(0, Math.Min(Available, CapLeft));

    public event Action? Updated;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<CybercreditBalanceUpdateEvent>(OnBalanceUpdate);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.InGame)
            RaiseNetworkEvent(new CybercreditBalanceRequestEvent());
    }

    private void OnBalanceUpdate(CybercreditBalanceUpdateEvent ev)
    {
        Available = ev.Available;
        CapLeft = ev.CapLeft;

        if (BringIn > MaxBringIn)
            SetBringIn(MaxBringIn);
        else
            Updated?.Invoke();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        BringIn = 0;
        Updated?.Invoke();
    }

    public void SetBringIn(int amount)
    {
        BringIn = Math.Clamp(amount, 0, MaxBringIn);
        RaiseNetworkEvent(new CybercreditSetBringInEvent(BringIn));
        Updated?.Invoke();
    }
}
