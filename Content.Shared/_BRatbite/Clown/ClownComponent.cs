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
    public EntProtoId PushHorn = "PushHorn";

    // prevent farming your friends, or atleast making it more annoying to do

    [DataField]
    public FixedPoint2 VictimCap = 5;

    [DataField]
    public TimeSpan VictimCapWindow = TimeSpan.FromMinutes(3);

    [DataField]
    public TimeSpan StamcritCooldown = TimeSpan.FromSeconds(20);

    [DataField]
    public Dictionary<ProtoId<JobPrototype>, float> JobMultipliers = new()
    {
        { "SecurityCadet", 2f },
        { "SecurityOfficer", 2f },
        { "Detective", 2f },
        { "Warden", 2f },
        { "RedsightOverseer", 2.5f },
        { "BlueshieldOfficer", 2.5f },
        { "NanotrasenRepresentative", 2.5f },
        { "HeadOfPersonnel", 2.5f },
        { "ChiefEngineer", 2.5f },
        { "ChiefMedicalOfficer", 2.5f },
        { "ResearchDirector", 2.5f },
        { "Quartermaster", 2.5f },
        { "Captain", 3f },
        { "HeadOfSecurity", 3f },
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
    public float CommandRange = 15f;

    [DataField]
    public EntProtoId UplinkAction = "ActionOpenClownUplink";

    [ViewVariables]
    public EntityUid? UplinkActionEntity;

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> VictimWindowEnd = new();

    [ViewVariables]
    public Dictionary<EntityUid, FixedPoint2> VictimEarned = new();

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> NextStamcritReward = new();
}
