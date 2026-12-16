using Litho.Modules.Motion.Views;
using Prism.Ioc;
using Prism.Modularity;

namespace Litho.Modules.Motion;

/// <summary>运动控制模块：轴面板（使能/回零/Jog/定位/插补/前馈/跟随误差）。</summary>
public class MotionModule : IModule
{
    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterForNavigation<MotionView>("MotionView");
    }

    public void OnInitialized(IContainerProvider containerProvider)
    {
    }
}
