using Litho.Modules.SecsGem.Views;
using Prism.Ioc;
using Prism.Modularity;

namespace Litho.Modules.SecsGem;

/// <summary>SECS/GEM 模块：HSMS + SECS-II + GEM 行为（Phase 3 实装）。</summary>
public class SecsGemModule : IModule
{
    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterForNavigation<SecsGemView>("SecsGemView");
    }

    public void OnInitialized(IContainerProvider containerProvider)
    {
    }
}
