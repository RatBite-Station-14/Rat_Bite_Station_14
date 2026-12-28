// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._BRatbite.Clown;

[RegisterComponent]
public sealed partial class ClownAllyComponent : Component
{
    [ViewVariables]
    public EntityUid? Clown;

    [DataField]
    public float RetaliationRange = 10f;
}
