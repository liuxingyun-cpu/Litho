namespace Litho.Core.Motion;

/// <summary>
/// 前馈参数：速度前馈 KffV、加速度前馈 KffA。
/// 前馈用于抵消伺服滞后、降低跟随误差，是“控制质量”的核心调参项。
/// </summary>
public class FeedforwardConfig
{
    /// <summary>速度前馈增益 KffV（0~1，典型 0.8~1.0）。</summary>
    public double VelocityFeedforward { get; set; }

    /// <summary>加速度前馈增益 KffA（0~1，典型 0.2~0.6）。</summary>
    public double AccelerationFeedforward { get; set; }
}
