using System.Windows.Controls;
using OdooPosLogin.ViewModels;

namespace OdooPosLogin;

public partial class InventoryTrackingView : UserControl
{
    public InventoryTrackingViewModel VM => (InventoryTrackingViewModel)DataContext;

    public InventoryTrackingView()
    {
        InitializeComponent();
    }

    public Task ReloadAsync() => VM.ReloadAsync();
}
