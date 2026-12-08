using Content.Goobstation.Common.Changeling;
using Content.Shared.EntityEffects;
using Content.Shared.Popups;
using Content.Shared.Traits.Assorted;
using Robust.Shared.Prototypes;

namespace Content.Shared._BRatbite.EntityEffects.Effects;

public sealed partial class DehuskEffect : EntityEffectBase<DehuskEffect>
{
    public sealed class DehuskEffectSystem : EntityEffectSystem<AbsorbedComponent, DehuskEffect>
    {
        [Dependency] private readonly SharedPopupSystem _popup = default!;

        protected override void Effect(Entity<AbsorbedComponent> entity, ref EntityEffectEvent<DehuskEffect> args)
        {
            if (!entity.Comp.CanDehusk || entity.Comp.Dehusked)
                return;

            entity.Comp.Dehusked = true;
            RemComp<UnrevivableComponent>(entity.Owner);
            RemComp<AbsorbedComponent>(entity.Owner);
            _popup.PopupPredicted(Loc.GetString("dehusk-effect-popup"), entity.Owner, null);

            Dirty(entity);
        }

    }

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys) => Loc.GetString("dehusk-effect-guidebook-text");
}
