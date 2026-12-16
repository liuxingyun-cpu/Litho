using Litho.Modules.Equipment.Views;
using Prism.Ioc;
using Prism.Modularity;

namespace Litho.Modules.Equipment;

/// <summary>设备模块：状态机（Idle/Running/Pause/Error）+ Recipe 管理（Phase 2 实装）。</summary>
public class EquipmentModule : IModule
{
    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterForNavigation<EquipmentView>("EquipmentView");
    }

    public void OnInitialized(IContainerProvider containerProvider)
    {
    }
}
