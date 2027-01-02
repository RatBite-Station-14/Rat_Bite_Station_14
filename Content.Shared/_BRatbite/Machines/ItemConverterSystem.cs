using Content.Shared.Audio;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Power;
using Robust.Shared.Network;

namespace Content.Shared._BRatbite.Machines;

public sealed class ItemConverterSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedAmbientSoundSystem _ambientSound = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ItemConverterComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ItemConverterComponent, ItemConverterDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<ItemConverterComponent, PowerChangedEvent>(OnPowerChanged);
    }

    private void OnInteractUsing(Entity<ItemConverterComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (MetaData(args.Used).EntityPrototype?.ID != ent.Comp.InputPrototype.Id)
            return;

        args.Handled = true;

        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new ItemConverterDoAfterEvent(), ent, target: ent, used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs, out var doAfterId) && _doAfter.GetStatus(doAfterId) == DoAfterStatus.Running)
        {
            _appearance.SetData(ent.Owner, ItemConverterVisuals.Converting, true);

            if (ent.Comp.Sound != null)
            {
                _ambientSound.SetSound(ent.Owner, ent.Comp.Sound);
                _ambientSound.SetVolume(ent.Owner, ent.Comp.Volume);
                _ambientSound.SetAmbience(ent.Owner, true);
            }
        }
    }

    private void OnDoAfter(Entity<ItemConverterComponent> ent, ref ItemConverterDoAfterEvent args)
    {
        _appearance.SetData(ent.Owner, ItemConverterVisuals.Converting, false);

        if (ent.Comp.Sound != null)
            _ambientSound.SetAmbience(ent.Owner, false);

        if (args.Cancelled || args.Handled || args.Used == null)
            return;

        if (!Exists(args.Used.Value))
            return;

        args.Handled = true;

        PredictedQueueDel(args.Used.Value);

        if (_net.IsServer)
        {
            Spawn(ent.Comp.OutputPrototype, Transform(ent).Coordinates);
        }
    }

    private void OnPowerChanged(Entity<ItemConverterComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
        {
            _appearance.SetData(ent.Owner, ItemConverterVisuals.Converting, false);

            if (ent.Comp.Sound != null)
                _ambientSound.SetAmbience(ent.Owner, false);
        }
    }
}
