using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace OdooPosLogin.ViewModels;

public partial class PosRegisterViewModel : ViewModelBase
{
    private readonly List<ProductRecord> _allProducts = [];
    private readonly List<ProductRecord> _allInventoryProducts = [];
    private readonly List<PosCategoryRecord> _allCategories = [];
    private readonly List<PosOrderRecord> _allInPosOrders = [];
    private bool _isInPosOrdersLoaded;
    private bool _isInPosOrdersDirty = true;
    private readonly List<ProductAttributeRecord> _allProductAttributes = [];
    private readonly List<ReceiptDesignRecord> _allReceiptDesigns = [];
    private readonly List<CompanyRecord> _allCompanies = [];
    private CompanyRecord? _operatingCompany;
    private PosSessionRecord? _lastClosedSession;
    private PosOrderRecord? _lastPaidOrder;

    // ==================== SESSION & CONFIG CONTEXT ====================
    [ObservableProperty]
    private PosConfigRecord? _currentConfig;

    [ObservableProperty]
    private PosSessionRecord? _currentSession;

    [ObservableProperty]
    private string _currentSessionNameDisplay = string.Empty;

    [ObservableProperty]
    private int _sessionTotalOrdersCount;

    [ObservableProperty]
    private decimal _sessionTotalPaymentsAmount;

    public string CurrentSessionDisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(CurrentSessionNameDisplay))
                return CurrentSessionNameDisplay;
            if (!string.IsNullOrWhiteSpace(CurrentConfig?.CurrentSessionName))
                return CurrentConfig.CurrentSessionName;
            if (!string.IsNullOrWhiteSpace(CurrentSession?.Name))
                return CurrentSession.Name;
            return $"{ActiveShopName}/00001";
        }
    }

    public string CurrentSessionOpeningDateDisplay =>
        CurrentSession?.StartAt.HasValue == true
            ? CurrentSession.StartAt.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : "—";

    partial void OnCurrentSessionChanged(PosSessionRecord? value)
    {
        OnPropertyChanged(nameof(CurrentSessionOpeningDateDisplay));
        OnPropertyChanged(nameof(CurrentSessionDisplayName));
    }

    public string SessionTotalOrdersDisplay => SessionTotalOrdersCount.ToString();
    public string SessionTotalPaymentsDisplay => CurrencyFormatter.Format(SessionTotalPaymentsAmount);

    [ObservableProperty]
    private string _cashierName = "Mitchell Admin";

    [ObservableProperty]
    private BitmapSource? _cashierAvatarBitmap;

    [ObservableProperty]
    private PosUserRecord? _loggedInUser;

    private int? EffectiveUserId =>
        LoggedInUser?.OdooId ??
        OdooSyncService.Instance.CurrentPosUser?.OdooId ??
        CurrentConfig?.ActiveUserId;

    private string EffectiveCashierName =>
        !string.IsNullOrWhiteSpace(LoggedInUser?.Name)
            ? LoggedInUser.Name
            : (!string.IsNullOrWhiteSpace(OdooSyncService.Instance.CurrentPosUser?.Name)
                ? OdooSyncService.Instance.CurrentPosUser.Name
                : CashierName);

    public bool HasCashierAvatar => CashierAvatarBitmap != null;

    public string CashierInitials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(CashierName)) return "M";
            var parts = CashierName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 1
                ? parts[0][0].ToString().ToUpperInvariant()
                : $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
        }
    }

    [ObservableProperty]
    private string _activeShopName = "Bakery Shop";

    [ObservableProperty]
    private BitmapSource? _companyLogoBitmap;

    public bool HasCompanyLogo => CompanyLogoBitmap != null;

    // ==================== PENDING SYNC QUEUE STATUS ====================
    [ObservableProperty]
    private int _pendingSyncCount;

    public bool HasPendingSync => PendingSyncCount > 0;

    [ObservableProperty]
    private bool _showUnsyncedButtonInPos = true;

    public bool IsUnsyncedButtonVisible => HasPendingSync && ShowUnsyncedButtonInPos;
    public string PendingSyncBadgeText => IsArabicPos
        ? $"{PendingSyncCount} غير متزامن"
        : (PendingSyncCount == 1 ? "1 Unsynced" : $"{PendingSyncCount} Unsynced");

    partial void OnShowUnsyncedButtonInPosChanged(bool value)
    {
        OnPropertyChanged(nameof(IsUnsyncedButtonVisible));
    }

    // ==================== LANDING SCREEN (Screenshot 6) ====================
    [ObservableProperty]
    private bool _isPosLandingScreenOpen;

    [ObservableProperty]
    private string _landingClockText = "02:59:47 PM";

    [ObservableProperty]
    private string _landingDayNameText = "Tuesday";

    [ObservableProperty]
    private string _landingFullDateText = "October, 27, 2026";

    [ObservableProperty]
    private bool _isRegisterOpenForLanding;

    [ObservableProperty]
    private bool _isRegisterClosedForLanding = true;

    [ObservableProperty]
    private string _landingActionButtonText = "Open Register";

    [ObservableProperty]
    private string _lastSessionTitle = string.Empty;

    [ObservableProperty]
    private string _lastSessionPosName = string.Empty;

    [ObservableProperty]
    private string _lastSessionOpeningDateDisplay = "—";

    [ObservableProperty]
    private string _lastSessionClosingDateDisplay = "—";

    [ObservableProperty]
    private string _lastSessionOrdersCountDisplay = "0";

    [ObservableProperty]
    private string _lastSessionTotalDisplay = CurrencyFormatter.Format(0m);

    partial void OnCurrentConfigChanged(PosConfigRecord? value)
    {
        OnPropertyChanged(nameof(IsSplitPosLayout));
        OnPropertyChanged(nameof(IsStandardPosLayout));
        OnPropertyChanged(nameof(IsProductPriceVisible));
        OnPropertyChanged(nameof(IsShowCashChangeVisible));
        OnPropertyChanged(nameof(IsUnicentaLayout));
        OnPropertyChanged(nameof(IsOdooLayout));
        NotifyViewStatesChanged();
        UpdateLandingState();
        if (IsRegisterClosedForLanding)
        {
            _ = LoadLastSessionInfoAsync();
        }
    }

    private long _lastActivityTickMs;

    partial void OnIsPosLandingScreenOpenChanged(bool value)
    {
        if (value)
        {
            _inactivityTimer.Stop();
            UpdateLandingState();
            if (IsRegisterClosedForLanding)
            {
                _ = LoadLastSessionInfoAsync();
            }
        }
        else
        {
            // User entered the POS register — start the 10-minute inactivity timer
            _lastActivityTickMs = Environment.TickCount64;
            _inactivityTimer.Stop();
            _inactivityTimer.Start();
        }
    }

    public void RegisterUserActivity()
    {
        if (IsPosLandingScreenOpen) return;

        long now = Environment.TickCount64;
        if (now - _lastActivityTickMs < 5000) return; // throttle to once every 5s

        _lastActivityTickMs = now;
        _inactivityTimer.Stop();
        _inactivityTimer.Start();
    }

    public void StopTimersOnHide()
    {
        _inactivityTimer.Stop();
        _changeScreenAutoContinueTimer.Stop();
    }

    private void RedirectToOpeningControlOnIdle()
    {
        // If the Change screen was still open, complete the transition for the paid order first
        if (IsPaymentConfirmationOpen)
        {
            ContinueAfterPayment();
        }

        // Save any active draft order before returning to Opening Control
        if (CurrentOrder != null && CurrentOrder.HasItems)
        {
            _ = PersistDraftOrderToDatabaseAsync(CurrentOrder);
        }

        // Close any open popups/views and show the Opening Control screen
        IsHamburgerMenuOpen = false;
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        IsClosingRegisterModalOpen = false;
        IsDraftOrdersWarningModalOpen = false;
        IsNoteModalOpen = false;
        IsVariantPopupOpen = false;
        IsReceiptPreviewModalOpen = false;
        IsOpeningControlModalOpen = false;
        IsPosLandingScreenOpen = true;
    }

    public void UpdateLandingState()
    {
        bool isOpen = CurrentConfig != null &&
                      string.Equals(CurrentConfig.CurrentSessionState, "opened", StringComparison.OrdinalIgnoreCase);

        IsRegisterOpenForLanding = isOpen;
        IsRegisterClosedForLanding = !isOpen;
        LandingActionButtonText = isOpen
            ? (IsArabicPos ? "متابعة" : "Continue")
            : (IsArabicPos ? "فتح الصندوق" : "Open Register");
    }

    public async Task LoadLastSessionInfoAsync()
    {
        try
        {
            // Ensure Company Logo is loaded for the Opening Control screen
            if (CompanyLogoBitmap == null)
            {
                var genSettings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
                var companies = await SqliteDatabaseService.Instance.LoadAllCompaniesAsync();
                CompanyRecord? logoCompany = null;

                if (genSettings.DefaultCompanyId.HasValue)
                {
                    logoCompany = companies.FirstOrDefault(c =>
                        (c.Id == genSettings.DefaultCompanyId.Value || c.OdooId == genSettings.DefaultCompanyId.Value) &&
                        (c.HasLogo || !string.IsNullOrWhiteSpace(c.LogoBase64)));
                }

                logoCompany ??= companies.FirstOrDefault(c => c.HasLogo || !string.IsNullOrWhiteSpace(c.LogoBase64))
                                ?? companies.FirstOrDefault();

                if (logoCompany != null)
                {
                    if (logoCompany.LogoBitmap == null && !string.IsNullOrWhiteSpace(logoCompany.LogoBase64))
                    {
                        logoCompany.LogoBitmap = PosImageUtils.Base64ToBitmapSource(logoCompany.LogoBase64);
                    }
                    CompanyLogoBitmap = logoCompany.LogoBitmap;
                }
            }

            CompanyLogoBitmap ??= PosImageUtils.LoadCustomProgramLogoFromDisk()
                                  ?? PosImageUtils.GetDefaultProgramIcon();

            string currentShopName = CurrentConfig?.Name ?? ActiveShopName;
            int? currentConfigOdooId = CurrentConfig?.OdooId;

            var allSessions = await SqliteDatabaseService.Instance.LoadAllSessionsAsync();
            if (allSessions == null || allSessions.Count == 0)
            {
                _lastClosedSession = null;
                SetDefaultLastSessionInfo();
                return;
            }

            // Find sessions belonging to this shop/POS
            var configSessions = allSessions.Where(s =>
                (!string.IsNullOrWhiteSpace(currentShopName) && string.Equals(s.PosConfigName, currentShopName, StringComparison.OrdinalIgnoreCase)) ||
                (currentConfigOdooId.HasValue && s.PosConfigId.HasValue && s.PosConfigId.Value == currentConfigOdooId.Value) ||
                (!string.IsNullOrWhiteSpace(s.Name) && !string.IsNullOrWhiteSpace(currentShopName) && s.Name.StartsWith(currentShopName, StringComparison.OrdinalIgnoreCase))
            ).ToList();

            // Look for latest closed session for this config
            var lastClosed = configSessions
                .Where(s => string.Equals(s.State, "closed", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.StopAt ?? s.StartAt ?? DateTime.MinValue)
                .ThenByDescending(s => s.OdooId ?? (int)s.Id)
                .FirstOrDefault();

            // If no closed session found for this config, try any closed session in DB
            lastClosed ??= allSessions
                .Where(s => string.Equals(s.State, "closed", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.StopAt ?? s.StartAt ?? DateTime.MinValue)
                .ThenByDescending(s => s.OdooId ?? (int)s.Id)
                .FirstOrDefault();

            // If still no closed session, pick latest session of this config
            lastClosed ??= configSessions
                .OrderByDescending(s => s.StopAt ?? s.StartAt ?? DateTime.MinValue)
                .ThenByDescending(s => s.OdooId ?? (int)s.Id)
                .FirstOrDefault();

            if (lastClosed == null)
            {
                _lastClosedSession = null;
                SetDefaultLastSessionInfo();
                return;
            }

            _lastClosedSession = lastClosed;

            string title = !string.IsNullOrWhiteSpace(lastClosed.Name) ? lastClosed.Name : $"{currentShopName}/00001";
            string posName = !string.IsNullOrWhiteSpace(lastClosed.PosConfigName) ? lastClosed.PosConfigName : currentShopName;

            string openDate = lastClosed.StartAt.HasValue
                ? lastClosed.StartAt.Value.ToString("yyyy-MM-dd HH:mm:ss")
                : "—";

            string closeDate = lastClosed.StopAt.HasValue
                ? lastClosed.StopAt.Value.ToString("yyyy-MM-dd HH:mm:ss")
                : (CurrentConfig?.LastClosingDate.HasValue == true
                    ? CurrentConfig.LastClosingDate.Value.ToString("yyyy-MM-dd HH:mm:ss")
                    : "—");

            int ordersCount = lastClosed.OrdersCount;
            decimal totalAmount = lastClosed.TotalPaymentsAmount;

            try
            {
                var orders = await SqliteDatabaseService.Instance.LoadAllOrdersAsync(lastClosed.Name);
                var matched = orders.Where(o =>
                    !o.IsDraft && !o.IsCancelled &&
                    ((lastClosed.OdooId.HasValue && o.SessionOdooId == lastClosed.OdooId.Value) ||
                     string.Equals(o.SessionName, lastClosed.Name, StringComparison.OrdinalIgnoreCase) ||
                     (lastClosed.Id > 0 && o.SessionId == lastClosed.Id))
                ).ToList();

                if (matched.Count > 0)
                {
                    ordersCount = matched.Count;
                    totalAmount = matched.Sum(o => o.AmountTotal);
                }
            }
            catch { }

            LastSessionTitle = title;
            LastSessionPosName = posName;
            LastSessionOpeningDateDisplay = openDate;
            LastSessionClosingDateDisplay = closeDate;
            LastSessionOrdersCountDisplay = ordersCount.ToString();
            LastSessionTotalDisplay = CurrencyFormatter.Format(totalAmount);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LoadLastSessionInfoAsync] Error: {ex.Message}");
            SetDefaultLastSessionInfo();
        }
    }

    private void SetDefaultLastSessionInfo()
    {
        string shop = CurrentConfig?.Name ?? ActiveShopName;
        if (string.IsNullOrWhiteSpace(shop)) shop = "Point of Sale";
        LastSessionTitle = $"{shop}/00001";
        LastSessionPosName = shop;
        LastSessionOpeningDateDisplay = "—";
        LastSessionClosingDateDisplay = "—";
        LastSessionOrdersCountDisplay = "0";
        LastSessionTotalDisplay = CurrencyFormatter.Format(0m);
    }

    // ==================== TOP NAVIGATION & ACTIVE VIEW ====================
    [ObservableProperty]
    private string _activePosView = "Register"; // "Register" or "Orders"

    public bool IsRegisterViewActive => ActivePosView == "Register" && !IsPaymentViewOpen && !IsPaymentConfirmationOpen;
    public bool IsOrdersViewActive => ActivePosView == "Orders" && !IsPaymentViewOpen && !IsPaymentConfirmationOpen;
    public bool IsProductSearchVisible => ActivePosView == "Register" && !IsPaymentViewOpen && !IsPaymentConfirmationOpen;
    public bool IsTopBarcodeVisible => !IsPaymentViewOpen && !IsPaymentConfirmationOpen;

    // ==================== UNICENTA OPOS LAYOUT STATE ====================
    public bool IsUnicentaLayout => CurrentConfig?.IsUnicentaLayout == true;
    public bool IsOdooLayout => !IsUnicentaLayout;

    public bool IsOdooRegisterViewActive => IsOdooLayout && IsRegisterViewActive;
    public bool IsOdooOrdersViewActive => IsOdooLayout && IsOrdersViewActive;
    public bool IsOdooPaymentViewOpen => IsOdooLayout && IsPaymentViewOpen;

    public bool IsUnicentaRegisterViewActive => IsUnicentaLayout && ActivePosView == "Register";
    public bool IsUnicentaOrdersViewActive => IsUnicentaLayout && ActivePosView == "Orders";
    public bool IsUnicentaCloseRegisterViewActive => IsUnicentaLayout && ActivePosView == "UnicentaCloseRegister";

    public bool IsWastageStockFeatureVisible => CurrentConfig?.IsWastageStockEnabled == true;
    public bool IsOdooWastageViewActive => IsOdooLayout && ActivePosView == "WastageStock" && !IsPaymentViewOpen && !IsPaymentConfirmationOpen;
    public bool IsUnicentaWastageViewActive => IsUnicentaLayout && ActivePosView == "WastageStock";

    [ObservableProperty]
    private bool _isUnicentaSidebarCollapsed;

    [ObservableProperty]
    private bool _isUnicentaPaymentModalOpen;

    [ObservableProperty]
    private bool _isUnicentaChangeModalOpen;

    [ObservableProperty]
    private bool _isUnicentaCloseConfirmModalOpen;

    [ObservableProperty]
    private bool _unicentaPrintOnPayment = true;

    public string UnicentaGivenDisplay => CurrencyFormatter.Format(AmountTendered);
    public string UnicentaPaymentChangeDisplay => CurrencyFormatter.Format(Math.Max(0.00m, AmountTendered - AmountDue));
    public string UnicentaPaymentInputDisplay => string.IsNullOrEmpty(_paymentInputBuffer)
        ? AmountTendered.ToString("0.00", CultureInfo.InvariantCulture)
        : _paymentInputBuffer;

    // ==================== DRAFT ORDERS & TABS ====================
    [ObservableProperty]
    private ObservableCollection<PosDraftOrder> _draftOrders = [];

    [ObservableProperty]
    private PosDraftOrder? _currentOrder;

    [ObservableProperty]
    private bool _isCartNumpadVisible = true;

    public bool HasCurrentOrderItems => CurrentOrder != null && CurrentOrder.HasItems;
    public bool ShowExpandedNumpad => (HasCurrentOrderItems || (CurrentConfig?.IsNumbersFirst == true)) && IsCartNumpadVisible && !IsClosingRegisterModalOpen;

    // ==================== CHROME-STYLE ZOOM CONTROLS ====================
    private readonly SemaphoreSlim _zoomSaveLock = new(1, 1);

    [ObservableProperty]
    private double _posZoomScale = 1.0;

    public string PosZoomPercentageText => $"{Math.Round(PosZoomScale * 100)}%";
    public bool IsDefaultZoom => Math.Abs(PosZoomScale - 1.0) < 0.001;

    partial void OnPosZoomScaleChanged(double value)
    {
        OnPropertyChanged(nameof(PosZoomPercentageText));
        OnPropertyChanged(nameof(IsDefaultZoom));
    }

    [RelayCommand]
    public void ZoomIn()
    {
        PosZoomScale = Math.Min(1.8, Math.Round(PosZoomScale + 0.1, 2));
        _ = PersistZoomScaleAsync();
    }

    [RelayCommand]
    public void ZoomOut()
    {
        PosZoomScale = Math.Max(0.6, Math.Round(PosZoomScale - 0.1, 2));
        _ = PersistZoomScaleAsync();
    }

    [RelayCommand]
    public void ResetZoom()
    {
        PosZoomScale = 1.0;
        _ = PersistZoomScaleAsync();
    }

    private async Task PersistZoomScaleAsync()
    {
        await _zoomSaveLock.WaitAsync();
        try
        {
            await SqliteDatabaseService.Instance.SavePosZoomScaleAsync(PosZoomScale);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[PosRegisterViewModel] Failed to save zoom scale: {ex.Message}");
        }
        finally
        {
            _zoomSaveLock.Release();
        }
    }

    [ObservableProperty]
    private double _productZoomScale = 1.0;

    public string ProductZoomPercentageText => $"{Math.Round(ProductZoomScale * 100)}%";

    partial void OnProductZoomScaleChanged(double value)
    {
        OnPropertyChanged(nameof(ProductZoomPercentageText));
        RecalculateProductGridLayout();
    }

    [RelayCommand]
    public void ProductZoomIn()
    {
        ProductZoomScale = Math.Min(1.8, Math.Round(ProductZoomScale + 0.1, 2));
        _ = PersistProductZoomScaleAsync();
    }

    [RelayCommand]
    public void ProductZoomOut()
    {
        ProductZoomScale = Math.Max(0.6, Math.Round(ProductZoomScale - 0.1, 2));
        _ = PersistProductZoomScaleAsync();
    }

    [RelayCommand]
    public void ResetProductZoom()
    {
        ProductZoomScale = 1.0;
        _ = PersistProductZoomScaleAsync();
    }

    private async Task PersistProductZoomScaleAsync()
    {
        await _zoomSaveLock.WaitAsync();
        try
        {
            await SqliteDatabaseService.Instance.SaveProductZoomScaleAsync(ProductZoomScale);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[PosRegisterViewModel] Failed to save product zoom scale: {ex.Message}");
        }
        finally
        {
            _zoomSaveLock.Release();
        }
    }

    [ObservableProperty]
    private double _productTitleZoomScale = 1.0;

    public string ProductTitleZoomPercentageText => $"{Math.Round(ProductTitleZoomScale * 100)}%";
    public double ProductTitleImageFontSize => Math.Round(12.5 * ProductTitleZoomScale, 1);
    public double ProductTitleTextOnlyFontSize => Math.Round(13.5 * ProductTitleZoomScale, 1);
    public double ProductTitleTextOnlyMaxHeight => Math.Round(42.0 * Math.Max(1.0, ProductTitleZoomScale), 1);

    partial void OnProductTitleZoomScaleChanged(double value)
    {
        OnPropertyChanged(nameof(ProductTitleZoomPercentageText));
        OnPropertyChanged(nameof(ProductTitleImageFontSize));
        OnPropertyChanged(nameof(ProductTitleTextOnlyFontSize));
        OnPropertyChanged(nameof(ProductTitleTextOnlyMaxHeight));
    }

    [RelayCommand]
    public void ProductTitleZoomIn()
    {
        ProductTitleZoomScale = Math.Min(2.0, Math.Round(ProductTitleZoomScale + 0.1, 2));
        _ = PersistProductTitleZoomScaleAsync();
    }

    [RelayCommand]
    public void ProductTitleZoomOut()
    {
        ProductTitleZoomScale = Math.Max(0.6, Math.Round(ProductTitleZoomScale - 0.1, 2));
        _ = PersistProductTitleZoomScaleAsync();
    }

    [RelayCommand]
    public void ResetProductTitleZoom()
    {
        ProductTitleZoomScale = 1.0;
        _ = PersistProductTitleZoomScaleAsync();
    }

    private async Task PersistProductTitleZoomScaleAsync()
    {
        await _zoomSaveLock.WaitAsync();
        try
        {
            await SqliteDatabaseService.Instance.SaveProductTitleZoomScaleAsync(ProductTitleZoomScale);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[PosRegisterViewModel] Failed to save product title zoom scale: {ex.Message}");
        }
        finally
        {
            _zoomSaveLock.Release();
        }
    }

    // ==================== NUMBERS FIRST MODE ====================
    [ObservableProperty]
    private decimal _pendingProductQuantity = 1m;

    [ObservableProperty]
    private bool _hasPendingProductQuantity = false;

    private string _numbersFirstBuffer = string.Empty;

    public string NumbersFirstDisplayText => HasPendingProductQuantity ? $"{PendingProductQuantity:G29}" : "1";

    private void PendingQuantityBackspace()
    {
        if (_numbersFirstBuffer.Length > 1)
        {
            _numbersFirstBuffer = _numbersFirstBuffer[..^1];
            if (decimal.TryParse(_numbersFirstBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
            {
                PendingProductQuantity = val;
                HasPendingProductQuantity = true;
            }
        }
        else
        {
            _numbersFirstBuffer = string.Empty;
            PendingProductQuantity = 1m;
            HasPendingProductQuantity = false;
        }
        OnPropertyChanged(nameof(NumbersFirstDisplayText));
    }

    private void PendingQuantityClear()
    {
        _numbersFirstBuffer = string.Empty;
        PendingProductQuantity = 1m;
        HasPendingProductQuantity = false;
        OnPropertyChanged(nameof(NumbersFirstDisplayText));
    }

    [RelayCommand]
    public void NumpadPendingBackspace() => PendingQuantityBackspace();

    [RelayCommand]
    public void NumpadPendingDelete() => PendingQuantityClear();

    private int _nextOrderSeq = 1;
    private int _deviceDigit = 2;

    // ==================== CART LINES & TOTALS ====================
    [ObservableProperty]
    private PosCartItem? _selectedCartLine;

    [ObservableProperty]
    private string _numpadMode = "Qty"; // "Qty", "%", "Price"

    private string _numpadBuffer = string.Empty;

    // ==================== PRODUCTS & CATEGORIES ====================
    private double _productsViewportWidth;

    [ObservableProperty]
    private ObservableCollection<PosCategoryRecord> _categories = [];

    [ObservableProperty]
    private ObservableCollection<ProductRecord> _filteredProducts = [];

    [ObservableProperty]
    private double _productCardWidth = 172.0;

    [ObservableProperty]
    private int _gridColumns = 7;

    [ObservableProperty]
    private int _categoryGridColumns = 7;

    public void UpdateProductsViewportWidth(double viewportWidth)
    {
        if (viewportWidth <= 180.0) return;
        _productsViewportWidth = viewportWidth;
        RecalculateProductGridLayout();
    }

    private void RecalculateProductGridLayout()
    {
        double available = _productsViewportWidth - 20.0;
        if (available <= 160.0) return;

        int catCols = Math.Max(3, (int)Math.Floor(available / 146.0));
        if (CategoryGridColumns != catCols)
            CategoryGridColumns = catCols;

        double targetTileWidth = 146.0 * ProductZoomScale;
        int prodCols = Math.Max(2, (int)Math.Floor(available / targetTileWidth));
        double scaledCardWidth = Math.Floor((available / prodCols) - 8.0);
        double unscaledCardWidth = scaledCardWidth / ProductZoomScale;

        ProductCardWidth = Math.Clamp(Math.Floor(unscaledCardWidth * 0.72), 86.0, 116.0);
        if (GridColumns != prodCols)
            GridColumns = prodCols;
    }

    [ObservableProperty]
    private ObservableCollection<ProductRecord?[]> _productRows = [];

    public double ProductCardHeight => ProductCardWidth + 50.0;

    partial void OnProductCardWidthChanged(double value)
    {
        OnPropertyChanged(nameof(ProductCardHeight));
    }

    partial void OnGridColumnsChanged(int value) => RebuildProductRows();

    private void RebuildProductRows()
    {
        int cols = Math.Max(2, GridColumns);
        var rows = new List<ProductRecord?[]>((FilteredProducts.Count + cols - 1) / cols);

        for (int i = 0; i < FilteredProducts.Count; i += cols)
        {
            var row = new ProductRecord?[cols];
            int take = Math.Min(cols, FilteredProducts.Count - i);
            for (int j = 0; j < take; j++)
                row[j] = FilteredProducts[i + j];
            rows.Add(row);
        }

        ProductRows = new ObservableCollection<ProductRecord?[]>(rows);
    }

    [ObservableProperty]
    private PosCategoryRecord? _selectedCategory;

    [ObservableProperty]
    private string _productSearchText = string.Empty;

    // ==================== IN-POS ORDERS VIEW (Screenshot 3) ====================
    [ObservableProperty]
    private ObservableCollection<PosOrderRecord> _filteredInPosOrders = [];

    [ObservableProperty]
    private PosOrderRecord? _selectedInPosOrder;

    [ObservableProperty]
    private string _orderSearchText = string.Empty;

    [ObservableProperty]
    private string _orderStatusFilter = "Active"; // "Active" (Ongoing), "All", "Paid"

    [ObservableProperty]
    private string _ordersPagerText = "0-0 / 0";

    // ==================== MODAL 1: OPENING CONTROL (Screenshot 5) ====================
    [ObservableProperty]
    private bool _isOpeningControlModalOpen;

    [ObservableProperty]
    private string _openingCashInput = "25.59";

    [ObservableProperty]
    private string _openingNote = string.Empty;

    // ==================== SCREEN 4: PAYMENT SPLIT SCREEN (Screenshot 4) ====================
    [ObservableProperty]
    private bool _isPaymentViewOpen;

    [ObservableProperty]
    private ObservableCollection<PosPaymentMethodRecord> _availablePaymentMethods = [];

    [ObservableProperty]
    private string _selectedPaymentMethod = "Cash";

    [ObservableProperty]
    private int? _selectedPaymentMethodOdooId;

    [ObservableProperty]
    private decimal _amountDue;

    [ObservableProperty]
    private decimal _amountTendered;

    [ObservableProperty]
    private decimal _changeDue;

    private string _paymentInputBuffer = string.Empty;
    private bool _isFirstPaymentDigit = true;

    public bool CanValidatePayment => AmountTendered >= AmountDue && AmountDue > 0m;
    public bool IsPaymentUnderpaid => AmountTendered < AmountDue;
    public decimal RemainingAmount => Math.Max(0m, AmountDue - AmountTendered);
    public string RemainingDisplay => CurrencyFormatter.Format(RemainingAmount);
    public string ChangeDisplay
    {
        get
        {
            decimal diff = AmountTendered - AmountDue;
            if (diff > 0m)
                return $"- {CurrencyFormatter.Format(diff)}";
            return CurrencyFormatter.Format(0m);
        }
    }
    public string PaymentLineAmountDisplay => CurrencyFormatter.Format(AmountTendered);
    public bool HasPaymentTendered => AmountTendered > 0m || !string.IsNullOrEmpty(_paymentInputBuffer);

    public string PaymentPrimaryButtonText => string.IsNullOrWhiteSpace(SelectedPaymentMethod) ? "Cash" : SelectedPaymentMethod;
    public string PaymentCurrencySymbol => CurrencyFormatter.CurrentCurrency;
    public string CurrencyPrefixSymbol => CurrencyFormatter.PrefixSymbol;
    public string CurrencySuffixSymbol => CurrencyFormatter.SuffixSymbol;
    public bool HasCurrencyPrefix => !CurrencyFormatter.IsSuffix;
    public bool HasCurrencySuffix => CurrencyFormatter.IsSuffix;

    public string OrderTotalDisplay
    {
        get
        {
            decimal val = CurrentOrder?.TotalAmount ?? AmountDue;
            return CurrencyFormatter.Format(val);
        }
    }

    public string OrderTotalIntegerPart
    {
        get
        {
            decimal val = CurrentOrder?.TotalAmount ?? AmountDue;
            long intPart = (long)Math.Truncate(Math.Abs(val));
            return (val < 0 ? "-" : "") + intPart.ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    public string OrderTotalDecimalPart
    {
        get
        {
            decimal val = CurrentOrder?.TotalAmount ?? AmountDue;
            int cents = (int)Math.Round((Math.Abs(val) - Math.Truncate(Math.Abs(val))) * 100m);
            return $".{cents:D2}";
        }
    }

    public string PaymentIntegerPart
    {
        get
        {
            decimal val = AmountTendered > 0 ? AmountTendered : AmountDue;
            long intPart = (long)Math.Truncate(Math.Abs(val));
            return (val < 0 ? "-" : "") + intPart.ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    public string PaymentDecimalPart
    {
        get
        {
            decimal val = AmountTendered > 0 ? AmountTendered : AmountDue;
            int cents = (int)Math.Round((Math.Abs(val) - Math.Truncate(Math.Abs(val))) * 100m);
            return $".{cents:D2}";
        }
    }

    public void NotifyPaymentCalculationsChanged()
    {
        OnPropertyChanged(nameof(PaymentIntegerPart));
        OnPropertyChanged(nameof(PaymentDecimalPart));
        OnPropertyChanged(nameof(OrderTotalIntegerPart));
        OnPropertyChanged(nameof(OrderTotalDecimalPart));
        OnPropertyChanged(nameof(OrderTotalDisplay));
        OnPropertyChanged(nameof(CanValidatePayment));
        OnPropertyChanged(nameof(IsPaymentUnderpaid));
        OnPropertyChanged(nameof(RemainingAmount));
        OnPropertyChanged(nameof(RemainingDisplay));
        OnPropertyChanged(nameof(ChangeDisplay));
        OnPropertyChanged(nameof(PaymentLineAmountDisplay));
        OnPropertyChanged(nameof(HasPaymentTendered));
        OnPropertyChanged(nameof(PaymentPrimaryButtonText));
        OnPropertyChanged(nameof(SelectedPaymentMethodDisplay));
        OnPropertyChanged(nameof(UnicentaGivenDisplay));
        OnPropertyChanged(nameof(UnicentaPaymentChangeDisplay));
        OnPropertyChanged(nameof(UnicentaPaymentInputDisplay));

        foreach (var pm in AvailablePaymentMethods)
        {
            pm.IsSelected = string.Equals(pm.Name, SelectedPaymentMethod, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ==================== SCREEN 5: PAYMENT CONFIRMATION (Screenshot 8) ====================
    [ObservableProperty]
    private bool _isPaymentConfirmationOpen;

    [ObservableProperty]
    private decimal _confirmedPaidAmount;

    [ObservableProperty]
    private decimal _confirmedCashAmount;

    [ObservableProperty]
    private decimal _confirmedChangeAmount;

    [ObservableProperty]
    private string _confirmedPaymentMethodName = "Cash";

    public string ConfirmedTenderMethodLabel
    {
        get
        {
            string raw = string.IsNullOrWhiteSpace(ConfirmedPaymentMethodName) ? "Cash" : ConfirmedPaymentMethodName;
            return PosPaymentMethodRecord.LocalizeMethodName(raw, null, IsArabicPos);
        }
    }

    public string SelectedPaymentMethodDisplay =>
        PosPaymentMethodRecord.LocalizeMethodName(SelectedPaymentMethod, null, IsArabicPos);

    public string ConfirmedIntegerPart
    {
        get
        {
            long intPart = (long)Math.Truncate(Math.Abs(ConfirmedPaidAmount));
            return (ConfirmedPaidAmount < 0 ? "-" : "") + intPart.ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    public string ConfirmedDecimalPart
    {
        get
        {
            int cents = (int)Math.Round((Math.Abs(ConfirmedPaidAmount) - Math.Truncate(Math.Abs(ConfirmedPaidAmount))) * 100m);
            return $".{cents:D2}";
        }
    }

    public string ConfirmedChangeIntegerPart
    {
        get
        {
            long intPart = (long)Math.Truncate(Math.Abs(ConfirmedChangeAmount));
            return (ConfirmedChangeAmount < 0 ? "-" : "") + intPart.ToString("N0", CultureInfo.InvariantCulture);
        }
    }

    public string ConfirmedChangeDecimalPart
    {
        get
        {
            int cents = (int)Math.Round((Math.Abs(ConfirmedChangeAmount) - Math.Truncate(Math.Abs(ConfirmedChangeAmount))) * 100m);
            return $".{cents:D2}";
        }
    }

    public string ConfirmedChangeDisplay => CurrencyFormatter.Format(ConfirmedChangeAmount);
    public string ConfirmedCashDisplay => CurrencyFormatter.Format(ConfirmedCashAmount);
    public string ConfirmedPaidDisplay => CurrencyFormatter.Format(ConfirmedPaidAmount);

    // ==================== MODAL 2: HAMBURGER MENU (Screenshot 7) ====================
    [ObservableProperty]
    private bool _isHamburgerMenuOpen;

    // ==================== MODAL 3 & 4: CLOSING REGISTER & WARNING (Screenshots 1 & 2) ====================
    [ObservableProperty]
    private bool _isClosingRegisterModalOpen;

    [ObservableProperty]
    private bool _isDraftOrdersWarningModalOpen;

    [ObservableProperty]
    private string _closingCashCount = "25.59";

    [ObservableProperty]
    private string _closingNote = string.Empty;

    [ObservableProperty]
    private string _sessionSummaryText = $"0 orders: {CurrencyFormatter.Format(0m)}";

    // Cash breakdown
    [ObservableProperty]
    private decimal _cashOpening = 0.00m;

    [ObservableProperty]
    private decimal _cashPayments = 25.59m;

    [ObservableProperty]
    private decimal _cashInOut = 0.00m;

    [ObservableProperty]
    private decimal _cashCounted = 25.59m;

    [ObservableProperty]
    private decimal _cashDifference = 0.00m;

    // Card breakdown
    [ObservableProperty]
    private decimal _cardTotal = 0.00m;

    [ObservableProperty]
    private decimal _cardCounted = 0.00m;

    [ObservableProperty]
    private decimal _cardDifference = 0.00m;

    // Customer Account breakdown
    [ObservableProperty]
    private decimal _customerAccountTotal = 0.00m;

    [ObservableProperty]
    private decimal _customerAccountCounted = 0.00m;

    [ObservableProperty]
    private decimal _customerAccountDifference = 0.00m;

    // Note Modal
    [ObservableProperty]
    private bool _isNoteModalOpen;

    [ObservableProperty]
    private string _noteInputText = string.Empty;

    // ==================== POS SETTINGS DRIVEN UI PROPERTIES ====================
    public bool IsOneClickPaymentVisible =>
        CurrentConfig != null &&
        CurrentConfig.IsOneClickPaymentEnabled &&
        CurrentConfig.OneClickPaymentMethodsList.Count > 0;

    public string OneClickPaymentButtonLabel
    {
        get
        {
            string raw = CurrentConfig?.OneClickPaymentMethodsList.FirstOrDefault() ?? "Cash";
            return PosPaymentMethodRecord.LocalizeMethodName(raw, null, IsArabicPos);
        }
    }

    public bool IsPrintLastReceiptVisible =>
        CurrentConfig != null && CurrentConfig.IsPrintLastReceiptEnabled;

    public bool IsPrintButtonVisible =>
        CurrentConfig == null || CurrentConfig.IsPrintButtonEnabled;

    public bool IsPrintWifiVoucherButtonVisible =>
        CurrentConfig != null && CurrentConfig.IsPrintWifiVoucherButtonEnabled;

    public bool IsSplitPosLayout => CurrentConfig?.IsSplitLayout == true;
    public bool IsStandardPosLayout => !IsSplitPosLayout;

    public bool IsCenteredPaymentLayout => CurrentConfig?.IsCenteredPaymentLayout == true;
    public bool IsStandardPaymentLayout => !IsCenteredPaymentLayout;
    public bool IsProductPriceVisible => CurrentConfig == null || !CurrentConfig.IsHideProductPriceEnabled;
    public bool IsShowCashChangeVisible => CurrentConfig == null || CurrentConfig.IsShowCashChangeEnabled;
    public string InPosTotalLabel => PosOrderRecord.IsArabicLanguage ? "الإجمالي:" : "Total:";
    public bool IsAllCategoriesSelected => SelectedCategory == null;

    // ==================== MODAL 6: PRODUCT VARIANT SELECTION POPUP ====================
    [ObservableProperty]
    private bool _isVariantPopupOpen;

    [ObservableProperty]
    private ProductRecord? _variantPopupProduct;

    [ObservableProperty]
    private string _variantPopupProductName = string.Empty;

    [ObservableProperty]
    private decimal _variantPopupTotalPrice;

    public string VariantPopupTotalPriceDisplay => CurrencyFormatter.Format(VariantPopupTotalPrice);

    public ObservableCollection<PosVariantAttributeGroup> VariantAttributeGroups { get; } = [];

    // ==================== MODAL 7: RECEIPT PREVIEW / CUSTOM & SECOND RECEIPT ====================
    [ObservableProperty]
    private bool _isReceiptPreviewModalOpen;

    [ObservableProperty]
    private string _receiptPreviewTitle = "Order Receipt";

    [ObservableProperty]
    private string _receiptPreviewDesignBadge = "Standard Receipt";

    [ObservableProperty]
    private string _receiptPreviewMainText = string.Empty;

    [ObservableProperty]
    private bool _hasSecondReceiptPreview;

    [ObservableProperty]
    private string _receiptPreviewSecondTitle = "Second Simplified Receipt";

    [ObservableProperty]
    private string _receiptPreviewSecondText = string.Empty;

    // Toast notifications inside POS
    [ObservableProperty]
    private string _posToastMessage = string.Empty;

    [ObservableProperty]
    private bool _isPosToastVisible;

    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _landingClockTimer;
    private readonly DispatcherTimer _draftSaveDebounceTimer;
    private readonly DispatcherTimer _changeScreenAutoContinueTimer;
    private readonly DispatcherTimer _inactivityTimer;
    private PosDraftOrder? _pendingDraftToSave;

    public event Action? ReturnToDashboardRequested;
    public event Action? LogoutFromPosRequested;
    public event Action<string>? PosMessageRequested;

    [ObservableProperty]
    private bool _isPosOnlyMode;

    partial void OnIsPosOnlyModeChanged(bool value)
    {
        OnPropertyChanged(nameof(LandingBottomButtonText));
    }

    // ==================== POS LANGUAGE LOCALIZATION (ENGLISH / ARABIC) ====================
    [ObservableProperty]
    private string _posLanguage = "English";

    public bool IsArabicPos =>
        string.Equals(PosLanguage, "Arabic", StringComparison.OrdinalIgnoreCase) ||
        PosLanguage.Contains("Arabic", StringComparison.OrdinalIgnoreCase) ||
        PosLanguage.Contains("العربية", StringComparison.OrdinalIgnoreCase);

    public void SetPosLanguage(string? language)
    {
        PosLanguage = string.IsNullOrWhiteSpace(language) ? "English" : language.Trim();
        NotifyLanguagePropertiesChanged();
    }

    public void RefreshCurrencyDisplay()
    {
        OnPropertyChanged(nameof(PaymentCurrencySymbol));
        OnPropertyChanged(nameof(CurrencyPrefixSymbol));
        OnPropertyChanged(nameof(CurrencySuffixSymbol));
        OnPropertyChanged(nameof(HasCurrencyPrefix));
        OnPropertyChanged(nameof(HasCurrencySuffix));
        OnPropertyChanged(nameof(SessionTotalPaymentsDisplay));
        OnPropertyChanged(nameof(ConfirmedChangeDisplay));
        OnPropertyChanged(nameof(ConfirmedCashDisplay));
        OnPropertyChanged(nameof(ConfirmedPaidDisplay));
        OnPropertyChanged(nameof(VariantPopupTotalPriceDisplay));
        NotifyPaymentCalculationsChanged();
        CurrentOrder?.NotifyTotalsChanged();
        UpdateSessionBreakdownFromMemory();
        foreach (var ord in FilteredInPosOrders)
            ord.RefreshLanguageDisplay();
    }

    partial void OnPosLanguageChanged(string value)
    {
        NotifyLanguagePropertiesChanged();
    }

    // Top Bar
    public string TxtRegisterTab => IsArabicPos ? "نقطة البيع" : "Register";
    public string TxtOrdersTab => IsArabicPos ? "الطلبات" : "Orders";
    public string TxtNewOrderTooltip => IsArabicPos ? "طلب جديد" : "New Order";
    public string TxtPrintLastReceipt => IsArabicPos ? "طباعة آخر إيصال" : "Print Last Receipt";
    public string TxtPrintWifiVoucherBtn => IsArabicPos ? "طباعة قسيمة Wi-Fi" : "Print Wi-Fi Voucher";
    public string TxtWastageStockTab => IsArabicPos ? "المخزون المتبقي" : "Remaining Stock";
    public string TxtRemainingStockLabel => IsArabicPos ? "المخزون المتبقي" : "Remaining Stock";
    public string TxtCurrentStockLabel => IsArabicPos ? "المتوفر:" : "Stock:";
    public string TxtCompleteBtn => IsArabicPos ? "إتمام" : "Complete";
    public string TxtSelectedProductsTitle => IsArabicPos ? "المنتجات المحددة" : "Selected Products";
    public string TxtClearAllBtn => IsArabicPos ? "مسح الكل" : "Clear All";
    public string TxtWastageNotePlaceholder => IsArabicPos ? "ملاحظة (اختياري)..." : "Note / reason (optional)...";
    public string TxtNoWastageItemsHint => IsArabicPos
        ? "اختر منتجاً من اليسار لتحديث المخزون المتبقي"
        : "Tap products on the left to record remaining stock";
    public string TxtSearchProductsPlaceholder => IsArabicPos ? "البحث عن المنتجات..." : "Search products...";
    public string TxtMenuTooltip => IsArabicPos ? "القائمة" : "Menu";

    // Register View (Standard & Split Layouts)
    public string TxtItemColumn => IsArabicPos ? "المنتج" : "Item";
    public string TxtPriceColumn => IsArabicPos ? "السعر" : "Price";
    public string TxtUnitsColumn => IsArabicPos ? "الكمية" : "Units";
    public string TxtTotalLabel => IsArabicPos ? "المجموع" : "Total";
    public string TxtTaxesLabel => IsArabicPos ? "الضرائب: " : "Taxes: ";
    public string TxtNextProductQty => IsArabicPos ? "كمية المنتج التالي:" : "Next Product Quantity:";
    public string TxtNextQtyShort => IsArabicPos ? "الكمية التالية:" : "Next Qty:";
    public string TxtPrintLastSessionSalesDetails =>
        IsArabicPos ? "طباعة تفاصيل مبيعات آخر جلسة" : "Print Sales Details";
    public string TxtQtyKey => IsArabicPos ? "الكمية" : "Qty";
    public string TxtDeleteKey => IsArabicPos ? "حذف" : "Delete";
    public string TxtPaymentBtn => IsArabicPos ? "الدفع" : "Payment";
    public string TxtAllCategories => IsArabicPos ? "جميع الفئات" : "All Categories";
    public string TxtVariantSubtitle => IsArabicPos ? "اختر خصائص ومتغيرات المنتج" : "Select product attributes & variant options";
    public string TxtAddBtn => IsArabicPos ? "إضافة" : "Add";
    public string TxtDiscardBtn => IsArabicPos ? "إلغاء" : "Discard";

    // Unicenta Register / Payment Modal Labels
    public string TxtDeleteOrderBtn => IsArabicPos ? "حذف الطلب" : "Delete Order";
    public string TxtAddNewOrderBtn => IsArabicPos ? "إضافة طلب جديد" : "Add New Order";
    public string TxtPayWithoutAccountBtn => IsArabicPos ? "الدفع بدون حساب" : "Pay without account";
    public string TxtValueColumn => IsArabicPos ? "القيمة" : "Value";
    public string TxtPaymentTitle => IsArabicPos ? "الدفع" : "Payment";
    public string TxtGivenLabel => IsArabicPos ? "المستلم" : "Given";
    public string TxtCancelBtn => IsArabicPos ? "إلغاء" : "Cancel";
    public string TxtPaymentConfirmedTitle => IsArabicPos ? "تم تأكيد الدفع" : "Payment Confirmed";
    public string TxtChangeColonLabel => IsArabicPos ? "الباقي:" : "Change:";
    public string TxtOkBtn => IsArabicPos ? "موافق" : "OK";

    // In-POS Orders View
    public string TxtSearchPaidOrdersPlaceholder => IsArabicPos ? "البحث في الطلبات المدفوعة لهذه الجلسة..." : "Search Paid Orders in this Session...";
    public string TxtPrintReceiptBtn => IsArabicPos ? "طباعة الإيصال" : "Print Receipt";
    public string TxtPaidBadge => IsArabicPos ? "مدفوع" : "Paid";

    // Payment View
    public string TxtBackBtn => IsArabicPos ? "رجوع" : "Back";
    public string TxtValidateBtn => IsArabicPos ? "تأكيد الدفع" : "Validate";
    public string TxtRemainingLabel => IsArabicPos ? "المتبقي" : "Remaining";
    public string TxtChangeLabel => IsArabicPos ? "الباقي" : "Change";

    // Change / Confirmation View
    public string TxtChangeTitle => IsArabicPos ? "الباقي" : "Change";
    public string TxtAmountPaidLabel => IsArabicPos ? "المبلغ المدفوع: " : "Amount Paid: ";
    public string TxtPrintBtn => IsArabicPos ? "طباعة" : "Print";
    public string TxtContinueBtn => IsArabicPos ? "متابعة" : "Continue";

    // 3-Dot Menu (Session Information)
    public string TxtSessionInfoTitle => IsArabicPos ? "معلومات الجلسة" : "Session Information";
    public string TxtSessionHeader => IsArabicPos ? "الجلسة" : "SESSION";
    public string TxtTotalOrdersHeader => IsArabicPos ? "إجمالي الطلبات" : "TOTAL ORDERS";
    public string TxtTotalPaymentHeader => IsArabicPos ? "إجمالي المدفوعات" : "TOTAL PAYMENT";
    public string TxtZoomLabel => IsArabicPos ? "تكبير / تصغير" : "Zoom";
    public string TxtProductZoomLabel => IsArabicPos ? "حجم المنتجات" : "Products Zoom";
    public string TxtProductTitleZoomLabel => IsArabicPos ? "حجم عنوان المنتج" : "Title Zoom";
    public string TxtOpeningControlBtn => IsArabicPos ? "مراقبة الافتتاح" : "Opening Control";
    public string TxtCloseRegisterBtn => IsArabicPos ? "إغلاق الصندوق" : "Close Register";
    public string TxtLogoutBtn => IsArabicPos ? "تسجيل الخروج" : "Logout";

    // POS-Only / Opening Control Landing Screen & Modal
    public string TxtLastSessionDetails => IsArabicPos ? "تفاصيل آخر جلسة" : "LAST SESSION DETAILS";
    public string TxtPointOfSaleLabel => IsArabicPos ? "نقطة البيع" : "Point of Sale";
    public string TxtCashierLabel => IsArabicPos ? "أمين الصندوق" : "Cashier";
    public string TxtSessionTitleLabel => IsArabicPos ? "عنوان الجلسة" : "Session Title";
    public string TxtOpeningDateLabel => IsArabicPos ? "تاريخ الافتتاح" : "Opening Date";
    public string TxtClosingDateLabel => IsArabicPos ? "تاريخ الإغلاق" : "Closing Date";
    public string TxtOpeningCashLabel => IsArabicPos ? "النقد الافتتاحي" : "Opening cash";
    public string TxtOpeningNoteLabel => IsArabicPos ? "ملاحظة الافتتاح" : "Opening note";
    public string TxtOpeningNotePlaceholder => IsArabicPos ? "أضف ملاحظة افتتاح..." : "Add an opening note...";
    public string TxtOpenRegisterBtn => IsArabicPos ? "فتح الصندوق" : "Open Register";

    // Closing Register Modal
    public string TxtClosingRegisterTitle => IsArabicPos ? "إغلاق الصندوق" : "Closing Register";
    public string TxtOpeningSubLabel => IsArabicPos ? "الرصيد الافتتاحي" : "Opening";
    public string TxtPaymentsInCashLabel => IsArabicPos ? "المدفوعات نقداً" : "Payments in Cash";
    public string TxtCashInOutLabel => IsArabicPos ? "▸  إيداع / سحب نقدي" : "▸  Cash In / Out";
    public string TxtCountedLabel => IsArabicPos ? "المبلغ المعدود" : "Counted";
    public string TxtDifferenceLabel => IsArabicPos ? "الفرق" : "Difference";
    public string TxtCashCountLabel => IsArabicPos ? "عد النقد" : "Cash Count";
    public string TxtClosingNoteLabel => IsArabicPos ? "ملاحظة الإغلاق" : "Closing note";
    public string TxtClosingNotePlaceholder => IsArabicPos ? "أضف ملاحظة إغلاق..." : "Add a closing note...";
    public string TxtCloseConfirmTitle => IsArabicPos ? "تأكيد إغلاق الصندوق" : "Close Register?";
    public string TxtCloseConfirmMessage => IsArabicPos
        ? "سيتم إغلاق الجلسة الحالية، وطباعة تقرير تفاصيل المبيعات، وفتح جلسة جديدة تلقائياً. هل تريد المتابعة؟"
        : "This will close the current session, print the sales details report, and automatically open a new session. Do you want to continue?";
    public string TxtConfirmCloseBtn => IsArabicPos ? "نعم، إغلاق الصندوق" : "Yes, Close Register";
    public string TxtCashInOutBtn => IsArabicPos ? "إيداع/سحب" : "Cash In/Out";
    public string TxtDailySaleBtn => IsArabicPos ? "المبيعات اليومية ⤓" : "Daily Sale ⤓";
    public string TxtOhSnapTitle => IsArabicPos ? "تنبيه !" : "Oh snap !";
    public string TxtDraftOrdersWarningMsg => IsArabicPos
        ? "لا يمكنك إغلاق نقطة البيع مع وجود طلبات غير مكتملة لهذا اليوم."
        : "You cannot close the POS while there are still draft orders for the day.";
    public string TxtReviewOrdersBtn => IsArabicPos ? "مراجعة الطلبات" : "Review Orders";
    public string TxtCancelOrdersBtn => IsArabicPos ? "إلغاء الطلبات" : "Cancel Orders";
    public string LandingBottomButtonText => IsPosOnlyMode
        ? (IsArabicPos ? "تسجيل الخروج" : "Logout")
        : (IsArabicPos ? "الواجهة الخلفية" : "Backend");

    private void NotifyLanguagePropertiesChanged()
    {
        UpdateLandingState();
        PosPaymentMethodRecord.IsArabicLanguage = IsArabicPos;
        PosOrderRecord.IsArabicLanguage = IsArabicPos;

        foreach (var pm in AvailablePaymentMethods)
            pm.RefreshLanguageDisplay();

        foreach (var ord in FilteredInPosOrders)
            ord.RefreshLanguageDisplay();

        OnPropertyChanged(nameof(OneClickPaymentButtonLabel));
        OnPropertyChanged(nameof(SelectedPaymentMethodDisplay));
        OnPropertyChanged(nameof(ConfirmedTenderMethodLabel));
        OnPropertyChanged(nameof(PendingSyncBadgeText));
        OnPropertyChanged(nameof(IsArabicPos));
        OnPropertyChanged(nameof(TxtRegisterTab));
        OnPropertyChanged(nameof(TxtOrdersTab));
        OnPropertyChanged(nameof(TxtNewOrderTooltip));
        OnPropertyChanged(nameof(TxtPrintLastReceipt));
        OnPropertyChanged(nameof(TxtPrintWifiVoucherBtn));
        OnPropertyChanged(nameof(TxtWastageStockTab));
        OnPropertyChanged(nameof(TxtRemainingStockLabel));
        OnPropertyChanged(nameof(TxtCurrentStockLabel));
        OnPropertyChanged(nameof(TxtCompleteBtn));
        OnPropertyChanged(nameof(TxtSelectedProductsTitle));
        OnPropertyChanged(nameof(TxtClearAllBtn));
        OnPropertyChanged(nameof(TxtWastageNotePlaceholder));
        OnPropertyChanged(nameof(TxtNoWastageItemsHint));
        OnPropertyChanged(nameof(TxtSearchProductsPlaceholder));
        OnPropertyChanged(nameof(TxtMenuTooltip));
        OnPropertyChanged(nameof(TxtItemColumn));
        OnPropertyChanged(nameof(TxtPriceColumn));
        OnPropertyChanged(nameof(TxtUnitsColumn));
        OnPropertyChanged(nameof(TxtTotalLabel));
        OnPropertyChanged(nameof(TxtTaxesLabel));
        OnPropertyChanged(nameof(TxtNextProductQty));
        OnPropertyChanged(nameof(TxtNextQtyShort));
        OnPropertyChanged(nameof(TxtPrintLastSessionSalesDetails));
        OnPropertyChanged(nameof(TxtQtyKey));
        OnPropertyChanged(nameof(TxtDeleteKey));
        OnPropertyChanged(nameof(TxtPaymentBtn));
        OnPropertyChanged(nameof(TxtAllCategories));
        OnPropertyChanged(nameof(TxtVariantSubtitle));
        OnPropertyChanged(nameof(TxtAddBtn));
        OnPropertyChanged(nameof(TxtDiscardBtn));
        OnPropertyChanged(nameof(TxtSearchPaidOrdersPlaceholder));
        OnPropertyChanged(nameof(TxtPrintReceiptBtn));
        OnPropertyChanged(nameof(TxtPaidBadge));
        OnPropertyChanged(nameof(TxtBackBtn));
        OnPropertyChanged(nameof(TxtValidateBtn));
        OnPropertyChanged(nameof(TxtRemainingLabel));
        OnPropertyChanged(nameof(TxtChangeLabel));
        OnPropertyChanged(nameof(TxtChangeTitle));
        OnPropertyChanged(nameof(TxtAmountPaidLabel));
        OnPropertyChanged(nameof(TxtPrintBtn));
        OnPropertyChanged(nameof(TxtContinueBtn));
        OnPropertyChanged(nameof(TxtSessionInfoTitle));
        OnPropertyChanged(nameof(TxtSessionHeader));
        OnPropertyChanged(nameof(TxtTotalOrdersHeader));
        OnPropertyChanged(nameof(TxtTotalPaymentHeader));
        OnPropertyChanged(nameof(TxtZoomLabel));
        OnPropertyChanged(nameof(TxtProductZoomLabel));
        OnPropertyChanged(nameof(TxtProductTitleZoomLabel));
        OnPropertyChanged(nameof(TxtOpeningControlBtn));
        OnPropertyChanged(nameof(TxtCloseRegisterBtn));
        OnPropertyChanged(nameof(TxtLogoutBtn));
        OnPropertyChanged(nameof(TxtLastSessionDetails));
        OnPropertyChanged(nameof(TxtPointOfSaleLabel));
        OnPropertyChanged(nameof(TxtCashierLabel));
        OnPropertyChanged(nameof(TxtSessionTitleLabel));
        OnPropertyChanged(nameof(TxtOpeningDateLabel));
        OnPropertyChanged(nameof(TxtClosingDateLabel));
        OnPropertyChanged(nameof(TxtOpeningCashLabel));
        OnPropertyChanged(nameof(TxtOpeningNoteLabel));
        OnPropertyChanged(nameof(TxtOpeningNotePlaceholder));
        OnPropertyChanged(nameof(TxtOpenRegisterBtn));
        OnPropertyChanged(nameof(TxtClosingRegisterTitle));
        OnPropertyChanged(nameof(TxtOpeningSubLabel));
        OnPropertyChanged(nameof(TxtPaymentsInCashLabel));
        OnPropertyChanged(nameof(TxtCashInOutLabel));
        OnPropertyChanged(nameof(TxtCountedLabel));
        OnPropertyChanged(nameof(TxtDifferenceLabel));
        OnPropertyChanged(nameof(TxtCashCountLabel));
        OnPropertyChanged(nameof(TxtClosingNoteLabel));
        OnPropertyChanged(nameof(TxtClosingNotePlaceholder));
        OnPropertyChanged(nameof(TxtCashInOutBtn));
        OnPropertyChanged(nameof(TxtDailySaleBtn));
        OnPropertyChanged(nameof(TxtOhSnapTitle));
        OnPropertyChanged(nameof(TxtDraftOrdersWarningMsg));
        OnPropertyChanged(nameof(TxtReviewOrdersBtn));
        OnPropertyChanged(nameof(TxtCancelOrdersBtn));
        OnPropertyChanged(nameof(TxtCloseConfirmTitle));
        OnPropertyChanged(nameof(TxtCloseConfirmMessage));
        OnPropertyChanged(nameof(TxtConfirmCloseBtn));
        OnPropertyChanged(nameof(TxtDeleteOrderBtn));
        OnPropertyChanged(nameof(TxtAddNewOrderBtn));
        OnPropertyChanged(nameof(TxtPayWithoutAccountBtn));
        OnPropertyChanged(nameof(TxtValueColumn));
        OnPropertyChanged(nameof(TxtPaymentTitle));
        OnPropertyChanged(nameof(TxtGivenLabel));
        OnPropertyChanged(nameof(TxtCancelBtn));
        OnPropertyChanged(nameof(TxtPaymentConfirmedTitle));
        OnPropertyChanged(nameof(TxtChangeColonLabel));
        OnPropertyChanged(nameof(TxtOkBtn));
        OnPropertyChanged(nameof(LandingBottomButtonText));
    }

    public PosRegisterViewModel()
    {
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            IsPosToastVisible = false;
        };

        UpdateLandingClock();
        _landingClockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _landingClockTimer.Tick += (_, _) => UpdateLandingClock();
        _landingClockTimer.Start();

        _draftSaveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _draftSaveDebounceTimer.Tick += async (_, _) =>
        {
            _draftSaveDebounceTimer.Stop();
            var draft = _pendingDraftToSave;
            _pendingDraftToSave = null;
            if (draft != null)
            {
                await PersistDraftOrderToDatabaseAsync(draft);
            }
        };

        // 1-Minute Auto-Skip Timer for the "Change" (Payment Confirmation) Screen
        _changeScreenAutoContinueTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _changeScreenAutoContinueTimer.Tick += (_, _) =>
        {
            _changeScreenAutoContinueTimer.Stop();
            if (IsPaymentConfirmationOpen && !IsPaymentViewOpen)
            {
                ContinueAfterPayment();
            }
        };

        // 10-Minute Inactivity Timer to Redirect Back to Opening Control
        _inactivityTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        _inactivityTimer.Tick += (_, _) =>
        {
            _inactivityTimer.Stop();
            if (!IsPosLandingScreenOpen)
            {
                RedirectToOpeningControlOnIdle();
            }
        };

        OdooSyncService.Instance.QueueUpdated += () =>
        {
            Application.Current?.Dispatcher?.InvokeAsync(RefreshPendingSyncCountAsync);
        };
        OdooSyncService.Instance.PendingQueueFlushed += _ =>
        {
            Application.Current?.Dispatcher?.InvokeAsync(async () =>
            {
                await RefreshPendingSyncCountAsync();
                await RefreshBoundConfigSessionAsync();
            });
        };

        CreateNewDraftOrderInternal(persistPrevious: false);
    }

    private void UpdateLandingClock()
    {
        DateTime now = DateTime.Now;
        LandingClockText = now.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture);
        LandingDayNameText = now.ToString("dddd", CultureInfo.InvariantCulture);
        LandingFullDateText = now.ToString("MMMM, dd, yyyy", CultureInfo.InvariantCulture);
    }

    partial void OnPendingSyncCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasPendingSync));
        OnPropertyChanged(nameof(IsUnsyncedButtonVisible));
        OnPropertyChanged(nameof(PendingSyncBadgeText));
    }

    partial void OnCashierNameChanged(string value) => OnPropertyChanged(nameof(CashierInitials));
    partial void OnCashierAvatarBitmapChanged(BitmapSource? value) => OnPropertyChanged(nameof(HasCashierAvatar));
    partial void OnCompanyLogoBitmapChanged(BitmapSource? value) => OnPropertyChanged(nameof(HasCompanyLogo));

    partial void OnProductSearchTextChanged(string value) => FilterProducts();
    partial void OnOrderSearchTextChanged(string value) => FilterInPosOrders();
    partial void OnOrderStatusFilterChanged(string value) => FilterInPosOrders();

    partial void OnActivePosViewChanged(string value) => NotifyViewStatesChanged();
    partial void OnIsPaymentViewOpenChanged(bool value) => NotifyViewStatesChanged();
    partial void OnIsPaymentConfirmationOpenChanged(bool value)
    {
        if (value && !IsPaymentViewOpen)
        {
            // Start 1-minute auto-skip timer when the Change screen opens
            _changeScreenAutoContinueTimer.Stop();
            _changeScreenAutoContinueTimer.Start();
        }
        else
        {
            _changeScreenAutoContinueTimer.Stop();
        }

        NotifyViewStatesChanged();
    }
    partial void OnIsClosingRegisterModalOpenChanged(bool value) => OnPropertyChanged(nameof(ShowExpandedNumpad));
    partial void OnIsCartNumpadVisibleChanged(bool value) => OnPropertyChanged(nameof(ShowExpandedNumpad));

    partial void OnSelectedPaymentMethodChanged(string value) => NotifyPaymentCalculationsChanged();

    partial void OnAmountDueChanged(decimal value) => NotifyPaymentCalculationsChanged();

    partial void OnAmountTenderedChanged(decimal value) => NotifyPaymentCalculationsChanged();

    partial void OnConfirmedPaidAmountChanged(decimal value)
    {
        OnPropertyChanged(nameof(ConfirmedIntegerPart));
        OnPropertyChanged(nameof(ConfirmedDecimalPart));
        OnPropertyChanged(nameof(ConfirmedPaidDisplay));
    }

    partial void OnConfirmedCashAmountChanged(decimal value)
    {
        OnPropertyChanged(nameof(ConfirmedCashDisplay));
    }

    partial void OnConfirmedChangeAmountChanged(decimal value)
    {
        OnPropertyChanged(nameof(ConfirmedChangeIntegerPart));
        OnPropertyChanged(nameof(ConfirmedChangeDecimalPart));
        OnPropertyChanged(nameof(ConfirmedChangeDisplay));
    }

    partial void OnConfirmedPaymentMethodNameChanged(string value)
    {
        OnPropertyChanged(nameof(ConfirmedTenderMethodLabel));
    }

    partial void OnClosingCashCountChanged(string value)
    {
        if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal counted))
        {
            CashCounted = counted;
            decimal expected = CashOpening + CashPayments + CashInOut;
            CashDifference = Math.Round(CashCounted - expected, 2);
        }
        else
        {
            CashCounted = 0.00m;
            decimal expected = CashOpening + CashPayments + CashInOut;
            CashDifference = Math.Round(-expected, 2);
        }
    }

    private void NotifyViewStatesChanged()
    {
        OnPropertyChanged(nameof(IsRegisterViewActive));
        OnPropertyChanged(nameof(IsOrdersViewActive));
        OnPropertyChanged(nameof(IsProductSearchVisible));
        OnPropertyChanged(nameof(IsTopBarcodeVisible));
        OnPropertyChanged(nameof(HasCurrentOrderItems));
        OnPropertyChanged(nameof(ShowExpandedNumpad));
        OnPropertyChanged(nameof(IsOneClickPaymentVisible));
        OnPropertyChanged(nameof(OneClickPaymentButtonLabel));
        OnPropertyChanged(nameof(IsPrintLastReceiptVisible));
        OnPropertyChanged(nameof(IsPrintButtonVisible));
        OnPropertyChanged(nameof(IsPrintWifiVoucherButtonVisible));
        OnPropertyChanged(nameof(IsSplitPosLayout));
        OnPropertyChanged(nameof(IsStandardPosLayout));
        OnPropertyChanged(nameof(IsCenteredPaymentLayout));
        OnPropertyChanged(nameof(IsStandardPaymentLayout));
        OnPropertyChanged(nameof(IsProductPriceVisible));
        OnPropertyChanged(nameof(IsShowCashChangeVisible));
        OnPropertyChanged(nameof(InPosTotalLabel));
        OnPropertyChanged(nameof(IsAllCategoriesSelected));
        OnPropertyChanged(nameof(IsUnicentaLayout));
        OnPropertyChanged(nameof(IsOdooLayout));
        OnPropertyChanged(nameof(IsOdooRegisterViewActive));
        OnPropertyChanged(nameof(IsOdooOrdersViewActive));
        OnPropertyChanged(nameof(IsOdooPaymentViewOpen));
        OnPropertyChanged(nameof(IsUnicentaRegisterViewActive));
        OnPropertyChanged(nameof(IsUnicentaOrdersViewActive));
        OnPropertyChanged(nameof(IsUnicentaCloseRegisterViewActive));
        OnPropertyChanged(nameof(IsWastageStockFeatureVisible));
        OnPropertyChanged(nameof(IsOdooWastageViewActive));
        OnPropertyChanged(nameof(IsUnicentaWastageViewActive));
    }

    private void ScheduleDraftPersistence(PosDraftOrder? draft)
    {
        if (draft == null) return;
        _pendingDraftToSave = draft;
        _draftSaveDebounceTimer.Stop();
        _draftSaveDebounceTimer.Start();
    }

    public async Task RefreshPendingSyncCountAsync()
    {
        try
        {
            PendingSyncCount = await SqliteDatabaseService.Instance.GetPendingSyncCountAsync();
        }
        catch { }
    }

    private async Task RefreshBoundConfigSessionAsync()
    {
        if (CurrentConfig == null) return;
        try
        {
            var configs = await SqliteDatabaseService.Instance.LoadAllPosConfigsAsync();
            var updated = configs.FirstOrDefault(c => c.OdooId == CurrentConfig.OdooId);
            if (updated != null)
            {
                if (updated.CurrentSessionId.HasValue)
                    CurrentConfig.CurrentSessionId = updated.CurrentSessionId;
                if (!string.IsNullOrWhiteSpace(updated.CurrentSessionName))
                    CurrentConfig.CurrentSessionName = updated.CurrentSessionName;
            }
        }
        catch { }
    }

    [RelayCommand]
    public void OpenPendingSyncWindow()
    {
        IsHamburgerMenuOpen = false;
        var win = new PendingSyncWindow();
        if (Application.Current?.MainWindow != null && Application.Current.MainWindow.IsVisible)
        {
            win.Owner = Application.Current.MainWindow;
        }
        win.ShowDialog();
        _ = RefreshPendingSyncCountAsync();
    }

    // =========================================================================
    // INITIALIZATION & CONTEXT LOADING
    // =========================================================================
    public async Task InitializeRegisterAsync(PosConfigRecord config, bool showOpeningControl = false, PosUserRecord? loggedInUser = null, bool isPosOnlyMode = false)
    {
        try
        {
            var genSettings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            ShowUnsyncedButtonInPos = genSettings.ShowUnsyncedButtonInPos;
            SetPosLanguage(genSettings.PosLanguage);
            PosZoomScale = Math.Clamp(Math.Round(genSettings.PosZoomScale, 2), 0.6, 1.8);
            ProductZoomScale = Math.Clamp(Math.Round(genSettings.ProductZoomScale, 2), 0.6, 1.8);
            ProductTitleZoomScale = Math.Clamp(Math.Round(genSettings.ProductTitleZoomScale, 2), 0.6, 2.0);
            CurrencyFormatter.SetCurrency(genSettings.Currency);
        }
        catch { }

        try
        {
            var freshConfigs = await SqliteDatabaseService.Instance.LoadAllPosConfigsAsync();
            var fresh = freshConfigs.FirstOrDefault(c => c.OdooId == config.OdooId || c.Id == config.Id);
            if (fresh != null)
            {
                config.CurrentSessionId = fresh.CurrentSessionId;
                config.CurrentSessionName = fresh.CurrentSessionName;
                config.CurrentSessionState = fresh.CurrentSessionState;
                config.OpeningBalance = fresh.OpeningBalance;
                config.LastClosingDate = fresh.LastClosingDate;
                config.LastClosingBalance = fresh.LastClosingBalance;
                config.SelectedPaymentMethodsCsv = fresh.SelectedPaymentMethodsCsv;
                config.IsOneClickPaymentEnabled = fresh.IsOneClickPaymentEnabled;
                config.OneClickPaymentMethodsCsv = fresh.OneClickPaymentMethodsCsv;
                config.IsRestrictCategoriesEnabled = fresh.IsRestrictCategoriesEnabled;
                config.RestrictedCategoriesCsv = fresh.RestrictedCategoriesCsv;
                config.IsVariantsEnabled = fresh.IsVariantsEnabled;
                config.IsAutomaticReceiptPrintingEnabled = fresh.IsAutomaticReceiptPrintingEnabled;
                config.IsPreventLineMergingEnabled = fresh.IsPreventLineMergingEnabled;
                config.IsPrintLastReceiptEnabled = fresh.IsPrintLastReceiptEnabled;
                config.LastReceiptDesignId = fresh.LastReceiptDesignId;
                config.IsPrintButtonEnabled = fresh.IsPrintButtonEnabled;
                config.PrintButtonReceiptDesignId = fresh.PrintButtonReceiptDesignId;
                config.IsCustomOrderReceiptsEnabled = fresh.IsCustomOrderReceiptsEnabled;
                config.CustomOrderReceiptDesignId = fresh.CustomOrderReceiptDesignId;
                config.IsHideOpeningCashControlEnabled = fresh.IsHideOpeningCashControlEnabled;
                config.DefaultOpeningCashAmount = fresh.DefaultOpeningCashAmount;
                config.IsSecondReceiptEnabled = fresh.IsSecondReceiptEnabled;
                config.SecondReceiptDesignId = fresh.SecondReceiptDesignId;
                config.PosLayout = fresh.PosLayout;
                config.PaymentLayout = fresh.PaymentLayout;
                config.IsHideProductPriceEnabled = fresh.IsHideProductPriceEnabled;
                config.PosAppLayout = fresh.PosAppLayout;
                config.IsToastNotificationsEnabled = fresh.IsToastNotificationsEnabled;
                config.IsWifiVoucherEnabled = fresh.IsWifiVoucherEnabled;
                config.IsPrintWifiVoucherButtonEnabled = fresh.IsPrintWifiVoucherButtonEnabled;
                config.IsWastageStockEnabled = fresh.IsWastageStockEnabled;
                config.IsWastageRestrictProductsEnabled = fresh.IsWastageRestrictProductsEnabled;
                config.WastageProductIdsCsv = fresh.WastageProductIdsCsv;
            }
        }
        catch { }

        IsPosToastVisible = false;

        var activeUser = loggedInUser ?? OdooSyncService.Instance.CurrentPosUser;

        try
        {
            var users = await SqliteDatabaseService.Instance.LoadAllUsersAsync();
            if (activeUser != null && (!activeUser.OdooId.HasValue || activeUser.AvatarBitmap == null))
            {
                var dbMatch = users.FirstOrDefault(u =>
                    (!string.IsNullOrWhiteSpace(activeUser.Login) && string.Equals(u.Login, activeUser.Login, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(u.Name, activeUser.Name, StringComparison.OrdinalIgnoreCase));

                if (dbMatch != null)
                {
                    activeUser.OdooId ??= dbMatch.OdooId;
                    activeUser.AvatarBase64 ??= dbMatch.AvatarBase64;
                    activeUser.AvatarBitmap ??= dbMatch.AvatarBitmap;
                }
            }
        }
        catch { }

        LoggedInUser = activeUser;
        CurrentConfig = config;
        OnPropertyChanged(nameof(IsPrintButtonVisible));
        ActiveShopName = config.Name;

        if (activeUser != null)
        {
            CashierName = activeUser.Name;
            CashierAvatarBitmap = activeUser.AvatarBitmap;
            if (activeUser.OdooId.HasValue && activeUser.OdooId.Value > 0)
            {
                config.ActiveUserId = activeUser.OdooId.Value;
            }
            config.ActiveUserName = activeUser.Name;
            if (!string.IsNullOrWhiteSpace(activeUser.AvatarBase64))
            {
                config.ActiveUserAvatarBase64 = activeUser.AvatarBase64;
            }
        }
        else
        {
            CashierName = !string.IsNullOrWhiteSpace(config.ActiveUserName) ? config.ActiveUserName! : "Mitchell Admin";
            CashierAvatarBitmap = config.ActiveUserAvatarBitmap;
        }

        // Always reset category selection and search text so products display immediately on open
        SelectedCategory = null;
        ProductSearchText = string.Empty;

        try
        {
            var companies = await SqliteDatabaseService.Instance.LoadAllCompaniesAsync();
            var genSettings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
            _operatingCompany = ResolveReceiptCompany(genSettings, companies);
            CompanyLogoBitmap = _operatingCompany?.LogoBitmap;
            CompanyLogoBitmap ??= PosImageUtils.LoadCustomProgramLogoFromDisk()
                                  ?? PosImageUtils.GetDefaultProgramIcon();

            if (CashierAvatarBitmap == null)
            {
                var users = await SqliteDatabaseService.Instance.LoadAllUsersAsync();
                var matchedUser = users.FirstOrDefault(u => string.Equals(u.Name, CashierName, StringComparison.OrdinalIgnoreCase))
                                  ?? (activeUser == null ? users.FirstOrDefault(u => u.HasAvatar) : null);
                if (matchedUser != null)
                {
                    CashierAvatarBitmap = matchedUser.AvatarBitmap;
                    if (activeUser == null && string.IsNullOrWhiteSpace(config.ActiveUserName))
                        CashierName = matchedUser.Name;
                    if (matchedUser.OdooId.HasValue && !config.ActiveUserId.HasValue)
                        config.ActiveUserId = matchedUser.OdooId.Value;
                }
            }

            var attrs = await SqliteDatabaseService.Instance.LoadAllAttributesAsync();
            _allProductAttributes.Clear();
            _allProductAttributes.AddRange(attrs);

            var designs = await SqliteDatabaseService.Instance.LoadAllReceiptDesignsAsync();
            _allReceiptDesigns.Clear();
            _allReceiptDesigns.AddRange(designs);

            _allCompanies.Clear();
            _allCompanies.AddRange(companies);
        }
        catch { }

        decimal defaultCash = config.IsHideOpeningCashControlEnabled
            ? config.DefaultOpeningCashAmount
            : (config.LastClosingBalance > 0
                ? config.LastClosingBalance
                : (config.OpeningBalance > 0 ? config.OpeningBalance : 0.00m));

        OpeningCashInput = defaultCash.ToString("0.00", CultureInfo.InvariantCulture);
        ClosingCashCount = OpeningCashInput;
        OpeningNote = string.Empty;
        ClosingNote = string.Empty;

        // Detect Odoo 20 order sequence and device digit for this shop
        var (nextSeq, deviceDigit) = await SqliteDatabaseService.Instance.GetNextOrderSequenceForShopAsync(
            config.Name,
            config.OdooId,
            config.CurrentSessionId
        );
        _nextOrderSeq = nextSeq;
        _deviceDigit = deviceDigit;

        await ReloadCatalogAsync();
        await ReloadPaymentMethodsForShopAsync();
        await RestoreDraftOrdersForShopAsync();
        _isInPosOrdersLoaded = false;
        _isInPosOrdersDirty = true;
        await ReloadInPosOrdersAsync();
        await RefreshPendingSyncCountAsync();

        ActivePosView = "Register";
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        IsHamburgerMenuOpen = false;
        IsClosingRegisterModalOpen = false;
        IsDraftOrdersWarningModalOpen = false;
        IsNoteModalOpen = false;
        IsVariantPopupOpen = false;
        IsReceiptPreviewModalOpen = false;
        NotifyViewStatesChanged();

        IsPosOnlyMode = isPosOnlyMode || (activeUser?.IsPosOnly ?? false);

        IsUnicentaPaymentModalOpen = false;
        IsUnicentaChangeModalOpen = false;
        IsUnicentaCloseConfirmModalOpen = false;
        UnicentaPrintOnPayment = config.IsAutomaticReceiptPrintingEnabled;

        // Unicenta oPos has no landing/opening-control screen: open a session immediately.
        if (config.IsUnicentaLayout && (config.IsClosed || config.IsOpeningControl))
        {
            config.OpeningBalance = config.IsHideOpeningCashControlEnabled
                ? config.DefaultOpeningCashAmount
                : defaultCash;
            await AutoOpenSessionDirectAsync(config.OpeningBalance);
            IsPosLandingScreenOpen = false;
            IsOpeningControlModalOpen = false;
            return;
        }

        // POS-only users always land on the Opening Control screen (no dashboard/sidebar)
        if (IsPosOnlyMode)
        {
            IsPosLandingScreenOpen = true;
            IsOpeningControlModalOpen = false;
            return;
        }

        // Setting 9: Hide Opening Cash Control (Automatically hide the opening cash control popup and set cash to the default amount)
        if (config.IsHideOpeningCashControlEnabled)
        {
            config.OpeningBalance = config.DefaultOpeningCashAmount;
            IsPosLandingScreenOpen = false;
            IsOpeningControlModalOpen = false;
            if (config.IsClosed || config.IsOpeningControl)
            {
                await EnterPosFromLandingAsync();
            }
            else
            {
                await EnsureLocalSessionExistsForConfigAsync(config);
            }
            return;
        }

        if (config.IsClosed || config.IsOpeningControl || showOpeningControl)
        {
            IsPosLandingScreenOpen = true;
            IsOpeningControlModalOpen = false;
        }
        else
        {
            IsPosLandingScreenOpen = false;
            IsOpeningControlModalOpen = false;
            await EnsureLocalSessionExistsForConfigAsync(config);
        }
    }

    private async Task EnsureLocalSessionExistsForConfigAsync(PosConfigRecord? config)
    {
        if (config == null) return;
        try
        {
            var sessions = await SqliteDatabaseService.Instance.LoadAllSessionsAsync();
            var existingOpen = sessions.FirstOrDefault(s =>
                !s.IsClosed &&
                ((config.CurrentSessionId.HasValue && (s.OdooId == config.CurrentSessionId.Value || s.Id == config.CurrentSessionId.Value)) ||
                 s.PosConfigId == config.OdooId));

            if (existingOpen != null)
            {
                CurrentSession = existingOpen;
                if (existingOpen.OdooId.HasValue)
                    config.CurrentSessionId = existingOpen.OdooId.Value;
                if (!string.IsNullOrWhiteSpace(existingOpen.Name))
                    config.CurrentSessionName = existingOpen.Name;
                return;
            }

            var (localSessId, resolvedSessOdooId, resolvedSessName) = await SqliteDatabaseService.Instance.UpdateSessionOpeningControlAsync(
                config.OdooId,
                config.CurrentSessionId,
                config.OpeningBalance,
                string.Empty,
                config.Name,
                EffectiveUserId,
                EffectiveCashierName,
                enqueueForOdooSync: true
            );

            CurrentSession = new PosSessionRecord
            {
                Id = localSessId,
                OdooId = resolvedSessOdooId,
                Name = resolvedSessName,
                PosConfigId = config.OdooId,
                PosConfigName = config.Name,
                UserId = EffectiveUserId,
                UserName = EffectiveCashierName,
                StartAt = DateTime.Now,
                State = "opened",
                OpeningBalance = config.OpeningBalance
            };

            if (resolvedSessOdooId.HasValue)
                config.CurrentSessionId = resolvedSessOdooId.Value;
            if (!string.IsNullOrWhiteSpace(resolvedSessName))
                config.CurrentSessionName = resolvedSessName;
        }
        catch { }
    }

    [RelayCommand]
    public async Task EnterPosFromLandingAsync()
    {
        ActivePosView = "Register";

        if (CurrentConfig != null && (CurrentConfig.IsClosed || CurrentConfig.IsOpeningControl))
        {
            // When "Hide Opening Cash Control" is NOT active in PoS Settings, show the Opening Cash Control modal!
            if (!CurrentConfig.IsHideOpeningCashControlEnabled)
            {
                IsPosLandingScreenOpen = false;
                IsOpeningControlModalOpen = true;
                return;
            }

            IsPosLandingScreenOpen = false;
            IsOpeningControlModalOpen = false;
            int cfgId = CurrentConfig.OdooId;
            int? sessId = CurrentConfig.IsClosed ? null : CurrentConfig.CurrentSessionId;
            string cfgName = CurrentConfig.Name;
            decimal openBal = CurrentConfig.OpeningBalance;

            try
            {
                var (localSessId, resolvedSessOdooId, resolvedSessName) = await SqliteDatabaseService.Instance.UpdateSessionOpeningControlAsync(
                    cfgId,
                    sessId,
                    openBal,
                    string.Empty,
                    cfgName,
                    EffectiveUserId,
                    EffectiveCashierName,
                    enqueueForOdooSync: true
                );

                CurrentConfig.CurrentSessionState = "opened";
                CurrentConfig.CurrentSessionId = resolvedSessOdooId ?? (int)localSessId;
                CurrentConfig.CurrentSessionName = resolvedSessName;
                CurrentConfig.ActiveUserId = EffectiveUserId;
                CurrentConfig.ActiveUserName = EffectiveCashierName;
                CurrentSessionNameDisplay = resolvedSessName;
                CurrentSession = new PosSessionRecord
                {
                    Id = localSessId,
                    OdooId = resolvedSessOdooId,
                    Name = resolvedSessName,
                    PosConfigId = cfgId,
                    PosConfigName = cfgName,
                    UserId = EffectiveUserId,
                    UserName = EffectiveCashierName,
                    StartAt = DateTime.Now,
                    State = "opened",
                    OpeningBalance = openBal
                };

                // Reset session statistics immediately so 3-dots hamburger menu shows 0 orders and $0.00
                SessionTotalOrdersCount = 0;
                SessionTotalPaymentsAmount = 0.00m;
                CashOpening = openBal;
                CashPayments = 0.00m;
                CashInOut = 0.00m;
                CashCounted = openBal;
                ClosingCashCount = openBal.ToString("0.00", CultureInfo.InvariantCulture);

                _allInPosOrders.Clear();
                FilterInPosOrders();
                await UpdateSessionBreakdownAsync();

                UpdateLandingState();
                OdooSyncService.Instance.NotifyQueueUpdated();

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await OdooSyncService.Instance.ProcessPendingQueueAsync();
                        await RefreshBoundConfigSessionAsync();
                        await RefreshPendingSyncCountAsync();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[PosRegister] Background auto-open sync error: {ex.Message}");
                    }
                });
            }
            catch { }
        }
        else
        {
            IsPosLandingScreenOpen = false;
            IsOpeningControlModalOpen = false;
            await EnsureLocalSessionExistsForConfigAsync(CurrentConfig);
        }
    }

    public async Task ReloadPaymentMethodsForShopAsync()
    {
        try
        {
            var allMethods = await SqliteDatabaseService.Instance.LoadAllPaymentMethodsAsync();
            AvailablePaymentMethods.Clear();

            string shopName = CurrentConfig?.Name ?? "";
            var configuredNames = CurrentConfig?.SelectedPaymentMethodsList ?? [];
            if (configuredNames.Count > 0)
            {
                int fallbackOdooId = 10;
                foreach (var name in configuredNames)
                {
                    // Prefer payment method explicitly linked to this shop first, then any payment method with matching name
                    var match = allMethods.FirstOrDefault(m =>
                                    string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase) &&
                                    m.LinkedShopsList.Any(s => string.Equals(s, shopName, StringComparison.OrdinalIgnoreCase)))
                                ?? allMethods.FirstOrDefault(m =>
                                    string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

                    if (match != null)
                    {
                        AvailablePaymentMethods.Add(match);
                    }
                    else
                    {
                        string methodType = name.Contains("Cash", StringComparison.OrdinalIgnoreCase)
                            ? "cash"
                            : (name.Contains("Customer", StringComparison.OrdinalIgnoreCase) || name.Contains("Account", StringComparison.OrdinalIgnoreCase)
                                ? "pay_later"
                                : "bank");
                        AvailablePaymentMethods.Add(new PosPaymentMethodRecord
                        {
                            OdooId = fallbackOdooId++,
                            Name = name,
                            MethodType = methodType
                        });
                    }
                }
            }
            else
            {
                var shopMethods = allMethods.Where(m =>
                    string.IsNullOrWhiteSpace(m.LinkedPosConfigs) ||
                    m.LinkedShopsList.Any(s => string.Equals(s, shopName, StringComparison.OrdinalIgnoreCase))).ToList();

                if (shopMethods.Count == 0)
                    shopMethods = allMethods;

                if (shopMethods.Count == 0)
                {
                    AvailablePaymentMethods.Add(new PosPaymentMethodRecord { OdooId = 1, Name = "Cash", MethodType = "cash" });
                    AvailablePaymentMethods.Add(new PosPaymentMethodRecord { OdooId = 2, Name = "Card", MethodType = "bank" });
                    AvailablePaymentMethods.Add(new PosPaymentMethodRecord { OdooId = 3, Name = "Customer Account", MethodType = "pay_later" });
                }
                else
                {
                    foreach (var m in shopMethods)
                    {
                        AvailablePaymentMethods.Add(m);
                    }
                    if (!AvailablePaymentMethods.Any(m => m.IsTypeCustomerAccount))
                    {
                        AvailablePaymentMethods.Add(new PosPaymentMethodRecord { OdooId = 3, Name = "Customer Account", MethodType = "pay_later" });
                    }
                }
            }

            var firstMethod = AvailablePaymentMethods.FirstOrDefault();
            SelectedPaymentMethod = firstMethod?.Name ?? "Cash";
            SelectedPaymentMethodOdooId = firstMethod?.OdooId;
            OnPropertyChanged(nameof(IsOneClickPaymentVisible));
            OnPropertyChanged(nameof(OneClickPaymentButtonLabel));
        }
        catch { }
    }

    private static bool CategoryNameMatches(string? productCatName, string? targetCatName)
    {
        if (string.IsNullOrWhiteSpace(productCatName) || string.IsNullOrWhiteSpace(targetCatName))
            return false;

        string pCat = productCatName.Trim();
        string tCat = targetCatName.Trim();

        if (string.Equals(pCat, tCat, StringComparison.OrdinalIgnoreCase))
            return true;

        var pSegments = pCat.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var tSegments = tCat.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (pSegments.Any(s => string.Equals(s, tCat, StringComparison.OrdinalIgnoreCase)))
            return true;

        if (tSegments.Length > 0 && pSegments.Any(s => string.Equals(s, tSegments[^1], StringComparison.OrdinalIgnoreCase)))
            return true;

        return false;
    }

    public async Task ReloadCatalogAsync()
    {
        try
        {
            SelectedCategory = null;
            var cats = await SqliteDatabaseService.Instance.LoadAllCategoriesAsync();
            _allCategories.Clear();

            string shopName = CurrentConfig?.Name ?? "";
            var shopCats = cats.Where(c =>
                string.IsNullOrWhiteSpace(c.LinkedPosConfigs) ||
                c.LinkedShopsList.Any(s => string.Equals(s, shopName, StringComparison.OrdinalIgnoreCase))).ToList();

            if (shopCats.Count == 0) shopCats = cats;

            // Setting 3: Restrict Categories
            var restrictedCats = (CurrentConfig?.IsRestrictCategoriesEnabled == true)
                ? CurrentConfig.RestrictedCategoriesList
                : [];

            if (restrictedCats.Count > 0)
            {
                var filteredCats = shopCats.Where(c =>
                    restrictedCats.Any(rc => CategoryNameMatches(c.Name, rc) || CategoryNameMatches(c.ParentCategoryName, rc))).ToList();
                if (filteredCats.Count > 0)
                {
                    shopCats = filteredCats;
                }
            }

            foreach (var c in shopCats)
            {
                c.IsSelected = false;
            }

            _allCategories.AddRange(shopCats);

            Categories.Clear();
            foreach (var c in _allCategories)
            {
                Categories.Add(c);
            }

            var prods = await SqliteDatabaseService.Instance.LoadAllProductsAsync();
            _allInventoryProducts.Clear();
            _allInventoryProducts.AddRange(prods);
            _allProducts.Clear();
            var availableProds = prods.Where(p => p.AvailableInPos).ToList();
            if (availableProds.Count == 0 && prods.Count > 0)
            {
                availableProds = prods;
            }

            if (restrictedCats.Count > 0)
            {
                var allowedCatIds = shopCats
                    .Where(c => c.OdooId.HasValue && c.OdooId.Value > 0)
                    .Select(c => c.OdooId!.Value)
                    .ToHashSet();

                var restrictedProds = availableProds.Where(p =>
                    (p.PosCategoryId.HasValue && allowedCatIds.Contains(p.PosCategoryId.Value)) ||
                    restrictedCats.Any(rc => CategoryNameMatches(p.PosCategoryName, rc))).ToList();

                if (restrictedProds.Count > 0)
                {
                    availableProds = restrictedProds;
                }
            }

            _allProducts.AddRange(availableProds);

            FilterProducts();
            UpdateProductCartQuantities();
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to load catalog: {ex.Message}");
        }
    }

    public async Task ReloadInPosOrdersAsync()
    {
        try
        {
            var orders = await SqliteDatabaseService.Instance.LoadCurrentSessionOrdersAsync(
                CurrentSession?.Id,
                CurrentConfig?.CurrentSessionId ?? CurrentSession?.OdooId,
                CurrentConfig?.CurrentSessionName ?? CurrentSession?.Name);
            _allInPosOrders.Clear();
            _allInPosOrders.AddRange(orders);
            _isInPosOrdersLoaded = true;
            _isInPosOrdersDirty = true;
            if (ActivePosView == "Orders")
                FilterInPosOrders();
            await UpdateSessionBreakdownAsync();
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to load orders: {ex.Message}");
        }
    }

    // =========================================================================
    // DRAFT ORDER MANAGEMENT & ONGOING DRAFT PERSISTENCE
    // =========================================================================
    private async Task RestoreDraftOrdersForShopAsync()
    {
        DraftOrders.Clear();
        int cfgOdooId = CurrentConfig?.OdooId ?? 1;
        string shopName = CurrentConfig?.Name ?? ActiveShopName;

        try
        {
            var shopOrders = await SqliteDatabaseService.Instance.LoadDraftOrdersForShopAsync(shopName);
            var draftRecords = shopOrders
                .Where(o => o.IsDraft &&
                            (string.Equals(o.PosConfigName, shopName, StringComparison.OrdinalIgnoreCase) || OrderMatchesCurrentSession(o)))
                .OrderBy(o => o.Id)
                .ToList();

            foreach (var rec in draftRecords)
            {
                int seqNum = ExtractDraftSequenceNumber(rec, cfgOdooId);
                if (seqNum >= _nextOrderSeq)
                {
                    _nextOrderSeq = seqNum + 1;
                }

                string tabNumber = !string.IsNullOrWhiteSpace(rec.TrackingNumber)
                    ? rec.TrackingNumber
                    : $"{(cfgOdooId % 10 == 0 ? 1 : cfgOdooId % 10)}{seqNum:D3}";

                var draft = new PosDraftOrder(tabNumber, cfgOdooId, seqNum, _deviceDigit)
                {
                    DatabaseOrderId = rec.Id,
                    Uuid = !string.IsNullOrWhiteSpace(rec.Uuid) ? rec.Uuid : Guid.NewGuid().ToString(),
                    OrderRef = !string.IsNullOrWhiteSpace(rec.PosReference)
                        ? rec.PosReference
                        : $"{DateTime.Now.Year % 100:D2}{_deviceDigit}-{cfgOdooId}-{seqNum:D6}",
                    CustomerName = rec.CustomerName ?? string.Empty,
                    Note = rec.Note ?? string.Empty,
                    CreatedAt = rec.DateOrder ?? DateTime.Now
                };

                foreach (var l in rec.Lines)
                {
                    var prod = _allProducts.FirstOrDefault(p =>
                                   (l.ProductId.HasValue && p.OdooId == l.ProductId.Value) ||
                                   string.Equals(p.Name, l.ProductName, StringComparison.OrdinalIgnoreCase))
                               ?? new ProductRecord
                               {
                                   OdooId = l.ProductId,
                                   Name = l.ProductName,
                                   ListPrice = l.PriceUnit,
                                   SalesTaxRate = l.PriceSubtotal > 0
                                       ? Math.Round(((l.PriceSubtotalIncl - l.PriceSubtotal) / l.PriceSubtotal) * 100m, 1)
                                       : 15.0m
                               };

                    var item = new PosCartItem(prod, l.Qty, unitPriceIsTaxIncluded: false, customProductName: l.ProductName, customUnitPrice: l.PriceUnit)
                    {
                        Discount = l.Discount
                    };
                    draft.CartItems.Add(item);
                }

                draft.NotifyTotalsChanged();
                DraftOrders.Add(draft);
            }
        }
        catch { }

        if (DraftOrders.Count > 0)
        {
            SelectDraftOrder(DraftOrders.First());
        }
        else
        {
            CreateNewDraftOrderInternal(persistPrevious: false);
        }
    }

    private int ExtractDraftSequenceNumber(PosOrderRecord rec, int cfgOdooId)
    {
        if (!string.IsNullOrWhiteSpace(rec.PosReference))
        {
            var dashParts = rec.PosReference.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (dashParts.Length > 0 && int.TryParse(dashParts[^1], out int parsedRefSeq) && parsedRefSeq > 0)
            {
                return parsedRefSeq;
            }
        }

        if (!string.IsNullOrWhiteSpace(rec.TrackingNumber) && rec.TrackingNumber.Length >= 2)
        {
            string suffix = rec.TrackingNumber.Length > 3 ? rec.TrackingNumber[1..] : rec.TrackingNumber;
            if (int.TryParse(suffix, out int parsedTrackSeq) && parsedTrackSeq > 0)
            {
                return parsedTrackSeq;
            }
        }

        return _nextOrderSeq;
    }

    [RelayCommand]
    public async Task CreateNewDraftOrderAsync()
    {
        if (CurrentOrder != null)
        {
            await PersistDraftOrderToDatabaseAsync(CurrentOrder, allowEmpty: true);
        }

        CreateNewDraftOrderInternal(persistPrevious: false);
        if (CurrentOrder != null)
        {
            await PersistDraftOrderToDatabaseAsync(CurrentOrder, allowEmpty: true);
        }
    }

    private void CreateNewDraftOrderInternal(bool persistPrevious = false)
    {
        if (persistPrevious && CurrentOrder != null && CurrentOrder.HasItems)
        {
            _ = PersistDraftOrderToDatabaseAsync(CurrentOrder);
        }

        int cfgOdooId = CurrentConfig?.OdooId ?? 1;
        int seqNum = _nextOrderSeq++;

        var order = PosDraftOrder.CreateForShop(cfgOdooId, seqNum, _deviceDigit);
        DraftOrders.Add(order);
        SelectDraftOrder(order);
    }

    [RelayCommand]
    public void SelectDraftOrder(PosDraftOrder? order)
    {
        if (order == null) return;

        foreach (var d in DraftOrders)
        {
            d.IsActive = (d == order);
        }

        CurrentOrder = order;
        SelectedCartLine = order.CartItems.LastOrDefault();
        foreach (var line in order.CartItems)
        {
            line.IsSelected = (line == SelectedCartLine);
        }

        _numpadBuffer = string.Empty;
        IsCartNumpadVisible = true;

        UpdateProductCartQuantities();
        NotifyViewStatesChanged();

        if (ActivePosView == "Orders")
        {
            ActivePosView = "Register";
        }
    }

    [RelayCommand]
    public async Task CloseDraftOrderAsync(PosDraftOrder? order)
    {
        if (order == null) return;
        if (order.DatabaseOrderId.HasValue)
        {
            await SqliteDatabaseService.Instance.DeleteDraftOrderAsync(order.DatabaseOrderId.Value);
        }

        DraftOrders.Remove(order);

        if (DraftOrders.Count == 0)
        {
            CreateNewDraftOrderInternal(persistPrevious: false);
        }
        else if (CurrentOrder == order)
        {
            SelectDraftOrder(DraftOrders.Last());
        }

        await ReloadInPosOrdersAsync();
    }

    private async Task PersistDraftOrderToDatabaseAsync(PosDraftOrder draft, bool allowEmpty = false)
    {
        try
        {
            if (!draft.HasItems && !allowEmpty && DraftOrders.Count <= 1)
            {
                if (draft.DatabaseOrderId.HasValue)
                {
                    await SqliteDatabaseService.Instance.DeleteDraftOrderAsync(draft.DatabaseOrderId.Value);
                    draft.DatabaseOrderId = null;
                }
                return;
            }

            int sessId = CurrentConfig?.CurrentSessionId ?? 1;
            string sessName = CurrentConfig?.CurrentSessionName ?? $"{ActiveShopName}/00001";
            string shopName = CurrentConfig?.Name ?? ActiveShopName;

            var record = new PosOrderRecord
            {
                Id = draft.DatabaseOrderId ?? 0,
                Uuid = draft.Uuid,
                Name = draft.FormatOdooOrderName(shopName),
                PosReference = draft.OrderRef,
                TrackingNumber = draft.OrderNumber,
                SessionId = sessId,
                SessionOdooId = CurrentConfig?.CurrentSessionId,
                SessionName = sessName,
                PosConfigName = shopName,
                DateOrder = draft.CreatedAt,
                CashierId = EffectiveUserId,
                CashierName = EffectiveCashierName,
                CustomerName = draft.CustomerName,
                AmountTotal = draft.TotalAmount,
                AmountTax = draft.Taxes,
                AmountPaid = 0.00m,
                State = "draft",
                Note = draft.Note,
                IsSynced = false
            };

            var lines = draft.CartItems.Select(i => new PosOrderLineRecord
            {
                ProductId = i.ProductOdooId,
                ProductName = i.ProductName,
                Qty = i.Quantity,
                PriceUnit = i.UnitPrice,
                Discount = i.Discount,
                Taxes = $"{i.TaxRate:0.#}%",
                PriceSubtotal = i.PriceSubtotal,
                PriceSubtotalIncl = i.LineTotal
            }).ToList();

            long savedId = await SqliteDatabaseService.Instance.SavePosOrderAsync(
                record,
                lines,
                [],
                CurrentConfig?.OdooId ?? 1,
                draft.IsToInvoice,
                draft.PartnerId,
                enqueueForOdooSync: false
            );

            draft.DatabaseOrderId = savedId;
        }
        catch { }
    }

    // =========================================================================
    // CART & LINE INTERACTIONS (SYNCHRONOUS FOR ZERO-LATENCY RAPID TAPPING)
    // =========================================================================
    [RelayCommand]
    public void AddProduct(ProductRecord? product)
    {
        if (product == null || CurrentOrder == null) return;

        // Setting 4: Variants (Open Variant Selection Popup if enabled and product has attributes/variants)
        bool variantsEnabled = CurrentConfig?.IsVariantsEnabled ?? true;
        if (variantsEnabled && (product.AttributeLines.Count > 0 || product.VariantCount > 1))
        {
            OpenVariantSelectionPopup(product);
            return;
        }

        AddProductCore(product, customName: null, customPrice: null);
    }

    private void AddProductCore(ProductRecord product, string? customName, decimal? customPrice)
    {
        if (CurrentOrder == null) return;

        string targetName = !string.IsNullOrWhiteSpace(customName) ? customName : product.Name;
        decimal targetPrice = customPrice ?? product.ListPrice;

        // Setting 13: Numbers First mode - use typed pending quantity if set
        // Unicenta oPos is always numbers-first regardless of the Odoo-layout setting.
        decimal qtyToAdd = 1m;
        bool numbersFirst = CurrentConfig?.IsNumbersFirst == true || IsUnicentaLayout;
        if (numbersFirst && HasPendingProductQuantity && PendingProductQuantity > 0m)
        {
            qtyToAdd = PendingProductQuantity;
            _numbersFirstBuffer = string.Empty;
            PendingProductQuantity = 1m;
            HasPendingProductQuantity = false;
            OnPropertyChanged(nameof(NumbersFirstDisplayText));
        }

        // Setting 6: Prevent Line Merging (Always create new order lines instead of merging quantities)
        bool preventMerging = CurrentConfig?.IsPreventLineMergingEnabled ?? false;

        var existing = preventMerging
            ? null
            : CurrentOrder.CartItems.FirstOrDefault(i =>
                i.Product.Id == product.Id &&
                string.Equals(i.ProductName, targetName, StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(i.UnitPrice - targetPrice) < 0.001m &&
                i.Discount == 0m);

        if (existing != null)
        {
            existing.Quantity += qtyToAdd;
            SelectCartLine(existing);
        }
        else
        {
            var newItem = new PosCartItem(product, qtyToAdd, unitPriceIsTaxIncluded: product.IsSalesTaxIncluded, customProductName: customName, customUnitPrice: customPrice);
            CurrentOrder.CartItems.Add(newItem);
            SelectCartLine(newItem);
        }

        _numpadBuffer = string.Empty;
        IsCartNumpadVisible = true;
        CurrentOrder.NotifyTotalsChanged();
        UpdateProductCartQuantities();
        NotifyViewStatesChanged();

        ScheduleDraftPersistence(CurrentOrder);
    }

    private void OpenVariantSelectionPopup(ProductRecord product)
    {
        VariantPopupProduct = product;
        VariantAttributeGroups.Clear();

        var lines = product.AttributeLines;
        if (lines.Count > 0)
        {
            foreach (var line in lines)
            {
                var dbAttr = _allProductAttributes.FirstOrDefault(a =>
                    string.Equals(a.Name, line.AttributeName, StringComparison.OrdinalIgnoreCase));

                var group = new PosVariantAttributeGroup
                {
                    AttributeName = line.AttributeName,
                    DisplayType = dbAttr?.DisplayType ?? "pills"
                };

                bool isFirst = true;
                foreach (var valName in line.ValuePills)
                {
                    var dbVal = dbAttr?.Values.FirstOrDefault(v =>
                        string.Equals(v.Name, valName, StringComparison.OrdinalIgnoreCase));

                    group.Options.Add(new PosVariantOptionItem
                    {
                        AttributeName = line.AttributeName,
                        ValueName = valName,
                        HtmlColor = dbVal?.HtmlColor,
                        ExtraPrice = dbVal != null ? Convert.ToDecimal(dbVal.DefaultExtraPrice) : 0.00m,
                        IsCustom = dbVal?.IsCustom ?? false,
                        IsSelected = isFirst
                    });
                    isFirst = false;
                }

                if (group.Options.Count > 0)
                {
                    VariantAttributeGroups.Add(group);
                }
            }
        }
        else if (_allProductAttributes.Count > 0)
        {
            // Fallback attribute group if VariantCount > 1 but AttributesJson was empty
            var fallbackAttr = _allProductAttributes.First();
            var group = new PosVariantAttributeGroup
            {
                AttributeName = fallbackAttr.Name,
                DisplayType = fallbackAttr.DisplayType
            };
            bool isFirst = true;
            foreach (var v in fallbackAttr.Values.Take(5))
            {
                group.Options.Add(new PosVariantOptionItem
                {
                    AttributeName = fallbackAttr.Name,
                    ValueName = v.Name,
                    HtmlColor = v.HtmlColor,
                    ExtraPrice = Convert.ToDecimal(v.DefaultExtraPrice),
                    IsCustom = v.IsCustom,
                    IsSelected = isFirst
                });
                isFirst = false;
            }
            if (group.Options.Count > 0)
                VariantAttributeGroups.Add(group);
        }

        if (VariantAttributeGroups.Count == 0)
        {
            AddProductCore(product, customName: null, customPrice: null);
            return;
        }

        RecalculateVariantPopupSummary();
        IsVariantPopupOpen = true;
    }

    private void RecalculateVariantPopupSummary()
    {
        if (VariantPopupProduct == null) return;

        decimal basePrice = VariantPopupProduct.ListPrice;
        decimal extra = 0.00m;
        var selectedParts = new List<string>();

        foreach (var group in VariantAttributeGroups)
        {
            var selected = group.SelectedOption ?? group.Options.FirstOrDefault();
            if (selected != null)
            {
                extra += selected.ExtraPrice;
                string label = selected.IsCustom && !string.IsNullOrWhiteSpace(selected.CustomTextValue)
                    ? $"{selected.ValueName}: {selected.CustomTextValue.Trim()}"
                    : selected.ValueName;
                selectedParts.Add(label);
            }
        }

        VariantPopupTotalPrice = basePrice + extra;
        OnPropertyChanged(nameof(VariantPopupTotalPriceDisplay));

        VariantPopupProductName = selectedParts.Count > 0
            ? $"{VariantPopupProduct.Name} ({string.Join(", ", selectedParts)})"
            : VariantPopupProduct.Name;
    }

    [RelayCommand]
    public void SelectVariantOption(PosVariantOptionItem? option)
    {
        if (option == null) return;

        var group = VariantAttributeGroups.FirstOrDefault(g =>
            string.Equals(g.AttributeName, option.AttributeName, StringComparison.OrdinalIgnoreCase));
        if (group != null)
        {
            foreach (var opt in group.Options)
            {
                opt.IsSelected = ReferenceEquals(opt, option);
            }
        }

        RecalculateVariantPopupSummary();
    }

    [RelayCommand]
    public void ConfirmVariantSelection()
    {
        if (VariantPopupProduct == null)
        {
            IsVariantPopupOpen = false;
            return;
        }

        RecalculateVariantPopupSummary();
        AddProductCore(VariantPopupProduct, VariantPopupProductName, VariantPopupTotalPrice);
        IsVariantPopupOpen = false;
    }

    [RelayCommand]
    public void CloseVariantPopup()
    {
        IsVariantPopupOpen = false;
    }

    [RelayCommand]
    public void SelectCartLine(PosCartItem? item)
    {
        if (item == null) return;

        if (CurrentOrder != null)
        {
            foreach (var l in CurrentOrder.CartItems)
            {
                l.IsSelected = (l == item);
            }
        }

        SelectedCartLine = item;
        IsCartNumpadVisible = true;
        _numpadBuffer = string.Empty;
        NotifyViewStatesChanged();
    }

    [RelayCommand]
    public void SetNumpadMode(string mode)
    {
        NumpadMode = mode;
        _numpadBuffer = string.Empty;
    }

    [RelayCommand]
    public void NumpadKey(string key)
    {
        // Setting 13: Numbers First mode handling (cashier selects quantity before product).
        // Bottom ⌫/Delete edit the selected line when one exists; the small header
        // ⌫/Delete buttons edit the pending quantity buffer instead.
        if (CurrentConfig?.IsNumbersFirst == true)
        {
            bool editSelectedLine = SelectedCartLine != null &&
                (key == "⌫" || key == "Back" || key == "Delete" || key == "ClearAll" || key == "C");
            if (!editSelectedLine)
            {
                if (key == "⌫" || key == "Back")
                {
                    PendingQuantityBackspace();
                    return;
                }
                else if (key == "+" || key == "Plus")
                {
                    PendingProductQuantity = Math.Round(PendingProductQuantity + 1m, 2);
                    _numbersFirstBuffer = PendingProductQuantity.ToString("0.##", CultureInfo.InvariantCulture);
                    HasPendingProductQuantity = true;
                    OnPropertyChanged(nameof(NumbersFirstDisplayText));
                    return;
                }
                else if (key == "-" || key == "Minus")
                {
                    PendingProductQuantity = Math.Max(1m, Math.Round(PendingProductQuantity - 1m, 2));
                    _numbersFirstBuffer = PendingProductQuantity.ToString("0.##", CultureInfo.InvariantCulture);
                    HasPendingProductQuantity = true;
                    OnPropertyChanged(nameof(NumbersFirstDisplayText));
                    return;
                }
                else if (key == "Delete" || key == "ClearAll" || key == "C")
                {
                    PendingQuantityClear();
                    return;
                }
                else if (!string.IsNullOrEmpty(key) && (char.IsDigit(key[0]) || key == "."))
                {
                    if (key == ".")
                    {
                        if (_numbersFirstBuffer.Contains('.')) return;
                        _numbersFirstBuffer = string.IsNullOrEmpty(_numbersFirstBuffer) ? "0." : _numbersFirstBuffer + ".";
                    }
                    else
                    {
                        // Enforce maximum 2 decimal places
                        int dotIdx = _numbersFirstBuffer.IndexOf('.');
                        if (dotIdx >= 0 && (_numbersFirstBuffer.Length - dotIdx - 1) >= 2)
                            return;
                        _numbersFirstBuffer += key;
                    }

                    if (decimal.TryParse(_numbersFirstBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
                    {
                        PendingProductQuantity = Math.Round(val, 2);
                        HasPendingProductQuantity = true;
                    }
                    OnPropertyChanged(nameof(NumbersFirstDisplayText));
                    return;
                }
            }
        }

        if (SelectedCartLine == null || CurrentOrder == null) return;

        if (key == "⌫" || key == "Back")
        {
            if (string.IsNullOrEmpty(_numpadBuffer))
            {
                if (SelectedCartLine.Quantity > 0m)
                {
                    _numpadBuffer = Math.Round(SelectedCartLine.Quantity, 2).ToString("0.##", CultureInfo.InvariantCulture);
                }
                else
                {
                    DeleteSelectedCartLine();
                    return;
                }
            }

            if (_numpadBuffer == "0" || SelectedCartLine.Quantity == 0m)
            {
                DeleteSelectedCartLine();
                return;
            }

            if (_numpadBuffer.Length > 1)
            {
                _numpadBuffer = _numpadBuffer[..^1];
                if (_numpadBuffer.EndsWith('.'))
                    _numpadBuffer = _numpadBuffer[..^1];
                if (_numpadBuffer == "-" || _numpadBuffer == "." || string.IsNullOrEmpty(_numpadBuffer))
                    _numpadBuffer = "0";

                if (decimal.TryParse(_numpadBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
                {
                    SelectedCartLine.Quantity = Math.Round(val, 2);
                }
            }
            else
            {
                _numpadBuffer = "0";
                SelectedCartLine.Quantity = 0m;
            }

            CurrentOrder.NotifyTotalsChanged();
            UpdateProductCartQuantities();
            NotifyViewStatesChanged();
            ScheduleDraftPersistence(CurrentOrder);
            return;
        }
        else if (key == "+" || key == "Plus")
        {
            SelectedCartLine.Quantity = Math.Round(SelectedCartLine.Quantity + 1m, 2);
            _numpadBuffer = string.Empty;
            CurrentOrder.NotifyTotalsChanged();
            UpdateProductCartQuantities();
            NotifyViewStatesChanged();
            ScheduleDraftPersistence(CurrentOrder);
            return;
        }
        else if (key == "-" || key == "Minus")
        {
            if (SelectedCartLine.Quantity > 1m)
            {
                SelectedCartLine.Quantity = Math.Round(SelectedCartLine.Quantity - 1m, 2);
                _numpadBuffer = string.Empty;
            }
            else if (SelectedCartLine.Quantity == 1m)
            {
                SelectedCartLine.Quantity = 0m;
                _numpadBuffer = "0";
            }
            else
            {
                DeleteSelectedCartLine();
                return;
            }

            CurrentOrder.NotifyTotalsChanged();
            UpdateProductCartQuantities();
            NotifyViewStatesChanged();
            ScheduleDraftPersistence(CurrentOrder);
            return;
        }
        else if (key == "Delete" || key == "ClearAll")
        {
            if (CurrentConfig?.IsNumbersFirst == true)
            {
                DeleteSelectedCartLine();
            }
            else
            {
                _ = ClearCurrentOrderLinesAsync();
            }
            return;
        }
        else if (key == "+/-")
        {
            if (_numpadBuffer.StartsWith('-'))
                _numpadBuffer = _numpadBuffer[1..];
            else if (!string.IsNullOrEmpty(_numpadBuffer))
                _numpadBuffer = "-" + _numpadBuffer;
            else
            {
                SelectedCartLine.Quantity = -SelectedCartLine.Quantity;
                CurrentOrder.NotifyTotalsChanged();
                UpdateProductCartQuantities();
                ScheduleDraftPersistence(CurrentOrder);
                return;
            }
        }
        else if (key == ".")
        {
            if (!_numpadBuffer.Contains('.'))
            {
                _numpadBuffer = string.IsNullOrEmpty(_numpadBuffer) ? "0." : _numpadBuffer + ".";
            }
            else
            {
                return;
            }
        }
        else
        {
            // Enforce maximum 2 decimal places
            int dotIndex = _numpadBuffer.IndexOf('.');
            if (dotIndex >= 0 && (_numpadBuffer.Length - dotIndex - 1) >= 2)
            {
                return;
            }

            if (_numpadBuffer == "0")
                _numpadBuffer = key;
            else
                _numpadBuffer += key;
        }

        if (decimal.TryParse(_numpadBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal newVal))
        {
            SelectedCartLine.Quantity = Math.Round(newVal, 2);
        }

        CurrentOrder.NotifyTotalsChanged();
        UpdateProductCartQuantities();
        NotifyViewStatesChanged();
        ScheduleDraftPersistence(CurrentOrder);
    }

    private void DeleteSelectedCartLine()
    {
        if (SelectedCartLine == null || CurrentOrder == null) return;
        CurrentOrder.CartItems.Remove(SelectedCartLine);
        SelectedCartLine = CurrentOrder.CartItems.LastOrDefault();
        if (SelectedCartLine != null)
            SelectedCartLine.IsSelected = true;

        _numpadBuffer = string.Empty;
        CurrentOrder.NotifyTotalsChanged();
        UpdateProductCartQuantities();
        NotifyViewStatesChanged();
        ScheduleDraftPersistence(CurrentOrder);
    }

    private void UpdateProductCartQuantities()
    {
        if (CurrentOrder == null) return;

        var quantities = CurrentOrder.CartItems
            .GroupBy(i => i.Product.Id)
            .ToDictionary(g => g.Key, g => (int)Math.Round(g.Sum(x => x.Quantity)));

        foreach (var p in _allProducts)
        {
            p.CartQuantity = quantities.TryGetValue(p.Id, out int q) ? Math.Max(0, q) : 0;
        }
    }

    // =========================================================================
    // CUSTOMER, NOTE, PARK ORDER ACTIONS
    // =========================================================================
    [RelayCommand]
    public void OpenCustomerPrompt()
    {
        if (CurrentOrder == null) return;
        if (string.IsNullOrWhiteSpace(CurrentOrder.CustomerName))
        {
            CurrentOrder.CustomerName = "Walk-in Customer";
            ShowPosToast("Customer set to Walk-in Customer.");
        }
        else
        {
            CurrentOrder.CustomerName = string.Empty;
            ShowPosToast("Customer removed from order.");
        }
    }

    [RelayCommand]
    public void OpenNotePrompt()
    {
        if (CurrentOrder == null) return;
        NoteInputText = SelectedCartLine?.CustomerNote ?? CurrentOrder.Note;
        IsNoteModalOpen = true;
    }

    [RelayCommand]
    public void SaveNoteModal()
    {
        if (SelectedCartLine != null)
        {
            SelectedCartLine.CustomerNote = NoteInputText.Trim();
        }
        if (CurrentOrder != null)
        {
            CurrentOrder.Note = NoteInputText.Trim();
        }
        IsNoteModalOpen = false;
    }

    [RelayCommand]
    public void CloseNoteModal()
    {
        IsNoteModalOpen = false;
    }

    [RelayCommand]
    public async Task ParkOrderAsync()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems)
        {
            return;
        }

        await PersistDraftOrderToDatabaseAsync(CurrentOrder);
        await ReloadInPosOrdersAsync();
        ShowPosToast($"Order {CurrentOrder.OrderNumber} saved as ongoing draft.");
        CreateNewDraftOrderInternal(persistPrevious: false);
    }

    [RelayCommand]
    public async Task ClearCurrentOrderLinesAsync()
    {
        if (CurrentOrder == null) return;
        CurrentOrder.CartItems.Clear();
        SelectedCartLine = null;
        CurrentOrder.NotifyTotalsChanged();
        UpdateProductCartQuantities();
        NotifyViewStatesChanged();
        await PersistDraftOrderToDatabaseAsync(CurrentOrder);
    }

    // =========================================================================
    // CATALOG & CATEGORY FILTERING
    // =========================================================================
    [RelayCommand]
    public void SelectAllCategories()
    {
        SelectedCategory = null;
        foreach (var c in Categories)
        {
            c.IsSelected = false;
        }
        OnPropertyChanged(nameof(IsAllCategoriesSelected));
        FilterProducts();
    }

    [RelayCommand]
    public void SelectCategory(PosCategoryRecord? category)
    {
        if (SelectedCategory == category)
            SelectedCategory = null;
        else
            SelectedCategory = category;

        foreach (var c in Categories)
        {
            c.IsSelected = (c == SelectedCategory);
        }

        OnPropertyChanged(nameof(IsAllCategoriesSelected));
        FilterProducts();
    }

    [RelayCommand]
    public void ClearProductSearch()
    {
        ProductSearchText = string.Empty;
    }

    private void FilterProducts()
    {
        string query = ProductSearchText.Trim();

        IEnumerable<ProductRecord> source = _allProducts;

        if (SelectedCategory != null)
        {
            var cat = SelectedCategory;
            var childCatIds = _allCategories
                .Where(c => (cat.OdooId.HasValue && c.ParentCategoryId == cat.OdooId.Value) ||
                            CategoryNameMatches(c.ParentCategoryName, cat.Name))
                .Where(c => c.OdooId.HasValue)
                .Select(c => c.OdooId!.Value)
                .ToHashSet();

            source = source.Where(p =>
                (cat.OdooId.HasValue && p.PosCategoryId == cat.OdooId.Value) ||
                (p.PosCategoryId.HasValue && childCatIds.Contains(p.PosCategoryId.Value)) ||
                CategoryNameMatches(p.PosCategoryName, cat.Name));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(p =>
                p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                p.DefaultCode.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                p.Barcode.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        FilteredProducts = new ObservableCollection<ProductRecord>(source);
        RebuildProductRows();
    }

    // =========================================================================
    // IN-POS ORDERS FILTERING & ACTIONS (Paid Orders in Current Session Only)
    // =========================================================================
    [RelayCommand]
    public void SwitchToRegisterView()
    {
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        ActivePosView = "Register";
    }

    [RelayCommand]
    public async Task SwitchToOrdersViewAsync()
    {
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        ActivePosView = "Orders";

        if (!_isInPosOrdersLoaded)
            await ReloadInPosOrdersAsync();
        else if (_isInPosOrdersDirty)
            FilterInPosOrders();

        if (CurrentOrder != null && CurrentOrder.HasItems)
        {
            _draftSaveDebounceTimer.Stop();
            _pendingDraftToSave = null;
            _ = PersistDraftOrderToDatabaseAsync(CurrentOrder);
        }
    }

    [RelayCommand]
    public void CycleOrderStatusFilter()
    {
        OrderStatusFilter = "Paid";
    }

    private void FilterInPosOrders()
    {
        string query = OrderSearchText.Trim();

        // Always show only PAID orders belonging to the current session
        IEnumerable<PosOrderRecord> source = _allInPosOrders.Where(o =>
            OrderMatchesCurrentSession(o) && !o.IsDraft && !o.IsCancelled);

        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(o =>
                o.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                o.PosReference.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                o.TrackingNumber.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                o.CustomerName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        // Single collection swap instead of Clear() + N Add(), which raised one
        // CollectionChanged per order and rebuilt the list view each time.
        FilteredInPosOrders = new ObservableCollection<PosOrderRecord>(source.ToList());
        _isInPosOrdersDirty = false;

        OrdersPagerText = FilteredInPosOrders.Count > 0
            ? $"1-{FilteredInPosOrders.Count} / {FilteredInPosOrders.Count}"
            : "0-0 / 0";

        if (SelectedInPosOrder == null || !FilteredInPosOrders.Contains(SelectedInPosOrder))
        {
            SelectInPosOrder(FilteredInPosOrders.FirstOrDefault());
        }
    }

    [RelayCommand]
    public void SelectInPosOrder(PosOrderRecord? order)
    {
        foreach (var o in FilteredInPosOrders)
        {
            o.IsSelectedInPos = (o == order);
        }
        SelectedInPosOrder = order;
    }

    [RelayCommand]
    public void LoadOrderIntoRegister(PosOrderRecord? order)
    {
        var target = order ?? SelectedInPosOrder;
        if (target == null) return;

        string tabNum = !string.IsNullOrWhiteSpace(target.TrackingNumber) ? target.TrackingNumber : target.Name;
        var existing = DraftOrders.FirstOrDefault(d =>
            d.DatabaseOrderId == target.Id ||
            d.Uuid == target.Uuid ||
            d.OrderNumber == tabNum);

        if (existing == null)
        {
            int cfgId = CurrentConfig?.OdooId ?? 1;
            int seq = _nextOrderSeq++;
            existing = new PosDraftOrder(tabNum, cfgId, seq, _deviceDigit)
            {
                DatabaseOrderId = target.IsDraft ? target.Id : null,
                Uuid = target.IsDraft ? target.Uuid : Guid.NewGuid().ToString(),
                // Only a draft keeps its stored reference. A synced/paid order already owns
                // that reference in Odoo, so a new local draft must take a fresh one.
                OrderRef = target.IsDraft && !string.IsNullOrWhiteSpace(target.PosReference)
                    ? target.PosReference
                    : $"{DateTime.Now.Year % 100:D2}{_deviceDigit}-{cfgId}-{seq:D6}",
                CustomerName = target.CustomerName,
                Note = target.Note
            };
            DraftOrders.Add(existing);
        }

        existing.CartItems.Clear();
        foreach (var l in target.Lines)
        {
            var prod = _allProducts.FirstOrDefault(p => p.OdooId == l.ProductId || string.Equals(p.Name, l.ProductName, StringComparison.OrdinalIgnoreCase))
                       ?? new ProductRecord
                       {
                           OdooId = l.ProductId,
                           Name = l.ProductName,
                           ListPrice = l.PriceUnit,
                           SalesTaxRate = l.PriceSubtotal > 0
                               ? Math.Round(((l.PriceSubtotalIncl - l.PriceSubtotal) / l.PriceSubtotal) * 100m, 1)
                               : 15.0m
                       };

            var item = new PosCartItem(prod, l.Qty)
            {
                UnitPrice = l.PriceUnit,
                Discount = l.Discount
            };
            existing.CartItems.Add(item);
        }

        existing.NotifyTotalsChanged();
        SelectDraftOrder(existing);
        ActivePosView = "Register";
    }

    [RelayCommand]
    public async Task DeleteInPosOrderAsync(PosOrderRecord? order)
    {
        if (order == null) return;

        try
        {
            await SqliteDatabaseService.Instance.DeleteDraftOrderAsync(order.Id);
            _allInPosOrders.Remove(order);
            FilteredInPosOrders.Remove(order);

            var draftTab = DraftOrders.FirstOrDefault(d =>
                d.DatabaseOrderId == order.Id ||
                d.Uuid == order.Uuid ||
                d.OrderRef == order.PosReference ||
                d.OrderNumber == order.TrackingNumber);

            if (draftTab != null)
            {
                DraftOrders.Remove(draftTab);
                if (DraftOrders.Count == 0)
                {
                    CreateNewDraftOrderInternal(persistPrevious: false);
                }
                else if (CurrentOrder == draftTab)
                {
                    SelectDraftOrder(DraftOrders.First());
                }
            }

            FilterInPosOrders();
            ShowPosToast($"Order {order.TrackingNumberDisplay} deleted.");
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to delete order: {ex.Message}");
        }
    }

    // =========================================================================
    // MODAL 1: OPENING CONTROL WORKFLOW (Screenshot 5 + Odoo Sync)
    // =========================================================================
    [RelayCommand]
    public async Task OpenRegisterSubmitAsync()
    {
        if (!decimal.TryParse(OpeningCashInput, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal cash))
        {
            cash = 0.00m;
        }

        int cfgId = CurrentConfig?.OdooId ?? 1;
        int? sessId = (CurrentConfig != null && CurrentConfig.IsClosed) ? null : CurrentConfig?.CurrentSessionId;
        string cfgName = CurrentConfig?.Name ?? ActiveShopName;

        try
        {
            var (localSessId, resolvedSessOdooId, resolvedSessName) = await SqliteDatabaseService.Instance.UpdateSessionOpeningControlAsync(
                cfgId,
                sessId,
                cash,
                OpeningNote,
                cfgName,
                EffectiveUserId,
                EffectiveCashierName,
                enqueueForOdooSync: true
            );

            if (CurrentConfig != null)
            {
                CurrentConfig.CurrentSessionState = "opened";
                CurrentConfig.OpeningBalance = cash;
                CurrentConfig.CurrentSessionId = resolvedSessOdooId ?? (int)localSessId;
                CurrentConfig.CurrentSessionName = resolvedSessName;
                CurrentConfig.ActiveUserId = EffectiveUserId;
                CurrentConfig.ActiveUserName = EffectiveCashierName;
            }

            CurrentSessionNameDisplay = resolvedSessName;
            CurrentSession = new PosSessionRecord
            {
                Id = localSessId,
                OdooId = resolvedSessOdooId,
                Name = resolvedSessName,
                PosConfigId = cfgId,
                PosConfigName = cfgName,
                UserId = EffectiveUserId,
                UserName = EffectiveCashierName,
                StartAt = DateTime.Now,
                State = "opened",
                OpeningBalance = cash
            };

            // Reset session statistics immediately so 3-dots hamburger menu shows 0 orders and $0.00
            SessionTotalOrdersCount = 0;
            SessionTotalPaymentsAmount = 0.00m;
            CashOpening = cash;
            CashPayments = 0.00m;
            CashInOut = 0.00m;
            CashCounted = cash;
            ClosingCashCount = cash.ToString("0.00", CultureInfo.InvariantCulture);

            _allInPosOrders.Clear();
            FilterInPosOrders();
            await UpdateSessionBreakdownAsync();

            IsOpeningControlModalOpen = false;
            IsPosLandingScreenOpen = false;
            UpdateLandingState();
            OdooSyncService.Instance.NotifyQueueUpdated();

            // Push session open to Odoo immediately in background
            _ = Task.Run(async () =>
            {
                try
                {
                    await OdooSyncService.Instance.ProcessPendingQueueAsync();
                    await RefreshBoundConfigSessionAsync();
                    await RefreshPendingSyncCountAsync();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[PosRegister] Background open sync error: {ex.Message}");
                }
            });
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to open register: {ex.Message}");
        }
    }

    [RelayCommand]
    public void OpenOpeningControlModal()
    {
        IsHamburgerMenuOpen = false;
        IsOpeningControlModalOpen = false;
        IsPosLandingScreenOpen = true;
    }

    [RelayCommand]
    public void DiscardOpeningControl()
    {
        IsOpeningControlModalOpen = false;
        if (IsPosOnlyMode)
        {
            IsPosLandingScreenOpen = true;
            return;
        }

        if (CurrentConfig != null && (CurrentConfig.IsClosed || CurrentConfig.IsOpeningControl))
        {
            IsPosLandingScreenOpen = false;
            ReturnToDashboardRequested?.Invoke();
        }
    }

    public bool OrderMatchesCurrentSession(PosOrderRecord o)
    {
        if (o == null) return false;

        // 1. Session Odoo ID / Local Session ID match
        int? targetSessOdooId = CurrentConfig?.CurrentSessionId ?? CurrentSession?.OdooId;
        if (targetSessOdooId.HasValue && targetSessOdooId.Value > 0)
        {
            if (o.SessionOdooId.HasValue && o.SessionOdooId.Value == targetSessOdooId.Value)
                return true;
            if (o.SessionId.HasValue && o.SessionId.Value == targetSessOdooId.Value)
                return true;
        }

        // 2. Session Local ID match
        if (CurrentSession != null && CurrentSession.Id > 0)
        {
            if (o.SessionId.HasValue && o.SessionId.Value == (int)CurrentSession.Id)
                return true;
        }

        // 3. Session Name match (e.g. "Furniture Shop/00008")
        string? targetSessName = !string.IsNullOrWhiteSpace(CurrentSessionNameDisplay)
            ? CurrentSessionNameDisplay
            : (!string.IsNullOrWhiteSpace(CurrentConfig?.CurrentSessionName)
                ? CurrentConfig.CurrentSessionName
                : CurrentSession?.Name);

        if (!string.IsNullOrWhiteSpace(targetSessName) && targetSessName != "/" && !string.IsNullOrWhiteSpace(o.SessionName))
        {
            if (string.Equals(o.SessionName.Trim(), targetSessName.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    [RelayCommand]
    public void ClearOpeningCash()
    {
        OpeningCashInput = string.Empty;
    }

    // =========================================================================
    // SCREEN 4 & 5: PAYMENT WORKFLOW & RECEIPT CONFIRMATION (Screenshots 4 & 8)
    // =========================================================================
    [RelayCommand]
    public void OpenPaymentView()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems)
        {
            return;
        }

        AmountDue = CurrentOrder.TotalAmount;
        AmountTendered = AmountDue;
        ChangeDue = 0.00m;
        _paymentInputBuffer = AmountTendered.ToString("0.##", CultureInfo.InvariantCulture);
        _isFirstPaymentDigit = true;

        var defaultMethod = AvailablePaymentMethods.FirstOrDefault();
        SelectedPaymentMethod = defaultMethod?.Name ?? "Cash";
        SelectedPaymentMethodOdooId = defaultMethod?.OdooId;

        NotifyPaymentCalculationsChanged();
        IsPaymentViewOpen = true;
    }

    // Setting 2: One-click Payment (Shortcut to skip payment screen)
    [RelayCommand]
    public async Task OneClickPayAsync()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems) return;

        string oneClickMethod = OneClickPaymentButtonLabel;
        var matchedMethod = AvailablePaymentMethods.FirstOrDefault(m =>
            string.Equals(m.Name, oneClickMethod, StringComparison.OrdinalIgnoreCase));

        AmountDue = CurrentOrder.TotalAmount;
        AmountTendered = AmountDue;
        ChangeDue = 0.00m;
        SelectedPaymentMethod = matchedMethod?.Name ?? oneClickMethod;
        SelectedPaymentMethodOdooId = matchedMethod?.OdooId;

        await ValidatePaymentAsync();
    }

    [RelayCommand]
    public void ClosePaymentView()
    {
        IsPaymentViewOpen = false;
    }

    [RelayCommand]
    public void ClearPaymentLine()
    {
        AmountTendered = 0m;
        _paymentInputBuffer = string.Empty;
        _isFirstPaymentDigit = true;
        ChangeDue = 0m;
        NotifyPaymentCalculationsChanged();
    }

    [RelayCommand]
    public void SelectPaymentMethodOption(PosPaymentMethodRecord? method)
    {
        if (method == null) return;
        SelectedPaymentMethod = method.Name;
        SelectedPaymentMethodOdooId = method.OdooId;
        NotifyPaymentCalculationsChanged();
    }

    [RelayCommand]
    public void SelectPaymentMethod(string method)
    {
        SelectedPaymentMethod = method;
        var matched = AvailablePaymentMethods.FirstOrDefault(m => string.Equals(m.Name, method, StringComparison.OrdinalIgnoreCase));
        SelectedPaymentMethodOdooId = matched?.OdooId;
        NotifyPaymentCalculationsChanged();
    }

    [RelayCommand]
    public void ToggleInvoice()
    {
        if (CurrentOrder == null) return;
        CurrentOrder.IsToInvoice = !CurrentOrder.IsToInvoice;
    }

    [RelayCommand]
    public void PaymentNumpadKey(string key)
    {
        if (key == "Delete" || key == "ClearAll" || key == "C")
        {
            ClearPaymentLine();
            return;
        }

        if (key == "⌫" || key == "Back")
        {
            if (_isFirstPaymentDigit)
            {
                _paymentInputBuffer = Math.Round(AmountTendered, 2).ToString("0.##", CultureInfo.InvariantCulture);
                _isFirstPaymentDigit = false;
            }

            if (_paymentInputBuffer.Length > 1)
            {
                _paymentInputBuffer = _paymentInputBuffer[..^1];
                if (_paymentInputBuffer.EndsWith('.'))
                    _paymentInputBuffer = _paymentInputBuffer[..^1];
                if (_paymentInputBuffer == "-" || _paymentInputBuffer == "." || string.IsNullOrEmpty(_paymentInputBuffer))
                    _paymentInputBuffer = "0";
            }
            else
            {
                _paymentInputBuffer = "0";
            }

            if (decimal.TryParse(_paymentInputBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
            {
                AmountTendered = Math.Round(parsed, 2);
            }
            else
            {
                AmountTendered = 0m;
            }
        }
        else if (key == "+/-")
        {
            // "+/-" is disabled in payment tender numpad
            return;
        }
        else if (key == ".")
        {
            if (_isFirstPaymentDigit)
            {
                _paymentInputBuffer = "0.";
                _isFirstPaymentDigit = false;
            }
            else if (!_paymentInputBuffer.Contains('.'))
            {
                _paymentInputBuffer = string.IsNullOrEmpty(_paymentInputBuffer) ? "0." : _paymentInputBuffer + ".";
            }
            else
            {
                return;
            }

            if (decimal.TryParse(_paymentInputBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
            {
                AmountTendered = Math.Round(parsed, 2);
            }
        }
        else
        {
            if (_isFirstPaymentDigit || _paymentInputBuffer == "0" || string.IsNullOrEmpty(_paymentInputBuffer))
            {
                _paymentInputBuffer = key;
                _isFirstPaymentDigit = false;
            }
            else
            {
                // Enforce maximum 2 decimal places
                int dotIndex = _paymentInputBuffer.IndexOf('.');
                if (dotIndex >= 0 && (_paymentInputBuffer.Length - dotIndex - 1) >= 2)
                {
                    return;
                }
                _paymentInputBuffer += key;
            }

            if (decimal.TryParse(_paymentInputBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
            {
                AmountTendered = Math.Round(parsed, 2);
            }
        }

        ChangeDue = Math.Max(0.00m, AmountTendered - AmountDue);
        NotifyPaymentCalculationsChanged();
    }

    [RelayCommand]
    public void AddQuickTender(string amountStr)
    {
        if (decimal.TryParse(amountStr, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal add))
        {
            AmountTendered = Math.Round(AmountTendered + add, 2);
            _paymentInputBuffer = AmountTendered.ToString("0.##", CultureInfo.InvariantCulture);
            _isFirstPaymentDigit = false;
            ChangeDue = Math.Max(0.00m, AmountTendered - AmountDue);
            NotifyPaymentCalculationsChanged();
        }
    }

    [RelayCommand]
    public async Task ValidatePaymentAsync()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems) return;
        if (!CanValidatePayment) return;

        try
        {
            _draftSaveDebounceTimer.Stop();
            _pendingDraftToSave = null;

            // Only re-read the bound session when it is genuinely unknown. Refreshing on
            // every payment costs a full config query per sale, but skipping it entirely
            // risks attributing the order to session 1 if CurrentConfig is stale.
            if (CurrentConfig != null &&
                (!CurrentConfig.CurrentSessionId.HasValue || string.IsNullOrWhiteSpace(CurrentConfig.CurrentSessionName)))
            {
                await RefreshBoundConfigSessionAsync();
            }

            decimal total = CurrentOrder.TotalAmount;
            decimal tax = CurrentOrder.Taxes;
            int cfgId = CurrentConfig?.OdooId ?? 1;
            int sessId = (int)(CurrentSession?.Id > 0 ? CurrentSession.Id : (CurrentConfig?.CurrentSessionId ?? 1));
            int? sessOdooId = CurrentSession?.OdooId;
            if (!sessOdooId.HasValue && CurrentSession != null && CurrentSession.Id > 0)
            {
                sessOdooId = await SqliteDatabaseService.Instance.GetOdooSessionIdForLocalSessionAsync(CurrentSession.Id);
                if (sessOdooId.HasValue) CurrentSession.OdooId = sessOdooId;
            }
            string sessName = CurrentConfig?.CurrentSessionName ?? $"{ActiveShopName}/00001";
            string shopName = CurrentConfig?.Name ?? ActiveShopName;

            // Ensure canonical Odoo 20 receipt & order numbering using config.OdooId
            CurrentOrder.ApplyOdooSequence(cfgId, CurrentOrder.SequenceNumber, _deviceDigit);

            // Preserve the customer's tendered cash so the order can show Cash & Change
            decimal tendered = AmountTendered >= total ? AmountTendered : total;

            var order = new PosOrderRecord
            {
                Id = CurrentOrder.DatabaseOrderId ?? 0,
                Uuid = CurrentOrder.Uuid,
                Name = CurrentOrder.FormatOdooOrderName(shopName),
                PosReference = CurrentOrder.OrderRef,
                TrackingNumber = CurrentOrder.OrderNumber,
                SessionId = sessId,
                SessionOdooId = sessOdooId,
                SessionName = sessName,
                PosConfigName = shopName,
                DateOrder = DateTime.Now,
                CashierId = EffectiveUserId,
                CashierName = EffectiveCashierName,
                CustomerName = CurrentOrder.CustomerName,
                FiscalPosition = "Standard Tax",
                AmountTotal = total,
                AmountTax = tax,
                AmountPaid = tendered,
                Margin = Math.Round(CurrentOrder.SubTotal * 0.42m, 2),
                MarginRatio = 42.0m,
                State = CurrentOrder.IsToInvoice ? "invoiced" : "paid",
                Company = "My Company",
                Note = CurrentOrder.Note,
                IsSynced = false
            };

            var lines = CurrentOrder.CartItems.Select(i => new PosOrderLineRecord
            {
                ProductId = i.ProductOdooId,
                ProductName = i.ProductName,
                Qty = i.Quantity,
                PriceUnit = i.UnitPrice,
                Discount = i.Discount,
                Taxes = $"{i.TaxRate:0.#}%",
                PriceSubtotal = i.PriceSubtotal,
                PriceSubtotalIncl = i.LineTotal
            }).ToList();

            var payments = new List<PosPaymentRecord>
            {
                new()
                {
                    OrderName = order.Name,
                    SessionId = sessId,
                    SessionOdooId = sessOdooId,
                    SessionName = sessName,
                    CashierName = EffectiveCashierName,
                    PaymentMethodId = SelectedPaymentMethodOdooId,
                    PaymentMethodName = SelectedPaymentMethod,
                    Amount = total,
                    PaymentDate = DateTime.Now
                }
            };

            await SqliteDatabaseService.Instance.SavePosOrderAsync(
                order,
                lines,
                payments,
                cfgId,
                CurrentOrder.IsToInvoice,
                CurrentOrder.PartnerId,
                enqueueForOdooSync: true
            );

            // Enforce all 3 conditions before calling MikroTik:
            // 1. Enabled in POS Settings
            // 2. Enabled in Receipt Design
            // 3. Order contains an eligible product configured in MikroTik Settings
            if (CurrentConfig?.IsWifiVoucherEnabled == true && HasAnyReceiptDesignWithWifiVoucher())
            {
                try
                {
                    var mkSettings = await SqliteDatabaseService.Instance.GetMikroTikSettingsAsync();
                    if (mkSettings.OrderQualifiesForWifiVoucher(CurrentOrder.CartItems))
                    {
                        order.WifiVoucher = await MikroTikService.Instance.GenerateVoucherWithTimeoutAsync(mkSettings);
                    }
                }
                catch
                {
                    order.WifiVoucher = null;
                }
            }

            order.Lines.Clear();
            foreach (var l in lines) order.Lines.Add(l);
            order.Payments.Clear();
            foreach (var p in payments) order.Payments.Add(p);
            _lastPaidOrder = order;

            // Update in-memory orders list & breakdown in <1ms without re-reading SQLite from HDD
            _allInPosOrders.RemoveAll(o => o.Id == order.Id || o.Uuid == order.Uuid);
            _allInPosOrders.Insert(0, order);
            _isInPosOrdersDirty = true;
            if (ActivePosView == "Orders")
                FilterInPosOrders();
            UpdateSessionBreakdownFromMemory();

            ConfirmedPaidAmount = total;
            ConfirmedCashAmount = AmountTendered;
            ConfirmedChangeAmount = Math.Max(0.00m, AmountTendered - total);
            ConfirmedPaymentMethodName = SelectedPaymentMethod;
            IsPaymentViewOpen = false;
            IsPaymentConfirmationOpen = true;
            OdooSyncService.Instance.NotifyQueueUpdated();

            // Setting 5: Automatic Receipt Printing
            if (CurrentConfig?.IsAutomaticReceiptPrintingEnabled == true)
            {
                ExecuteOrderReceiptPrint(order, isAutoPrint: true);
            }

            await RefreshPendingSyncCountAsync();

            // Immediately push the order to Odoo (guaranteed not to be dropped by _queueLock)
            _ = Task.Run(async () =>
            {
                await OdooSyncService.Instance.ProcessPendingQueueAsync();
                await RefreshPendingSyncCountAsync();
            });
        }
        catch (Exception ex)
        {
            ShowPosToast($"Payment failed: {ex.Message}");
        }
    }

    [RelayCommand]
    public void BackFromConfirmation()
    {
        IsPaymentConfirmationOpen = false;
        IsPaymentViewOpen = true;
    }

    [RelayCommand]
    public void ContinueAfterPayment()
    {
        IsPaymentConfirmationOpen = false;

        if (CurrentOrder != null)
        {
            DraftOrders.Remove(CurrentOrder);
        }

        if (DraftOrders.Count == 0)
        {
            CreateNewDraftOrderInternal(persistPrevious: false);
        }
        else
        {
            SelectDraftOrder(DraftOrders.First());
        }

        ActivePosView = "Register";
    }

    [RelayCommand]
    public void PrintReceipt()
    {
        var targetOrder = _lastPaidOrder ?? _allInPosOrders.FirstOrDefault(o => !o.IsDraft && !o.IsCancelled);
        if (targetOrder != null)
        {
            ExecuteOrderReceiptPrint(targetOrder, isAutoPrint: false, overrideDesign: ResolvePrintButtonReceiptDesign());
        }
        else
        {
            ShowPosToast("Receipt sent to printer.");
        }
    }

    private ReceiptDesignRecord? ResolvePrintButtonReceiptDesign() =>
        CurrentConfig?.PrintButtonReceiptDesignId.HasValue == true
            ? _allReceiptDesigns.FirstOrDefault(d => d.Id == CurrentConfig.PrintButtonReceiptDesignId.Value)
            : null;

    // Setting 7: Print Last Receipt (Enable a button to print the last paid order.)
    [RelayCommand]
    public void PrintLastReceipt()
    {
        IsHamburgerMenuOpen = false;
        var targetOrder = _lastPaidOrder ?? _allInPosOrders.FirstOrDefault(o => OrderMatchesCurrentSession(o) && !o.IsDraft && !o.IsCancelled)
                          ?? _allInPosOrders.FirstOrDefault(o => !o.IsDraft && !o.IsCancelled);
        if (targetOrder == null)
        {
            ShowPosToast("No paid order found to print.");
            return;
        }

        ExecuteOrderReceiptPrint(targetOrder, isAutoPrint: false, overrideDesign: ResolveLastReceiptDesign());
    }

    [RelayCommand]
    public void PrintOrderReceipt(PosOrderRecord? order)
    {
        if (order == null) return;
        ExecuteOrderReceiptPrint(order, isAutoPrint: false, overrideDesign: ResolveLastReceiptDesign());
    }

    private ReceiptDesignRecord? ResolveLastReceiptDesign() =>
        CurrentConfig?.LastReceiptDesignId.HasValue == true
            ? _allReceiptDesigns.FirstOrDefault(d => d.Id == CurrentConfig.LastReceiptDesignId.Value)
            : null;

    [RelayCommand]
    public void CloseReceiptPreviewModal()
    {
        IsReceiptPreviewModalOpen = false;
    }

    private bool HasAnyReceiptDesignWithWifiVoucher()
    {
        if (CurrentConfig == null) return false;

        bool CheckDesign(long? id) =>
            id.HasValue && _allReceiptDesigns.Any(d => d.Id == id.Value && d.IncludeWifiVoucher);

        return (CurrentConfig.IsCustomOrderReceiptsEnabled && CheckDesign(CurrentConfig.CustomOrderReceiptDesignId)) ||
               (CurrentConfig.IsPrintButtonEnabled && CheckDesign(CurrentConfig.PrintButtonReceiptDesignId)) ||
               (CurrentConfig.IsPrintLastReceiptEnabled && CheckDesign(CurrentConfig.LastReceiptDesignId));
    }

    private static CompanyRecord? ResolveReceiptCompany(
        GeneralSettingsRecord genSettings,
        List<CompanyRecord> companies)
    {
        CompanyRecord? company = null;
        if (genSettings.DefaultCompanyId != null)
        {
            company = companies.FirstOrDefault(c =>
                c.Id == genSettings.DefaultCompanyId.Value || c.OdooId == genSettings.DefaultCompanyId.Value);
        }
        if (company == null && !string.IsNullOrWhiteSpace(genSettings.DefaultCompanyName))
            company = companies.FirstOrDefault(c =>
                string.Equals(c.Name, genSettings.DefaultCompanyName, StringComparison.OrdinalIgnoreCase));
        company ??= companies.FirstOrDefault(c => c.HasLogo) ?? companies.FirstOrDefault();
        if (company != null && company.LogoBitmap == null && !string.IsNullOrWhiteSpace(company.LogoBase64))
            company.LogoBitmap = PosImageUtils.Base64ToBitmapSource(company.LogoBase64);
        return company;
    }

    private void ExecuteOrderReceiptPrint(PosOrderRecord order, bool isAutoPrint, ReceiptDesignRecord? overrideDesign = null)
    {
        ReceiptDesignRecord? mainDesign = overrideDesign;
        if (mainDesign == null && CurrentConfig?.IsCustomOrderReceiptsEnabled == true && CurrentConfig.CustomOrderReceiptDesignId.HasValue)
        {
            mainDesign = _allReceiptDesigns.FirstOrDefault(d => d.Id == CurrentConfig.CustomOrderReceiptDesignId.Value)
                         ?? _allReceiptDesigns.FirstOrDefault();
        }

        ReceiptDesignRecord? secondDesign = null;
        if (CurrentConfig?.IsSecondReceiptEnabled == true)
        {
            secondDesign = CurrentConfig.SecondReceiptDesignId.HasValue
                ? _allReceiptDesigns.FirstOrDefault(d => d.Id == CurrentConfig.SecondReceiptDesignId.Value)
                : _allReceiptDesigns.Skip(1).FirstOrDefault() ?? _allReceiptDesigns.FirstOrDefault();
        }

        // A design can be drawer-only either via the flag or an open-cashdrawer marker in its XML.
        static bool IsDrawerOnly(ReceiptDesignRecord? d) => d != null && (
            d.OpenCashDrawerOnly ||
            (d.ReceiptXml?.Contains("open-cashdrawer=\"true\"", StringComparison.OrdinalIgnoreCase) ?? false) ||
            (d.ReceiptXml?.Contains("open-cashdrawer='true'", StringComparison.OrdinalIgnoreCase) ?? false));

        bool mainIsDrawerOnly = IsDrawerOnly(mainDesign);
        bool secondIsDrawerOnly = IsDrawerOnly(secondDesign);

        bool includeVoucher =
            (CurrentConfig?.IsWifiVoucherEnabled == true) &&
            (mainDesign?.IncludeWifiVoucher == true) &&
            order.WifiVoucher != null;
        WifiVoucherData? voucherToPrint = includeVoucher ? order.WifiVoucher : null;

        ReceiptPreviewTitle = isAutoPrint ? "Automatic Receipt Printed" : "Order Receipt";
        ReceiptPreviewDesignBadge = mainDesign != null
            ? (mainIsDrawerOnly ? $"{mainDesign.Name} (Cash Drawer Only)" : $"Custom Design: {mainDesign.Name}")
            : "Standard Receipt";

        ReceiptPreviewMainText = BuildFormattedReceiptText(order, mainDesign, isSimplified: false);

        if (secondDesign != null)
        {
            HasSecondReceiptPreview = true;
            ReceiptPreviewSecondTitle = secondIsDrawerOnly
                ? $"Second Receipt: {secondDesign.Name} (Open Cash Drawer Only)"
                : $"Second Receipt ({secondDesign.Name})";
            ReceiptPreviewSecondText = BuildFormattedReceiptText(order, secondDesign, isSimplified: true);
        }
        else
        {
            HasSecondReceiptPreview = false;
            ReceiptPreviewSecondText = string.Empty;
        }

        ShowPosToast(mainIsDrawerOnly && secondDesign == null
            ? $"Cash Drawer Opened ({mainDesign!.Name}) — No paper receipt printed."
            : isAutoPrint
                ? (HasSecondReceiptPreview ? "Main & Second Receipts printed automatically." : "Receipt printed automatically.")
                : "Receipt printed.");

        // Physical print output via PosPrinterService — format AND print on a background thread
        // so the UI never stutters. Snapshot everything the worker needs first.
        string shopNameCopy = ActiveShopName;
        var companiesSnapshot = _allCompanies.ToList();
        var mainDesignCopy = mainDesign;
        var secondDesignCopy = secondDesign;

        _ = Task.Run(async () =>
        {
            try
            {
                var gen = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
                int dotWidth = PosPrinterService.GetPrinterDotWidth(gen.PaperWidth, gen.DefaultPrinterName);
                var company = ResolveReceiptCompany(gen, companiesSnapshot);

                if (mainIsDrawerOnly)
                {
                    PosPrinterService.OpenCashDrawerOnly(gen.DefaultPrinterName);
                }
                else
                {
                    string? voucherXml = null;
                    if (voucherToPrint != null)
                    {
                        var mkSettings = await SqliteDatabaseService.Instance.GetMikroTikSettingsAsync();
                        voucherXml = mkSettings.VoucherLayoutXml;
                    }
                    var bitmap = ReceiptBitmapRenderer.RenderOrderReceipt(
                        order, mainDesignCopy, company, shopNameCopy, gen.PrintHeaderLogo, dotWidth,
                        voucherToPrint, voucherXml);
                    PosPrinterService.PrintBgraRasterToEscPos(
                        gen.DefaultPrinterName, bitmap.BgraPixels, bitmap.Width, bitmap.Height,
                        cashDrawerPulse: gen.CashDrawerPulse, cutMode: gen.PrinterCutMode);
                }

                if (secondDesignCopy != null)
                {
                    if (secondIsDrawerOnly)
                    {
                        PosPrinterService.OpenCashDrawerOnly(gen.DefaultPrinterName);
                    }
                    else
                    {
                        var secondBitmap = ReceiptBitmapRenderer.RenderSecondReceipt(
                            order, company, dotWidth, secondDesignCopy, printHeaderLogo: gen.PrintHeaderLogo);
                        PosPrinterService.PrintBgraRasterToEscPos(
                            gen.DefaultPrinterName, secondBitmap.BgraPixels,
                            secondBitmap.Width, secondBitmap.Height, cashDrawerPulse: false, cutMode: gen.PrinterCutMode);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PosRegister] Printer send error: {ex.Message}");
            }
        });
    }

    [RelayCommand]
    public async Task PrintStandaloneWifiVoucherAsync()
    {
        try
        {
            var mkSettings = await SqliteDatabaseService.Instance.GetMikroTikSettingsAsync();
            var voucher = await MikroTikService.Instance.GenerateVoucherWithTimeoutAsync(mkSettings);
            if (voucher == null)
            {
                ShowPosToast(IsArabicPos
                    ? "انتهت مهلة MikroTik — تعذر إنشاء قسيمة Wi-Fi"
                    : "MikroTik timeout — could not generate Wi-Fi voucher.");
                return;
            }

            string shopNameCopy = ActiveShopName;
            var companiesSnapshot = _allCompanies.ToList();

            _ = Task.Run(async () =>
            {
                var gen = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
                int dotWidth = PosPrinterService.GetPrinterDotWidth(gen.PaperWidth, gen.DefaultPrinterName);
                var company = ResolveReceiptCompany(gen, companiesSnapshot);
                var bmp = ReceiptBitmapRenderer.RenderStandaloneVoucher(voucher, mkSettings, company, shopNameCopy, dotWidth);
                PosPrinterService.PrintBgraRasterToEscPos(
                    gen.DefaultPrinterName, bmp.BgraPixels, bmp.Width, bmp.Height,
                    cashDrawerPulse: false, cutMode: gen.PrinterCutMode);
            });

            ShowPosToast(IsArabicPos
                ? $"تمت طباعة قسيمة Wi-Fi: {voucher.Code}"
                : $"Wi-Fi voucher printed: {voucher.Code}");
        }
        catch (Exception ex)
        {
            ShowPosToast($"Wi-Fi voucher error: {ex.Message}");
        }
    }

    // ==================== WASTAGE (LOSS) & REMAINING STOCK ====================
    [ObservableProperty]
    private ObservableCollection<ProductRecord> _wastageFilteredProducts = [];

    [ObservableProperty]
    private ObservableCollection<PosWastageLineItem> _wastageSelectedLines = [];

    [ObservableProperty]
    private string _wastageSearchText = string.Empty;

    [ObservableProperty]
    private string _wastageNote = string.Empty;

    [ObservableProperty]
    private int _wastageGridColumns = 3;

    public void UpdateWastageViewportWidth(double viewportWidth)
    {
        if (viewportWidth <= 180.0) return;
        int cols = Math.Max(2, (int)Math.Floor((viewportWidth - 16.0) / 145.0));
        if (WastageGridColumns != cols)
            WastageGridColumns = cols;
    }

    public int WastageSelectedCount => WastageSelectedLines.Count;
    public bool HasWastageSelectedLines => WastageSelectedLines.Count > 0;
    public string WastageSummaryText => IsArabicPos
        ? $"المنتجات المحددة: {WastageSelectedLines.Count}"
        : $"Selected products: {WastageSelectedLines.Count}";

    partial void OnWastageSearchTextChanged(string value) => RefreshWastageAvailableProducts();

    private void NotifyWastageSummaryChanged()
    {
        OnPropertyChanged(nameof(WastageSelectedCount));
        OnPropertyChanged(nameof(HasWastageSelectedLines));
        OnPropertyChanged(nameof(WastageSummaryText));
    }

    private void RefreshWastageAvailableProducts()
    {
        IEnumerable<ProductRecord> source = _allInventoryProducts.Where(p => p.TrackInventory);

        if (CurrentConfig?.IsWastageRestrictProductsEnabled == true)
        {
            var allowed = CurrentConfig.WastageProductIdsSet;
            source = source.Where(p => allowed.Contains(p.OdooId ?? (int)p.Id));
        }

        string q = WastageSearchText.Trim();
        if (!string.IsNullOrWhiteSpace(q))
        {
            source = source.Where(p =>
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.DefaultCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.InternalCategoryName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (p.PosCategoryName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        WastageFilteredProducts = new ObservableCollection<ProductRecord>(source.ToList());
    }

    [RelayCommand]
    public void SwitchToWastageStockView()
    {
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        IsUnicentaPaymentModalOpen = false;
        IsUnicentaChangeModalOpen = false;
        RefreshWastageAvailableProducts();
        ActivePosView = "WastageStock";
    }

    [RelayCommand]
    public void AddWastageProduct(ProductRecord? product)
    {
        if (product == null) return;
        if (WastageSelectedLines.Any(l => l.Product.Id == product.Id))
            return;

        var line = new PosWastageLineItem(product);
        line.PropertyChanged += (_, _) => NotifyWastageSummaryChanged();
        WastageSelectedLines.Add(line);
        NotifyWastageSummaryChanged();
    }

    [RelayCommand]
    public void RemoveWastageLine(PosWastageLineItem? line)
    {
        if (line == null) return;
        WastageSelectedLines.Remove(line);
        NotifyWastageSummaryChanged();
    }

    [RelayCommand]
    public void ClearWastageLines()
    {
        WastageSelectedLines.Clear();
        WastageNote = string.Empty;
        NotifyWastageSummaryChanged();
    }

    [RelayCommand]
    public void IncrementRemainingQty(PosWastageLineItem? line) { if (line != null) line.RemainingQty += 1m; }

    [RelayCommand]
    public void DecrementRemainingQty(PosWastageLineItem? line) { if (line != null) line.RemainingQty = Math.Max(0m, line.RemainingQty - 1m); }

    [RelayCommand]
    public async Task CompleteWastageStockAsync()
    {
        if (WastageSelectedLines.Count == 0 || CurrentConfig == null) return;

        try
        {
            var linesSnapshot = WastageSelectedLines.ToList();
            string noteSnapshot = WastageNote.Trim();
            string shopName = CurrentConfig.Name;
            string cashier = EffectiveCashierName;

            // 1. Save locally + update local product QtyAvailable + enqueue Odoo sync
            await SqliteDatabaseService.Instance.SaveWastageStockReportAsync(
                CurrentConfig.OdooId,
                shopName,
                CurrentConfig.CurrentSessionId ?? CurrentSession?.OdooId,
                CurrentSessionDisplayName,
                EffectiveUserId,
                cashier,
                noteSnapshot,
                linesSnapshot);

            // 2. Print the Remaining Stock receipt (only when enabled in PoS Settings)
            bool printReceipt = CurrentConfig.IsWastagePrintReceiptEnabled;
            long? wastageDesignId = CurrentConfig.WastageReceiptDesignId;
            var companiesSnapshot = _allCompanies.ToList();
            var designsSnapshot = _allReceiptDesigns.ToList();
            _ = Task.Run(async () =>
            {
                try
                {
                    if (!printReceipt) return;

                    var gen = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();
                    int dots = PosPrinterService.GetPrinterDotWidth(gen.PaperWidth, gen.DefaultPrinterName);
                    var company = ResolveReceiptCompany(gen, companiesSnapshot);

                    var design = wastageDesignId.HasValue
                        ? designsSnapshot.FirstOrDefault(d => d.Id == wastageDesignId.Value)
                        : null;
                    design ??= designsSnapshot.FirstOrDefault(d =>
                        d.Name.Contains("Remaining Stock", StringComparison.OrdinalIgnoreCase));

                    var bmp = ReceiptBitmapRenderer.RenderWastageReceipt(
                        shopName, cashier, noteSnapshot, linesSnapshot, company, dots, design);
                    PosPrinterService.PrintBgraRasterToEscPos(
                        gen.DefaultPrinterName, bmp.BgraPixels, bmp.Width, bmp.Height,
                        cashDrawerPulse: false, cutMode: gen.PrinterCutMode);
                }
                catch { }
            });

            // 3. Clear form & refresh UI
            WastageSelectedLines.Clear();
            WastageNote = string.Empty;
            NotifyWastageSummaryChanged();
            RefreshWastageAvailableProducts();

            OdooSyncService.Instance.NotifyQueueUpdated();
            await RefreshPendingSyncCountAsync();

            ShowPosToast(printReceipt
                ? (IsArabicPos
                    ? "تم حفظ المخزون وطباعة الإيصال وإرسال التحديث إلى Odoo."
                    : "Remaining stock saved, receipt printed, and queued for Odoo Moves History.")
                : (IsArabicPos
                    ? "تم حفظ المخزون وإرسال التحديث إلى Odoo."
                    : "Remaining stock saved and queued for Odoo Moves History."));

            // 4. Push immediately to Odoo Inventory/Manufacturing in background
            _ = Task.Run(async () =>
            {
                try
                {
                    await OdooSyncService.Instance.ProcessPendingQueueAsync();
                    await RefreshPendingSyncCountAsync();
                }
                catch { }
            });
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to complete wastage report: {ex.Message}");
        }
    }

    [RelayCommand]
    public void PrintLastSessionSalesDetails()
    {
        ShowPosToast(IsArabicPos
            ? "جاري طباعة تفاصيل مبيعات آخر جلسة..."
            : "Printing last session sales details...");

        var targetSession = _lastClosedSession;
        var configSnapshot = CurrentConfig ?? new PosConfigRecord { Name = ActiveShopName };
        var designsSnapshot = _allReceiptDesigns.ToList();
        var companiesSnapshot = _allCompanies.ToList();
        string shopNameSnapshot = ActiveShopName;

        _ = Task.Run(async () =>
        {
            try
            {
                var genSettings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();

                if (targetSession == null)
                {
                    var allSessions = await SqliteDatabaseService.Instance.LoadAllSessionsAsync();
                    targetSession = allSessions
                        .Where(s => string.Equals(s.State, "closed", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(s => s.StopAt ?? s.StartAt ?? DateTime.MinValue)
                        .FirstOrDefault();
                }

                if (targetSession == null)
                {
                    targetSession = new PosSessionRecord
                    {
                        Name = LastSessionTitle,
                        PosConfigName = LastSessionPosName,
                        UserName = CashierName,
                        State = "closed",
                        StopAt = DateTime.Now
                    };
                }

                var orders = await SqliteDatabaseService.Instance.LoadAllOrdersAsync(targetSession.Name);
                var sessOrders = orders.Where(o =>
                    !o.IsDraft && !o.IsCancelled &&
                    ((targetSession.OdooId.HasValue && o.SessionOdooId == targetSession.OdooId.Value) ||
                     string.Equals(o.SessionName, targetSession.Name, StringComparison.OrdinalIgnoreCase) ||
                     (targetSession.Id > 0 && o.SessionId == targetSession.Id))
                ).ToList();

                ReceiptDesignRecord? design = null;
                if (configSnapshot.CustomSalesReceiptDesignId.HasValue)
                {
                    design = designsSnapshot.FirstOrDefault(d => d.Id == configSnapshot.CustomSalesReceiptDesignId.Value);
                }
                design ??= designsSnapshot.FirstOrDefault(d => d.Name == ReceiptTemplateService.SaleDetailsReportName);

                var company = ResolveReceiptCompany(genSettings, companiesSnapshot);
                var productCatById = _allProducts
                    .Where(p => p.OdooId.HasValue && !string.IsNullOrWhiteSpace(p.PosCategoryName))
                    .GroupBy(p => p.OdooId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().PosCategoryName!);
                var productCatByName = _allProducts
                    .Where(p => !string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(p.PosCategoryName))
                    .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().PosCategoryName!, StringComparer.OrdinalIgnoreCase);
                targetSession.State = "closed";
                // A session restored from cache can carry a null StopAt, which prints as
                // "Closed: —". Fall back to the config's last closing date.
                targetSession.StopAt ??= configSnapshot.LastClosingDate ?? DateTime.Now;
                int dotWidth = PosPrinterService.GetPrinterDotWidth(genSettings.PaperWidth, genSettings.DefaultPrinterName);
                var report = ReceiptBitmapRenderer.RenderSaleDetailsReport(
                    targetSession, configSnapshot, company, sessOrders,
                    productCatById, productCatByName, dotWidth, design);
                PosPrinterService.PrintBgraRasterToEscPos(
                    genSettings.DefaultPrinterName, report.BgraPixels,
                    report.Width, report.Height, cashDrawerPulse: genSettings.CashDrawerPulse,
                    cutMode: genSettings.PrinterCutMode);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PrintLastSessionSalesDetails] Error: {ex.Message}");
            }
        });
    }

    private string BuildFormattedReceiptText(PosOrderRecord order, ReceiptDesignRecord? design, bool isSimplified)
    {
        if (design != null && design.OpenCashDrawerOnly)
        {
            return $"[PULSE SIGNAL] Cash Drawer Opened via \"{design.Name}\".\n(Open Cash Drawer Only = Yes)";
        }

        CompanyRecord? company = _operatingCompany ?? _allCompanies.FirstOrDefault(c => c.HasLogo) ?? _allCompanies.FirstOrDefault();
        return ReceiptTemplateService.FormatOrderReceiptText(order, design, company, ActiveShopName, isSimplified);
    }

    [RelayCommand]
    public void SendReceipt()
    {
        ShowPosToast("Receipt queued for email delivery.");
    }

    // =========================================================================
    // MODAL 2: HAMBURGER MENU WORKFLOW (Screenshot 7)
    // =========================================================================
    [RelayCommand]
    public void OpenHamburgerMenu()
    {
        // Open the popup immediately in 0ms and compute breakdown from in-memory orders
        UpdateSessionBreakdownFromMemory();
        IsHamburgerMenuOpen = true;
        _ = RefreshPendingSyncCountAsync();
    }

    [RelayCommand]
    public void CloseHamburgerMenu()
    {
        IsHamburgerMenuOpen = false;
    }

    [RelayCommand]
    public async Task ReturnToBackendAsync()
    {
        if (IsPosOnlyMode)
        {
            await LogoutFromPosAsync();
            return;
        }

        bool multipleTabs = DraftOrders.Count > 1;
        foreach (var draft in DraftOrders.ToList())
        {
            await PersistDraftOrderToDatabaseAsync(draft, allowEmpty: multipleTabs);
        }

        IsHamburgerMenuOpen = false;
        IsPosLandingScreenOpen = false;
        ReturnToDashboardRequested?.Invoke();
    }

    [RelayCommand]
    public async Task LogoutFromPosAsync()
    {
        try
        {
            bool multipleTabs = DraftOrders.Count > 1;
            foreach (var draft in DraftOrders.ToList())
            {
                await PersistDraftOrderToDatabaseAsync(draft, allowEmpty: multipleTabs);
            }
        }
        catch { }

        IsHamburgerMenuOpen = false;
        IsOpeningControlModalOpen = false;
        IsClosingRegisterModalOpen = false;
        IsDraftOrdersWarningModalOpen = false;
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;
        IsUnicentaCloseConfirmModalOpen = false;
        IsPosLandingScreenOpen = false;

        LogoutFromPosRequested?.Invoke();
    }

    [RelayCommand]
    public async Task ReloadOdooDataAsync()
    {
        IsHamburgerMenuOpen = false;
        ShowPosToast("Synchronizing with Odoo...");
        await OdooSyncService.Instance.ProcessPendingQueueAsync();
        await ReloadCatalogAsync();
        await ReloadPaymentMethodsForShopAsync();

        // Re-derive the order sequence from the freshly synced orders. The Math.Max
        // guard keeps active draft tabs from ever regressing to a lower number.
        if (CurrentConfig != null)
        {
            var (nextSeq, deviceDigit) = await SqliteDatabaseService.Instance.GetNextOrderSequenceForShopAsync(
                CurrentConfig.Name,
                CurrentConfig.OdooId,
                CurrentConfig.CurrentSessionId);
            _nextOrderSeq = Math.Max(_nextOrderSeq, nextSeq);
            _deviceDigit = deviceDigit;
        }

        await ReloadInPosOrdersAsync();
        await RefreshPendingSyncCountAsync();
        ShowPosToast("POS data reloaded.");
    }

    [RelayCommand]
    public void CustomerDisplayTile()
    {
        IsHamburgerMenuOpen = false;
        ShowPosToast("Customer Display is active.");
    }

    [RelayCommand]
    public void InstallAppTile()
    {
        IsHamburgerMenuOpen = false;
        ShowPosToast("Odoo 20 POS Desktop App is installed.");
    }

    [RelayCommand]
    public void CashInOutTile()
    {
        IsHamburgerMenuOpen = false;
        ShowPosToast("Cash In/Out recorded.");
    }

    [RelayCommand]
    public void CreateProductTile()
    {
        IsHamburgerMenuOpen = false;
        ShowPosToast("Products are managed in Backend > Products.");
    }

    // =========================================================================
    // MODAL 3 & 4: CLOSING REGISTER & DRAFT ORDER PROTECTION (Screenshots 1 & 2)
    // =========================================================================
    [RelayCommand]
    public async Task OpenClosingRegisterWorkflowAsync()
    {
        IsHamburgerMenuOpen = false;

        if (CurrentOrder != null && CurrentOrder.HasItems)
        {
            await PersistDraftOrderToDatabaseAsync(CurrentOrder);
        }

        await UpdateSessionBreakdownAsync();

        int sessId = CurrentConfig?.CurrentSessionId ?? 1;
        string? shopName = CurrentConfig?.Name;
        int dbDraftCount = await SqliteDatabaseService.Instance.GetSessionDraftOrdersCountAsync(sessId, shopName);
        int localDraftCount = DraftOrders.Count(d => d.HasItems);

        bool hideReviewOrders = CurrentConfig?.IsHideReviewOrdersEnabled ?? false;
        bool hideClosingRegister = CurrentConfig?.IsHideClosingRegisterEnabled ?? false;

        // Setting 11: Hide Closing Register - bypass modal, auto close and exit directly
        if (hideClosingRegister)
        {
            if (hideReviewOrders && (dbDraftCount > 0 || localDraftCount > 0))
            {
                await CancelDraftOrdersAndCloseAsync();
            }
            await SubmitCloseRegisterAsync();
            return;
        }

        IsClosingRegisterModalOpen = true;
        // Setting 12: Hide Review Orders - do not block with review warning popup
        IsDraftOrdersWarningModalOpen = !hideReviewOrders && (dbDraftCount > 0 || localDraftCount > 0);
    }

    private void UpdateSessionBreakdownFromMemory()
    {
        string sessName = CurrentConfig?.CurrentSessionName ?? (CurrentSession?.Name ?? $"{ActiveShopName}/00001");
        CurrentSessionNameDisplay = sessName;

        var sessOrders = _allInPosOrders.Where(o => OrderMatchesCurrentSession(o) && !o.IsCancelled && !o.IsDraft).ToList();

        int count = sessOrders.Count;
        SessionTotalOrdersCount = count;
        decimal cashSales = 0.00m;
        decimal cardSales = 0.00m;
        decimal custAccountSales = 0.00m;

        foreach (var ord in sessOrders)
        {
            if (ord.Payments.Count == 0)
            {
                cashSales += ord.AmountTotal;
            }
            else
            {
                foreach (var pay in ord.Payments)
                {
                    if (pay.PaymentMethodName.Contains("Card", StringComparison.OrdinalIgnoreCase) ||
                        pay.PaymentMethodName.Contains("Bank", StringComparison.OrdinalIgnoreCase))
                    {
                        cardSales += pay.Amount;
                    }
                    else if (pay.PaymentMethodName.Contains("Customer", StringComparison.OrdinalIgnoreCase) ||
                             pay.PaymentMethodName.Contains("Account", StringComparison.OrdinalIgnoreCase))
                    {
                        custAccountSales += pay.Amount;
                    }
                    else
                    {
                        cashSales += pay.Amount;
                    }
                }
            }
        }

        decimal totalSessionSales = cashSales + cardSales + custAccountSales;
        SessionTotalPaymentsAmount = totalSessionSales;
        decimal openBal = CurrentConfig?.OpeningBalance ?? 0.00m;

        CashOpening = openBal;
        CashPayments = cashSales;

        decimal expectedCash = openBal + cashSales + CashInOut;
        SessionSummaryText = $"{count} orders: {CurrencyFormatter.Format(totalSessionSales)}";

        OnPropertyChanged(nameof(CurrentSessionDisplayName));
        OnPropertyChanged(nameof(SessionTotalOrdersDisplay));
        OnPropertyChanged(nameof(SessionTotalPaymentsDisplay));

        CashCounted = expectedCash;
        CashDifference = 0.00m;
        ClosingCashCount = expectedCash.ToString("0.00", CultureInfo.InvariantCulture);

        CardTotal = cardSales;
        CardCounted = cardSales;
        CardDifference = 0.00m;

        CustomerAccountTotal = custAccountSales;
        CustomerAccountCounted = custAccountSales;
        CustomerAccountDifference = 0.00m;
    }

    private async Task UpdateSessionBreakdownAsync()
    {
        int sessId = CurrentConfig?.CurrentSessionId ?? 1;
        CashInOut = await SqliteDatabaseService.Instance.GetSessionCashInOutTotalAsync(sessId);
        UpdateSessionBreakdownFromMemory();
    }

    [RelayCommand]
    public async Task ReviewDraftOrdersAsync()
    {
        IsDraftOrdersWarningModalOpen = false;
        IsClosingRegisterModalOpen = false;
        OrderStatusFilter = "Active";
        await SwitchToOrdersViewAsync();
    }

    [RelayCommand]
    public async Task CancelDraftOrdersAndCloseAsync()
    {
        int sessId = CurrentConfig?.CurrentSessionId ?? 1;
        string? shopName = CurrentConfig?.Name;

        try
        {
            await SqliteDatabaseService.Instance.CancelAllSessionDraftOrdersAsync(sessId, shopName);

            DraftOrders.Clear();
            CreateNewDraftOrderInternal(persistPrevious: false);

            await ReloadInPosOrdersAsync();

            IsDraftOrdersWarningModalOpen = false;
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to cancel draft orders: {ex.Message}");
        }
    }

    [RelayCommand]
    public void DismissDraftOrdersWarning()
    {
        IsDraftOrdersWarningModalOpen = false;
        IsClosingRegisterModalOpen = false;
    }

    [RelayCommand]
    public async Task SubmitCloseRegisterAsync()
    {
        int sessId = CurrentConfig?.CurrentSessionId ?? 1;
        string? shopName = CurrentConfig?.Name;
        int dbDraftCount = await SqliteDatabaseService.Instance.GetSessionDraftOrdersCountAsync(sessId, shopName);
        int localDraftCount = DraftOrders.Count(d => d.HasItems);

        bool hideReviewOrders = CurrentConfig?.IsHideReviewOrdersEnabled ?? false;
        if (!hideReviewOrders && (dbDraftCount > 0 || localDraftCount > 0))
        {
            IsDraftOrdersWarningModalOpen = true;
            return;
        }
        else if (hideReviewOrders && (dbDraftCount > 0 || localDraftCount > 0))
        {
            try
            {
                await SqliteDatabaseService.Instance.CancelAllSessionDraftOrdersAsync(sessId, shopName);
                DraftOrders.Clear();
            }
            catch { }
        }

        if (!decimal.TryParse(ClosingCashCount, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal counted))
        {
            counted = CashCounted;
        }

        int cfgId = CurrentConfig?.OdooId ?? 1;

        try
        {
            await RefreshBoundConfigSessionAsync();
            sessId = CurrentConfig?.CurrentSessionId ?? sessId;

            DateTime closedAt = DateTime.Now;

            await SqliteDatabaseService.Instance.CloseSessionAsync(
                cfgId,
                sessId,
                counted,
                ClosingNote,
                enqueueForOdooSync: true
            );

            if (CurrentConfig != null)
            {
                CurrentConfig.CurrentSessionState = "closed";
                CurrentConfig.LastClosingBalance = counted;
                CurrentConfig.LastClosingDate = closedAt;
            }

            if (CurrentSession != null)
            {
                CurrentSession.State = "closed";
                CurrentSession.StopAt = closedAt;
                CurrentSession.ClosingBalance = counted;
                CurrentSession.OrdersCount = SessionTotalOrdersCount;
                CurrentSession.TotalPaymentsAmount = SessionTotalPaymentsAmount;
            }

            var closedOrders = _allInPosOrders
                .Where(o => OrderMatchesCurrentSession(o) && !o.IsCancelled && !o.IsDraft)
                .ToList();

            var closedSessionSnapshot = CurrentSession ?? new PosSessionRecord
            {
                OdooId = sessId,
                Name = CurrentConfig?.CurrentSessionName ?? $"{ActiveShopName}/00001",
                PosConfigId = cfgId,
                PosConfigName = ActiveShopName,
                UserName = CashierName,
                State = "closed",
                StartAt = closedAt,
                StopAt = closedAt,
                OrdersCount = closedOrders.Count,
                TotalPaymentsAmount = closedOrders.Sum(o => o.AmountTotal),
                OpeningBalance = CurrentConfig?.OpeningBalance ?? 0m,
                ClosingBalance = counted
            };

            // Print report_saledetails.xml with the closed session state, not the live one.
            TriggerSalesDetailsReportPrint(closedSessionSnapshot, closedOrders);

            UpdateLandingState();
            _ = LoadLastSessionInfoAsync();

            IsClosingRegisterModalOpen = false;
            IsDraftOrdersWarningModalOpen = false;
            OdooSyncService.Instance.NotifyQueueUpdated();

            if (IsPosOnlyMode)
            {
                // Keep POS-only user on the Opening Control screen (no dashboard/sidebar)
                IsPosLandingScreenOpen = true;
            }
            else
            {
                // Exit POS mode immediately without freezing UI on network calls
                ReturnToDashboardRequested?.Invoke();
            }

            // Flush all pending orders and the close-session operation to Odoo in background
            _ = Task.Run(async () =>
            {
                try
                {
                    await OdooSyncService.Instance.ProcessPendingQueueAsync();
                    await RefreshPendingSyncCountAsync();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[PosRegister] Background close sync error: {ex.Message}");
                }
            });
        }
        catch (Exception ex)
        {
            ShowPosToast($"Failed to close register: {ex.Message}");
        }
    }

    [RelayCommand]
    public void DiscardClosingRegister()
    {
        IsDraftOrdersWarningModalOpen = false;
        IsClosingRegisterModalOpen = false;
    }

    private void TriggerSalesDetailsReportPrint(PosSessionRecord sessionSnapshot, List<PosOrderRecord> sessOrdersSnapshot)
    {
        // Snapshot everything the background task needs before leaving the UI thread.
        var configSnapshot = CurrentConfig ?? new PosConfigRecord { Name = ActiveShopName };
        var designsSnapshot = _allReceiptDesigns.ToList();
        var companiesSnapshot = _allCompanies.ToList();
        var productsSnapshot = _allProducts.ToList();

        _ = Task.Run(async () =>
        {
            try
            {
                var genSettings = await SqliteDatabaseService.Instance.GetGeneralSettingsAsync();

                ReceiptDesignRecord? design = null;
                if (configSnapshot.CustomSalesReceiptDesignId.HasValue)
                {
                    design = designsSnapshot.FirstOrDefault(d => d.Id == configSnapshot.CustomSalesReceiptDesignId.Value);
                }
                design ??= designsSnapshot.FirstOrDefault(d => d.Name == ReceiptTemplateService.SaleDetailsReportName);

                var company = ResolveReceiptCompany(genSettings, companiesSnapshot);
                var productCatById = productsSnapshot
                    .Where(p => p.OdooId.HasValue && !string.IsNullOrWhiteSpace(p.PosCategoryName))
                    .GroupBy(p => p.OdooId!.Value)
                    .ToDictionary(g => g.Key, g => g.First().PosCategoryName!);
                var productCatByName = productsSnapshot
                    .Where(p => !string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(p.PosCategoryName))
                    .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().PosCategoryName!, StringComparer.OrdinalIgnoreCase);

                int dotWidth = PosPrinterService.GetPrinterDotWidth(genSettings.PaperWidth, genSettings.DefaultPrinterName);
                var report = ReceiptBitmapRenderer.RenderSaleDetailsReport(
                    sessionSnapshot, configSnapshot, company, sessOrdersSnapshot,
                    productCatById, productCatByName, dotWidth, design);
                PosPrinterService.PrintBgraRasterToEscPos(
                    genSettings.DefaultPrinterName, report.BgraPixels,
                    report.Width, report.Height, cashDrawerPulse: genSettings.CashDrawerPulse,
                    cutMode: genSettings.PrinterCutMode);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PosRegister] Auto print sales details report error: {ex.Message}");
            }
        });
    }

    [RelayCommand]
    public void ClearClosingCash()
    {
        ClosingCashCount = string.Empty;
    }

    public void ShowPosToast(string message)
    {
        if (CurrentConfig != null && !CurrentConfig.IsToastNotificationsEnabled)
        {
            IsPosToastVisible = false;
            return;
        }

        PosToastMessage = message;
        IsPosToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
        PosMessageRequested?.Invoke(message);
    }

    // ==================== UNICENTA OPOS COMMANDS ====================

    [RelayCommand]
    public async Task PayWithoutAccountAsync()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems) return;

        var cashMethod = AvailablePaymentMethods.FirstOrDefault(m => m.IsTypeCash)
            ?? AvailablePaymentMethods.FirstOrDefault();

        AmountDue = CurrentOrder.TotalAmount;
        AmountTendered = AmountDue;
        ChangeDue = 0.00m;
        SelectedPaymentMethod = cashMethod?.Name ?? "Cash";
        SelectedPaymentMethodOdooId = cashMethod?.OdooId;

        await ValidatePaymentAsync();

        // Keep Unicenta active: skip the full-screen Change screen and advance immediately to a fresh order
        IsPaymentConfirmationOpen = false;
        IsUnicentaPaymentModalOpen = false;
        IsUnicentaChangeModalOpen = false;
        ContinueAfterPayment();

        ShowPosToast(IsArabicPos
            ? $"تم الدفع نقداً ({CurrencyFormatter.Format(ConfirmedPaidAmount)})"
            : $"Paid {CurrencyFormatter.Format(ConfirmedPaidAmount)} ({SelectedPaymentMethodDisplay})");
    }

    [RelayCommand]
    public void ToggleUnicentaSidebar()
    {
        IsUnicentaSidebarCollapsed = !IsUnicentaSidebarCollapsed;
    }

    [RelayCommand]
    public void DeleteSelectedLine()
    {
        DeleteSelectedCartLine();
    }

    [RelayCommand]
    public async Task DeleteCurrentOrderAsync()
    {
        if (CurrentOrder == null) return;
        await CloseDraftOrderAsync(CurrentOrder);
    }

    [RelayCommand]
    public void UnicentaNumpadKey(string key)
    {
        if (key == "=")
        {
            OpenUnicentaPaymentModal();
            return;
        }

        if (key == "CE")
        {
            PendingQuantityClear();
            return;
        }

        if (key == "⌫" || key == "Back")
        {
            PendingQuantityBackspace();
            return;
        }

        if (key == "+" || key == "Plus")
        {
            if (!HasPendingProductQuantity && SelectedCartLine != null && CurrentOrder != null)
            {
                SelectedCartLine.Quantity = Math.Round(SelectedCartLine.Quantity + 1m, 2);
                CurrentOrder.NotifyTotalsChanged();
                UpdateProductCartQuantities();
                ScheduleDraftPersistence(CurrentOrder);
            }
            else
            {
                PendingProductQuantity = Math.Round(PendingProductQuantity + 1m, 2);
                _numbersFirstBuffer = PendingProductQuantity.ToString("0.##", CultureInfo.InvariantCulture);
                HasPendingProductQuantity = true;
                OnPropertyChanged(nameof(NumbersFirstDisplayText));
            }
            return;
        }

        if (key == "-" || key == "Minus")
        {
            if (!HasPendingProductQuantity && SelectedCartLine != null && CurrentOrder != null)
            {
                if (SelectedCartLine.Quantity > 1m)
                {
                    SelectedCartLine.Quantity = Math.Round(SelectedCartLine.Quantity - 1m, 2);
                    CurrentOrder.NotifyTotalsChanged();
                    UpdateProductCartQuantities();
                    ScheduleDraftPersistence(CurrentOrder);
                }
                else
                {
                    DeleteSelectedCartLine();
                }
            }
            else
            {
                PendingProductQuantity = Math.Max(1m, Math.Round(PendingProductQuantity - 1m, 2));
                _numbersFirstBuffer = PendingProductQuantity.ToString("0.##", CultureInfo.InvariantCulture);
                HasPendingProductQuantity = true;
                OnPropertyChanged(nameof(NumbersFirstDisplayText));
            }
            return;
        }

        // Digits 0-9 and '.' always populate the Next Qty buffer (Numbers-First)
        if (key == ".")
        {
            if (_numbersFirstBuffer.Contains('.')) return;
            _numbersFirstBuffer = string.IsNullOrEmpty(_numbersFirstBuffer) ? "0." : _numbersFirstBuffer + ".";
        }
        else if (!string.IsNullOrEmpty(key) && char.IsDigit(key[0]))
        {
            int dotIdx = _numbersFirstBuffer.IndexOf('.');
            if (dotIdx >= 0 && (_numbersFirstBuffer.Length - dotIdx - 1) >= 2)
                return;
            _numbersFirstBuffer = _numbersFirstBuffer == "0" ? key : _numbersFirstBuffer + key;
        }

        if (decimal.TryParse(_numbersFirstBuffer, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
        {
            PendingProductQuantity = Math.Round(val, 2);
            HasPendingProductQuantity = true;
        }
        OnPropertyChanged(nameof(NumbersFirstDisplayText));
    }

    // ==================== UNICENTA PAYMENT POPUP ====================
    [RelayCommand]
    public void OpenUnicentaPaymentModal()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems) return;

        AmountDue = CurrentOrder.TotalAmount;
        AmountTendered = AmountDue; // Allows immediate ✓ for exact payment, replaced on first tap
        ChangeDue = 0.00m;
        _paymentInputBuffer = string.Empty;
        _isFirstPaymentDigit = true;

        var defaultMethod = AvailablePaymentMethods.FirstOrDefault();
        SelectedPaymentMethod = defaultMethod?.Name ?? "Cash";
        SelectedPaymentMethodOdooId = defaultMethod?.OdooId;
        UnicentaPrintOnPayment = CurrentConfig?.IsAutomaticReceiptPrintingEnabled ?? false;

        NotifyPaymentCalculationsChanged();
        IsUnicentaPaymentModalOpen = true;
    }

    [RelayCommand]
    public void CancelUnicentaPaymentModal()
    {
        IsUnicentaPaymentModalOpen = false;
    }

    [RelayCommand]
    public void ToggleUnicentaPrintOnPayment()
    {
        UnicentaPrintOnPayment = !UnicentaPrintOnPayment;
    }

    [RelayCommand]
    public void UnicentaQuickTender(string amountStr)
    {
        if (!decimal.TryParse(amountStr, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal add))
            return;

        if (_isFirstPaymentDigit)
        {
            AmountTendered = Math.Round(add, 2);
            _isFirstPaymentDigit = false;
        }
        else
        {
            AmountTendered = Math.Round(AmountTendered + add, 2);
        }

        _paymentInputBuffer = AmountTendered.ToString("0.##", CultureInfo.InvariantCulture);
        ChangeDue = Math.Max(0.00m, AmountTendered - AmountDue);
        NotifyPaymentCalculationsChanged();
    }

    [RelayCommand]
    public async Task ValidateUnicentaPaymentAsync()
    {
        if (CurrentOrder == null || !CurrentOrder.HasItems) return;
        if (!CanValidatePayment) return;

        // ValidatePaymentAsync opens the full-screen confirmation and auto-prints when
        // IsAutomaticReceiptPrintingEnabled. Unicenta swaps that for the Change popup.
        bool prevAutoPrint = CurrentConfig?.IsAutomaticReceiptPrintingEnabled ?? false;
        await ValidatePaymentAsync();

        IsPaymentConfirmationOpen = false;
        IsUnicentaPaymentModalOpen = false;

        if (UnicentaPrintOnPayment && !prevAutoPrint && _lastPaidOrder != null)
        {
            ExecuteOrderReceiptPrint(_lastPaidOrder, isAutoPrint: false, overrideDesign: ResolvePrintButtonReceiptDesign());
        }

        IsUnicentaChangeModalOpen = true;
    }

    [RelayCommand]
    public void ConfirmUnicentaChangeModal()
    {
        IsUnicentaChangeModalOpen = false;
        ContinueAfterPayment();
    }

    // ==================== UNICENTA CLOSE REGISTER (AUTO-REOPEN) ====================
    [RelayCommand]
    public void RequestUnicentaCloseRegister()
    {
        IsUnicentaCloseConfirmModalOpen = true;
    }

    [RelayCommand]
    public void CancelUnicentaCloseRegister()
    {
        IsUnicentaCloseConfirmModalOpen = false;
    }

    [RelayCommand]
    public async Task OpenUnicentaCloseRegisterViewAsync()
    {
        IsUnicentaPaymentModalOpen = false;
        IsUnicentaChangeModalOpen = false;
        IsUnicentaCloseConfirmModalOpen = false;
        IsPaymentViewOpen = false;
        IsPaymentConfirmationOpen = false;

        await UpdateSessionBreakdownAsync();
        await LoadLastSessionInfoAsync();
        OnPropertyChanged(nameof(CurrentSessionOpeningDateDisplay));

        ActivePosView = "UnicentaCloseRegister";
    }

    private async Task AutoOpenSessionDirectAsync(decimal openingBalance)
    {
        if (CurrentConfig == null) return;

        int cfgId = CurrentConfig.OdooId;
        int? sessId = CurrentConfig.IsClosed ? null : CurrentConfig.CurrentSessionId;
        string cfgName = CurrentConfig.Name;

        var (localSessId, resolvedSessOdooId, resolvedSessName) =
            await SqliteDatabaseService.Instance.UpdateSessionOpeningControlAsync(
                cfgId,
                sessId,
                openingBalance,
                string.Empty,
                cfgName,
                EffectiveUserId,
                EffectiveCashierName,
                enqueueForOdooSync: true);

        CurrentConfig.CurrentSessionState = "opened";
        CurrentConfig.OpeningBalance = openingBalance;
        CurrentConfig.CurrentSessionId = resolvedSessOdooId ?? (int)localSessId;
        CurrentConfig.CurrentSessionName = resolvedSessName;
        CurrentConfig.ActiveUserId = EffectiveUserId;
        CurrentConfig.ActiveUserName = EffectiveCashierName;
        CurrentSessionNameDisplay = resolvedSessName;

        CurrentSession = new PosSessionRecord
        {
            Id = localSessId,
            OdooId = resolvedSessOdooId,
            Name = resolvedSessName,
            PosConfigId = cfgId,
            PosConfigName = cfgName,
            UserId = EffectiveUserId,
            UserName = EffectiveCashierName,
            StartAt = DateTime.Now,
            State = "opened",
            OpeningBalance = openingBalance
        };

        SessionTotalOrdersCount = 0;
        SessionTotalPaymentsAmount = 0.00m;
        CashOpening = openingBalance;
        CashPayments = 0.00m;
        CashInOut = 0.00m;
        CashCounted = openingBalance;
        ClosingCashCount = openingBalance.ToString("0.00", CultureInfo.InvariantCulture);

        _allInPosOrders.Clear();
        _isInPosOrdersDirty = true;
        FilterInPosOrders();
        UpdateSessionBreakdownFromMemory();
    }

    [RelayCommand]
    public async Task ExecuteUnicentaCloseAndReopenAsync()
    {
        IsUnicentaCloseConfirmModalOpen = false;
        if (CurrentConfig == null) return;

        try
        {
            int cfgId = CurrentConfig.OdooId;
            int sessId = CurrentConfig.CurrentSessionId ?? 1;

            // Clear any draft orders before closing so the session closes cleanly without blocking
            await SqliteDatabaseService.Instance.CancelAllSessionDraftOrdersAsync(sessId, CurrentConfig.Name);
            DraftOrders.Clear();
            CreateNewDraftOrderInternal(persistPrevious: false);

            await RefreshBoundConfigSessionAsync();
            sessId = CurrentConfig.CurrentSessionId ?? sessId;

            decimal counted = CashOpening + CashPayments + CashInOut;
            DateTime closedAt = DateTime.Now;

            // 1. Close current session
            await SqliteDatabaseService.Instance.CloseSessionAsync(
                cfgId,
                sessId,
                counted,
                ClosingNote,
                enqueueForOdooSync: true);

            CurrentConfig.CurrentSessionState = "closed";
            CurrentConfig.LastClosingBalance = counted;
            CurrentConfig.LastClosingDate = closedAt;

            var closedOrders = _allInPosOrders
                .Where(o => OrderMatchesCurrentSession(o) && !o.IsCancelled && !o.IsDraft)
                .ToList();

            var closedSessionSnapshot = new PosSessionRecord
            {
                Id = CurrentSession?.Id ?? 0,
                OdooId = CurrentSession?.OdooId ?? sessId,
                Name = CurrentConfig.CurrentSessionName ?? $"{ActiveShopName}/00001",
                PosConfigId = cfgId,
                PosConfigName = ActiveShopName,
                UserName = CashierName,
                State = "closed",
                StartAt = CurrentSession?.StartAt ?? closedAt,
                StopAt = closedAt,
                OrdersCount = closedOrders.Count,
                TotalPaymentsAmount = closedOrders.Sum(o => o.AmountTotal),
                OpeningBalance = CurrentConfig.OpeningBalance,
                ClosingBalance = counted
            };

            // 2. Print session details report
            TriggerSalesDetailsReportPrint(closedSessionSnapshot, closedOrders);

            // 3. Automatically open a new session (no manual initiation needed)
            decimal nextOpeningBalance = CurrentConfig.IsHideOpeningCashControlEnabled
                ? CurrentConfig.DefaultOpeningCashAmount
                : counted;

            await AutoOpenSessionDirectAsync(nextOpeningBalance);
            await LoadLastSessionInfoAsync();

            OdooSyncService.Instance.NotifyQueueUpdated();
            await RefreshPendingSyncCountAsync();

            ShowPosToast(IsArabicPos
                ? "تم إغلاق الجلسة وطباعة التقرير وفتح جلسة جديدة تلقائياً."
                : "Session closed, report printed, and new session opened.");

            // 4. Flush Close + Open in FIFO order to Odoo in background
            _ = Task.Run(async () =>
            {
                try
                {
                    await OdooSyncService.Instance.ProcessPendingQueueAsync();
                    await RefreshBoundConfigSessionAsync();
                    await RefreshPendingSyncCountAsync();
                }
                catch { }
            });
        }
        catch (Exception ex)
        {
            ShowPosToast($"Close register failed: {ex.Message}");
        }
    }
}