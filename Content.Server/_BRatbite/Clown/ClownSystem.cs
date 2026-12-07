// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Common.MartialArts;
using Content.Goobstation.Maths.FixedPoint;
using Content.Goobstation.Shared.Vehicles.Clowncar;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Store.Systems;
using Content.Shared._BRatbite.Clown;
using Content.Shared.Access.Systems;
using Content.Shared.Actions;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Pointing;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Content.Shared.Slippery;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._BRatbite.Clown;

public sealed class ClownSystem : EntitySystem
{
    private static readonly ProtoId<NpcFactionPrototype> HonkFaction = "Honk";
    private static readonly ProtoId<CurrencyPrototype> HonkCredit = "HonkCredit";
    private static readonly ProtoId<ReagentPrototype> Lube = "SpaceLube";
    private static readonly ProtoId<TagPrototype> ClownMask = "ClownMask";

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedIdCardSystem _idCard = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly NpcFactionSystem _faction = default!;
    [Dependency] private readonly NPCSystem _npc = default!;
    [Dependency] private readonly NPCRetaliationSystem _retaliation = default!;
    [Dependency] private readonly HTNSystem _htn = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedJobSystem _jobs = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;
    [Dependency] private readonly StoreSystem _store = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClownComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ClownComponent, DidUnequipHandEvent>(OnLetGo);
        SubscribeLocalEvent<ClownComponent, DamageChangedEvent>(OnDamaged);
        SubscribeLocalEvent<ClownComponent, ComboAttackPerformedEvent>(OnAttack);
        SubscribeLocalEvent<ClownComponent, ThrowEvent>(OnPushed);
        SubscribeLocalEvent<ClownComponent, AfterPointedAtEvent>(OnPointedAt);
        SubscribeLocalEvent<SlipperyComponent, SlipEvent>(OnSlip);
        SubscribeLocalEvent<PrankOwnerComponent, GotEquippedHandEvent>(OnPickedUp);
        SubscribeLocalEvent<PrankOwnerComponent, ThrowDoHitEvent>(OnThrowHit);
        SubscribeLocalEvent<DragInsertContainerComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ClownComponent, EntInsertedIntoContainerMessage>(OnClownInserted);
        SubscribeLocalEvent<ClownComponent, EntRemovedFromContainerMessage>(OnClownRemoved);
    }

    private void OnStartup(Entity<ClownComponent> ent, ref ComponentStartup args)
    {
        _faction.AddFaction(ent.Owner, HonkFaction);
    }

    private void OnClownInserted(Entity<ClownComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateUplinkAction(ent);
    }

    private void OnClownRemoved(Entity<ClownComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateUplinkAction(ent);
    }

    private void UpdateUplinkAction(Entity<ClownComponent> ent)
    {
        var wearingMask = _inventory.TryGetSlotEntity(ent, "mask", out var mask) && _tag.HasTag(mask.Value, ClownMask);
        var attached = _actions.GetAction(ent.Comp.UplinkActionEntity)?.Comp.AttachedEntity == ent.Owner;

        if (wearingMask == attached)
            return;

        if (!TryGetUplink(ent, out var uplink))
            return;

        if (wearingMask)
        {
            _actions.AddAction(ent, ref ent.Comp.UplinkActionEntity, ent.Comp.UplinkAction, uplink.Value);
            return;
        }

        _actions.RemoveAction(ent.Owner, ent.Comp.UplinkActionEntity);
        _store.CloseUi(uplink.Value);
    }

    private bool TryGetUplink(EntityUid clown, [NotNullWhen(true)] out EntityUid? uplink)
    {
        uplink = null;
        if (!TryComp<ImplantedComponent>(clown, out var implanted))
            return false;

        foreach (var implant in implanted.ImplantContainer.ContainedEntities)
        {
            if (TryComp<StoreComponent>(implant, out var store) && store.CurrencyWhitelist.Contains(HonkCredit))
            {
                uplink = implant;
                return true;
            }
        }

        return false;
    }

    private void OnLetGo(Entity<ClownComponent> ent, ref DidUnequipHandEvent args)
    {
        if (HasComp<SlipperyComponent>(args.Unequipped)
            || HasComp<CreamPieComponent>(args.Unequipped)
            || IsThrownPrank(ent, args.Unequipped))
            EnsureComp<PrankOwnerComponent>(args.Unequipped).Clown = ent.Owner;
    }

    private void OnPickedUp(Entity<PrankOwnerComponent> ent, ref GotEquippedHandEvent args)
    {
        if (args.User != ent.Comp.Clown)
            RemCompDeferred<PrankOwnerComponent>(ent);
    }

    private void OnSlip(Entity<SlipperyComponent> ent, ref SlipEvent args)
    {
        // lube keeps reslipping people already on the floor
        if (HasComp<KnockedDownComponent>(args.Slipped))
            return;

        if (TryComp<PrankOwnerComponent>(ent, out var prank))
        {
            if (TryComp<ClownComponent>(prank.Clown, out var prankClown))
                TryReward((prank.Clown, prankClown), args.Slipped, prankClown.SlipReward);
            return;
        }

        // puddles don't track who spilled them
        if (!TryComp<PuddleComponent>(ent, out var puddle))
            return;

        var query = EntityQueryEnumerator<ClownComponent>();
        if (!query.MoveNext(out var clownUid, out var clown) || !CanReward((clownUid, clown), args.Slipped))
            return;

        if (_solution.ResolveSolution(ent.Owner, puddle.SolutionName, ref puddle.Solution, out var solution)
            && solution.ContainsPrototype(Lube))
            Reward((clownUid, clown), args.Slipped, clown.SlipReward);
    }

    private void OnThrowHit(Entity<PrankOwnerComponent> ent, ref ThrowDoHitEvent args)
    {
        if (!TryComp<ClownComponent>(ent.Comp.Clown, out var clown))
            return;

        if (HasComp<CreamPieComponent>(ent))
        {
            if (HasComp<CreamPiedComponent>(args.Target))
                TryReward((ent.Comp.Clown, clown), args.Target, clown.PieReward);
        }
        else if (IsThrownPrank((ent.Comp.Clown, clown), ent))
        {
            TryReward((ent.Comp.Clown, clown), args.Target, clown.ThrowReward);
        }
    }

    private void OnPushed(Entity<ClownComponent> ent, ref ThrowEvent args)
    {
        if (_hands.GetActiveItem(ent.Owner) is not { } held
            || MetaData(held).EntityPrototype?.ID != ent.Comp.PushHorn.Id)
            return;

        TryReward(ent, args.Thrown, ent.Comp.PushReward);
    }

    // clown car doesn't track who stuffed someone in
    private void OnInserted(Entity<DragInsertContainerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!TryComp<ClowncarComponent>(ent, out var car) || args.Container.ID != car.Container)
            return;

        var query = EntityQueryEnumerator<ClownComponent>();
        if (query.MoveNext(out var clownUid, out var clown))
            TryReward((clownUid, clown), args.Entity, clown.KidnapReward);
    }

    private bool IsThrownPrank(Entity<ClownComponent> clown, EntityUid item)
    {
        return MetaData(item).EntityPrototype is { } proto && clown.Comp.ThrownPranks.Contains(proto.ID);
    }

    private void OnAttack(Entity<ClownComponent> ent, ref ComboAttackPerformedEvent args)
    {
        if (MetaData(args.Weapon).EntityPrototype is not { } weaponProto
            || !ent.Comp.Toys.Contains(weaponProto.ID)
            || !TryComp<StaminaComponent>(args.Target, out var stamina)
            || !stamina.Critical)
            return;

        var now = _timing.CurTime;
        if (ent.Comp.NextStamcritReward.TryGetValue(args.Target, out var next) && now < next)
            return;

        ent.Comp.NextStamcritReward[args.Target] = now + ent.Comp.StamcritCooldown;
        TryReward(ent, args.Target, ent.Comp.StamcritReward);
    }

    private void OnDamaged(Entity<ClownComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin is not { } attacker || attacker == ent.Owner)
            return;

        if (_faction.IsMember(attacker, HonkFaction))
            return;

        foreach (var ally in GetAllies(ent, ent.Comp.RetaliationRange))
        {
            if (TryComp<NPCRetaliationComponent>(ally, out var retaliation))
                _retaliation.TryRetaliate((ally, retaliation), attacker);
        }
    }

    private void OnPointedAt(Entity<ClownComponent> ent, ref AfterPointedAtEvent args)
    {
        if (args.Pointed == ent.Owner || !HasComp<MobStateComponent>(args.Pointed))
            return;

        foreach (var ally in GetAllies(ent, ent.Comp.CommandRange))
        {
            if (!TryComp<NPCRetaliationComponent>(ally, out var retaliation)
                || !_retaliation.TryRetaliate((ally, retaliation), args.Pointed))
                continue;

            _npc.SetBlackboard(ally, NPCBlackboard.CurrentOrderedTarget, args.Pointed, ally.Comp);
            if (ally.Comp.Plan != null)
                _htn.ShutdownPlan(ally.Comp);

            _htn.Replan(ally.Comp);
        }
    }

    private IEnumerable<Entity<HTNComponent>> GetAllies(EntityUid clown, float range)
    {
        foreach (var ally in _lookup.GetEntitiesInRange<HTNComponent>(Transform(clown).Coordinates, range))
        {
            if (_faction.IsMember(ally.Owner, HonkFaction))
                yield return ally;
        }
    }

    private void TryReward(Entity<ClownComponent> clown, EntityUid victim, FixedPoint2 baseAmount)
    {
        if (CanReward(clown, victim))
            Reward(clown, victim, baseAmount);
    }

    private bool CanReward(Entity<ClownComponent> clown, EntityUid victim)
    {
        if (HasComp<ClownComponent>(victim) || !HasComp<ActorComponent>(victim) || !_mobState.IsAlive(victim))
            return false;

        return !clown.Comp.VictimWindowEnd.TryGetValue(victim, out var windowEnd)
            || _timing.CurTime >= windowEnd
            || clown.Comp.VictimEarned[victim] < clown.Comp.VictimCap;
    }

    private void Reward(Entity<ClownComponent> clown, EntityUid victim, FixedPoint2 baseAmount)
    {
        var now = _timing.CurTime;
        if (!clown.Comp.VictimWindowEnd.TryGetValue(victim, out var windowEnd) || now >= windowEnd)
        {
            clown.Comp.VictimWindowEnd[victim] = now + clown.Comp.VictimCapWindow;
            clown.Comp.VictimEarned[victim] = 0;
        }

        var multiplier = 1f;
        if (_mind.TryGetMind(victim, out var mindId, out _) && _jobs.MindTryGetJobId(mindId, out var job) && job != null)
            multiplier = clown.Comp.JobMultipliers.GetValueOrDefault(job.Value, 1f);

        // acting heads only have the job on their id
        if (_idCard.TryFindIdCard(victim, out var id) && id.Comp.JobPrototype is { } idJob)
            multiplier = MathF.Max(multiplier, clown.Comp.JobMultipliers.GetValueOrDefault(idJob, 1f));

        var amount = baseAmount * multiplier;
        clown.Comp.VictimEarned[victim] += amount;

        if (!TryGetUplink(clown, out var uplink))
            return;

        _store.TryAddCurrency(new Dictionary<string, FixedPoint2> { { HonkCredit, amount } }, uplink.Value);
        _popup.PopupEntity(Loc.GetString("clown-honk-credits-earned", ("amount", amount.ToString())), clown, clown);
    }
}
