using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OdooPosLogin.ViewModels;

namespace OdooPosLogin;

public partial class PosRegisterView : UserControl
{
    public PosRegisterViewModel VM => (PosRegisterViewModel)DataContext;
    private Point _lastMousePosition;

    public PosRegisterView()
    {
        InitializeComponent();

        PreviewKeyDown += PosRegisterView_PreviewKeyDown;
        PreviewMouseDown += (_, _) => VM.RegisterUserActivity();
        PreviewMouseWheel += (_, _) => VM.RegisterUserActivity();
        PreviewTouchDown += (_, _) => VM.RegisterUserActivity();
        PreviewStylusDown += (_, _) => VM.RegisterUserActivity();
        PreviewMouseMove += PosRegisterView_PreviewMouseMove;

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                VM.RegisterUserActivity();
            }
            else
            {
                VM.StopTimersOnHide();
            }
        };
    }

    private void PosRegisterView_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        Point pos = e.GetPosition(this);
        // Only reset idle timer if the mouse actually moved (ignores layout-triggered MouseMove events)
        if (Math.Abs(pos.X - _lastMousePosition.X) > 2.0 || Math.Abs(pos.Y - _lastMousePosition.Y) > 2.0)
        {
            _lastMousePosition = pos;
            VM.RegisterUserActivity();
        }
    }

    private void ProductsScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DataContext is not PosRegisterViewModel vm) return;
        vm.UpdateProductsViewportWidth(e.NewSize.Width);
    }

    private void PosRegisterView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        VM.RegisterUserActivity();

        if (Keyboard.FocusedElement is TextBox)
            return;

        if (VM.IsUnicentaPaymentModalOpen)
        {
            if (e.Key == Key.Enter && VM.CanValidatePayment)
            {
                VM.ValidateUnicentaPaymentCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                VM.CancelUnicentaPaymentModalCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }
        else if (VM.IsUnicentaChangeModalOpen && (e.Key == Key.Enter || e.Key == Key.Escape))
        {
            VM.ConfirmUnicentaChangeModalCommand.Execute(null);
            e.Handled = true;
            return;
        }
        else if (VM.IsUnicentaCloseConfirmModalOpen)
        {
            if (e.Key == Key.Enter)
            {
                VM.ExecuteUnicentaCloseAndReopenCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                VM.CancelUnicentaCloseRegisterCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        if (VM.IsPosLandingScreenOpen || VM.IsOpeningControlModalOpen || VM.IsClosingRegisterModalOpen ||
            VM.IsHamburgerMenuOpen || VM.IsDraftOrdersWarningModalOpen || VM.IsNoteModalOpen)
        {
            return;
        }

        string? keyToken = null;
        if (e.Key >= Key.D0 && e.Key <= Key.D9)
            keyToken = (e.Key - Key.D0).ToString();
        else if (e.Key >= Key.NumPad0 && e.Key <= Key.NumPad9)
            keyToken = (e.Key - Key.NumPad0).ToString();
        else if (e.Key == Key.OemPeriod || e.Key == Key.Decimal)
            keyToken = ".";
        else if (e.Key == Key.Back)
            keyToken = "⌫";

        if (keyToken == null) return;

        if (VM.IsUnicentaPaymentModalOpen)
        {
            VM.PaymentNumpadKeyCommand.Execute(keyToken);
            e.Handled = true;
        }
        else if (VM.IsOdooPaymentViewOpen)
        {
            VM.PaymentNumpadKeyCommand.Execute(keyToken);
            e.Handled = true;
        }
        else if (VM.IsUnicentaRegisterViewActive)
        {
            VM.UnicentaNumpadKeyCommand.Execute(keyToken);
            e.Handled = true;
        }
        else if (VM.IsOdooRegisterViewActive)
        {
            VM.NumpadKeyCommand.Execute(keyToken);
            e.Handled = true;
        }
    }

    // Clicking anywhere on the Change (confirmation) screen background continues the flow.
    // Clicks that originate on a button (Print / Continue) are left to the button itself.
    private void ChangeScreenBackground_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!VM.IsPaymentConfirmationOpen) return;
        if (IsInsideButton(e.OriginalSource as System.Windows.DependencyObject)) return;

        VM.ContinueAfterPaymentCommand.Execute(null);
        e.Handled = true;
    }

    private static bool IsInsideButton(System.Windows.DependencyObject? source)
    {
        while (source != null)
        {
            if (source is System.Windows.Controls.Button) return true;
            source = System.Windows.Media.VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    // Clicking the dark backdrop outside the 3-dot session popup closes it.
    private void HamburgerBackdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource) && VM.IsHamburgerMenuOpen)
        {
            VM.CloseHamburgerMenuCommand.Execute(null);
            e.Handled = true;
        }
    }
}
