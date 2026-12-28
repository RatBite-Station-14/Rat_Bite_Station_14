// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._BRatbite.Clown;

[RegisterComponent]
public sealed partial class ClownComponent : Component
{
    [DataField]
    public FixedPoint2 SlipReward = 1;

    [DataField]
    public FixedPoint2 PieReward = 1;

    [DataField]
    public FixedPoint2 StamcritReward = 3;

    [DataField]
    public FixedPoint2 ThrowReward = 1;

    [DataField]
    public FixedPoint2 KidnapReward = 3;

    [DataField]
    public FixedPoint2 PushReward = 1;

    [DataField]
    public FixedPoint2 ItemPrankReward = 1;

    [DataField]
    public EntProtoId PushHorn = "PushHorn";

    [DataField]
    public float PushStaminaDamage = 25f;

    [DataField]
    public FixedPoint2 VictimCap = 10;

    [DataField]
    public TimeSpan VictimCapWindow = TimeSpan.FromMinutes(3);

    [DataField]
    public TimeSpan StamcritCooldown = TimeSpan.FromSeconds(20);

    [DataField]
    public FixedPoint2 PassiveReward;

    [DataField]
    public TimeSpan PassiveInterval = TimeSpan.FromMinutes(1);

    [DataField]
    public FixedPoint2 MedalReward = 3;

    [DataField]
    public EntProtoId Medal = "ClothingNeckClownmedal";

    [DataField]
    public TimeSpan SlipHitCooldown = TimeSpan.FromSeconds(10);

    [DataField]
    public float OwnerlessRange = 15f;

    [DataField]
    public Dictionary<ProtoId<JobPrototype>, float> JobMultipliers = new()
    {
        { "Janitor", 2f },
        { "SecurityCadet", 2.5f },
        { "SecurityOfficer", 2.5f },
        { "Detective", 2.5f },
        { "Warden", 2.5f },
        { "MedOrderly", 2.5f },
        { "CargoInsurance", 2.5f },
        { "ScicurityGuard", 2.5f },
        { "EngiSentry", 2.5f },
        { "RedsightOverseer", 3.5f },
        { "BlueshieldOfficer", 3.5f },
        { "NanotrasenRepresentative", 3.5f },
        { "HeadOfPersonnel", 3.5f },
        { "ChiefEngineer", 3.5f },
        { "ChiefMedicalOfficer", 3.5f },
        { "ResearchDirector", 3.5f },
        { "Quartermaster", 3.5f },
        { "Captain", 3.5f },
        { "HeadOfSecurity", 3.5f },
        { "CentralCommandOfficial", 5f },
        { "NanotrasenCareerTrainer", 5f },
    };

    [DataField]
    public HashSet<EntProtoId> SlipWeapons = new()
    {
        "BananiumSword",
    };

    [DataField]
    public HashSet<EntProtoId> IgnoredSlippers = new()
    {
        "WhoopieCushion",
    };

    [DataField]
    public HashSet<EntProtoId> Toys = new()
    {
        "ToyHammer",
        "ToySword",
        "FoamBlade",
        "FoamCutlass",
        "CardSword",
        "LollyChopClown",
        "MobClownGoblinAlly",
    };

    [DataField]
    public HashSet<EntProtoId> ThrownPranks = new()
    {
        "Dart",
        "DartBlue",
        "DartPurple",
        "DartYellow",
        "SnapPop",
    };

    [DataField]
    public float RetaliationRange = 10f;

    [DataField]
    public float CommandRange = 30f;

    [DataField]
    public EntProtoId UplinkAction = "ActionOpenClownUplink";

    [ViewVariables]
    public EntityUid? UplinkActionEntity;

    [ViewVariables]
    public TimeSpan NextPassiveReward;

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> VictimWindowEnd = new();

    [ViewVariables]
    public Dictionary<EntityUid, FixedPoint2> VictimEarned = new();

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> NextStamcritReward = new();

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> NextSlipHitReward = new();
}
