using System.Runtime.InteropServices;

namespace Litho.Motion.Leadshine;

/// <summary>
/// 真实雷赛卡 SDK 适配（P/Invoke LTDMC.dll）。
/// 函数签名与官方头文件 LTDMC.cs（命名空间 csLTDMC，2023-12-18 版，DMC-E3000 系列）一致。
/// 使用 _unit 后缀函数（物理单位：位置 mm、速度 mm/s、加速度换算为时间 s），无需脉冲换算；
/// 前提是已在 Motion 调试软件中完成 EtherCAT 从站配置与电子齿轮/单位标定并下载到卡。
/// </summary>
public class LtdmcSdk : ILeadshineSdk
{
    private const string Dll = "LTDMC.dll";
    private const CallingConvention Std = CallingConvention.StdCall;

    private ushort _cardId;
    private bool _initialized;

    public int AxisCount { get; private set; }

    // ==================== 板卡初始化/关闭 ====================

    [DllImport(Dll, EntryPoint = "dmc_board_init", CallingConvention = Std, CharSet = CharSet.Ansi)]
    private static extern short dmc_board_init();

    [DllImport(Dll, EntryPoint = "dmc_board_close", CallingConvention = Std, CharSet = CharSet.Ansi)]
    private static extern short dmc_board_close();

    [DllImport(Dll, EntryPoint = "dmc_get_CardInfList", CallingConvention = Std, CharSet = CharSet.Ansi)]
    private static extern short dmc_get_CardInfList(ref ushort CardNum, uint[] CardTypeList, ushort[] CardIdList);

    // ==================== 伺服使能 ====================

    [DllImport(Dll, EntryPoint = "dmc_set_sevon_enable", CallingConvention = Std)]
    private static extern short dmc_set_sevon_enable(ushort CardNo, ushort axis, ushort on_off);

    [DllImport(Dll, EntryPoint = "dmc_get_sevon_enable", CallingConvention = Std)]
    private static extern short dmc_get_sevon_enable(ushort CardNo, ushort axis);

    // ==================== 速度参数 / 点位运动 ====================

    [DllImport(Dll, EntryPoint = "dmc_set_profile_unit", CallingConvention = Std)]
    private static extern short dmc_set_profile_unit(ushort CardNo, ushort Axis, double Min_Vel, double Max_Vel, double Tacc, double Tdec, double Stop_Vel);

    [DllImport(Dll, EntryPoint = "dmc_pmove_unit", CallingConvention = Std)]
    private static extern short dmc_pmove_unit(ushort CardNo, ushort axis, double Dist, ushort posi_mode);

    [DllImport(Dll, EntryPoint = "dmc_vmove", CallingConvention = Std)]
    private static extern short dmc_vmove(ushort CardNo, ushort axis, ushort dir);

    [DllImport(Dll, EntryPoint = "dmc_change_speed_unit", CallingConvention = Std)]
    private static extern short dmc_change_speed_unit(ushort CardNo, ushort Axis, double New_Vel, double Taccdec);

    // ==================== 回零 ====================

    [DllImport(Dll, EntryPoint = "dmc_set_homemode", CallingConvention = Std)]
    private static extern short dmc_set_homemode(ushort CardNo, ushort axis, ushort home_dir, double vel, ushort mode, ushort EZ_count);

    [DllImport(Dll, EntryPoint = "dmc_home_move", CallingConvention = Std)]
    private static extern short dmc_home_move(ushort CardNo, ushort axis);

    // ==================== 位置 ====================

    [DllImport(Dll, EntryPoint = "dmc_set_position_unit", CallingConvention = Std)]
    private static extern short dmc_set_position_unit(ushort CardNo, ushort axis, double pos);

    [DllImport(Dll, EntryPoint = "dmc_get_position_unit", CallingConvention = Std)]
    private static extern short dmc_get_position_unit(ushort CardNo, ushort axis, ref double pos);

    [DllImport(Dll, EntryPoint = "dmc_get_encoder_unit", CallingConvention = Std)]
    private static extern short dmc_get_encoder_unit(ushort CardNo, ushort axis, ref double pos);

    // ==================== 速度反馈 / 到位 / 停止 ====================

    [DllImport(Dll, EntryPoint = "dmc_read_current_speed_unit", CallingConvention = Std)]
    private static extern short dmc_read_current_speed_unit(ushort CardNo, ushort Axis, ref double current_speed);

    [DllImport(Dll, EntryPoint = "dmc_check_done", CallingConvention = Std)]
    private static extern short dmc_check_done(ushort CardNo, ushort axis);

    [DllImport(Dll, EntryPoint = "dmc_stop", CallingConvention = Std)]
    private static extern short dmc_stop(ushort CardNo, ushort axis, ushort stop_mode);

    [DllImport(Dll, EntryPoint = "dmc_get_stop_reason", CallingConvention = Std)]
    private static extern short dmc_get_stop_reason(ushort CardNo, ushort axis, ref int StopReason);

    // ==================== 前馈 ====================

    [DllImport(Dll, EntryPoint = "dmc_set_feedforward_profile", CallingConvention = Std)]
    private static extern short dmc_set_feedforward_profile(ushort CardNo, ushort Axis, double vel_offset_coef, double tor_offset_coef);

    // ==================== ILeadshineSdk 实现 ====================

    public void Initialize(LeadshineConnectionOptions options)
    {
        var ret = dmc_board_init();
        if (ret <= 0)
            throw new InvalidOperationException($"雷赛卡初始化失败，返回 {ret}");

        ushort cardNum = 0;
        var cardTypeList = new uint[8];
        var cardIdList = new ushort[8];
        var r = dmc_get_CardInfList(ref cardNum, cardTypeList, cardIdList);
        if (r != 0 || cardNum == 0)
            throw new InvalidOperationException($"读取雷赛卡信息失败，错误码 {r}");

        _cardId = cardIdList[0];
        AxisCount = options.AxisCount;
        _initialized = true;
    }

    public void Shutdown()
    {
        if (_initialized)
            dmc_board_close();
        _initialized = false;
    }

    public void EnableAxis(int axis)
    {
        EnsureReady();
        dmc_set_sevon_enable(_cardId, (ushort)axis, 1);
    }

    public void DisableAxis(int axis)
    {
        EnsureReady();
        dmc_set_sevon_enable(_cardId, (ushort)axis, 0);
    }

    public void Home(int axis, double speed)
    {
        EnsureReady();
        // mode 回零方式对齐 CiA 402（1~35）；此处默认 1，可按机械原点配置调整。
        dmc_set_homemode(_cardId, (ushort)axis, 0, speed, 1, 0);
        dmc_home_move(_cardId, (ushort)axis);
    }

    public void MoveAbsolute(int axis, double position, double velocity, double acceleration, double deceleration)
    {
        EnsureReady();
        // 加速度(mm/s²) → 加减速时间(s)；Stop_Vel 停速设为 0
        double tacc = acceleration > 0 ? velocity / acceleration : 0.1;
        double tdec = deceleration > 0 ? velocity / deceleration : 0.1;
        dmc_set_profile_unit(_cardId, (ushort)axis, 0, velocity, tacc, tdec, 0);
        dmc_pmove_unit(_cardId, (ushort)axis, position, 1); // posi_mode: 1=绝对
    }

    public void MoveVelocity(int axis, double velocity, double acceleration)
    {
        EnsureReady();
        double tacc = acceleration > 0 ? Math.Abs(velocity) / acceleration : 0.1;
        dmc_set_profile_unit(_cardId, (ushort)axis, 0, Math.Abs(velocity), tacc, tacc, 0);
        dmc_vmove(_cardId, (ushort)axis, velocity >= 0 ? (ushort)0 : (ushort)1);
    }

    public void Stop(int axis, bool decel)
    {
        EnsureReady();
        dmc_stop(_cardId, (ushort)axis, decel ? (ushort)0 : (ushort)1);
    }

    public void SetPosition(int axis, double position)
    {
        EnsureReady();
        dmc_set_position_unit(_cardId, (ushort)axis, position);
    }

    public void SetFeedforward(int axis, double velocityFeedforward, double accelerationFeedforward)
    {
        EnsureReady();
        // vel_offset_coef = 速度前馈 KffV；tor_offset_coef = 转矩前馈 ≈ 加速度前馈 KffA
        dmc_set_feedforward_profile(_cardId, (ushort)axis, velocityFeedforward, accelerationFeedforward);
    }

    public double GetCommandPosition(int axis)
    {
        EnsureReady();
        double pos = 0;
        dmc_get_position_unit(_cardId, (ushort)axis, ref pos);
        return pos;
    }

    public double GetActualPosition(int axis)
    {
        EnsureReady();
        double pos = 0;
        dmc_get_encoder_unit(_cardId, (ushort)axis, ref pos);
        return pos;
    }

    public double GetVelocity(int axis)
    {
        EnsureReady();
        double speed = 0;
        dmc_read_current_speed_unit(_cardId, (ushort)axis, ref speed);
        return speed;
    }

    public LeadshineAxisStatus GetAxisStatus(int axis)
    {
        EnsureReady();
        bool enabled = dmc_get_sevon_enable(_cardId, (ushort)axis) == 1;
        bool inMotion = dmc_check_done(_cardId, (ushort)axis) == 0;

        int stopReason = 0;
        dmc_get_stop_reason(_cardId, (ushort)axis, ref stopReason);
        // 停止原因非 0 视为异常停止（限位/报警）；具体码值与正常停止的区分在联调时按手册细化。
        bool error = stopReason != 0;

        return new LeadshineAxisStatus(enabled, inMotion, !inMotion, error, false, false, false);
    }

    private void EnsureReady()
    {
        if (!_initialized)
            throw new InvalidOperationException("雷赛 SDK 未初始化，请先调用 Initialize()。");
    }

    public void Dispose() => Shutdown();
}
