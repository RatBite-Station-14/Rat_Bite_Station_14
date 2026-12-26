using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Weather;
using Content.Shared.Whitelist;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._DV.Weather;

/// <summary>
/// Handles weather damage for exposed entities.
/// </summary>
public sealed partial class WeatherEffectsSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly EntityWhitelistSystem _whitelist = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedWeatherSystem _weather = default!;
    [Dependency] private readonly AtmosphereSystem _atmos = default!;

    private EntityQuery<MapGridComponent> _gridQuery;

    public override void Initialize()
    {
        base.Initialize();

        _gridQuery = GetEntityQuery<MapGridComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<WeatherComponent>();
        while (query.MoveNext(out var map, out var weather))
        {
            if (now < weather.NextUpdate)
                continue;

            weather.NextUpdate = now + weather.UpdateDelay;

            foreach (var (id, data) in weather.Weather)
            {
                // start and end do no damage
                if (data.State != WeatherState.Running)
                    continue;

                UpdateDamage(map, id);

                UpdateWeatherAtmosphere(map, weather, id); // Ratbite
            }

            if (weather.Weather.Count == 0)
            {
                ResetWeatherAtmosphere(map, weather); // Ratbite
            }
        }
    }
    private void UpdateDamage(EntityUid map, ProtoId<WeatherPrototype> id)
    {
        var weather = _proto.Index(id);
        if (weather.Damage is not { } damage)
            return;

        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mob, out var xform))
        {
            // don't give dead bodies 10000 burn, that's not fun for anyone
            if (xform.MapUid != map || mob.CurrentState == MobState.Dead)
                continue;

            // if not in space, check for being indoors
            if (xform.GridUid is { } gridUid && _gridQuery.TryComp(gridUid, out var grid))
            {
                var tile = _map.GetTileRef((gridUid, grid), xform.Coordinates);
                if (!_weather.CanWeatherAffect(gridUid, grid, tile))
                    continue;
            }

            if (_whitelist.IsWhitelistFailOrNull(weather.DamageBlacklist, uid))
                _damageable.TryChangeDamage(uid, damage, interruptsDoAfters: false);
        }
    }

    // Ratbite Begin: Add Atmosphere Weather Updating
    private void UpdateWeatherAtmosphere(EntityUid uid, WeatherComponent weatherComp, ProtoId<WeatherPrototype> id)
    {
        if (!TryComp<MapAtmosphereComponent>(uid, out var map))
            return;

        var weather = _proto.Index(id);
        if (weather.NewMixture is not { } newMixture)
            return;

        if (map.Mixture == newMixture)
            return;

        // Assumes this runs first, might not work
        weatherComp.OldMixture ??= map.Mixture;

        _atmos.SetMapGasMixture(uid, newMixture, map);
    }

    private void ResetWeatherAtmosphere(EntityUid uid, WeatherComponent weather)
    {
        if (!TryComp<MapAtmosphereComponent>(uid, out var map))
            return;

        if (weather.OldMixture is not { } oldMixture)
            return;

        if (map.Mixture == oldMixture)
            return;

        _atmos.SetMapGasMixture(uid, oldMixture, map);
    }
    // Ratbite End
}
