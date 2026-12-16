// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Wires;
using Content.Shared._BRatbite.Machines;

namespace Content.IntegrationTests.Tests.Construction.Interaction;

public sealed class MachineConstruction : InteractionTest
{
    private const string MachineFrame = "MachineFrame";
    private const string Unfinished = "UnfinishedMachineFrame";
    private const string ProtolatheBoard = "ProtolatheMachineCircuitboard";
    private const string Protolathe = "Protolathe";
    private const string Beaker = "Beaker";

    [Test]
    public async Task ConstructProtolathe()
    {
        await StartConstruction(MachineFrame);
        await InteractUsing(Steel, 5);
        ClientAssertPrototype(Unfinished, Target);
        await Interact(Wrench, Cable);
        AssertPrototype(MachineFrame);
        await Interact(ProtolatheBoard, Manipulator1, Manipulator1, Manipulator1, Manipulator1, Beaker, Beaker, Screw);
        AssertPrototype(Protolathe);
    }

    [Test]
    public async Task DeconstructProtolathe()
    {
        await StartDeconstruction(Protolathe);
        await Server.WaitPost(() => // Ratbite: account for Bolting/Wires
        {
            var uid = SEntMan.GetEntity(Target!.Value);
            var boltable = SEntMan.GetComponent<BoltableMachineComponent>(uid);
            var wireComp = SEntMan.GetComponent<WiresComponent>(uid);
            boltable.Bolted = false;
            SEntMan.RemoveComponent<WiresComponent>(uid);
            SEntMan.Dirty(uid, wireComp);
            SEntMan.Dirty(uid, boltable);
        });
        await RunTicks(5);
        await Interact(Screw, Pry);
        AssertPrototype(MachineFrame);
        await Interact(Pry, Cut);
        AssertPrototype(Unfinished);
        await Interact(Wrench, Screw);
        AssertDeleted();
        await AssertEntityLookup(
            (Steel, 5),
            (Cable, 1),
            (Beaker, 2),
            (Manipulator1, 4),
            (ProtolatheBoard, 1));
    }

    [Test]
    public async Task ChangeMachine()
    {
        // Partially deconstruct a protolathe.
        await SpawnTarget(Protolathe);
        await Server.WaitPost(() => // Ratbite: account for Bolting/Wires
        {
            var uid = SEntMan.GetEntity(Target!.Value);
            var boltable = SEntMan.GetComponent<BoltableMachineComponent>(uid);
            var wireComp = SEntMan.GetComponent<WiresComponent>(uid);
            boltable.Bolted = false;
            SEntMan.RemoveComponent<WiresComponent>(uid);
            SEntMan.Dirty(uid, wireComp);
            SEntMan.Dirty(uid, boltable);
        });
        await RunTicks(5);
        await Interact(Screw, Pry, Pry);
        AssertPrototype(MachineFrame);

        // Change it into an autolathe
        await InteractUsing("AutolatheMachineCircuitboard");
        AssertPrototype(MachineFrame);
        await Interact(Manipulator1, Manipulator1, Manipulator1, Manipulator1, Glass, Screw);
        AssertPrototype("Autolathe");
    }
}
