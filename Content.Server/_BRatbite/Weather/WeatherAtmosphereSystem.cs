using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._BRatbite.Weather;
using Content.Shared.Weather;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._BRatbite.Weather;

/// <summary>
/// Handles atmospheric weather conditions
/// </summary>
public sealed partial class WeatherEffectsSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly AtmosphereSystem _atmos = default!;

    private EntityQuery<MapGridComponent> _gridQuery;

    private readonly HashSet<EntityUid> _dirty = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WeatherComponent, WeatherChangedEvent>(OnWeatherChanged);
    }

    private void OnWeatherChanged(Entity<WeatherComponent> ent, ref WeatherChangedEvent args)
    {
        _dirty.Add(ent);
    }


    public override void Update(float frameTime)
    {
        base.Update(frameTime); // ends/starts weathers

        foreach (var uid in _dirty)
            RefreshAtmosphere(uid);

        _dirty.Clear();
    }

    private void RefreshAtmosphere(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || !TryComp<WeatherComponent>(uid, out var weather))
            return;

        // Newest active weather that has a gas mixture wins
        WeatherPrototype? target = null;
        var newest = TimeSpan.MinValue;

        foreach (var (id, data) in weather.Weather)
        {
            var proto = _proto.Index(id);
            if (data.State != WeatherState.Running || proto.Mixture == null || data.StartTime <= newest)
                continue;

            target = proto;
            newest = data.StartTime;
        }

        TryComp<WeatherAtmosphereComponent>(uid, out var over);

        if (target == null)
        {
            if (over == null)
                return;

            _atmos.SetMapAtmosphere(uid, over.OriginalSpace, over.Original);
            RemComp<WeatherAtmosphereComponent>(uid);
            return;
        }

        if (over?.Applied == target.ID)
            return;

        // Captures the original gas mixture
        if (over == null)
        {
            var map = EnsureComp<MapAtmosphereComponent>(uid);
            over = AddComp<WeatherAtmosphereComponent>(uid);
            over.Original.CopyFrom(map.Mixture);
            over.OriginalSpace = map.Space;
        }

        over.Applied = target.ID;
        _atmos.SetMapAtmosphere(uid, false, target.Mixture!.Clone());
    }
}
