// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Goobstation.Common.MartialArts;
using Content.Goobstation.Maths.FixedPoint;
using Content.Goobstation.Shared.Vehicles.Clowncar;
using Content.Server._Goobstation.Wizard.Store;
using Content.Server.Lube;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Store.Systems;
using Content.Shared._BRatbite.Clown;
using Content.Shared._BRatbite.Pointing;
using Content.Shared.Access.Systems;
using Content.Shared.Actions;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Fluids.Components;
using Content.Shared.Glue;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Implants.Components;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Lube;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Pointing;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Content.Shared.Slippery;
using Content.Shared.SSDIndicator;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Map;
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
    private const string StayTarget = "ClownStayTarget";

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
    [Dependency] private readonly ItemToggleSystem _toggle = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedStaminaSystem _stamina = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClownComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ClownComponent, DidUnequipHandEvent>(OnLetGo);
        SubscribeLocalEvent<ClownComponent, DamageChangedEvent>(OnDamaged);
        SubscribeLocalEvent<ClownComponent, ComboAttackPerformedEvent>(OnAttack);
        SubscribeLocalEvent<ClownComponent, ThrowEvent>(OnPushed);
        SubscribeLocalEvent<ClownComponent, AfterPointedAtEvent>(OnPointedAt);
        SubscribeLocalEvent<ClownComponent, AfterPointedAtTileEvent>(OnPointedAtTile);
        SubscribeLocalEvent<SlipperyComponent, SlipEvent>(OnSlip);
        SubscribeLocalEvent<PrankOwnerComponent, GotEquippedHandEvent>(OnPickedUp);
        SubscribeLocalEvent<PrankOwnerComponent, ThrowDoHitEvent>(OnThrowHit);
        SubscribeLocalEvent<PrankOwnerComponent, BeforeGettingEquippedHandEvent>(OnLubedPickup, after: [typeof(LubedSystem)]);
        SubscribeLocalEvent<ItemPrankedEvent>(OnItemPranked);
        SubscribeLocalEvent<DragInsertContainerComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<ClownComponent, EntInsertedIntoContainerMessage>(OnClownInserted);
        SubscribeLocalEvent<ClownComponent, EntRemovedFromContainerMessage>(OnClownRemoved);
        SubscribeLocalEvent<ClownAllyComponent, ItemPurchasedEvent>(OnAllyPurchased);
        SubscribeLocalEvent<ClownGoldenSoapComponent, ItemPurchasedEvent>(OnGoldenSoapPurchased);
        SubscribeLocalEvent<ClownAllyComponent, DidUnequipHandEvent>(OnAllyLetGo);
        SubscribeLocalEvent<ClownAllyComponent, ComboAttackPerformedEvent>(OnAllyAttack);
        SubscribeLocalEvent<ClownAllyComponent, ThrowEvent>(OnAllyPushed);
        SubscribeLocalEvent<ClownAllyComponent, DamageChangedEvent>(OnAllyDamaged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ClownComponent>();
        while (query.MoveNext(out var uid, out var clown))
        {
            if (now < clown.NextPassiveReward)
                continue;

            clown.NextPassiveReward = now + clown.PassiveInterval;

            if (!_mobState.IsAlive(uid))
                continue;

            var reward = clown.PassiveReward;
            if (_inventory.TryGetSlotEntity(uid, "neck", out var neck) && MetaData(neck.Value).EntityPrototype?.ID == clown.Medal.Id)
                reward += clown.MedalReward;

            if (reward > 0)
                Pay((uid, clown), reward);
        }
    }

    private void OnStartup(Entity<ClownComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.NextPassiveReward = _timing.CurTime + ent.Comp.PassiveInterval;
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

    public void ClaimPrank(EntityUid user, EntityUid item)
    {
        if (ResolveClown(user) is { } clown)
            EnsureComp<PrankOwnerComponent>(item).Clown = clown;
    }

    private EntityUid? ResolveClown(EntityUid user)
    {
        if (HasComp<ClownComponent>(user))
            return user;

        if (TryComp<ClownAllyComponent>(user, out var ally) && HasComp<ClownComponent>(ally.Clown))
            return ally.Clown;

        return null;
    }

    private void OnAllyPurchased(Entity<ClownAllyComponent> ent, ref ItemPurchasedEvent args)
    {
        ent.Comp.Clown = args.Buyer;
    }

    private void OnGoldenSoapPurchased(Entity<ClownGoldenSoapComponent> ent, ref ItemPurchasedEvent args)
    {
        if (!TryComp<ClownComponent>(args.Buyer, out var clown))
            return;

        clown.PassiveReward = FixedPoint2.Max(clown.PassiveReward, ent.Comp.PassiveReward);
    }

    private void OnLetGo(Entity<ClownComponent> ent, ref DidUnequipHandEvent args)
    {
        if (IsPrankItem(ent, args.Unequipped))
            EnsureComp<PrankOwnerComponent>(args.Unequipped).Clown = ent.Owner;
    }

    private void OnAllyLetGo(Entity<ClownAllyComponent> ent, ref DidUnequipHandEvent args)
    {
        if (ent.Comp.Clown is not { } clownUid || !TryComp<ClownComponent>(clownUid, out var clown))
            return;

        if (IsPrankItem((clownUid, clown), args.Unequipped))
            EnsureComp<PrankOwnerComponent>(args.Unequipped).Clown = clownUid;
    }

    private bool IsPrankItem(Entity<ClownComponent> clown, EntityUid item)
    {
        return HasComp<SlipperyComponent>(item)
            || HasComp<CreamPieComponent>(item)
            || IsThrownPrank(clown, item);
    }

    private void OnPickedUp(Entity<PrankOwnerComponent> ent, ref GotEquippedHandEvent args)
    {
        if (IsOwnSide(ent.Comp.Clown, args.User))
            return;

        if (HasComp<GluedComponent>(ent) && TryComp<ClownComponent>(ent.Comp.Clown, out var clown))
            TryReward((ent.Comp.Clown, clown), args.User, clown.ItemPrankReward);

        RemCompDeferred<PrankOwnerComponent>(ent);
    }

    private void OnLubedPickup(Entity<PrankOwnerComponent> ent, ref BeforeGettingEquippedHandEvent args)
    {
        if (!args.Cancelled
            || !HasComp<LubedComponent>(ent)
            || IsOwnSide(ent.Comp.Clown, args.User)
            || !TryComp<ClownComponent>(ent.Comp.Clown, out var clown))
            return;

        TryReward((ent.Comp.Clown, clown), args.User, clown.ItemPrankReward);
    }

    private bool IsOwnSide(EntityUid clown, EntityUid user)
    {
        return user == clown || TryComp<ClownAllyComponent>(user, out var ally) && ally.Clown == clown;
    }

    private void OnItemPranked(ref ItemPrankedEvent args)
    {
        ClaimPrank(args.User, args.Target);
    }

    private void OnSlip(Entity<SlipperyComponent> ent, ref SlipEvent args)
    {
        if (HasComp<KnockedDownComponent>(args.Slipped))
            return;

        EntityUid? owner = null;
        if (TryComp<PrankOwnerComponent>(ent, out var prank))
            owner = prank.Clown;
        else if (TryComp<ClownAllyComponent>(ent, out var ally))
            owner = ally.Clown;
        else if (IsLubePuddle(ent))
            owner = FindNearestClown(ent, limitRange: false);

        if (owner is not { } clownUid || !TryComp<ClownComponent>(clownUid, out var clown))
            return;

        if (MetaData(ent).EntityPrototype is { } proto && clown.IgnoredSlippers.Contains(proto.ID))
            return;

        TryReward((clownUid, clown), args.Slipped, clown.SlipReward);
    }

    private bool IsLubePuddle(Entity<SlipperyComponent> ent)
    {
        return TryComp<PuddleComponent>(ent, out var puddle)
            && _solution.ResolveSolution(ent.Owner, puddle.SolutionName, ref puddle.Solution, out var solution)
            && solution.ContainsPrototype(Lube);
    }

    private EntityUid? FindNearestClown(EntityUid near, bool limitRange = true)
    {
        var nearPos = _transform.GetMapCoordinates(near);
        EntityUid? best = null;
        var bestDist = float.MaxValue;

        var query = EntityQueryEnumerator<ClownComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var clown, out var xform))
        {
            if (!_mobState.IsAlive(uid) || !TryGetUplink(uid, out _))
                continue;

            var pos = _transform.GetMapCoordinates(uid, xform);
            var sameMap = pos.MapId == nearPos.MapId;
            if (!sameMap && limitRange)
                continue;

            var dist = sameMap ? (pos.Position - nearPos.Position).Length() : float.MaxValue / 2;
            if ((limitRange && dist > clown.OwnerlessRange) || dist >= bestDist)
                continue;

            best = uid;
            bestDist = dist;
        }

        return best;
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
        Pushed(ent, ent, args.Thrown);
    }

    private void OnAllyPushed(Entity<ClownAllyComponent> ent, ref ThrowEvent args)
    {
        if (ent.Comp.Clown is { } clownUid && TryComp<ClownComponent>(clownUid, out var clown))
            Pushed((clownUid, clown), ent, args.Thrown);
    }

    private void Pushed(Entity<ClownComponent> clown, EntityUid user, EntityUid thrown)
    {
        if (_hands.GetActiveItem(user) is not { } held
            || held == thrown
            || MetaData(held).EntityPrototype?.ID != clown.Comp.PushHorn.Id)
            return;

        _stamina.TakeStaminaDamage(thrown, clown.Comp.PushStaminaDamage, source: user, with: held);

        if (TryComp<StaminaComponent>(thrown, out var stamina) && stamina.Critical
            && (!clown.Comp.NextStamcritReward.TryGetValue(thrown, out var next) || _timing.CurTime >= next))
        {
            clown.Comp.NextStamcritReward[thrown] = _timing.CurTime + clown.Comp.StamcritCooldown;
            TryReward(clown, thrown, clown.Comp.StamcritReward);
            return;
        }

        TryReward(clown, thrown, clown.Comp.PushReward);
    }

    private void OnInserted(Entity<DragInsertContainerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!TryComp<ClowncarComponent>(ent, out var car) || args.Container.ID != car.Container)
            return;

        if (FindNearestClown(ent) is { } clownUid && TryComp<ClownComponent>(clownUid, out var clown))
            TryReward((clownUid, clown), args.Entity, clown.KidnapReward);
    }

    private bool IsThrownPrank(Entity<ClownComponent> clown, EntityUid item)
    {
        return MetaData(item).EntityPrototype is { } proto && clown.Comp.ThrownPranks.Contains(proto.ID);
    }

    private void OnAttack(Entity<ClownComponent> ent, ref ComboAttackPerformedEvent args)
    {
        Attacked(ent, args);
    }

    private void OnAllyAttack(Entity<ClownAllyComponent> ent, ref ComboAttackPerformedEvent args)
    {
        if (ent.Comp.Clown is { } clownUid && TryComp<ClownComponent>(clownUid, out var clown))
            Attacked((clownUid, clown), args);
    }

    private void Attacked(Entity<ClownComponent> ent, ComboAttackPerformedEvent args)
    {
        if (MetaData(args.Weapon).EntityPrototype is not { } weaponProto)
            return;

        var now = _timing.CurTime;

        if (ent.Comp.SlipWeapons.Contains(weaponProto.ID)
            && args.Type is ComboAttackType.Harm or ComboAttackType.HarmLight
            && _toggle.IsActivated(args.Weapon))
        {
            if (!ent.Comp.NextSlipHitReward.TryGetValue(args.Target, out var nextSlip) || now >= nextSlip)
            {
                ent.Comp.NextSlipHitReward[args.Target] = now + ent.Comp.SlipHitCooldown;
                TryReward(ent, args.Target, ent.Comp.SlipReward);
            }
        }

        if (!ent.Comp.Toys.Contains(weaponProto.ID)
            || !TryComp<StaminaComponent>(args.Target, out var stamina)
            || !stamina.Critical)
            return;

        if (ent.Comp.NextStamcritReward.TryGetValue(args.Target, out var next) && now < next)
            return;

        ent.Comp.NextStamcritReward[args.Target] = now + ent.Comp.StamcritCooldown;
        TryReward(ent, args.Target, ent.Comp.StamcritReward);
    }

    private void OnDamaged(Entity<ClownComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased)
            Defend(ent, args.Origin, ent.Comp.RetaliationRange);
    }

    private void OnAllyDamaged(Entity<ClownAllyComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageIncreased && !HasComp<ClownComponent>(args.Origin))
            Defend(ent, args.Origin, ent.Comp.RetaliationRange);
    }

    private void Defend(EntityUid victim, EntityUid? origin, float range)
    {
        if (origin is not { } attacker || attacker == victim || _faction.IsMember(attacker, HonkFaction))
            return;

        foreach (var ally in GetAllies(victim, range))
        {
            if (TryComp<NPCRetaliationComponent>(ally, out var retaliation))
                _retaliation.TryRetaliate((ally, retaliation), attacker);
        }
    }

    private void OnPointedAt(Entity<ClownComponent> ent, ref AfterPointedAtEvent args)
    {
        if (args.Pointed == ent.Owner)
        {
            foreach (var ally in GetAllies(ent, ent.Comp.CommandRange))
            {
                Order(ally, NPCBlackboard.FollowTarget, StayTarget, new EntityCoordinates(ent, Vector2.Zero));
            }

            return;
        }

        if (!HasComp<MobStateComponent>(args.Pointed))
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

    private void OnPointedAtTile(Entity<ClownComponent> ent, ref AfterPointedAtTileEvent args)
    {
        foreach (var ally in GetAllies(ent, ent.Comp.CommandRange))
        {
            Order(ally, StayTarget, NPCBlackboard.FollowTarget, Transform(ally).Coordinates);
        }
    }

    private void Calm(Entity<HTNComponent> ally)
    {
        ally.Comp.Blackboard.Remove<EntityUid>(NPCBlackboard.CurrentOrderedTarget);

        if (!TryComp<FactionExceptionComponent>(ally, out var exception))
            return;

        foreach (var hostile in exception.Hostiles.ToArray())
        {
            _faction.DeAggroEntity((ally, exception), hostile);
        }
    }

    private void Order(Entity<HTNComponent> ally, string key, string replacedKey, EntityCoordinates target)
    {
        Calm(ally);
        ally.Comp.Blackboard.Remove<EntityCoordinates>(replacedKey);
        _npc.SetBlackboard(ally, key, target, ally.Comp);
        if (ally.Comp.Plan != null)
            _htn.ShutdownPlan(ally.Comp);

        _htn.Replan(ally.Comp);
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
        if (!IsValidVictim(victim))
            return;

        if (IsCapped(clown, victim))
        {
            _popup.PopupEntity(Loc.GetString("clown-honk-credits-capped"), clown, clown);
            return;
        }

        Reward(clown, victim, baseAmount);
    }

    private bool IsValidVictim(EntityUid victim)
    {
        if (HasComp<ClownComponent>(victim)
            || HasComp<ClownAllyComponent>(victim)
            || _faction.IsMember(victim, HonkFaction)
            || !HasComp<HumanoidAppearanceComponent>(victim)
            || !HasComp<ActorComponent>(victim)
            || !_mobState.IsAlive(victim))
            return false;

        return !TryComp<SSDIndicatorComponent>(victim, out var ssd) || !ssd.IsSSD;
    }

    private bool IsCapped(Entity<ClownComponent> clown, EntityUid victim)
    {
        return clown.Comp.VictimWindowEnd.TryGetValue(victim, out var windowEnd)
            && _timing.CurTime < windowEnd
            && clown.Comp.VictimEarned.GetValueOrDefault(victim) >= clown.Comp.VictimCap;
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

        if (_idCard.TryFindIdCard(victim, out var id) && id.Comp.JobPrototype is { } idJob)
            multiplier = MathF.Max(multiplier, clown.Comp.JobMultipliers.GetValueOrDefault(idJob, 1f));

        var amount = baseAmount * multiplier;
        clown.Comp.VictimEarned[victim] += amount;
        Pay(clown, amount);
    }

    private void Pay(Entity<ClownComponent> clown, FixedPoint2 amount)
    {
        if (!TryGetUplink(clown, out var uplink))
            return;

        _store.TryAddCurrency(new Dictionary<string, FixedPoint2> { { HonkCredit, amount } }, uplink.Value);
        _popup.PopupEntity(Loc.GetString("clown-honk-credits-earned", ("amount", amount.ToString())), clown, clown);
    }
}
