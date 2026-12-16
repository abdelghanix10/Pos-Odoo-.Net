using System.Windows;
using System.Windows.Controls;
using OdooPosLogin.ViewModels;

namespace OdooPosLogin;

public partial class PosWastageStockView : UserControl
{
    public PosWastageStockView()
    {
        InitializeComponent();
    }

    private void ProductsArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DataContext is PosRegisterViewModel vm)
        {
            vm.UpdateWastageViewportWidth(e.NewSize.Width);
        }
    }
}
