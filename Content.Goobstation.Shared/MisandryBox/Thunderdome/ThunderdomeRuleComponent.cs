using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Whitelist;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Goobstation.Shared.MisandryBox.Thunderdome;

[DataDefinition]
public sealed partial class ThunderdomeWeaponLoadout
{
    [DataField(required: true)]
    public string Gear = string.Empty;

    [DataField(required: true)]
    public string Name = string.Empty;

    [DataField]
    public string Description = string.Empty;

    [DataField(required: true)]
    public string Category = string.Empty;

    [DataField(required: true)]
    public string Sprite = string.Empty;
}

[RegisterComponent]
public sealed partial class ThunderdomeRuleComponent : Component
{
    [DataField]
    public MapId? ArenaMap;

    [DataField]
    public HashSet<EntityUid> ArenaGrids = new();

    [DataField]
    public HashSet<NetEntity> Players = new();

    [DataField]
    public Dictionary<NetUserId, int> Kills = new();

    [DataField]
    public Dictionary<NetUserId, int> Deaths = new();

    [DataField]
    public bool Active;

    [DataField]
    public string Gear = "ThunderdomeBaseGear";

    [DataField]
    public List<ThunderdomeWeaponLoadout> WeaponLoadouts = new();

    [DataField]
    public TimeSpan CleanupInterval = TimeSpan.FromSeconds(25);

    [DataField]
    public float SweepDespawnTime = 10f;

    [DataField]
    public TimeSpan NextCleanup;

    // Ratbite Begin:
    [DataField]
    public bool AllowTraits = false;

    // Defaults to default species if species is on the blacklist
    [DataField]
    public HashSet<ProtoId<SpeciesPrototype>> SpeciesBlacklist = [];
    // Ratbite End
}
