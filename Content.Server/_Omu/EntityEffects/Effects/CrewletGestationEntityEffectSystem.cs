// SPDX-License-Identifier: MIT

using Content.Server._Omu.Crewlet;
using Content.Shared._Omu.EntityEffects.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;

namespace Content.Server._Omu.EntityEffects.Effects;

public sealed partial class CrewletGestationEntityEffectSystem
    : EntityEffectSystem<HumanoidAppearanceComponent, CrewletGestationEntityEffect>
{
    [Dependency] private readonly CrewletGestationSystem _gestation = default!;

    protected override void Effect(Entity<HumanoidAppearanceComponent> entity,
        ref EntityEffectEvent<CrewletGestationEntityEffect> args)
    {
        _gestation.Trigger(entity, args.Effect);
    }
}
