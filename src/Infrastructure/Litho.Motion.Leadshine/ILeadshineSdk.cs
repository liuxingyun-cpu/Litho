namespace Litho.Motion.Leadshine;

/// <summary>
/// 雷赛 SDK 抽象：把 P/Invoke（LTDMC.dll / LTDMC.cs）细节隔离在具体实现之后。
/// 统一使用物理单位（位置 mm、速度 mm/s、加速度 mm/s²），由实现负责脉冲换算。
/// 实现：
/// - <see cref="LtdmcSdk"/>：真实卡 P/Invoke（签名需以官方 LTDMC.cs 为准）。
/// - <see cref="SimulatedLeadshineSdk"/>：内存模拟（单元测试 / 真实卡接入前联调）。
/// </summary>
public interface ILeadshineSdk : IDisposable
{
    void Initialize(LeadshineConnectionOptions options);
    void Shutdown();

    /// <summary>初始化后可用轴数。</summary>
    int AxisCount { get; }

    void EnableAxis(int axis);
    void DisableAxis(int axis);

    /// <summary>发起回零（异步，进度经 <see cref="GetAxisStatus"/> 轮询反馈）。</summary>
    void Home(int axis, double speed);

    void MoveAbsolute(int axis, double position, double velocity, double acceleration, double deceleration);
    void MoveVelocity(int axis, double velocity, double acceleration);
    void Stop(int axis, bool decel);

    /// <summary>位置清零/置位（设当前位置为指定值）。</summary>
    void SetPosition(int axis, double position);

    /// <summary>设置速度前馈/加速度前馈（映射伺服 CiA 402 前馈参数）。</summary>
    void SetFeedforward(int axis, double velocityFeedforward, double accelerationFeedforward);

    double GetCommandPosition(int axis);
    double GetActualPosition(int axis);
    double GetVelocity(int axis);
    LeadshineAxisStatus GetAxisStatus(int axis);
}
