using Prism.Events;
using Litho.Core.Motion;

namespace Litho.Core.Events;

/// <summary>轴状态变化广播。</summary>
public class AxisStateChangedEvent : PubSubEvent<AxisStateChangedEvent.Payload>
{
    public record Payload(int Axis, AxisState State);
}
