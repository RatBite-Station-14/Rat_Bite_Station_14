using Content.Shared.Atmos;
using Content.Shared.Weather;
using Robust.Shared.Prototypes;

[RegisterComponent]
public sealed partial class WeatherAtmosphereComponent : Component
{
    [DataField] public ProtoId<WeatherPrototype> Applied;

    /// The original gas mixture of the map
    [DataField] public GasMixture Original = new();

    [DataField] public bool OriginalSpace;
}
