// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Maths.FixedPoint;

namespace Content.Shared._BRatbite.Clown;

[RegisterComponent]
public sealed partial class ClownGoldenSoapComponent : Component
{
    [DataField]
    public FixedPoint2 PassiveReward = 3;
}
