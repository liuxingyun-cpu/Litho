using Prism.Commands;
using Prism.Mvvm;
using Prism.Navigation.Regions;

namespace Litho.Modules.Shell.ViewModels;

public class ShellViewModel : BindableBase
{
    //Ã·Ωª≤‚ ‘
    private readonly IRegionManager _regionManager;

    public DelegateCommand<string> NavigateCommand { get; }

    public ShellViewModel(IRegionManager regionManager)
    {
        _regionManager = regionManager;
        NavigateCommand = new DelegateCommand<string>(Navigate);
    }

    private void Navigate(string? viewName)
    {
        if (!string.IsNullOrEmpty(viewName))
            _regionManager.RequestNavigate("ContentRegion", viewName);
    }
}
