using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Server.Stack;
using Content.Shared._BRatbite.CCVar;
using Content.Shared._BRatbite.Cybercredits;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Stacks;
using Content.Shared.Storage.EntitySystems;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._BRatbite.Cybercredits;

public sealed class CybercreditSystem : EntitySystem
{
    [Dependency] private readonly IServerDbManager _db = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly StackSystem _stack = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedStorageSystem _storage = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly PowerReceiverSystem _power = default!;

    public static readonly ProtoId<StackPrototype> CybercreditStack = "Cybercredit";

    private sealed class Ledger
    {
        public int BroughtIn;
        public int Deposited;
        public bool Spawned;
        public string UserName = string.Empty;
        public string? CharacterName;
    }

    private sealed record SummaryEntry(string UserName, string? CharacterName, int BroughtIn, int Deposited, int Credited, int Net);

    private readonly Dictionary<NetUserId, int> _balances = new();
    private readonly Dictionary<NetUserId, int> _bringIn = new();
    private readonly Dictionary<NetUserId, Ledger> _ledgers = new();
    private List<SummaryEntry>? _summary;

    private bool _enabled;
    private int _min;
    private int _max;
    private int _cap;
    private float _fee;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, RatbiteCVars.CybercreditsEnabled, v => _enabled = v, true);
        Subs.CVar(_cfg, RatbiteCVars.CybercreditsBalanceMin, v => _min = v, true);
        Subs.CVar(_cfg, RatbiteCVars.CybercreditsBalanceMax, v => _max = v, true);
        Subs.CVar(_cfg, RatbiteCVars.CybercreditsRoundCap, v => _cap = v, true);
        Subs.CVar(_cfg, RatbiteCVars.CybercreditsDepositFee, v => _fee = v, true);

        _player.PlayerStatusChanged += OnPlayerStatusChanged;

        SubscribeNetworkEvent<CybercreditBalanceRequestEvent>(OnBalanceRequest);
        SubscribeNetworkEvent<CybercreditSetBringInEvent>(OnSetBringIn);

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndText);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);

        SubscribeLocalEvent<CybercreditTerminalComponent, InteractUsingEvent>(OnTerminalInteractUsing);
        SubscribeLocalEvent<CybercreditTerminalComponent, CybercreditWithdrawMessage>(OnTerminalWithdraw);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _player.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private async void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus != SessionStatus.Connected)
            return;

        try
        {
            var userId = e.Session.UserId;
            _balances[userId] = await _db.GetCybercredits(userId);
            SendBalance(e.Session);
        }
        catch (Exception ex)
        {
            Log.Error($"Failed to load cybercredits for {e.Session}: {ex}");
        }
    }

    private void OnBalanceRequest(CybercreditBalanceRequestEvent msg, EntitySessionEventArgs args)
    {
        SendBalance(args.SenderSession);
    }

    private void OnSetBringIn(CybercreditSetBringInEvent msg, EntitySessionEventArgs args)
    {
        _bringIn[args.SenderSession.UserId] = Math.Max(0, msg.Amount);
    }

    public int GetCredited(int deposited)
    {
        return (int) Math.Floor(deposited * (1f - _fee));
    }

    public int GetAvailable(NetUserId userId)
    {
        var balance = _balances.GetValueOrDefault(userId);
        if (_summary != null || !_ledgers.TryGetValue(userId, out var ledger))
            return balance;

        return balance + GetCredited(ledger.Deposited) - ledger.BroughtIn;
    }

    public int GetCapLeft(NetUserId userId)
    {
        if (_summary != null)
            return 0;

        var broughtIn = _ledgers.TryGetValue(userId, out var ledger) ? ledger.BroughtIn : 0;
        return Math.Max(0, _cap - broughtIn);
    }

    private int GetMaxTake(NetUserId userId)
    {
        return Math.Max(0, Math.Min(GetAvailable(userId), GetCapLeft(userId)));
    }

    private Ledger GetLedger(ICommonSession session)
    {
        if (!_ledgers.TryGetValue(session.UserId, out var ledger))
        {
            ledger = new Ledger();
            _ledgers[session.UserId] = ledger;
        }

        ledger.UserName = session.Name;
        return ledger;
    }

    private void SendBalance(ICommonSession session)
    {
        var ev = new CybercreditBalanceUpdateEvent(GetAvailable(session.UserId), GetCapLeft(session.UserId));
        RaiseNetworkEvent(ev, session);
    }

    private void SendBalance(NetUserId userId)
    {
        if (_player.TryGetSessionById(userId, out var session))
            SendBalance(session);
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (!_enabled || _summary != null || ev.JobId == null)
            return;

        var ledger = GetLedger(ev.Player);
        if (ledger.Spawned)
            return;

        ledger.Spawned = true;
        ledger.CharacterName = ev.Profile.Name;

        var amount = Math.Min(_bringIn.GetValueOrDefault(ev.Player.UserId), GetMaxTake(ev.Player.UserId));
        if (amount <= 0)
            return;

        ledger.BroughtIn += amount;
        GiveCredits(ev.Mob, amount, true);
        SendBalance(ev.Player);
    }

    private void GiveCredits(EntityUid mob, int amount, bool preferBag)
    {
        var stacks = _stack.SpawnMultipleAtPosition(CybercreditStack, amount, Transform(mob).Coordinates);
        foreach (var stack in stacks)
        {
            if (preferBag
                && _inventory.TryGetSlotEntity(mob, "back", out var back)
                && _storage.Insert(back.Value, stack, out _, playSound: false))
                continue;

            _hands.PickupOrDrop(mob, stack);
        }
    }

    private void OnTerminalInteractUsing(Entity<CybercreditTerminalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !TryComp<StackComponent>(args.Used, out var stack)
            || stack.StackTypeId != CybercreditStack)
            return;

        args.Handled = true;

        if (!_enabled || _summary != null || !_power.IsPowered(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("cybercredit-terminal-offline"), ent, args.User);
            return;
        }

        if (!_player.TryGetSessionByEntity(args.User, out var session))
            return;

        var count = stack.Count;
        QueueDel(args.Used);

        var ledger = GetLedger(session);
        ledger.Deposited += count;

        _popup.PopupEntity(Loc.GetString("cybercredit-terminal-deposited",
                ("amount", count),
                ("credited", GetCredited(count))),
            ent,
            args.User);
        SendBalance(session);
    }

    private void OnTerminalWithdraw(Entity<CybercreditTerminalComponent> ent, ref CybercreditWithdrawMessage args)
    {
        if (!_enabled || _summary != null || args.Amount <= 0)
            return;

        if (!_player.TryGetSessionByEntity(args.Actor, out var session))
            return;

        if (args.Amount > GetMaxTake(session.UserId))
        {
            _popup.PopupEntity(Loc.GetString("cybercredit-terminal-insufficient"), ent, args.Actor);
            return;
        }

        var ledger = GetLedger(session);
        ledger.BroughtIn += args.Amount;
        GiveCredits(args.Actor, args.Amount, false);
        SendBalance(session);
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent ev)
    {
        if (ev.New == GameRunLevel.PostRound)
            Commit();
    }

    private void OnRoundEndText(RoundEndTextAppendEvent ev)
    {
        if (_summary == null || _summary.Count == 0)
            return;

        ev.AddLine(Loc.GetString("cybercredit-round-end-header"));
        foreach (var entry in _summary)
        {
            ev.AddLine(Loc.GetString("cybercredit-round-end-line",
                ("character", entry.CharacterName ?? entry.UserName),
                ("user", entry.UserName),
                ("broughtIn", entry.BroughtIn),
                ("deposited", entry.Deposited),
                ("credited", entry.Credited),
                ("net", entry.Net)));
        }
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        if (_summary == null)
            Commit();

        _summary = null;
        _bringIn.Clear();

        foreach (var session in _player.Sessions)
        {
            SendBalance(session);
        }
    }

    private void Commit()
    {
        _summary = new List<SummaryEntry>();

        if (!_enabled)
        {
            _ledgers.Clear();
            return;
        }

        foreach (var (userId, ledger) in _ledgers)
        {
            if (ledger.BroughtIn == 0 && ledger.Deposited == 0)
                continue;

            var credited = GetCredited(ledger.Deposited);
            var net = credited - ledger.BroughtIn;
            _summary.Add(new SummaryEntry(ledger.UserName, ledger.CharacterName, ledger.BroughtIn, ledger.Deposited, credited, net));

            if (net == 0)
                continue;

            _balances[userId] = (int) Math.Clamp((long) _balances.GetValueOrDefault(userId) + net, _min, _max);
            _ = WriteDelta(userId, net);
        }

        _ledgers.Clear();
    }

    private async Task WriteDelta(NetUserId userId, int delta)
    {
        try
        {
            var balance = await _db.ModifyCybercredits(userId, delta, _min, _max);
            if (balance == null)
                return;

            _balances[userId] = balance.Value;
            SendBalance(userId);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to write cybercredits for {userId}: {e}");
        }
    }

    public async Task<int?> SetBalance(NetUserId userId, int balance)
    {
        var result = await _db.SetCybercredits(userId, Math.Clamp(balance, _min, _max));
        if (result == null)
            return null;

        _balances[userId] = result.Value;
        SendBalance(userId);
        return result;
    }

    public async Task<int?> AddBalance(NetUserId userId, int delta)
    {
        var result = await _db.ModifyCybercredits(userId, delta, _min, _max);
        if (result == null)
            return null;

        _balances[userId] = result.Value;
        SendBalance(userId);
        return result;
    }

    public Task<int> GetStoredBalance(NetUserId userId)
    {
        return _db.GetCybercredits(userId);
    }
}
