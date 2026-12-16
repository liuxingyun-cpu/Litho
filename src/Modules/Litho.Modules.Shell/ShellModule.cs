using Prism.Ioc;
using Prism.Modularity;
using Prism.Navigation.Regions;

namespace Litho.Modules.Shell;

/// <summary>外壳模块：主窗口 + Region 划分 + 导航。</summary>
public class ShellModule : IModule
{
    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        // ShellView 作为主窗口，由 Host 的 CreateShell 直接解析，无需注册导航。
    }

    public void OnInitialized(IContainerProvider containerProvider)
    {
        var regionManager = containerProvider.Resolve<IRegionManager>();
        regionManager.RequestNavigate("ContentRegion", "MotionView");
    }
}
