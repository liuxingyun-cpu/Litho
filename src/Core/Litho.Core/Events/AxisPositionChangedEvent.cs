using Prism.Events;

namespace Litho.Core.Events;

/// <summary>轴位置/速度/跟随误差周期性广播（UI 订阅刷新）。</summary>
public class AxisPositionChangedEvent : PubSubEvent<AxisPositionChangedEvent.Payload>
{
    public record Payload(int Axis, double CommandPosition, double ActualPosition, double Velocity, double FollowingError);
}
