using Robust.Shared.Physics.Events;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._BRatbite.Singularity;

public sealed class BlockParticleAcceleratorSystem : EntitySystem
{
    [Dependency] private readonly TagSystem _tags = default!;
    private static readonly ProtoId<TagPrototype> ParticleAcceleratorProjectileTag = "ParticleAcceleratorProjectile";

    public override void Initialize()
    {
        SubscribeLocalEvent<BlockParticleAcceleratorComponent, StartCollideEvent>(OnCollide);
    }

    private void OnCollide(Entity<BlockParticleAcceleratorComponent> ent, ref StartCollideEvent args)
    {
        if (_tags.HasTag(args.OtherEntity, ParticleAcceleratorProjectileTag))
        {
            QueueDel(args.OtherEntity);
        }
    }
}
