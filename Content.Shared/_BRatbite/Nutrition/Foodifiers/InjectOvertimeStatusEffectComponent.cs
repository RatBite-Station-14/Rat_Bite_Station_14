using Robust.Shared.GameStates;

namespace Content.Shared._BRatbite.Nutrition.Foodifiers;

[RegisterComponent, NetworkedComponent]
public sealed partial class InjectOvertimeStatusEffectComponent : Component
{
    [DataField]
    public float InjectAmountPerSecond = 0.5f;

    [ViewVariables]
    public float PendingAmount;
}
