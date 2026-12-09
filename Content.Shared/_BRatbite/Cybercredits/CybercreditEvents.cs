using Robust.Shared.Serialization;

namespace Content.Shared._BRatbite.Cybercredits;

[Serializable, NetSerializable]
public sealed class CybercreditBalanceRequestEvent : EntityEventArgs;

[Serializable, NetSerializable]
public sealed class CybercreditBalanceUpdateEvent(int available, int capLeft) : EntityEventArgs
{
    public int Available = available;
    public int CapLeft = capLeft;
}

[Serializable, NetSerializable]
public sealed class CybercreditSetBringInEvent(int amount) : EntityEventArgs
{
    public int Amount = amount;
}

[Serializable, NetSerializable]
public enum CybercreditTerminalUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CybercreditWithdrawMessage(int amount) : BoundUserInterfaceMessage
{
    public int Amount = amount;
}
