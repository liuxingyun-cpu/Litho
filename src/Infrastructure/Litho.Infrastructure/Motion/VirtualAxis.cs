using Litho.Core.Motion;

namespace Litho.Infrastructure.Motion;

/// <summary>
/// 虚拟轴：梯形速度规划生成“指令位置”，叠加“位置环 + 速度环 + 速度/加速度前馈”的简化伺服模型，
/// 得到“实际位置”与“跟随误差”。用于演示控制质量——速度/加速度/前馈如何影响跟随误差。
/// </summary>
public class VirtualAxis
{
    private enum Mode { Idle, PointToPoint, Velocity }

    private Mode _mode = Mode.Idle;
    private AxisState _state = AxisState.Disabled;

    // 指令侧（梯形规划器）
    private double _cmdPos;
    private double _cmdVel;
    private double _cmdAcc;
    private double _target;                 // 点对点：目标位置；速度模式：目标速度
    private MotionProfile _profile = new();

    // 实际侧（伺服模型）
    private double _actPos;
    private double _actVel;

    // 伺服参数
    private const double PositionGain = 250.0;   // 位置环增益 Kp (1/s)
    private const double VelocityTau = 0.002;    // 速度环时间常数 (s)
    private FeedforwardConfig _ff = new();

    public int Index { get; }
    public string Name { get; }

    public AxisState State => _state;
    public double CommandPosition => _cmdPos;
    public double ActualPosition => _actPos;
    public double CommandVelocity => _cmdVel;

    /// <summary>跟随误差（指令位置 - 实际位置），是衡量控制质量的核心指标。</summary>
    public double FollowingError => _cmdPos - _actPos;

    public VirtualAxis(int index, string name)
    {
        Index = index;
        Name = name;
    }

    public void Enable()
    {
        if (_state != AxisState.Disabled) return;
        _state = AxisState.StandStill;
    }

    public void Disable()
    {
        _mode = Mode.Idle;
        _cmdVel = 0;
        _cmdAcc = 0;
        _actVel = 0;
        _state = AxisState.Disabled;
    }

    public void Home(MotionProfile profile)
    {
        if (_state == AxisState.Disabled) return;
        _state = AxisState.Homing;
        _cmdVel = 0;
        _cmdAcc = 0;
        MoveToInternal(0.0, profile);
    }

    public void MoveTo(double target, MotionProfile profile)
    {
        if (_state == AxisState.Disabled) return;
        MoveToInternal(target, profile);
    }

    private void MoveToInternal(double target, MotionProfile profile)
    {
        _target = target;
        _profile = profile.Clone();
        _mode = Mode.PointToPoint;
        _cmdAcc = 0;
        if (_state != AxisState.Homing)
            _state = AxisState.Moving;
    }

    public void MoveVelocity(double velocity, MotionProfile profile)
    {
        if (_state == AxisState.Disabled) return;
        _target = velocity;
        _profile = profile.Clone();
        _mode = Mode.Velocity;
        _state = Math.Abs(velocity) > 1e-9 ? AxisState.Moving : AxisState.StandStill;
    }

    public void Stop(bool decel)
    {
        if (_mode == Mode.Velocity && decel)
        {
            _target = 0.0; // 按加速度斜坡减速到 0
            return;
        }
        _cmdVel = 0;
        _cmdAcc = 0;
        _mode = Mode.Idle;
        _state = AxisState.StandStill;
    }

    public void SetFeedforward(FeedforwardConfig ff) => _ff = ff;

    public void Update(double dt)
    {
        if (_state == AxisState.Disabled || dt <= 0) return;
        UpdateCommand(dt);
        UpdateServo(dt);
    }

    private void UpdateCommand(double dt)
    {
        if (_mode == Mode.PointToPoint)
        {
            double remaining = _target - _cmdPos;
            double distToGo = Math.Abs(remaining);
            if (distToGo < 1e-6)
            {
                _cmdVel = 0;
                _cmdAcc = 0;
                _cmdPos = _target;
                _mode = Mode.Idle;
                _state = AxisState.StandStill;
                return;
            }

            double dir = Math.Sign(remaining);
            double vmax = Math.Abs(_profile.Velocity);
            double acc = Math.Abs(_profile.Acceleration);
            double dec = Math.Abs(_profile.Deceleration);
            double stopDist = _cmdVel * _cmdVel / (2.0 * dec);
            double prevVel = _cmdVel;

            if (stopDist >= distToGo)
            {
                _cmdVel -= dec * dt;
                if (_cmdVel < 0) _cmdVel = 0;
            }
            else
            {
                _cmdVel += acc * dt;
                if (_cmdVel > vmax) _cmdVel = vmax;
            }

            _cmdAcc = (_cmdVel - prevVel) / dt;
            _cmdPos += _cmdVel * dir * dt;

            if ((dir > 0 && _cmdPos >= _target) || (dir < 0 && _cmdPos <= _target))
            {
                _cmdPos = _target;
                _cmdVel = 0;
                _cmdAcc = 0;
                _mode = Mode.Idle;
                _state = AxisState.StandStill;
            }
        }
        else if (_mode == Mode.Velocity)
        {
            double tv = _target;
            double err = tv - _cmdVel;
            double maxDv = Math.Abs(_profile.Acceleration) * dt;
            double dv = Math.Clamp(err, -maxDv, maxDv);
            double prevVel = _cmdVel;
            _cmdVel += dv;
            _cmdAcc = dv / dt;
            _cmdPos += _cmdVel * dt;

            if (Math.Abs(err) < 1e-9 && Math.Abs(tv) < 1e-9)
            {
                _mode = Mode.Idle;
                _state = AxisState.StandStill;
            }
            _ = prevVel;
        }
    }

    private void UpdateServo(double dt)
    {
        // 简化伺服：位置环(比例) + 速度/加速度前馈 → 速度环一阶滞后
        double posErr = _cmdPos - _actPos;
        double velCmd = PositionGain * posErr
                        + _ff.VelocityFeedforward * _cmdVel
                        + _ff.AccelerationFeedforward * _cmdAcc * VelocityTau;
        double alpha = dt / (VelocityTau + dt);
        _actVel += (velCmd - _actVel) * alpha;
        _actPos += _actVel * dt;
    }
}
