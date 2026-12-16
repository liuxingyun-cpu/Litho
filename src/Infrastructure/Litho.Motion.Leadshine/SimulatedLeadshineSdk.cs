namespace Litho.Motion.Leadshine;

/// <summary>
/// 内存模拟雷赛 SDK：位置按一阶逼近目标（无真实伺服动力学），
/// 供 <see cref="LeadshineMotionController"/> 单元测试与真实卡接入前联调。
/// 速度模式用 NaN 目标表示“连续运动”（无终点）。
/// </summary>
public class SimulatedLeadshineSdk : ILeadshineSdk
{
    private sealed class Axis
    {
        public bool Enabled;
        public bool Homed;
        public double Command;   // 指令位置（点位模式立即到位）
        public double Actual;    // 实际位置（逐步逼近）
        public double Target;    // 目标位置；NaN = 速度模式
        public double Velocity;
    }

    private readonly object _gate = new();
    private Axis[] _axes = Array.Empty<Axis>();

    public int AxisCount { get; private set; }

    public void Initialize(LeadshineConnectionOptions options)
    {
        lock (_gate)
        {
            AxisCount = options.AxisCount;
            _axes = new Axis[AxisCount];
            for (int i = 0; i < AxisCount; i++)
                _axes[i] = new Axis();
        }
    }

    public void Shutdown()
    {
        lock (_gate)
        {
            _axes = Array.Empty<Axis>();
            AxisCount = 0;
        }
    }

    public void EnableAxis(int axis)
    {
        lock (_gate) _axes[axis].Enabled = true;
    }

    public void DisableAxis(int axis)
    {
        lock (_gate)
        {
            _axes[axis].Enabled = false;
            _axes[axis].Velocity = 0;
        }
    }

    public void Home(int axis, double speed)
    {
        lock (_gate)
        {
            var a = _axes[axis];
            a.Target = 0;
            a.Homed = true;
        }
    }

    public void MoveAbsolute(int axis, double position, double velocity, double acceleration, double deceleration)
    {
        lock (_gate)
        {
            var a = _axes[axis];
            a.Target = position;
            a.Command = position;
        }
    }

    public void MoveVelocity(int axis, double velocity, double acceleration)
    {
        lock (_gate)
        {
            var a = _axes[axis];
            a.Velocity = velocity;
            a.Target = double.NaN; // 速度模式
        }
    }

    public void Stop(int axis, bool decel)
    {
        lock (_gate)
        {
            var a = _axes[axis];
            a.Target = a.Actual;
            a.Velocity = 0;
        }
    }

    public void SetPosition(int axis, double position)
    {
        lock (_gate)
        {
            var a = _axes[axis];
            a.Command = position;
            a.Actual = position;
            a.Target = position;
        }
    }

    public void SetFeedforward(int axis, double velocityFeedforward, double accelerationFeedforward)
    {
        // 内存模拟：前馈不参与动力学，仅记录（可扩展为降低模拟跟随误差）。
    }

    public double GetCommandPosition(int axis)
    {
        lock (_gate) { Advance(); return _axes[axis].Command; }
    }

    public double GetActualPosition(int axis)
    {
        lock (_gate) { Advance(); return _axes[axis].Actual; }
    }

    public double GetVelocity(int axis)
    {
        lock (_gate) { Advance(); return _axes[axis].Velocity; }
    }

    public LeadshineAxisStatus GetAxisStatus(int axis)
    {
        lock (_gate)
        {
            Advance();
            var a = _axes[axis];
            bool inMotion = double.IsNaN(a.Target)
                ? Math.Abs(a.Velocity) > 1e-9
                : Math.Abs(a.Target - a.Actual) > 1e-6;
            return new LeadshineAxisStatus(a.Enabled, inMotion, !inMotion, false, a.Homed, false, false);
        }
    }

    private void Advance()
    {
        foreach (var a in _axes)
        {
            if (double.IsNaN(a.Target))
            {
                // 速度模式：位置按速度推进
                if (Math.Abs(a.Velocity) > 1e-9)
                    a.Actual += a.Velocity * 0.002;
            }
            else
            {
                double diff = a.Target - a.Actual;
                if (Math.Abs(diff) > 1e-6)
                {
                    double step = Math.Sign(diff) * Math.Min(Math.Abs(diff), 0.5);
                    a.Actual += step;
                    a.Velocity = Math.Sign(diff) * 50;
                }
                else
                {
                    a.Actual = a.Target;
                    a.Velocity = 0;
                }
            }
        }
    }

    public void Dispose() => Shutdown();
}
