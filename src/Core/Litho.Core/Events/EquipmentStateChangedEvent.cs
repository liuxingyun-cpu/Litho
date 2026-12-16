using Prism.Events;
using Litho.Core.Equipment;

namespace Litho.Core.Events;

/// <summary>设备状态变化广播（UI / SECS-GEM 订阅）。</summary>
public class EquipmentStateChangedEvent : PubSubEvent<EquipmentStateChangedEvent.Payload>
{
    public record Payload(EquipmentState From, EquipmentState To, EquipmentCommand Command);
}
