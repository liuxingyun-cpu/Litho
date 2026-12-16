namespace Litho.Core.Equipment;

public class EquipmentStateChangedEventArgs : EventArgs
{
    public EquipmentState From { get; }
    public EquipmentState To { get; }
    public EquipmentCommand Command { get; }

    public EquipmentStateChangedEventArgs(EquipmentState from, EquipmentState to, EquipmentCommand command)
    {
        From = from;
        To = to;
        Command = command;
    }
}
