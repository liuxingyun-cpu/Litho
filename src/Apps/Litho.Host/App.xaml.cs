using System.IO;
using System.Windows;
using Litho.Core.Equipment;
using Litho.Core.Motion;
using Litho.Core.Recipe;
using Litho.Core.SecsGem;
using Litho.Infrastructure.Equipment;
using Litho.Infrastructure.Motion;
using Litho.Infrastructure.Persistence;
using Litho.Infrastructure.SecsGem;
using Litho.Motion.Leadshine;
using Litho.Modules.Equipment;
using Litho.Modules.Motion;
using Litho.Modules.SecsGem;
using Litho.Modules.Shell;
using Litho.Modules.Shell.Views;
using Prism.DryIoc;
using Prism.Ioc;
using Prism.Modularity;
using Serilog;

namespace Litho.Host;

public partial class App : PrismApplication
{
    static App()
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.Console()
            .WriteTo.File("logs/litho-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();
    }

    protected override Window CreateShell()
    {
        return Container.Resolve<ShellView>();
    }

    protected override void RegisterTypes(IContainerRegistry containerRegistry)
    {
        // 轴配置（默认 13 轴）
        containerRegistry.RegisterInstance(EquipmentConfiguration.CreateDefault(13));
        // 运动控制器：默认仿真实现。
        // 切换为真实雷赛卡（Phase 4）：
        //   1) 将下行改为 containerRegistry.RegisterSingleton<IMotionController, LeadshineMotionController>();
        //   2) 将下方 ILeadshineSdk 注册从 SimulatedLeadshineSdk 改为 LtdmcSdk。
        containerRegistry.RegisterSingleton<IMotionController, SimulatedMotionController>();

        // 雷赛 SDK 抽象（LeadshineMotionController 使用）：默认内存模拟，接真实卡时改为 LtdmcSdk。
        containerRegistry.RegisterInstance(new LeadshineConnectionOptions { AxisCount = 13 });
        containerRegistry.RegisterSingleton<ILeadshineSdk, SimulatedLeadshineSdk>();

        // 设备状态机 + 设备控制器（状态机/报警/看门狗）
        containerRegistry.RegisterSingleton<IEquipmentStateMachine, EquipmentStateMachine>();
        containerRegistry.RegisterSingleton<IEquipmentController, EquipmentController>();

        // 配方仓储：SQLite（版本化 + 哈希 + 审计）
        var dbPath = Path.Combine(AppContext.BaseDirectory, "data", "litho.db");
        containerRegistry.RegisterInstance<IRecipeRepository>(new SqliteRecipeRepository(dbPath));

        // SECS/GEM（E37 HSMS + E5 报文 + E30 行为）：默认被动监听 127.0.0.1:5000
        containerRegistry.RegisterInstance(new SecsGemConfiguration());
        containerRegistry.RegisterSingleton<ISecsGemService, GemEquipmentService>();
    }

    protected override void ConfigureModuleCatalog(IModuleCatalog moduleCatalog)
    {
        moduleCatalog.AddModule<ShellModule>();
        moduleCatalog.AddModule<MotionModule>();
        moduleCatalog.AddModule<EquipmentModule>();
        moduleCatalog.AddModule<SecsGemModule>();
    }

    protected override void OnInitialized()
    {
        WireGlobalExceptionHandlers();
        base.OnInitialized();
    }

    /// <summary>防“死机”兜底：未处理异常统一记日志，UI 线程异常不再直接崩溃进程。</summary>
    private void WireGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error(e.ExceptionObject as Exception, "AppDomain 未处理异常");

        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error(e.Exception, "Dispatcher 未处理异常");
            e.Handled = true;
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "Task 未观察异常");
            e.SetObserved();
        };
    }
}
