using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace OdooPosLogin;

public partial class MainShellView : UserControl
{
    private bool _isSidebarCollapsed = false;
    private readonly double _expandedSidebarWidth = 196.0;
    private readonly double _collapsedSidebarWidth = 58.0;
    
    private bool _isPasswordRevealed = false;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _backupSchedulerTimer;
    private readonly DispatcherTimer _queueRefreshTimer;
    private bool _isLoadingSyncPolicy;
    private bool _isLoadingPrinterSettings;

    // Events to communicate with parent Window
    public event EventHandler? LogoutRequested;

    public string CurrentUser { get; private set; } = "Administrator";
    public PosUserRecord? CurrentPosUser { get; private set; }
    public PosDashboardView DashboardControl => DashboardViewControl;
    public CompanyManagementView CompaniesControl => CompaniesViewControl;
    public PaymentMethodManagementView PaymentMethodsControl => PaymentMethodsViewControl;
    public int LastKnownPendingSyncCount { get; private set; }
    public UserManagementView UsersControl => UsersViewControl;
    public PosCategoryManagementView CategoriesControl => CategoriesViewControl;
    public ProductAttributeManagementView AttributesControl => AttributesViewControl;
    public ProductTagManagementView TagsControl => TagsViewControl;
    public ProductManagementView ProductsControl => ProductsViewControl;
    public ComboChoiceManagementView CombosControl => ComboChoicesViewControl;
    public SessionManagementView SessionsControl => SessionsViewControl;
    public OrderManagementView OrdersControl => OrdersViewControl;
    public PaymentManagementView PaymentsControl => PaymentsViewControl;

    public MainShellView()
    {
        InitializeComponent();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ShellToastBanner.Visibility = Visibility.Collapsed;
        };

        for (int h = 0; h < 24; h++)
        {
            string hh = h.ToString("D2");
            BackupHourComboBox.Items.Add(hh);
            AutoPurgeHourComboBox.Items.Add(hh);
        }
        for (int m = 0; m < 60; m++)
        {
            string mm = m.ToString("D2");
            BackupMinuteComboBox.Items.Add(mm);
            AutoPurgeMinuteComboBox.Items.Add(mm);
        }
        BackupHourComboBox.SelectedItem = "23";
        BackupMinuteComboBox.SelectedItem = "00";
        AutoPurgeHourComboBox.SelectedItem = "23";
        AutoPurgeMinuteComboBox.SelectedItem = "00";

        _backupSchedulerTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
        _backupSchedulerTimer.Tick += async (_, _) =>
        {
            // Backup and purge touch the disk heavily: keep them off the UI thread
            string? createdPath = await Task.Run(() => SqliteDatabaseService.Instance.CheckAndRunScheduledBackupAsync());
            var purgeResult = await Task.Run(() => SqliteDatabaseService.Instance.CheckAndRunScheduledPurgeAsync());

            if (!string.IsNullOrWhiteSpace(createdPath) || purgeResult.HasValue)
            {
                await LoadGeneralAndPrinterSettingsAsync();
                if (purgeResult.HasValue)
                {
                    await RefreshDatabaseCountsAsync();
                }
            }
        };
        _backupSchedulerTimer.Start();
        _ = Task.Run(() => SqliteDatabaseService.Instance.CheckAndRunScheduledBackupAsync());

        UsersViewControl.RequestCloseToPos += (_, _) =>
        {
            SwitchToSettings();
        };

        // Wire Dashboard navigation
        DashboardViewControl.VM.OpenRegisterRequested += async config =>
        {
            bool showOpeningControl = config.IsOpeningControl || config.IsClosed;
            await RegisterViewControl.VM.InitializeRegisterAsync(config, showOpeningControl, CurrentPosUser);
            RegisterViewControl.Visibility = Visibility.Visible;
        };
        RegisterViewControl.VM.ReturnToDashboardRequested += async () =>
        {
            RegisterViewControl.Visibility = Visibility.Collapsed;
            await RefreshActiveViewAfterSyncAsync();
            await RefreshDatabaseCountsAsync();
        };
        RegisterViewControl.VM.LogoutFromPosRequested += () =>
        {
            RegisterViewControl.Visibility = Visibility.Collapsed;
            LogoutRequested?.Invoke(this, EventArgs.Empty);
        };
        DashboardViewControl.VM.ViewOrdersRequested += shopName =>
        {
            SwitchToOrders(shopName);
        };
        DashboardViewControl.VM.ViewSessionsRequested += shopName =>
        {
            SwitchToSessions(shopName);
        };
        DashboardViewControl.VM.ViewPaymentsRequested += shopName =>
        {
            SwitchToPayments(shopName);
        };
        DashboardViewControl.VM.ConfigureShopRequested += config =>
        {
            SwitchToPosSettings(config?.OdooId, openReceiptDesigns: false);
        };

        // Wire POS Settings navigation links
        PosSettingsViewControl.VM.NavigateToPaymentMethodsRequested += () =>
        {
            SwitchToPaymentMethods();
        };
        PosSettingsViewControl.VM.NavigateToCategoriesRequested += () =>
        {
            SwitchToCategories();
        };
        PosSettingsViewControl.VM.NavigateToAttributesRequested += () =>
        {
            SwitchToAttributes();
        };
        PosSettingsViewControl.VM.NavigateToReceiptDesignsRequested += () =>
        {
            SwitchToReceiptDesigns();
        };
        PosSettingsViewControl.VM.SettingsSaved += () =>
        {
            _ = DashboardViewControl.ReloadConfigsFromDatabaseAsync();
        };

        // Wire cross-navigation: Sessions smart buttons to Orders and Payments
        SessionsViewControl.VM.NavigateToOrdersRequested += sessionName =>
        {
            SwitchToOrders(sessionName);
        };
        SessionsViewControl.VM.NavigateToPaymentsRequested += sessionName =>
        {
            SwitchToPayments(sessionName);
        };

        // Refresh counts & timestamps when child views trigger their own sync
        CompaniesViewControl.CompaniesUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        PaymentMethodsViewControl.PaymentMethodsUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        UsersViewControl.UsersUpdated += () => _ = RefreshConfigAndCountsAsync();
        CategoriesViewControl.CategoriesUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        AttributesViewControl.AttributesUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        TagsViewControl.TagsUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        ProductsViewControl.ProductsUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        ProductsViewControl.ViewModel.ProductsOrderChanged += (_, _) =>
        {
            _ = RegisterViewControl.VM.ReloadCatalogAsync();
        };
        ComboChoicesViewControl.CombosUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        DashboardViewControl.VM.ConfigsUpdated += (_, _) => _ = RefreshDatabaseCountsAsync();
        SessionsViewControl.VM.SessionsUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        OrdersViewControl.VM.OrdersUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();
        PaymentsViewControl.VM.PaymentsUpdated += (_, _) => _ = RefreshConfigAndCountsAsync();

        // Live queue counter updates (debounced: the queue fires many events per sync)
        _queueRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _queueRefreshTimer.Tick += async (_, _) =>
        {
            _queueRefreshTimer.Stop();
            await RefreshDatabaseCountsAsync();
        };
        OdooSyncService.Instance.QueueUpdated += () =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                _queueRefreshTimer.Stop();
                _queueRefreshTimer.Start();
            });
        };

        // Listen for live online status updates
        OdooSyncService.Instance.OnlineStatusChanged += isOnline =>
        {
            Dispatcher.Invoke(() =>
            {
                if (isOnline)
                {
                    ConnectionStatusDot.Fill = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));
                    ConnectionStatusText.Text = "Odoo Online";
                }
                else
                {
                    ConnectionStatusDot.Fill = GetSafeBrush("MutedTextBrush", Color.FromRgb(0x9C, 0xA3, 0xAF));
                    ConnectionStatusText.Text = "Offline (Local Mode)";
                }
            });
        };

        _ = LoadSavedConfigAsync();
    }

    private async void OpenPendingSyncQueueWindow_Click(object sender, RoutedEventArgs e)
    {
        var win = new PendingSyncWindow();
        if (Application.Current?.MainWindow != null && Application.Current.MainWindow.IsVisible)
        {
            win.Owner = Application.Current.MainWindow;
        }
        win.ShowDialog();

        await RefreshActiveViewAfterSyncAsync();
        await RefreshDatabaseCountsAsync();
    }

    public void ShutdownTimers()
    {
        _toastTimer.Stop();
        _backupSchedulerTimer.Stop();
        _queueRefreshTimer.Stop();
    }

    private async Task RefreshActiveViewAfterSyncAsync()
    {
        if (RegisterViewControl.Visibility == Visibility.Visible) return;
        if (DashboardViewControl.Visibility == Visibility.Visible)
            await DashboardViewControl.ReloadConfigsFromDatabaseAsync();
        else if (SessionsViewControl.Visibility == Visibility.Visible)
            await SessionsViewControl.ReloadSessionsFromDatabaseAsync(resetDetailView: false);
        else if (OrdersViewControl.Visibility == Visibility.Visible)
            await OrdersViewControl.ReloadOrdersFromDatabaseAsync(resetDetailView: false);
        else if (PaymentsViewControl.Visibility == Visibility.Visible)
            await PaymentsViewControl.ReloadPaymentsFromDatabaseAsync(resetDetailView: false);
    }

    public async Task OnBackgroundSyncCompletedAsync(int syncedCount)
    {
        await RefreshActiveViewAfterSyncAsync();
        await RefreshDatabaseCountsAsync();
        ShowToast($"Synchronized {syncedCount} queued POS transaction(s) with Odoo.");
    }

    public async Task RefreshConfigAndCountsAsync()
    {
        await LoadSavedConfigAsync();
    }

    private async Task LoadSavedConfigAsync()
    {
        try
        {
            var config = await SqliteDatabaseService.Instance.GetOdooConfigAsync();
            CfgServerUrlTextBox.Text = config.ServerUrl;
            CfgDatabaseTextBox.Text = config.DatabaseName;
            CfgUsernameTextBox.Text = config.Username;
            SetCurrentPassword(config.ApiKey ?? "");

            LastSyncedStatusText.Text = string.IsNullOrEmpty(config.LastSyncedAt)
                ? "Last Synced: Never"
                : $"Last Synced: {config.LastSyncedAt}";

            var lastCompSync = await SqliteDatabaseService.Instance.GetLastCompanySyncStatusAsync();
            LastCompaniesSyncedStatusText.Text = string.IsNullOrEmpty(lastCompSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastCompSync}";

            var lastPayMethodSync = await SqliteDatabaseService.Instance.GetLastPaymentMethodSyncStatusAsync();
            LastPaymentMethodsSyncedStatusText.Text = string.IsNullOrEmpty(lastPayMethodSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastPayMethodSync}";

            var lastCatSync = await SqliteDatabaseService.Instance.GetLastCategorySyncStatusAsync();
            LastCategoriesSyncedStatusText.Text = string.IsNullOrEmpty(lastCatSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastCatSync}";

            var lastAttrSync = await SqliteDatabaseService.Instance.GetLastAttributeSyncStatusAsync();
            LastAttributesSyncedStatusText.Text = string.IsNullOrEmpty(lastAttrSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastAttrSync}";

            var lastTagSync = await SqliteDatabaseService.Instance.GetLastTagSyncStatusAsync();
            LastTagsSyncedStatusText.Text = string.IsNullOrEmpty(lastTagSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastTagSync}";

            var lastProdSync = await SqliteDatabaseService.Instance.GetLastProductSyncStatusAsync();
            LastProductsSyncedStatusText.Text = string.IsNullOrEmpty(lastProdSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastProdSync}";

            var lastComboSync = await SqliteDatabaseService.Instance.GetLastComboSyncStatusAsync();
            LastCombosSyncedStatusText.Text = string.IsNullOrEmpty(lastComboSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastComboSync}";

            var lastSessionSync = await SqliteDatabaseService.Instance.GetLastSessionSyncStatusAsync();
            LastSessionsSyncedStatusText.Text = string.IsNullOrEmpty(lastSessionSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastSessionSync}";

            var lastOrderSync = await SqliteDatabaseService.Instance.GetLastOrderSyncStatusAsync();
            LastOrdersSyncedStatusText.Text = string.IsNullOrEmpty(lastOrderSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastOrderSync}";

            var lastPaymentSync = await SqliteDatabaseService.Instance.GetLastPaymentSyncStatusAsync();
            LastPaymentsSyncedStatusText.Text = string.IsNullOrEmpty(lastPaymentSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastPaymentSync}";

            var lastConfigSync = await SqliteDatabaseService.Instance.GetLastPosConfigSyncStatusAsync();
            LastPosConfigsSyncedStatusText.Text = string.IsNullOrEmpty(lastConfigSync)
                ? "Last Synced: Never"
                : $"Last Synced: {lastConfigSync}";

            if (!string.IsNullOrEmpty(config.LastStatus))
            {
                ConnectionStatusText.Text = config.LastStatus;
                if (config.LastStatus.StartsWith("Connected", StringComparison.OrdinalIgnoreCase) ||
                    config.LastStatus.Equals("Odoo Online", StringComparison.OrdinalIgnoreCase))
                {
                    ConnectionStatusDot.Fill = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));
                }
            }

            await RefreshDatabaseCountsAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading Odoo config: {ex.Message}");
        }
    }

    public async Task RefreshDatabaseCountsAsync()
    {
        try
        {
            var counts = await SqliteDatabaseService.Instance.GetDatabaseCountsAsync();

            static string FormatCount(int count) => count == 1 ? "1 record" : $"{count} records";

            CompaniesCountBadgeText.Text = FormatCount(counts.CompaniesCount);
            PaymentMethodsCountBadgeText.Text = FormatCount(counts.PaymentMethodsCount);
            PosConfigsCountBadgeText.Text = FormatCount(counts.PosConfigsCount);
            SessionsCountBadgeText.Text = FormatCount(counts.SessionsCount);
            OrdersCountBadgeText.Text = FormatCount(counts.OrdersCount);
            PaymentsCountBadgeText.Text = FormatCount(counts.PaymentsCount);
            ProductsCountBadgeText.Text = FormatCount(counts.ProductsCount);
            CombosCountBadgeText.Text = FormatCount(counts.CombosCount);
            CategoriesCountBadgeText.Text = FormatCount(counts.CategoriesCount);
            AttributesCountBadgeText.Text = FormatCount(counts.AttributesCount);
            TagsCountBadgeText.Text = FormatCount(counts.TagsCount);
            UsersCountBadgeText.Text = FormatCount(counts.UsersCount);

            SidebarPendingCountText.Text = counts.PendingSyncCount.ToString();
            OpenPendingQueueBtnText.Text = $"Unsynced Queue ({counts.PendingSyncCount})";
            LastKnownPendingSyncCount = counts.PendingSyncCount;
        }
        catch { }
    }

    public async Task ReloadAllChildViewsAsync()
    {
        // Only reload the visible view: the others reload when the user switches to them.
        if (CompaniesViewControl.Visibility == Visibility.Visible)
            await CompaniesViewControl.ReloadCompaniesFromDatabaseAsync(resetDetailView: false);
        else if (PaymentMethodsViewControl.Visibility == Visibility.Visible)
            await PaymentMethodsViewControl.ReloadPaymentMethodsFromDatabaseAsync(resetDetailView: false);
        else if (DashboardViewControl.Visibility == Visibility.Visible)
            await DashboardViewControl.ReloadConfigsFromDatabaseAsync();
        else if (InventoryTrackingViewControl.Visibility == Visibility.Visible)
            await InventoryTrackingViewControl.ReloadAsync();
        else if (SessionsViewControl.Visibility == Visibility.Visible)
            await SessionsViewControl.ReloadSessionsFromDatabaseAsync(resetDetailView: false);
        else if (OrdersViewControl.Visibility == Visibility.Visible)
            await OrdersViewControl.ReloadOrdersFromDatabaseAsync(resetDetailView: false);
        else if (PaymentsViewControl.Visibility == Visibility.Visible)
            await PaymentsViewControl.ReloadPaymentsFromDatabaseAsync(resetDetailView: false);
        else if (ProductsViewControl.Visibility == Visibility.Visible)
            await ProductsViewControl.ReloadProductsFromDatabaseAsync(resetDetailView: false);
        else if (ComboChoicesViewControl.Visibility == Visibility.Visible)
            await ComboChoicesViewControl.ReloadCombosFromDatabaseAsync(resetDetailView: false);
        else if (CategoriesViewControl.Visibility == Visibility.Visible)
            await CategoriesViewControl.ReloadCategoriesFromDatabaseAsync(resetDetailView: false);
        else if (AttributesViewControl.Visibility == Visibility.Visible)
            await AttributesViewControl.ReloadAttributesFromDatabaseAsync(resetDetailView: false);
        else if (TagsViewControl.Visibility == Visibility.Visible)
            await TagsViewControl.ReloadTagsFromDatabaseAsync(resetDetailView: false);
        else if (UsersViewControl.Visibility == Visibility.Visible)
            await UsersViewControl.ReloadUsersFromDatabaseAsync(resetDetailView: false);

        UsersViewControl.NotifyUsersUpdated();
        await RefreshDatabaseCountsAsync();
    }

    public void SetCurrentUser(PosUserRecord user)
    {
        CurrentPosUser = user;
        CurrentUser = user.Name;
    }

    public void SetCurrentUser(string userName)
    {
        CurrentUser = userName;
    }

    public async Task StartSessionForUserAsync(PosUserRecord user)
    {
        SetCurrentUser(user);

        if (user.IsPosOnly)
        {
            // Hide Sidebar & Dashboard completely for POS-Only users
            SidebarContainerBorder.Visibility = Visibility.Collapsed;
            SidebarMenuColumn.Width = new GridLength(0);
            HideAllMainViews();

            var configs = await SqliteDatabaseService.Instance.LoadAllPosConfigsAsync();
            var targetConfig = configs.FirstOrDefault(c =>
                (user.AssignedPosConfigId.HasValue && c.OdooId == user.AssignedPosConfigId.Value) ||
                (!string.IsNullOrWhiteSpace(user.AssignedPosConfigName) &&
                 string.Equals(c.Name, user.AssignedPosConfigName, StringComparison.OrdinalIgnoreCase)))
                ?? configs.FirstOrDefault()
                ?? new PosConfigRecord
                {
                    Id = 1,
                    OdooId = 1,
                    Name = "Point of Sale",
                    CurrentSessionState = "closed"
                };

            await RegisterViewControl.VM.InitializeRegisterAsync(
                targetConfig,
                showOpeningControl: true,
                loggedInUser: user,
                isPosOnlyMode: true);

            RegisterViewControl.Visibility = Visibility.Visible;
        }
        else
        {
            // Full Administrator access: restore Sidebar & Dashboard
            SidebarContainerBorder.Visibility = Visibility.Visible;
            SidebarMenuColumn.Width = new GridLength(_isSidebarCollapsed ? _collapsedSidebarWidth : _expandedSidebarWidth);
            RegisterViewControl.Visibility = Visibility.Collapsed;
            SwitchToDashboard();
        }
    }

    // =========================================================================
    // 1. COLLAPSIBLE LEFT SIDEBAR TOGGLE (|< / >|)
    // =========================================================================
    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarCollapsed = !_isSidebarCollapsed;
        Visibility labelVis = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

        SidebarMenuColumn.Width = new GridLength(_isSidebarCollapsed ? _collapsedSidebarWidth : _expandedSidebarWidth);

        SidebarBrandTitle.Visibility = labelVis;
        SectionRegisterHeader.Visibility = labelVis;
        SectionCatalogHeader.Visibility = labelVis;
        SectionAdminHeader.Visibility = labelVis;

        DashboardLabel.Visibility = labelVis;
        InventoryTrackingLabel.Visibility = labelVis;
        SessionsLabel.Visibility = labelVis;
        OrdersLabel.Visibility = labelVis;
        PaymentsLabel.Visibility = labelVis;
        PaymentMethodsLabel.Visibility = labelVis;
        ProductsLabel.Visibility = labelVis;
        CombosLabel.Visibility = labelVis;
        CategoriesLabel.Visibility = labelVis;
        AttributesLabel.Visibility = labelVis;
        ProductTagsLabel.Visibility = labelVis;
        CompaniesLabel.Visibility = labelVis;
        UsersLabel.Visibility = labelVis;
        PendingSyncLabel.Visibility = labelVis;
        SidebarPendingCountBadge.Visibility = labelVis;
        PosSettingsLabel.Visibility = labelVis;
        ReceiptDesignsLabel.Visibility = labelVis;
        SettingsLabel.Visibility = labelVis;
        LogoutLabel.Visibility = labelVis;

        ToggleIconScale.ScaleX = _isSidebarCollapsed ? -1 : 1;
        SidebarToggleButton.HorizontalAlignment = _isSidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        SidebarToggleButton.ToolTip = _isSidebarCollapsed
            ? "Expand Navigation Sidebar (>|)"
            : "Collapse Navigation Sidebar (|<)";
    }

    // =========================================================================
    // 2. PRIMARY NAVIGATION (ALWAYS RESETS OPEN DETAIL PAGES BACK TO MAIN VIEW)
    // =========================================================================
    private void NavDashboard_Click(object sender, RoutedEventArgs e) => SwitchToDashboard();
    private void NavInventoryTracking_Click(object sender, RoutedEventArgs e) => SwitchToInventoryTracking();
    private void NavSessions_Click(object sender, RoutedEventArgs e) => SwitchToSessions();
    private void NavOrders_Click(object sender, RoutedEventArgs e) => SwitchToOrders();
    private void NavPayments_Click(object sender, RoutedEventArgs e) => SwitchToPayments();
    private void NavPaymentMethods_Click(object sender, RoutedEventArgs e) => SwitchToPaymentMethods();
    private void NavProducts_Click(object sender, RoutedEventArgs e) => SwitchToProducts();
    private void NavCombos_Click(object sender, RoutedEventArgs e) => SwitchToCombos();
    private void NavCategories_Click(object sender, RoutedEventArgs e) => SwitchToCategories();
    private void NavAttributes_Click(object sender, RoutedEventArgs e) => SwitchToAttributes();
    private void NavProductTags_Click(object sender, RoutedEventArgs e) => SwitchToTags();
    private void NavCompanies_Click(object sender, RoutedEventArgs e) => SwitchToCompanies();
    private void NavUsers_Click(object sender, RoutedEventArgs e) => SwitchToUsers();
    private void NavPosSettings_Click(object sender, RoutedEventArgs e) => SwitchToPosSettings();
    private void NavReceiptDesigns_Click(object sender, RoutedEventArgs e) => SwitchToReceiptDesigns();
    private void NavSettings_Click(object sender, RoutedEventArgs e) => SwitchToSettings();

    private void HideAllMainViews()
    {
        DashboardViewControl.Visibility = Visibility.Collapsed;
        InventoryTrackingViewControl.Visibility = Visibility.Collapsed;
        SettingsViewPanel.Visibility = Visibility.Collapsed;
        PosSettingsViewControl.Visibility = Visibility.Collapsed;
        CompaniesViewControl.Visibility = Visibility.Collapsed;
        PaymentMethodsViewControl.Visibility = Visibility.Collapsed;
        SessionsViewControl.Visibility = Visibility.Collapsed;
        OrdersViewControl.Visibility = Visibility.Collapsed;
        PaymentsViewControl.Visibility = Visibility.Collapsed;
        UsersViewControl.Visibility = Visibility.Collapsed;
        ProductsViewControl.Visibility = Visibility.Collapsed;
        ComboChoicesViewControl.Visibility = Visibility.Collapsed;
        CategoriesViewControl.Visibility = Visibility.Collapsed;
        AttributesViewControl.Visibility = Visibility.Collapsed;
        TagsViewControl.Visibility = Visibility.Collapsed;
    }

    private void SetActiveSidebarButton(Button activeButton, TextBlock activeLabel)
    {
        Style activeStyle = (Style)FindResource("ActiveSidebarItemButtonStyle");
        Style defaultStyle = (Style)FindResource("SidebarItemButtonStyle");
        Brush purpleBrush = (Brush)FindResource("OdooPurpleBrush");
        Brush primaryTextBrush = (Brush)FindResource("PrimaryTextBrush");

        Button[] allButtons =
        [
            NavDashboardBtn, NavInventoryTrackingBtn, NavSessionsBtn, NavOrdersBtn, NavPaymentsBtn, NavPaymentMethodsBtn,
            NavProductsBtn, NavCombosBtn, NavCategoriesBtn, NavAttributesBtn, NavProductTagsBtn,
            NavCompaniesBtn, NavUsersBtn, NavPosSettingsBtn, NavReceiptDesignsBtn, NavSettingsBtn
        ];

        TextBlock[] allLabels =
        [
            DashboardLabel, InventoryTrackingLabel, SessionsLabel, OrdersLabel, PaymentsLabel, PaymentMethodsLabel,
            ProductsLabel, CombosLabel, CategoriesLabel, AttributesLabel, ProductTagsLabel,
            CompaniesLabel, UsersLabel, PosSettingsLabel, ReceiptDesignsLabel, SettingsLabel
        ];

        foreach (var btn in allButtons)
            btn.Style = (btn == activeButton) ? activeStyle : defaultStyle;

        foreach (var lbl in allLabels)
            lbl.Foreground = (lbl == activeLabel) ? purpleBrush : primaryTextBrush;
    }

    public void SwitchToDashboard()
    {
        HideAllMainViews();
        DashboardViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavDashboardBtn, DashboardLabel);
        _ = DashboardViewControl.ReloadConfigsFromDatabaseAsync();
    }

    public void SwitchToInventoryTracking()
    {
        HideAllMainViews();
        InventoryTrackingViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavInventoryTrackingBtn, InventoryTrackingLabel);
        _ = InventoryTrackingViewControl.ReloadAsync();
    }

    public void SwitchToSessions(string? shopFilter = null)
    {
        HideAllMainViews();
        SessionsViewControl.VM.ResetToMainList();
        SessionsViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavSessionsBtn, SessionsLabel);
        _ = SessionsViewControl.ReloadSessionsFromDatabaseAsync(shopFilter, resetDetailView: true);
    }

    public void SwitchToOrders(string? sessionFilter = null)
    {
        HideAllMainViews();
        OrdersViewControl.VM.ResetToMainList();
        OrdersViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavOrdersBtn, OrdersLabel);
        _ = OrdersViewControl.ReloadOrdersFromDatabaseAsync(sessionFilter, resetDetailView: true);
    }

    public void SwitchToPayments(string? sessionFilter = null)
    {
        HideAllMainViews();
        PaymentsViewControl.VM.ResetToMainList();
        PaymentsViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavPaymentsBtn, PaymentsLabel);
        _ = PaymentsViewControl.ReloadPaymentsFromDatabaseAsync(sessionFilter, resetDetailView: true);
    }

    public void SwitchToPaymentMethods()
    {
        HideAllMainViews();
        PaymentMethodsViewControl.VM.ResetToMainList();
        PaymentMethodsViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavPaymentMethodsBtn, PaymentMethodsLabel);
        _ = PaymentMethodsViewControl.ReloadPaymentMethodsFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToProducts()
    {
        HideAllMainViews();
        ProductsViewControl.ViewModel.ResetToMainList();
        ProductsViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavProductsBtn, ProductsLabel);
        _ = ProductsViewControl.ReloadProductsFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToCombos()
    {
        HideAllMainViews();
        ComboChoicesViewControl.ViewModel.ResetToMainList();
        ComboChoicesViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavCombosBtn, CombosLabel);
        _ = ComboChoicesViewControl.ReloadCombosFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToCategories()
    {
        HideAllMainViews();
        CategoriesViewControl.ViewModel.ResetToMainList();
        CategoriesViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavCategoriesBtn, CategoriesLabel);
        _ = CategoriesViewControl.ReloadCategoriesFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToAttributes()
    {
        HideAllMainViews();
        AttributesViewControl.ViewModel.ResetToMainList();
        AttributesViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavAttributesBtn, AttributesLabel);
        _ = AttributesViewControl.ReloadAttributesFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToTags()
    {
        HideAllMainViews();
        TagsViewControl.ViewModel.ResetToMainList();
        TagsViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavProductTagsBtn, ProductTagsLabel);
        _ = TagsViewControl.ReloadTagsFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToCompanies()
    {
        HideAllMainViews();
        CompaniesViewControl.VM.ResetToMainList();
        CompaniesViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavCompaniesBtn, CompaniesLabel);
        _ = CompaniesViewControl.ReloadCompaniesFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToUsers()
    {
        HideAllMainViews();
        UsersViewControl.ViewModel.ResetToMainList();
        UsersViewControl.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavUsersBtn, UsersLabel);
        _ = UsersViewControl.ReloadUsersFromDatabaseAsync(resetDetailView: true);
    }

    public void SwitchToPosSettings(int? configOdooId = null, bool openReceiptDesigns = false)
    {
        HideAllMainViews();
        PosSettingsViewControl.Visibility = Visibility.Visible;
        PosSettingsViewControl.VM.IsReceiptDesignsSubTabSelected = openReceiptDesigns;
        if (openReceiptDesigns)
            SetActiveSidebarButton(NavReceiptDesignsBtn, ReceiptDesignsLabel);
        else
            SetActiveSidebarButton(NavPosSettingsBtn, PosSettingsLabel);
        _ = PosSettingsViewControl.VM.LoadDataAsync(configOdooId);
    }

    public void SwitchToReceiptDesigns()
    {
        SwitchToPosSettings(configOdooId: null, openReceiptDesigns: true);
    }

    public void SwitchToSettings()
    {
        HideAllMainViews();
        SettingsViewPanel.Visibility = Visibility.Visible;
        SetActiveSidebarButton(NavSettingsBtn, SettingsLabel);
        _ = RefreshConfigAndCountsAsync();
        _ = LoadGeneralAndPrinterSettingsAsync();
    }

    private void LogoutItem_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested?.Invoke(this, EventArgs.Empty);
    }

    // =========================================================================
    // 3. CONFIGURATION TAB STRIP SWITCHING & GENERAL / PRINTER SETTINGS
    // =========================================================================
    private void TabButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button clickedTab) return;

        Style activeStyle = (Style)FindResource("OdooActiveTabButtonStyle");
        Style inactiveStyle = (Style)FindResource("OdooInactiveTabButtonStyle");

        TabGeneralSettings.Style = inactiveStyle;
        TabOdooSync.Style = inactiveStyle;
        TabPrinter.Style = inactiveStyle;
        TabBackup.Style = inactiveStyle;
        TabLanguage.Style = inactiveStyle;
        TabMikroTik.Style = inactiveStyle;

        clickedTab.Style = activeStyle;

        string tabTag = clickedTab.Tag?.ToString() ?? "GeneralSettings";

        GeneralSettingsScrollViewer.Visibility = Visibility.Collapsed;
        OdooSyncScrollViewer.Visibility = Visibility.Collapsed;
        PrinterSettingsScrollViewer.Visibility = Visibility.Collapsed;
        BackupSettingsScrollViewer.Visibility = Visibility.Collapsed;
        LanguageSettingsScrollViewer.Visibility = Visibility.Collapsed;
        MikroTikSettingsScrollViewer.Visibility = Visibility.Collapsed;

        switch (tabTag)
        {
            case "GeneralSettings":
                GeneralSettingsScrollViewer.Visibility = Visibility.Visible;
                _ = LoadGeneralAndPrinterSettingsAsync();
                break;
            case "OdooSync":
            case "General":
                OdooSyncScrollViewer.Visibility = Visibility.Visible;
                _ = LoadGeneralAndPrinterSettingsAsync();
                break;
            case "Printer":
                PrinterSettingsScrollViewer.Visibility = Visibility.Visible;
                _ = LoadGeneralAndPrinterSettingsAsync();
                break;
            case "Backup":
                BackupSettingsScrollViewer.Visibility = Visibility.Visible;
                _ = LoadGeneralAndPrinterSettingsAsync();
                break;
            case "Language":
                LanguageSettingsScrollViewer.Visibility = Visibility.Visible;
                _ = LoadGeneralAndPrinterSettingsAsync();
                break;
            case "MikroTik":
                MikroTikSettingsScrollViewer.Visibility = Visibility.Visible;
                _ = LoadMikroTikSettingsAsync();
                break;
        }
    }

    private bool _isLoadingMikroTik;
    private bool _isMikroTikPassRevealed;
    private readonly List<MikroTikSelectableProductItem> _mikroTikAllProductItems = [];

    private async Task LoadMikroTikSettingsAsync()
    {
        _isLoadingMikroTik = true;
        try
        {
            var s = await SqliteDatabaseService.Instance.GetMikroTikSettingsAsync();
            MikroTikHostTextBox.Text = s.Host;
            SelectComboItemByTag(MikroTikProtocolComboBox, s.Protocol, "BinaryApi");
            MikroTikPortTextBox.Text = s.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MikroTikUsernameTextBox.Text = s.Username;
            MikroTikPasswordMasked.Password = s.Password;
            MikroTikPasswordRevealed.Text = s.Password;
            MikroTikHotspotServerTextBox.Text = s.HotspotServer;

            SelectComboItemByTag(MikroTikCodeCompositionComboBox, s.CodeComposition, "alphanumeric");
            MikroTikCodeLengthTextBox.Text = s.CodeLength.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MikroTikCodePrefixTextBox.Text = s.CodePrefix;
            SelectComboItemByTag(MikroTikAuthModeComboBox, s.AuthMode, "username_only");
            SelectComboItemByTag(MikroTikDurationModeComboBox, s.DurationMode, "usage");
            MikroTikDurationHoursTextBox.Text = s.DurationHours.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            MikroTikSharedUsersTextBox.Text = s.SharedUsers.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MikroTikPosTimeoutTextBox.Text = s.PosTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MikroTikLoginUrlTextBox.Text = s.LoginUrl;
            MikroTikVoucherXmlTextBox.Text = s.VoucherLayoutXml;
            SelectComboItemByTag(MikroTikProductFilterModeComboBox, s.ProductFilterMode, "include");
            await LoadMikroTikProductChecklistAsync(s.SelectedProductIdsSet);
        }
        finally
        {
            _isLoadingMikroTik = false;
        }
        await RefreshMikroTikVoucherPreviewAsync();
    }

    private MikroTikSettingsRecord ReadMikroTikForm()
    {
        int.TryParse(MikroTikPortTextBox.Text.Trim(), out int port);
        int.TryParse(MikroTikCodeLengthTextBox.Text.Trim(), out int codeLen);
        decimal.TryParse(MikroTikDurationHoursTextBox.Text.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal hours);
        int.TryParse(MikroTikSharedUsersTextBox.Text.Trim(), out int shared);
        int.TryParse(MikroTikPosTimeoutTextBox.Text.Trim(), out int timeout);

        return new MikroTikSettingsRecord
        {
            Host = MikroTikHostTextBox.Text.Trim(),
            Protocol = GetSelectedComboTag(MikroTikProtocolComboBox, "BinaryApi"),
            Port = port > 0 ? port : 8728,
            Username = MikroTikUsernameTextBox.Text.Trim(),
            Password = _isMikroTikPassRevealed ? MikroTikPasswordRevealed.Text : MikroTikPasswordMasked.Password,
            HotspotServer = MikroTikHotspotServerTextBox.Text.Trim(),
            CodeComposition = GetSelectedComboTag(MikroTikCodeCompositionComboBox, "alphanumeric"),
            CodeLength = codeLen > 0 ? codeLen : 6,
            CodePrefix = MikroTikCodePrefixTextBox.Text.Trim(),
            AuthMode = GetSelectedComboTag(MikroTikAuthModeComboBox, "username_only"),
            DurationMode = GetSelectedComboTag(MikroTikDurationModeComboBox, "usage"),
            DurationHours = hours > 0 ? hours : 2.0m,
            SharedUsers = shared > 0 ? shared : 1,
            PosTimeoutSeconds = timeout > 0 ? timeout : 4,
            LoginUrl = MikroTikLoginUrlTextBox.Text.Trim(),
            VoucherLayoutXml = MikroTikVoucherXmlTextBox.Text,
            ProductFilterMode = GetSelectedComboTag(MikroTikProductFilterModeComboBox, "include"),
            SelectedProductIdsCsv = string.Join(",", _mikroTikAllProductItems.Where(i => i.IsSelected).Select(i => i.ProductKey))
        };
    }

    private void MikroTikProtocolComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingMikroTik || MikroTikPortTextBox == null) return;
        string tag = GetSelectedComboTag(MikroTikProtocolComboBox, "BinaryApi");
        MikroTikPortTextBox.Text = tag == "RestApi" ? "80" : "8728";
    }

    private void ToggleMikroTikPassword_Click(object sender, RoutedEventArgs e)
    {
        _isMikroTikPassRevealed = !_isMikroTikPassRevealed;
        if (_isMikroTikPassRevealed)
        {
            MikroTikPasswordRevealed.Text = MikroTikPasswordMasked.Password;
            MikroTikPasswordMasked.Visibility = Visibility.Collapsed;
            MikroTikPasswordRevealed.Visibility = Visibility.Visible;
        }
        else
        {
            MikroTikPasswordMasked.Password = MikroTikPasswordRevealed.Text;
            MikroTikPasswordRevealed.Visibility = Visibility.Collapsed;
            MikroTikPasswordMasked.Visibility = Visibility.Visible;
        }
    }

    private async void MikroTikPreviewInput_Changed(object sender, EventArgs e)
    {
        if (!_isLoadingMikroTik && IsLoaded)
            await RefreshMikroTikVoucherPreviewAsync();
    }

    private async void RefreshMikroTikPreviewBtn_Click(object sender, RoutedEventArgs e) =>
        await RefreshMikroTikVoucherPreviewAsync();

    private void ResetMikroTikVoucherXmlBtn_Click(object sender, RoutedEventArgs e) =>
        MikroTikVoucherXmlTextBox.Text = MikroTikSettingsRecord.GetDefaultVoucherXml();

    private async Task LoadMikroTikProductChecklistAsync(HashSet<int> selectedIds)
    {
        var products = await SqliteDatabaseService.Instance.LoadAllProductsAsync();
        _mikroTikAllProductItems.Clear();

        foreach (var p in products.Where(x => x.AvailableInPos))
        {
            int key = p.OdooId ?? (int)p.Id;
            var item = new MikroTikSelectableProductItem
            {
                ProductKey = key,
                Name = p.Name,
                CategoryName = string.IsNullOrWhiteSpace(p.PosCategoryName) ? "Uncategorized" : p.PosCategoryName!,
                PriceDisplay = p.PriceDisplay,
                IsSelected = selectedIds.Contains(key)
            };
            item.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MikroTikSelectableProductItem.IsSelected))
                    UpdateMikroTikSelectedProductsCount();
            };
            _mikroTikAllProductItems.Add(item);
        }

        FilterMikroTikProductChecklist();
        UpdateMikroTikSelectedProductsCount();
    }

    private void FilterMikroTikProductChecklist()
    {
        string q = MikroTikProductSearchBox?.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _mikroTikAllProductItems
            : _mikroTikAllProductItems.Where(i =>
                i.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.CategoryName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        MikroTikProductsListBox.ItemsSource = filtered.ToList();
    }

    private void UpdateMikroTikSelectedProductsCount()
    {
        int count = _mikroTikAllProductItems.Count(i => i.IsSelected);
        MikroTikSelectedProductsCountText.Text = $"{count} selected";
    }

    private void MikroTikProductSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        FilterMikroTikProductChecklist();

    private void MikroTikSelectAllProducts_Click(object sender, RoutedEventArgs e)
    {
        if (MikroTikProductsListBox.ItemsSource is IEnumerable<MikroTikSelectableProductItem> visible)
        {
            foreach (var item in visible) item.IsSelected = true;
        }
        UpdateMikroTikSelectedProductsCount();
    }

    private void MikroTikClearAllProducts_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _mikroTikAllProductItems) item.IsSelected = false;
        UpdateMikroTikSelectedProductsCount();
    }

    private async Task RefreshMikroTikVoucherPreviewAsync()
    {
        try
        {
            var form = ReadMikroTikForm();
            var gen = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            var companies = await SqliteDatabaseService.Instance.LoadAllCompaniesAsync();
            var company = companies.FirstOrDefault(c => gen.DefaultCompanyId.HasValue && (c.Id == gen.DefaultCompanyId.Value || c.OdooId == gen.DefaultCompanyId.Value))
                          ?? companies.FirstOrDefault();
            int dots = PosPrinterService.GetPrinterDotWidth(gen.PaperWidth, gen.DefaultPrinterName);

            var (img, err) = ReceiptBitmapRenderer.RenderVoucherPreview(form, company, dots);
            if (img != null) MikroTikVoucherPreviewImage.Source = img;
            MikroTikVoucherPreviewErrorText.Text = err ?? string.Empty;
            MikroTikVoucherPreviewErrorBanner.Visibility = string.IsNullOrWhiteSpace(err) ? Visibility.Collapsed : Visibility.Visible;
        }
        catch { }
    }

    private async void TestMikroTikConnectionBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            TestMikroTikConnectionBtn.IsEnabled = false;
            MikroTikStatusText.Text = "Testing...";
            var form = ReadMikroTikForm();
            var (ok, msg) = await MikroTikService.Instance.TestConnectionAsync(form);
            MikroTikStatusText.Text = msg;
            MikroTikStatusText.Foreground = ok
                ? GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81))
                : GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast(msg, isError: !ok);
        }
        finally
        {
            TestMikroTikConnectionBtn.IsEnabled = true;
        }
    }

    private async void SaveMikroTikSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var form = ReadMikroTikForm();
            await SqliteDatabaseService.Instance.SaveMikroTikSettingsAsync(form);
            await RefreshMikroTikVoucherPreviewAsync();
            ShowToast("MikroTik settings saved successfully.");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save MikroTik settings: {ex.Message}", isError: true);
        }
    }

    public async Task LoadGeneralAndPrinterSettingsAsync()
    {
        try
        {
            // 1. Load Companies for Company Dropdown
            var companies = await SqliteDatabaseService.Instance.LoadAllCompaniesAsync();
            GeneralCompanyComboBox.ItemsSource = companies;

            // 2. Load Installed Printers for Printer Dropdown
            var printers = PosPrinterService.GetInstalledPrinters();
            PrinterDeviceComboBox.ItemsSource = printers;

            // 3. Load Saved Settings from SQLite
            var settings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();

            // Set Screen Mode
            if (string.Equals(settings.ScreenMode, "Fullscreen", StringComparison.OrdinalIgnoreCase))
            {
                GeneralScreenModeComboBox.SelectedIndex = 1; // Fullscreen
            }
            else
            {
                GeneralScreenModeComboBox.SelectedIndex = 0; // Window
            }

            // Set Default Company
            if (settings.DefaultCompanyId.HasValue && settings.DefaultCompanyId.Value > 0)
            {
                GeneralCompanyComboBox.SelectedValue = settings.DefaultCompanyId.Value;
            }
            else if (companies.Count > 0)
            {
                GeneralCompanyComboBox.SelectedIndex = 0;
            }

            // Set Currency
            SelectComboItemByTag(GeneralCurrencyComboBox, settings.Currency, "$");
            CurrencyFormatter.SetCurrency(settings.Currency);

            // Set Default Printer
            _isLoadingPrinterSettings = true;
            try
            {
                if (!string.IsNullOrWhiteSpace(settings.DefaultPrinterName) && printers.Contains(settings.DefaultPrinterName))
                {
                    PrinterDeviceComboBox.SelectedItem = settings.DefaultPrinterName;
                }
                else if (printers.Count > 0)
                {
                    var receiptP = printers.FirstOrDefault(p => p.Contains("80", StringComparison.OrdinalIgnoreCase) || p.Contains("POS", StringComparison.OrdinalIgnoreCase));
                    PrinterDeviceComboBox.SelectedItem = receiptP ?? printers[0];
                }

                // Set Paper Width — "Driver" resolves the width from the printer driver.
                UpdateDriverPaperWidthOptionLabel(PrinterDeviceComboBox.SelectedItem?.ToString());
                SelectComboItemByTag(PrinterPaperWidthComboBox, settings.PaperWidth, "Driver");
            }
            finally
            {
                _isLoadingPrinterSettings = false;
            }

            // Set Encoding
            int encIndex = 0;
            for (int i = 0; i < PrinterEncodingComboBox.Items.Count; i++)
            {
                if (PrinterEncodingComboBox.Items[i] is ComboBoxItem item &&
                    item.Content?.ToString()?.Contains(settings.PrinterEncoding, StringComparison.OrdinalIgnoreCase) == true)
                {
                    encIndex = i;
                    break;
                }
            }
            PrinterEncodingComboBox.SelectedIndex = encIndex;

            // Set Checkboxes
            PrinterAutoPrintCheckBox.IsChecked = settings.AutoPrintReceipt;
            PrinterCashDrawerCheckBox.IsChecked = settings.CashDrawerPulse;
            PrinterHeaderLogoCheckBox.IsChecked = settings.PrintHeaderLogo;
            SelectComboItemByTag(PrinterCutModeComboBox, settings.PrinterCutMode, "Standard");

            // Set Backup Controls
            BackupFolderPathTextBox.Text = settings.BackupFolderPath;
            AutoBackupEnabledCheckBox.IsChecked = settings.AutoBackupEnabled;
            BackupFrequencyComboBox.SelectedIndex = string.Equals(settings.BackupFrequency, "Weekly", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

            string[] timeParts = (settings.BackupTime ?? "23:00").Split(':');
            string hourPart = timeParts.Length > 0 && int.TryParse(timeParts[0], out int hVal) ? Math.Clamp(hVal, 0, 23).ToString("D2") : "23";
            string minPart = timeParts.Length > 1 && int.TryParse(timeParts[1], out int mVal) ? Math.Clamp(mVal, 0, 59).ToString("D2") : "00";
            BackupHourComboBox.SelectedItem = hourPart;
            BackupMinuteComboBox.SelectedItem = minPart;

            UpdateBackupStatusLabels(settings);

            // Set POS Language Dropdown
            PosLanguageComboBox.SelectedIndex = settings.IsArabicPos ? 1 : 0;
            RegisterViewControl.VM.SetPosLanguage(settings.PosLanguage);

            // Set Interface Buttons Visibility checkboxes
            GeneralShowUnsyncedInPosCheckBox.IsChecked = settings.ShowUnsyncedButtonInPos;
            GeneralShowSetupOnLoginCheckBox.IsChecked = settings.ShowSetupButtonOnLogin;
            RegisterViewControl.VM.ShowUnsyncedButtonInPos = settings.ShowUnsyncedButtonInPos;

            _isLoadingSyncPolicy = true;
            try
            {
                SelectComboItemByTag(SyncDataRetrievalComboBox, settings.SyncDataRetrievalPeriod, "Week");
                AutoPurgeOldDataCheckBox.IsChecked = settings.AutoPurgeOldDataEnabled;
                SelectComboItemByTag(AutoPurgePeriodComboBox, settings.AutoPurgeOlderThanPeriod, "3Months");
                SelectComboItemByTag(AutoPurgeFrequencyComboBox, settings.AutoPurgeFrequency, "Daily");

                string[] purgeTimeParts = (settings.AutoPurgeTime ?? "23:00").Split(':');
                string purgeHour = purgeTimeParts.Length > 0 && int.TryParse(purgeTimeParts[0], out int ph) ? Math.Clamp(ph, 0, 23).ToString("D2") : "23";
                string purgeMin = purgeTimeParts.Length > 1 && int.TryParse(purgeTimeParts[1], out int pm) ? Math.Clamp(pm, 0, 59).ToString("D2") : "00";
                AutoPurgeHourComboBox.SelectedItem = purgeHour;
                AutoPurgeMinuteComboBox.SelectedItem = purgeMin;

                SetAutoPurgeControlsEnabled(settings.AutoPurgeOldDataEnabled);
                UpdatePurgeStatusLabels(settings);
            }
            finally
            {
                _isLoadingSyncPolicy = false;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MainShellView] Error loading general settings: {ex.Message}");
        }
    }

    private void UpdateBackupStatusLabels(GeneralSettingsRecord settings)
    {
        LastBackupStatusText.Text = string.IsNullOrWhiteSpace(settings.LastBackupAt)
            ? "Never"
            : settings.LastBackupAt;

        if (!settings.AutoBackupEnabled)
        {
            NextBackupStatusText.Text = "Disabled (Manual Only)";
            return;
        }

        DateTime nextDt = SqliteDatabaseService.GetNextScheduledBackupDateTime(settings);
        if (DateTime.Now >= nextDt)
        {
            NextBackupStatusText.Text = $"Due Now ({settings.BackupFrequency} at {settings.BackupTime})";
        }
        else
        {
            NextBackupStatusText.Text = $"{nextDt:yyyy-MM-dd HH:mm} ({settings.BackupFrequency})";
        }
    }

    private void BrowseBackupFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Select POS Database Backup Folder"
        };

        if (!string.IsNullOrWhiteSpace(BackupFolderPathTextBox.Text) &&
            System.IO.Directory.Exists(BackupFolderPathTextBox.Text))
        {
            dialog.InitialDirectory = BackupFolderPathTextBox.Text;
        }

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            BackupFolderPathTextBox.Text = dialog.FolderName;
        }
    }

    private void OpenBackupFolderBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string folder = BackupFolderPathTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
            }
            System.IO.Directory.CreateDirectory(folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast($"Could not open backup folder: {ex.Message}", isError: true);
        }
    }

    private async void SaveBackupSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string folder = BackupFolderPathTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(folder))
            {
                ShowToast("Please specify a valid backup folder path.", isWarning: true);
                return;
            }

            string frequency = (BackupFrequencyComboBox.SelectedItem is ComboBoxItem item &&
                                string.Equals(item.Content?.ToString(), "Weekly", StringComparison.OrdinalIgnoreCase))
                ? "Weekly"
                : "Daily";

            string selectedHour = BackupHourComboBox.SelectedItem?.ToString() ?? "23";
            string selectedMinute = BackupMinuteComboBox.SelectedItem?.ToString() ?? "00";
            string backupTime = $"{selectedHour}:{selectedMinute}";

            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            current.BackupFolderPath = folder;
            current.AutoBackupEnabled = AutoBackupEnabledCheckBox.IsChecked ?? false;
            current.BackupFrequency = frequency;
            current.BackupTime = backupTime;

            await SqliteDatabaseService.Instance.SaveGeneralSettingsAsync(current);
            UpdateBackupStatusLabels(current);

            // If automatic backups were just enabled and a backup is due, run it now
            if (current.AutoBackupEnabled)
            {
                string? autoFile = await SqliteDatabaseService.Instance.CheckAndRunScheduledBackupAsync();
                if (!string.IsNullOrWhiteSpace(autoFile))
                {
                    current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
                    UpdateBackupStatusLabels(current);
                }
            }

            ShowToast($"Backup settings saved ({frequency} at {backupTime}).");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save backup settings: {ex.Message}", isError: true);
        }
    }

    private async void BackupNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            BackupNowBtn.IsEnabled = false;
            string folder = BackupFolderPathTextBox.Text.Trim();
            string backupPath = await SqliteDatabaseService.Instance.PerformDatabaseBackupAsync(folder);

            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            UpdateBackupStatusLabels(current);

            ShowToast($"Database backed up to: {System.IO.Path.GetFileName(backupPath)}");
        }
        catch (Exception ex)
        {
            ShowToast($"Backup failed: {ex.Message}", isError: true);
        }
        finally
        {
            BackupNowBtn.IsEnabled = true;
        }
    }

    private void BrowseRestoreFileBtn_Click(object sender, RoutedEventArgs e)
    {
        var openDialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select POS SQLite Backup File to Restore",
            Filter = "SQLite Database Backup (*.db;*.sqlite)|*.db;*.sqlite|All Files (*.*)|*.*",
            CheckFileExists = true
        };

        if (!string.IsNullOrWhiteSpace(BackupFolderPathTextBox.Text) &&
            System.IO.Directory.Exists(BackupFolderPathTextBox.Text))
        {
            openDialog.InitialDirectory = BackupFolderPathTextBox.Text;
        }

        if (openDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(openDialog.FileName))
        {
            RestoreFilePathTextBox.Text = openDialog.FileName;
        }
    }

    private async void ImportRestoreDbBtn_Click(object sender, RoutedEventArgs e)
    {
        string filePath = RestoreFilePathTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(filePath))
        {
            BrowseRestoreFileBtn_Click(sender, e);
            filePath = RestoreFilePathTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }
        }

        if (!System.IO.File.Exists(filePath))
        {
            ShowToast("Selected backup file does not exist.", isError: true);
            return;
        }

        var confirm = MessageBox.Show(
            $"Are you sure you want to import and restore the database from:\n\n{filePath}\n\nAll current local data will be replaced by the selected backup.",
            "Confirm Database Restore",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            ImportRestoreDbBtn.IsEnabled = false;
            await SqliteDatabaseService.Instance.RestoreDatabaseFromBackupAsync(filePath);

            await LoadSavedConfigAsync();
            await LoadGeneralAndPrinterSettingsAsync();
            await ReloadAllChildViewsAsync();

            ShowToast($"Database restored successfully from {System.IO.Path.GetFileName(filePath)}!");
        }
        catch (Exception ex)
        {
            ShowToast($"Restore failed: {ex.Message}", isError: true);
        }
        finally
        {
            ImportRestoreDbBtn.IsEnabled = true;
        }
    }

    private async void SaveLanguageSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string selectedLang = (PosLanguageComboBox.SelectedItem is ComboBoxItem item &&
                                   string.Equals(item.Tag?.ToString(), "Arabic", StringComparison.OrdinalIgnoreCase))
                ? "Arabic"
                : "English";

            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            current.PosLanguage = selectedLang;

            await SqliteDatabaseService.Instance.SaveGeneralSettingsAsync(current);
            RegisterViewControl.VM.SetPosLanguage(selectedLang);

            ShowToast(selectedLang == "Arabic"
                ? "POS language set to Arabic (العربية)."
                : "POS language set to English.");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save language settings: {ex.Message}", isError: true);
        }
    }

    private async void SaveGeneralSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string screenMode = (GeneralScreenModeComboBox.SelectedItem is ComboBoxItem item &&
                                 item.Content?.ToString() == "Fullscreen")
                                 ? "Fullscreen" : "Window";

            int? compId = null;
            string? compName = null;
            if (GeneralCompanyComboBox.SelectedItem is CompanyRecord comp)
            {
                compId = (int)comp.Id;
                compName = comp.Name;
            }

            string currency = GetSelectedComboTag(GeneralCurrencyComboBox, "$");

            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            current.ScreenMode = screenMode;
            current.DefaultCompanyId = compId;
            current.DefaultCompanyName = compName;
            current.Currency = currency;
            current.ShowUnsyncedButtonInPos = GeneralShowUnsyncedInPosCheckBox.IsChecked ?? true;
            current.ShowSetupButtonOnLogin = GeneralShowSetupOnLoginCheckBox.IsChecked ?? true;

            await SqliteDatabaseService.Instance.SaveGeneralSettingsAsync(current);

            CurrencyFormatter.SetCurrency(currency);
            if (PosSettingsViewControl.VM.PosConfigs.Count > 0)
                await PosSettingsViewControl.VM.LoadDataAsync();
            RegisterViewControl.VM.RefreshCurrencyDisplay();
            await ReloadAllChildViewsAsync();

            RegisterViewControl.VM.ShowUnsyncedButtonInPos = current.ShowUnsyncedButtonInPos;
            if (Application.Current?.MainWindow is MainWindow mw)
            {
                mw.ApplyLoginSetupButtonVisibility(current.ShowSetupButtonOnLogin);
            }

            // Apply screen mode immediately to MainWindow
            ApplyCurrentScreenMode(screenMode);

            ShowToast("General settings saved successfully!");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save general settings: {ex.Message}", isError: true);
        }
    }

    private void UpdateDriverPaperWidthOptionLabel(string? printerName)
    {
        var (_, sizeLabel) = PosPrinterService.GetDriverPaperSize(printerName);
        DriverPaperWidthItem.Content = string.IsNullOrWhiteSpace(sizeLabel)
            ? "Default Driver (Auto)"
            : $"Default Driver ({sizeLabel})";

        // WPF caches the closed ComboBox text; re-select so the new label shows.
        if (ReferenceEquals(PrinterPaperWidthComboBox.SelectedItem, DriverPaperWidthItem))
        {
            PrinterPaperWidthComboBox.SelectedIndex = -1;
            PrinterPaperWidthComboBox.SelectedItem = DriverPaperWidthItem;
        }
    }

    private void PrinterDeviceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoadingPrinterSettings) return;

        string? selectedPrinter = PrinterDeviceComboBox.SelectedItem?.ToString();
        UpdateDriverPaperWidthOptionLabel(selectedPrinter);
        PrinterPaperWidthComboBox.SelectedItem = DriverPaperWidthItem;
    }

    private void RefreshPrintersBtn_Click(object sender, RoutedEventArgs e)
    {
        _isLoadingPrinterSettings = true;
        try
        {
            string? previous = PrinterDeviceComboBox.SelectedItem?.ToString();
            var printers = PosPrinterService.GetInstalledPrinters();
            PrinterDeviceComboBox.ItemsSource = printers;

            if (!string.IsNullOrWhiteSpace(previous) && printers.Contains(previous))
                PrinterDeviceComboBox.SelectedItem = previous;
            else if (printers.Count > 0)
            {
                string winDefault = PosPrinterService.GetDefaultPrinter();
                PrinterDeviceComboBox.SelectedItem = printers.Contains(winDefault) ? winDefault : printers[0];
            }

            UpdateDriverPaperWidthOptionLabel(PrinterDeviceComboBox.SelectedItem?.ToString());
            ShowToast($"Found {printers.Count} installed printer(s).");
        }
        finally
        {
            _isLoadingPrinterSettings = false;
        }
    }

    private async void SavePrinterSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string printerName = PrinterDeviceComboBox.SelectedItem?.ToString() ?? "";
            string paperWidth = GetSelectedComboTag(PrinterPaperWidthComboBox, "Driver");

            string encoding = "UTF-8";
            if (PrinterEncodingComboBox.SelectedItem is ComboBoxItem encItem && encItem.Content != null)
            {
                string text = encItem.Content.ToString()!;
                if (text.Contains("CP437")) encoding = "CP437";
                else if (text.Contains("CP864")) encoding = "CP864";
                else if (text.Contains("Windows-1256")) encoding = "Windows-1256";
                else if (text.Contains("Windows-1252")) encoding = "Windows-1252";
                else encoding = "UTF-8";
            }

            bool autoPrint = PrinterAutoPrintCheckBox.IsChecked ?? false;
            bool cashDrawer = PrinterCashDrawerCheckBox.IsChecked ?? true;
            bool headerLogo = PrinterHeaderLogoCheckBox.IsChecked ?? true;

            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            current.DefaultPrinterName = printerName;
            current.PaperWidth = paperWidth;
            current.PrinterEncoding = encoding;
            current.AutoPrintReceipt = autoPrint;
            current.CashDrawerPulse = cashDrawer;
            current.PrintHeaderLogo = headerLogo;
            current.PrinterCutMode = GetSelectedComboTag(PrinterCutModeComboBox, "Standard");

            await SqliteDatabaseService.Instance.SaveGeneralSettingsAsync(current);
            if (PosSettingsViewControl.VM.PosConfigs.Count > 0)
                await PosSettingsViewControl.VM.LoadDataAsync();

            ShowToast("Printer settings saved successfully!");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save printer settings: {ex.Message}", isError: true);
        }
    }

    private async void PrintTestReceiptBtn_Click(object sender, RoutedEventArgs e)
    {
        string printerName = PrinterDeviceComboBox.SelectedItem?.ToString() ?? "";
        if (string.IsNullOrWhiteSpace(printerName))
        {
            ShowToast("Please select a printer first.", isError: true);
            return;
        }

        string paperWidth = GetSelectedComboTag(PrinterPaperWidthComboBox, "Driver");

        try
        {
            ShowToast($"Sending test receipt to '{printerName}'...");
            string cutMode = GetSelectedComboTag(PrinterCutModeComboBox, "Standard");
            bool ok = await Task.Run(() => PosPrinterService.PrintTestReceipt(printerName, paperWidth, cutMode));
            if (ok)
            {
                ShowToast("Test receipt printed successfully!");
            }
            else
            {
                ShowToast("Printer print command failed. Check printer connection.", isError: true);
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Print error: {ex.Message}", isError: true);
        }
    }

    public static void ApplyCurrentScreenMode(string screenMode)
    {
        if (Application.Current?.MainWindow != null)
        {
            if (Application.Current.MainWindow is MainWindow mw)
            {
                mw.ApplyScreenMode(screenMode);
            }
        }
    }

    // =========================================================================
    // 4. PASSWORD MASK / REVEAL TOGGLE & CREDENTIAL PERSISTENCE HELPER
    // =========================================================================
    private void TogglePasswordView_Click(object sender, RoutedEventArgs e)
    {
        _isPasswordRevealed = !_isPasswordRevealed;

        if (_isPasswordRevealed)
        {
            CfgPasswordRevealed.Text = CfgPasswordMasked.Password;
            CfgPasswordMasked.Visibility = Visibility.Collapsed;
            CfgPasswordRevealed.Visibility = Visibility.Visible;
            EyePupil.Fill = (Brush)FindResource("OdooPurpleBrush");
        }
        else
        {
            CfgPasswordMasked.Password = CfgPasswordRevealed.Text;
            CfgPasswordRevealed.Visibility = Visibility.Collapsed;
            CfgPasswordMasked.Visibility = Visibility.Visible;
            EyePupil.Fill = (Brush)FindResource("SecondaryTextBrush");
        }
    }

    private string GetCurrentPassword() =>
        _isPasswordRevealed ? CfgPasswordRevealed.Text : CfgPasswordMasked.Password;

    private void SetCurrentPassword(string password)
    {
        CfgPasswordMasked.Password = password;
        CfgPasswordRevealed.Text = password;
    }

    private static void SelectComboItemByTag(ComboBox comboBox, string? tagValue, string fallbackTag)
    {
        string target = string.IsNullOrWhiteSpace(tagValue) ? fallbackTag : tagValue.Trim();
        foreach (var item in comboBox.Items)
        {
            if (item is ComboBoxItem cbItem &&
                string.Equals(cbItem.Tag?.ToString(), target, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = cbItem;
                return;
            }
        }
        if (comboBox.Items.Count > 0) comboBox.SelectedIndex = 0;
    }

    private static string GetSelectedComboTag(ComboBox comboBox, string fallbackTag) =>
        comboBox.SelectedItem is ComboBoxItem cbItem && !string.IsNullOrWhiteSpace(cbItem.Tag?.ToString())
            ? cbItem.Tag.ToString()!
            : fallbackTag;

    private void SetAutoPurgeControlsEnabled(bool enabled)
    {
        AutoPurgePeriodComboBox.IsEnabled = enabled;
        AutoPurgeFrequencyComboBox.IsEnabled = enabled;
        AutoPurgeHourComboBox.IsEnabled = enabled;
        AutoPurgeMinuteComboBox.IsEnabled = enabled;
    }

    private void UpdatePurgeStatusLabels(GeneralSettingsRecord settings)
    {
        LastPurgeStatusText.Text = string.IsNullOrWhiteSpace(settings.LastPurgeAt)
            ? "Last cleanup: Never"
            : $"Last cleanup: {settings.LastPurgeAt}";

        if (!settings.AutoPurgeOldDataEnabled)
        {
            NextPurgeStatusText.Text = "Next cleanup: Disabled (Manual Only)";
            return;
        }

        DateTime nextDt = SqliteDatabaseService.GetNextScheduledPurgeDateTime(settings);
        NextPurgeStatusText.Text = DateTime.Now >= nextDt
            ? $"Next cleanup: Due Now ({settings.AutoPurgeFrequency} at {settings.AutoPurgeTime})"
            : $"Next cleanup: {nextDt:yyyy-MM-dd HH:mm} ({settings.AutoPurgeFrequency})";
    }

    private void AutoPurgeOldDataCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (AutoPurgePeriodComboBox == null) return;
        SetAutoPurgeControlsEnabled(AutoPurgeOldDataCheckBox.IsChecked == true);
        if (!_isLoadingSyncPolicy) _ = SaveSyncPolicyAsync(showToast: false);
    }

    private void SyncPolicyControl_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_isLoadingSyncPolicy && IsLoaded) _ = SaveSyncPolicyAsync(showToast: false);
    }

    private async void SaveSyncPolicyBtn_Click(object sender, RoutedEventArgs e)
    {
        await SaveSyncPolicyAsync(showToast: true);
    }

    private async Task SaveSyncPolicyAsync(bool showToast)
    {
        try
        {
            var current = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            string selectedHour = AutoPurgeHourComboBox.SelectedItem?.ToString() ?? "23";
            string selectedMinute = AutoPurgeMinuteComboBox.SelectedItem?.ToString() ?? "00";
            string purgeTime = $"{selectedHour}:{selectedMinute}";

            current.SyncDataRetrievalPeriod = GetSelectedComboTag(SyncDataRetrievalComboBox, "Week");
            current.AutoPurgeOldDataEnabled = AutoPurgeOldDataCheckBox.IsChecked == true;
            current.AutoPurgeOlderThanPeriod = GetSelectedComboTag(AutoPurgePeriodComboBox, "3Months");
            current.AutoPurgeFrequency = GetSelectedComboTag(AutoPurgeFrequencyComboBox, "Daily");
            current.AutoPurgeTime = purgeTime;

            await SqliteDatabaseService.Instance.SaveGeneralSettingsAsync(current);
            UpdatePurgeStatusLabels(current);

            if (showToast)
            {
                string purgeDesc = current.AutoPurgeOldDataEnabled
                    ? $"{current.AutoPurgeOlderThanPeriod} ({current.AutoPurgeFrequency} at {current.AutoPurgeTime})"
                    : "Off";
                ShowToast($"Sync policy saved (Retrieve: {current.SyncDataRetrievalPeriod}, Auto-cleanup: {purgeDesc}).");
            }
        }
        catch (Exception ex)
        {
            if (showToast) ShowToast($"Failed to save sync policy: {ex.Message}", isError: true);
        }
    }

    private async void PurgeOldDataNowBtn_Click(object sender, RoutedEventArgs e)
    {
        string periodTag = GetSelectedComboTag(AutoPurgePeriodComboBox, "3Months");
        string periodLabel = (AutoPurgePeriodComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? periodTag;
        var confirm = MessageBox.Show(
            $"Delete all synced sessions, orders, and payments older than {periodLabel} from the local SQLite database?\n\nUnsynced transactions, draft orders, and open sessions will NOT be deleted.",
            "Clean Old Local Data", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            PurgeOldDataNowBtn.IsEnabled = false;
            await SaveSyncPolicyAsync(showToast: false);
            var (ordersDel, paymentsDel, sessionsDel) =
                await SqliteDatabaseService.Instance.PurgeDataOlderThanPeriodAsync(periodTag);
            var updated = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            UpdatePurgeStatusLabels(updated);
            await RefreshDatabaseCountsAsync();
            await ReloadAllChildViewsAsync();
            ShowToast($"Cleanup complete: removed {ordersDel} order(s), {paymentsDel} payment(s), {sessionsDel} session(s) older than {periodLabel}.");
        }
        catch (Exception ex)
        {
            ShowToast($"Cleanup failed: {ex.Message}", isError: true);
        }
        finally
        {
            PurgeOldDataNowBtn.IsEnabled = true;
        }
    }

    private async Task<OdooConfigRecord> GetAndSaveCurrentFormConfigAsync()
    {
        await SaveSyncPolicyAsync(showToast: false);
        string url = CfgServerUrlTextBox.Text.Trim();
        string db = CfgDatabaseTextBox.Text.Trim();
        string user = CfgUsernameTextBox.Text.Trim();
        string pwd = GetCurrentPassword();

        if (!string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(db) && !string.IsNullOrWhiteSpace(user))
        {
            var config = new OdooConfigRecord(url, db, user, pwd, null, ConnectionStatusText.Text);
            await SqliteDatabaseService.Instance.SaveOdooConfigAsync(config);
            return config;
        }

        return await SqliteDatabaseService.Instance.GetOdooConfigAsync();
    }

    // =========================================================================
    // 5. ODOO CONNECTION ACTIONS (SAVE & TEST)
    // =========================================================================
    private async void SaveConnectionBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var config = new OdooConfigRecord(
                CfgServerUrlTextBox.Text.Trim(),
                CfgDatabaseTextBox.Text.Trim(),
                CfgUsernameTextBox.Text.Trim(),
                GetCurrentPassword(),
                null,
                ConnectionStatusText.Text
            );

            await SqliteDatabaseService.Instance.SaveOdooConfigAsync(config);
            ShowToast("Odoo connection credentials saved to local SQLite.");

            _ = OdooSyncService.Instance.CheckConnectivityAsync();
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to save: {ex.Message}", isError: true);
        }
    }

    private Brush GetSafeBrush(string resourceKey, Color fallbackColor)
    {
        if (TryFindResource(resourceKey) is Brush brush)
            return brush;
        return new SolidColorBrush(fallbackColor);
    }

    private static void SetButtonSpinAnimation(Button button, RotateTransform rotation, ProgressBar? progressBar, TextBlock buttonText, bool isLoading, string loadingText, string defaultText)
    {
        if (isLoading)
        {
            button.IsEnabled = false;
            buttonText.Text = loadingText;
            if (progressBar != null) progressBar.Visibility = Visibility.Visible;

            var spinAnim = new DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = TimeSpan.FromSeconds(0.9),
                RepeatBehavior = RepeatBehavior.Forever
            };
            rotation.BeginAnimation(RotateTransform.AngleProperty, spinAnim);
        }
        else
        {
            rotation.BeginAnimation(RotateTransform.AngleProperty, null);
            rotation.Angle = 0;
            buttonText.Text = defaultText;
            if (progressBar != null) progressBar.Visibility = Visibility.Collapsed;
            button.IsEnabled = true;
        }
    }

    private async void TestConnectionBtn_Click(object sender, RoutedEventArgs e)
    {
        var config = new OdooConfigRecord(
            CfgServerUrlTextBox.Text.Trim(),
            CfgDatabaseTextBox.Text.Trim(),
            CfgUsernameTextBox.Text.Trim(),
            GetCurrentPassword(),
            null,
            null
        );

        TestConnectionProgressBar.Visibility = Visibility.Visible;
        TestConnectionBtn.IsEnabled = false;
        ConnectionStatusDot.Fill = GetSafeBrush("MutedTextBrush", Color.FromRgb(0x9C, 0xA3, 0xAF));
        ConnectionStatusText.Text = "Verifying connection...";

        try
        {
            var result = await OdooSyncService.Instance.TestConnectionAsync(config);

            if (result.Success)
            {
                ConnectionStatusDot.Fill = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));
                ConnectionStatusText.Text = result.Message;
                ShowToast("Odoo connection verified successfully!");
            }
            else
            {
                ConnectionStatusDot.Fill = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
                ConnectionStatusText.Text = result.Message;
                ShowToast(result.Message, isError: true);
            }

            await SqliteDatabaseService.Instance.SaveOdooConfigAsync(config with { LastStatus = ConnectionStatusText.Text });
            _ = OdooSyncService.Instance.CheckConnectivityAsync();
        }
        catch (Exception ex)
        {
            ConnectionStatusDot.Fill = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ConnectionStatusText.Text = $"Error: {ex.Message}";
            ShowToast(ex.Message, isError: true);
        }
        finally
        {
            TestConnectionProgressBar.Visibility = Visibility.Collapsed;
            TestConnectionBtn.IsEnabled = true;
        }
    }

    // =========================================================================
    // 6. MASTER ONE-CLICK SYNCHRONIZATION & CLEAR LOCAL DATA
    // =========================================================================
    private async void SyncAllNowBtn_Click(object sender, RoutedEventArgs e)
    {
        await RunFullSynchronizationAsync();
    }

    public async Task<bool> RunFullSynchronizationAsync()
    {
        try
        {
            SetButtonSpinAnimation(SyncAllNowBtn, MasterSyncIconRotation, null, MasterSyncButtonText, true, "Synchronizing All 12 Odoo Models...", "Sync All Data from Odoo");
            ClearLocalCacheBtn.IsEnabled = false;

            var config = await GetAndSaveCurrentFormConfigAsync();
            if (string.IsNullOrWhiteSpace(config.ServerUrl) || string.IsNullOrWhiteSpace(config.DatabaseName) || string.IsNullOrWhiteSpace(config.Username))
            {
                MasterSyncStepText.Text = "Configuration Incomplete";
                MasterSyncSummaryText.Text = "Please enter your Odoo Server URL, Database Name, Username, and Password/API Key first.";
                MasterSyncSummaryText.Foreground = GetSafeBrush("WarningAmberBrush", Color.FromRgb(0xF5, 0x9E, 0x0B));
                ShowToast("Please fill in your Odoo connection credentials first.", isWarning: true);
                return false;
            }

            var progress = new Progress<SyncProgressReport>(report =>
            {
                MasterSyncStepText.Text = $"Step {report.StepNumber}/{report.TotalSteps}: {report.StatusMessage}";
                MasterSyncPercentText.Text = $"{report.Percentage:0}%";
                MasterSyncProgressBar.Value = report.Percentage;
            });

            var summary = await OdooSyncService.Instance.SyncAllFromOdooAsync(config, progress);

            MasterSyncStepText.Text = "All 12 Odoo Modules Synchronized Successfully";
            MasterSyncPercentText.Text = "100%";
            MasterSyncProgressBar.Value = 100;
            MasterSyncSummaryText.Text = summary.Message;
            MasterSyncSummaryText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await LoadSavedConfigAsync();
            await ReloadAllChildViewsAsync();

            ShowToast(summary.Message);
            return true;
        }
        catch (Exception ex)
        {
            MasterSyncStepText.Text = "Synchronization Interrupted";
            MasterSyncSummaryText.Text = $"Sync Failed: {ex.Message}";
            MasterSyncSummaryText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
            return false;
        }
        finally
        {
            SetButtonSpinAnimation(SyncAllNowBtn, MasterSyncIconRotation, null, MasterSyncButtonText, false, "Synchronizing All 12 Odoo Models...", "Sync All Data from Odoo");
            ClearLocalCacheBtn.IsEnabled = true;
        }
    }

    private async void ClearLocalCacheBtn_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            "Are you sure you want to clear all locally cached Companies, POS Shops, Payment Methods, Catalog, Order, Session, and User records?\n\nYour Odoo Server connection credentials will be kept intact.",
            "Clear Local Database",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await SqliteDatabaseService.Instance.ClearAllLocalDataAsync();
            MasterSyncProgressBar.Value = 0;
            MasterSyncPercentText.Text = "0%";
            MasterSyncStepText.Text = "Local database cleared";
            MasterSyncSummaryText.Text = "All local tables are now empty. Click 'Sync All Data from Odoo' to pull fresh records.";
            MasterSyncSummaryText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            await LoadSavedConfigAsync();
            await ReloadAllChildViewsAsync();
            ShowToast("All local entity data cleared.");
        }
        catch (Exception ex)
        {
            ShowToast($"Failed to clear local data: {ex.Message}", isError: true);
        }
    }

    // =========================================================================
    // 7. INDIVIDUAL MODULE SYNCHRONIZATION HANDLERS (ALL 12 MODELS)
    // =========================================================================
    private async void SyncCompaniesNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncCompaniesNowBtn, SettingsCompanySyncIconRotation, CompaniesSyncProgressBar, SettingsCompanySyncButtonText, true, "Syncing...", "Sync Companies");
            CompaniesSyncDetailText.Text = "Connecting to Odoo & reconciling res.company...";
            CompaniesSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var companies = await OdooSyncService.Instance.FetchOdooCompaniesAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooCompaniesAsync(companies);

            string statusMsg = $"Companies synced: {imported} added, {updated} updated, {deleted} removed ({companies.Count} total).";
            await SqliteDatabaseService.Instance.UpdateCompanySyncStatusAsync(DateTime.Now, statusMsg);

            LastCompaniesSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            CompaniesSyncDetailText.Text = statusMsg;
            CompaniesSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await CompaniesViewControl.ReloadCompaniesFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            CompaniesSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            CompaniesSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncCompaniesNowBtn, SettingsCompanySyncIconRotation, CompaniesSyncProgressBar, SettingsCompanySyncButtonText, false, "Syncing...", "Sync Companies");
        }
    }

    private async void SyncPaymentMethodsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncPaymentMethodsNowBtn, SettingsPayMethodSyncIconRotation, PaymentMethodsSyncProgressBar, SettingsPayMethodSyncButtonText, true, "Syncing...", "Sync Methods");
            PaymentMethodsSyncDetailText.Text = "Connecting to Odoo & reconciling pos.payment.method...";
            PaymentMethodsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var methods = await OdooSyncService.Instance.FetchOdooPaymentMethodsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooPaymentMethodsAsync(methods);

            string statusMsg = $"Payment methods synced: {imported} added, {updated} updated, {deleted} removed ({methods.Count} total).";
            await SqliteDatabaseService.Instance.UpdatePaymentMethodSyncStatusAsync(DateTime.Now, statusMsg);

            LastPaymentMethodsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            PaymentMethodsSyncDetailText.Text = statusMsg;
            PaymentMethodsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await PaymentMethodsViewControl.ReloadPaymentMethodsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            PaymentMethodsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            PaymentMethodsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncPaymentMethodsNowBtn, SettingsPayMethodSyncIconRotation, PaymentMethodsSyncProgressBar, SettingsPayMethodSyncButtonText, false, "Syncing...", "Sync Methods");
        }
    }

    private async void SyncUsersNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncUsersNowBtn, SettingsSyncIconRotation, SyncProgressBar, SettingsSyncButtonText, true, "Syncing...", "Sync Users");
            SyncDetailText.Text = "Connecting to Odoo & reconciling res.users...";
            SyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var odooUsers = await OdooSyncService.Instance.FetchOdooUsersAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooUsersAsync(odooUsers);

            string statusMsg = $"Users synced: {imported} added, {updated} updated, {deleted} removed ({odooUsers.Count} total).";
            await SqliteDatabaseService.Instance.UpdateSyncStatusAsync(DateTime.Now, statusMsg);

            LastSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            SyncDetailText.Text = statusMsg;
            SyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await UsersViewControl.ReloadUsersFromDatabaseAsync(resetDetailView: false);
            UsersViewControl.NotifyUsersUpdated();
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            SyncDetailText.Text = $"Sync Failed: {ex.Message}";
            SyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncUsersNowBtn, SettingsSyncIconRotation, SyncProgressBar, SettingsSyncButtonText, false, "Syncing...", "Sync Users");
        }
    }

    private async void SyncCategoriesNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncCategoriesNowBtn, SettingsCatSyncIconRotation, CategoriesSyncProgressBar, SettingsCatSyncButtonText, true, "Syncing...", "Sync Categories");
            CategoriesSyncDetailText.Text = "Connecting to Odoo & reconciling pos.category...";
            CategoriesSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var odooCategories = await OdooSyncService.Instance.FetchOdooCategoriesAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooCategoriesAsync(odooCategories);

            string statusMsg = $"Categories synced: {imported} added, {updated} updated, {deleted} removed ({odooCategories.Count} total).";
            await SqliteDatabaseService.Instance.UpdateCategorySyncStatusAsync(DateTime.Now, statusMsg);

            LastCategoriesSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            CategoriesSyncDetailText.Text = statusMsg;
            CategoriesSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await CategoriesViewControl.ReloadCategoriesFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            CategoriesSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            CategoriesSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncCategoriesNowBtn, SettingsCatSyncIconRotation, CategoriesSyncProgressBar, SettingsCatSyncButtonText, false, "Syncing...", "Sync Categories");
        }
    }

    private async void SyncAttributesNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncAttributesNowBtn, SettingsAttrSyncIconRotation, AttributesSyncProgressBar, SettingsAttrSyncButtonText, true, "Syncing...", "Sync Attributes");
            AttributesSyncDetailText.Text = "Connecting to Odoo & reconciling product.attribute...";
            AttributesSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var (odooAttrs, odooVals) = await OdooSyncService.Instance.FetchOdooAttributesAsync(config);
            var (aImp, aUpd, aDel, vImp, vUpd, vDel) = await SqliteDatabaseService.Instance.UpsertOdooAttributesAsync(odooAttrs, odooVals);

            string statusMsg = $"Attributes synced: {aImp} added, {aUpd} updated, {aDel} removed ({odooVals.Count} values).";
            await SqliteDatabaseService.Instance.UpdateAttributeSyncStatusAsync(DateTime.Now, statusMsg);

            LastAttributesSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            AttributesSyncDetailText.Text = statusMsg;
            AttributesSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await AttributesViewControl.ReloadAttributesFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            AttributesSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            AttributesSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncAttributesNowBtn, SettingsAttrSyncIconRotation, AttributesSyncProgressBar, SettingsAttrSyncButtonText, false, "Syncing...", "Sync Attributes");
        }
    }

    private async void SyncTagsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncTagsNowBtn, SettingsTagSyncIconRotation, TagsSyncProgressBar, SettingsTagSyncButtonText, true, "Syncing...", "Sync Tags");
            TagsSyncDetailText.Text = "Connecting to Odoo & reconciling product.tag...";
            TagsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var odooTags = await OdooSyncService.Instance.FetchOdooTagsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooTagsAsync(odooTags);

            string statusMsg = $"Tags synced: {imported} added, {updated} updated, {deleted} removed ({odooTags.Count} total).";
            await SqliteDatabaseService.Instance.UpdateTagSyncStatusAsync(DateTime.Now, statusMsg);

            LastTagsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            TagsSyncDetailText.Text = statusMsg;
            TagsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await TagsViewControl.ReloadTagsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            TagsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            TagsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncTagsNowBtn, SettingsTagSyncIconRotation, TagsSyncProgressBar, SettingsTagSyncButtonText, false, "Syncing...", "Sync Tags");
        }
    }

    private async void SyncProductsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncProductsNowBtn, SettingsProdSyncIconRotation, ProductsSyncProgressBar, SettingsProdSyncButtonText, true, "Syncing...", "Sync Products");
            ProductsSyncDetailText.Text = "Connecting to Odoo & reconciling product.template...";
            ProductsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var odooProducts = await OdooSyncService.Instance.FetchOdooProductsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooProductsAsync(odooProducts);

            string statusMsg = $"Products synced: {imported} added, {updated} updated, {deleted} removed ({odooProducts.Count} total).";
            await SqliteDatabaseService.Instance.UpdateProductSyncStatusAsync(DateTime.Now, statusMsg);

            LastProductsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            ProductsSyncDetailText.Text = statusMsg;
            ProductsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await ProductsViewControl.ReloadProductsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            ProductsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            ProductsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncProductsNowBtn, SettingsProdSyncIconRotation, ProductsSyncProgressBar, SettingsProdSyncButtonText, false, "Syncing...", "Sync Products");
        }
    }

    private async void SyncCombosNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncCombosNowBtn, SettingsComboSyncIconRotation, CombosSyncProgressBar, SettingsComboSyncButtonText, true, "Syncing...", "Sync Combos");
            CombosSyncDetailText.Text = "Connecting to Odoo & reconciling Combo Choices...";
            CombosSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var (combos, lines) = await OdooSyncService.Instance.FetchOdooComboChoicesAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooCombosAsync(combos, lines);

            string statusMsg = $"Combos synced: {imported} added, {updated} updated, {deleted} removed ({combos.Count} combos, {lines.Count} items).";
            await SqliteDatabaseService.Instance.UpdateComboSyncStatusAsync(DateTime.Now, statusMsg);

            LastCombosSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            CombosSyncDetailText.Text = statusMsg;
            CombosSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await ComboChoicesViewControl.ReloadCombosFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            CombosSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            CombosSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncCombosNowBtn, SettingsComboSyncIconRotation, CombosSyncProgressBar, SettingsComboSyncButtonText, false, "Syncing...", "Sync Combos");
        }
    }

    private async void SyncSessionsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncSessionsNowBtn, SettingsSessionSyncIconRotation, SessionsSyncProgressBar, SettingsSessionSyncButtonText, true, "Syncing...", "Sync Sessions");
            SessionsSyncDetailText.Text = "Connecting to Odoo & reconciling pos.session...";
            SessionsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var sessionsDto = await OdooSyncService.Instance.FetchOdooSessionsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooSessionsAsync(sessionsDto);

            string statusMsg = $"Sessions synced: {imported} added, {updated} updated, {deleted} removed ({sessionsDto.Count} total).";
            await SqliteDatabaseService.Instance.UpdateSessionSyncStatusAsync(DateTime.Now, statusMsg);

            LastSessionsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            SessionsSyncDetailText.Text = statusMsg;
            SessionsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await SessionsViewControl.ReloadSessionsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            SessionsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            SessionsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncSessionsNowBtn, SettingsSessionSyncIconRotation, SessionsSyncProgressBar, SettingsSessionSyncButtonText, false, "Syncing...", "Sync Sessions");
        }
    }

    private async void SyncOrdersNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncOrdersNowBtn, SettingsOrderSyncIconRotation, OrdersSyncProgressBar, SettingsOrderSyncButtonText, true, "Syncing...", "Sync Orders");
            OrdersSyncDetailText.Text = "Connecting to Odoo & reconciling pos.order & pos.order.line...";
            OrdersSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var (orders, lines, payments) = await OdooSyncService.Instance.FetchOdooOrdersAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooOrdersAsync(orders, lines, payments);

            string statusMsg = $"Orders synced: {imported} added, {updated} updated, {deleted} removed ({orders.Count} orders, {lines.Count} lines).";
            await SqliteDatabaseService.Instance.UpdateOrderSyncStatusAsync(DateTime.Now, statusMsg);

            LastOrdersSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            OrdersSyncDetailText.Text = statusMsg;
            OrdersSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await OrdersViewControl.ReloadOrdersFromDatabaseAsync(resetDetailView: false);
            await PaymentsViewControl.ReloadPaymentsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            OrdersSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            OrdersSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncOrdersNowBtn, SettingsOrderSyncIconRotation, OrdersSyncProgressBar, SettingsOrderSyncButtonText, false, "Syncing...", "Sync Orders");
        }
    }

    private async void SyncPaymentsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncPaymentsNowBtn, SettingsPaymentSyncIconRotation, PaymentsSyncProgressBar, SettingsPaymentSyncButtonText, true, "Syncing...", "Sync Payments");
            PaymentsSyncDetailText.Text = "Connecting to Odoo & reconciling pos.payment...";
            PaymentsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var paymentsDto = await OdooSyncService.Instance.FetchOdooPaymentsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooPaymentsAsync(paymentsDto);

            string statusMsg = $"Payments synced: {imported} added, {updated} updated, {deleted} removed ({paymentsDto.Count} total).";
            await SqliteDatabaseService.Instance.UpdatePaymentSyncStatusAsync(DateTime.Now, statusMsg);

            LastPaymentsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            PaymentsSyncDetailText.Text = statusMsg;
            PaymentsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await PaymentsViewControl.ReloadPaymentsFromDatabaseAsync(resetDetailView: false);
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            PaymentsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            PaymentsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncPaymentsNowBtn, SettingsPaymentSyncIconRotation, PaymentsSyncProgressBar, SettingsPaymentSyncButtonText, false, "Syncing...", "Sync Payments");
        }
    }

    private async void SyncPosConfigsNowBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetButtonSpinAnimation(SyncPosConfigsNowBtn, SettingsPosConfigSyncIconRotation, PosConfigsSyncProgressBar, SettingsPosConfigSyncButtonText, true, "Syncing...", "Sync Shops");
            PosConfigsSyncDetailText.Text = "Connecting to Odoo & reconciling pos.config...";
            PosConfigsSyncDetailText.Foreground = GetSafeBrush("SecondaryTextBrush", Color.FromRgb(0x6B, 0x72, 0x80));

            var config = await GetAndSaveCurrentFormConfigAsync();
            var odooConfigs = await OdooSyncService.Instance.FetchOdooPosConfigsAsync(config);
            var (imported, updated, deleted) = await SqliteDatabaseService.Instance.UpsertOdooPosConfigsAsync(odooConfigs);

            string statusMsg = $"POS Shops synced: {imported} added, {updated} updated, {deleted} removed ({odooConfigs.Count} total).";
            await SqliteDatabaseService.Instance.UpdatePosConfigSyncStatusAsync(DateTime.Now, statusMsg);

            LastPosConfigsSyncedStatusText.Text = $"Last Synced: {DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            PosConfigsSyncDetailText.Text = statusMsg;
            PosConfigsSyncDetailText.Foreground = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));

            await DashboardViewControl.ReloadConfigsFromDatabaseAsync();
            await RefreshDatabaseCountsAsync();

            ShowToast(statusMsg);
        }
        catch (Exception ex)
        {
            PosConfigsSyncDetailText.Text = $"Sync Failed: {ex.Message}";
            PosConfigsSyncDetailText.Foreground = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
            ShowToast($"Sync Failed: {ex.Message}", isError: true);
        }
        finally
        {
            SetButtonSpinAnimation(SyncPosConfigsNowBtn, SettingsPosConfigSyncIconRotation, PosConfigsSyncProgressBar, SettingsPosConfigSyncButtonText, false, "Syncing...", "Sync Shops");
        }
    }

    public void ShowToast(string message, bool isError = false, bool isWarning = false)
    {
        ShellToastMessageText.Text = message;
        if (isWarning)
        {
            ShellToastDot.Fill = GetSafeBrush("WarningAmberBrush", Color.FromRgb(0xF5, 0x9E, 0x0B));
        }
        else if (isError)
        {
            ShellToastDot.Fill = GetSafeBrush("DangerRedBrush", Color.FromRgb(0xDC, 0x26, 0x26));
        }
        else
        {
            ShellToastDot.Fill = GetSafeBrush("ActiveGreenBrush", Color.FromRgb(0x10, 0xB9, 0x81));
        }
        ShellToastBanner.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }
}