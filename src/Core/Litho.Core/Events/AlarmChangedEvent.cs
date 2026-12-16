using Prism.Events;
using Litho.Core.Equipment;

namespace Litho.Core.Events;

/// <summary>报警新增/状态变化广播。</summary>
public class AlarmChangedEvent : PubSubEvent<AlarmChangedEvent.Payload>
{
    public record Payload(EquipmentAlarm Alarm);
}
