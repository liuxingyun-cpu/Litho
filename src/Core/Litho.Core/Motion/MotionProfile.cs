namespace Litho.Core.Motion;

/// <summary>
/// 运动规划参数（单位约定：位置 mm，速度 mm/s，加速度 mm/s²，Jerk mm/s³）。
/// Jerk = 0 表示梯形速度规划，Jerk &gt; 0 表示 S 曲线规划。
/// </summary>
public class MotionProfile
{
    public double Velocity { get; set; } = 100.0;
    public double Acceleration { get; set; } = 500.0;
    public double Deceleration { get; set; } = 500.0;
    public double Jerk { get; set; } = 0.0;

    public MotionProfile Clone() => new()
    {
        Velocity = Velocity,
        Acceleration = Acceleration,
        Deceleration = Deceleration,
        Jerk = Jerk,
    };
}
