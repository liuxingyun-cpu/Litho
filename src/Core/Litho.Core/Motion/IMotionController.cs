namespace Litho.Core.Motion;

/// <summary>
/// 运动控制抽象，语义对齐 PLCopen 运动规范（CiA 402）：
/// 使能 / 回零 / Jog / 绝对定位 / 速度模式 / 停止 / 轨迹插补 / 前馈。
/// 具体实现：SimulatedMotionController（仿真轴模型）、LeadshineMotionController（雷赛 EtherCAT 卡）。
/// 位置/状态变化通过 Prism EventAggregator 广播（见 Litho.Core.Events）。
/// </summary>
public interface IMotionController : IDisposable
{
    int AxisCount { get; }

    /// <summary>控制器是否已初始化并运行（设备看门狗健康检查用）。</summary>
    bool IsInitialized { get; }

    /// <summary>初始化控制器（打开总线/卡、建周期任务）。</summary>
    void Initialize();

    /// <summary>关闭控制器（释放总线/卡、停止周期任务）。</summary>
    void Shutdown();

    void EnableAxis(int axis);
    void DisableAxis(int axis);
    void HomeAxis(int axis);

    /// <summary>绝对定位（点到点，按 profile 规划速度/加速度）。</summary>
    void MoveAbsolute(int axis, double position, MotionProfile profile);

    /// <summary>速度模式（连续运动）。</summary>
    void MoveVelocity(int axis, double velocity);

    /// <summary>点动。</summary>
    void Jog(int axis, double velocity, bool positive);

    /// <param name="decel">true 按减速度斜坡停止，false 立即停止。</param>
    void Stop(int axis, bool decel);
    void StopAll();

    /// <summary>多轴直线插补（联动）。axes 与 targets 长度一致。</summary>
    void LinearInterpolation(int[] axes, double[] targets, MotionProfile profile);

    /// <summary>圆弧插补（XY 平面 + 可选 Z 轴同步）。</summary>
    void CircularInterpolation(int[] axes, double[] center, double[] end, MotionProfile profile);

    void SetFeedforward(int axis, FeedforwardConfig ff);

    double GetCommandPosition(int axis);
    double GetActualPosition(int axis);
    double GetVelocity(int axis);
    double GetFollowingError(int axis);
    AxisState GetAxisState(int axis);
}
