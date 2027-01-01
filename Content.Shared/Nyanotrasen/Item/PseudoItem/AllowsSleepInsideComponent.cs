// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared.Nyanotrasen.Item.PseudoItem;

/// <summary>
///     Signifies that pseudo-item creatures can sleep inside the container to which this component is applied.
/// </summary>
[RegisterComponent, NetworkedComponent] // Ratbite: Adds NetworkedComponent
public sealed partial class AllowsSleepInsideComponent : Component
{
}
