// One input starts a shot and a performance. Previewing inventory items
// can retarget a joint or the lens, but never restarts the actor's clock.
public enum BayAction { Enter, Tab, Inspect, Return, Repeat, Equip, Protect, Details, Pilot }

public readonly record struct BayCue(BayAction Action, int Pilot, int Group, int Slot,
    bool Mirror = false, bool Rear = false, bool FromBack = false)
{
    public bool Portrait => Rear || Slot is 1 or 11;
    public bool WideTurn => Slot < 0 && Action is BayAction.Enter or BayAction.Tab or BayAction.Return;
    public bool Steps => Slot < 0 && Action is BayAction.Tab or BayAction.Return;
    public bool Spin => Action == BayAction.Tab && Pilot == 2 && Group == 3;
    public bool Confirm => Action is BayAction.Equip or BayAction.Protect;
    public bool Reverse => Group == 1 && FromBack;
    public int Side => Mirror || Slot is 6 or 8 || (Slot < 0 && Reverse) ? -1 : 1;
    public float Tempo => Pilot switch { 0 => 1.08f, 1 => .94f, _ => 1f };
}
