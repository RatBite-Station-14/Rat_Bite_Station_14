using System;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;


namespace Content.Shared._BRatbite.Singularity;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BlockParticleAcceleratorComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public bool Enabled = true;
}
