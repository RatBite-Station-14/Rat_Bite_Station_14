using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._BRatbite.Machines;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ItemConverterComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntProtoId InputPrototype = "FoodTomato";

    [DataField, AutoNetworkedField]
    public EntProtoId OutputPrototype = "FoodLemon";

    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(10);

    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound;

    [DataField, AutoNetworkedField]
    public float Volume = -5f;
}

[Serializable, NetSerializable]
public sealed partial class ItemConverterDoAfterEvent : SimpleDoAfterEvent
{
}

[Serializable, NetSerializable]
public enum ItemConverterVisuals : byte
{
    Converting,
}

[Serializable, NetSerializable]
public enum ItemConverterVisualLayers : byte
{
    Base,
}
