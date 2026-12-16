using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OdooPosLogin;

public class SparklineDataPoint
{
    public double X { get; set; }
    public double Y { get; set; }
    public double CanvasLeft => X - 12.0;
    public double CanvasTop => Y - 12.0;
    public double TooltipLeft => Math.Clamp(X - 65.0, 4.0, 155.0);
    public double TooltipTop => Math.Max(2.0, Y - 44.0);
    public double Value { get; set; }
    public string DateLabel { get; set; } = string.Empty;
    public string ValueLabel => string.Format(CultureInfo.InvariantCulture, "Sales Last 7 Days: {0:N2}", Value);
}

public class PosConfigRecord : INotifyPropertyChanged
{
    private static readonly Brush OpeningControlBadgeBrush = CreateFrozenBrush("#318896");
    private static readonly Brush ToCloseBadgeBrush = CreateFrozenBrush("#DC2626");
    private static readonly Brush ActiveSparklineBrush = CreateFrozenBrush("#714B67");
    private static readonly Brush InactiveSparklineBrush = CreateFrozenBrush("#714B67");
    private static readonly Brush InactiveMarkerBrush = CreateFrozenBrush("#714B67");

    private long _id;
    private int _odooId;
    private string _name = string.Empty;
    private int? _currentSessionId;
    private string? _currentSessionName;
    private string _currentSessionState = "closed"; // "closed", "opening_control", "opened", "to_close", "closing_control"
    private DateTime? _lastClosingDate;
    private decimal _lastClosingBalance = 0.00m;
    private decimal _openingBalance = 0.00m;
    private int? _activeUserId;
    private string? _activeUserName;
    private string? _activeUserAvatarBase64;
    private BitmapSource? _activeUserAvatarBitmap;
    private string _recentSalesPointsJson = "[]";
    private List<double> _recentSalesPoints = [];

    // Sparkline visual cache
    private string _strokeGeometryString = string.Empty;
    private string _areaGeometryString = string.Empty;
    private string _markerGeometryString = string.Empty;

    // =========================================================================
    // POS SETTINGS (10 Settings + Receipt Design selections)
    // =========================================================================
    private string _selectedPaymentMethodsCsv = "Cash,Card,Customer Account";
    private bool _isOneClickPaymentEnabled = false;
    private string _oneClickPaymentMethodsCsv = "Cash";
    private bool _isRestrictCategoriesEnabled = false;
    private string _restrictedCategoriesCsv = string.Empty;
    private bool _isVariantsEnabled = true;
    private bool _isAutomaticReceiptPrintingEnabled = false;
    private bool _isPreventLineMergingEnabled = false;
    private bool _isPrintLastReceiptEnabled = false;
    private long? _lastReceiptDesignId = null;
    private bool _isPrintButtonEnabled = true;
    private long? _printButtonReceiptDesignId = null;
    private bool _isCustomOrderReceiptsEnabled = false;
    private long? _customOrderReceiptDesignId = null;
    private bool _isHideOpeningCashControlEnabled = false;
    private decimal _defaultOpeningCashAmount = 0.00m;
    private bool _isSecondReceiptEnabled = false;
    private long? _secondReceiptDesignId = null;
    private bool _isHideClosingRegisterEnabled = false;
    private long? _customSalesReceiptDesignId = null;
    private bool _isHideReviewOrdersEnabled = false;
    private string _numbersFirstOrProducts = "products"; // "products" or "numbers"
    private string _posLayout = "standard"; // "standard" or "split"
    private string _paymentLayout = "standard"; // "standard" or "centered"
    private string _posAppLayout = "odoo"; // "odoo" or "unicenta"
    private bool _isHideProductPriceEnabled = false;
    private bool _isToastNotificationsEnabled = true;
    private bool _isWifiVoucherEnabled;
    private bool _isPrintWifiVoucherButtonEnabled;
    private bool _isWastageStockEnabled;
    private bool _isWastageRestrictProductsEnabled;
    private string _wastageProductIdsCsv = string.Empty;
    private bool _isWastagePrintReceiptEnabled = true;
    private long? _wastageReceiptDesignId;

    public string SelectedPaymentMethodsCsv
    {
        get => _selectedPaymentMethodsCsv;
        set
        {
            if (_selectedPaymentMethodsCsv != value)
            {
                _selectedPaymentMethodsCsv = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedPaymentMethodsList));
            }
        }
    }

    public List<string> SelectedPaymentMethodsList =>
        string.IsNullOrWhiteSpace(_selectedPaymentMethodsCsv)
            ? []
            : _selectedPaymentMethodsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public bool IsOneClickPaymentEnabled
    {
        get => _isOneClickPaymentEnabled;
        set { if (_isOneClickPaymentEnabled != value) { _isOneClickPaymentEnabled = value; OnPropertyChanged(); } }
    }

    public string OneClickPaymentMethodsCsv
    {
        get => _oneClickPaymentMethodsCsv;
        set
        {
            if (_oneClickPaymentMethodsCsv != value)
            {
                _oneClickPaymentMethodsCsv = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OneClickPaymentMethodsList));
            }
        }
    }

    public List<string> OneClickPaymentMethodsList =>
        string.IsNullOrWhiteSpace(_oneClickPaymentMethodsCsv)
            ? []
            : _oneClickPaymentMethodsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public bool IsRestrictCategoriesEnabled
    {
        get => _isRestrictCategoriesEnabled;
        set { if (_isRestrictCategoriesEnabled != value) { _isRestrictCategoriesEnabled = value; OnPropertyChanged(); } }
    }

    public string RestrictedCategoriesCsv
    {
        get => _restrictedCategoriesCsv;
        set
        {
            if (_restrictedCategoriesCsv != value)
            {
                _restrictedCategoriesCsv = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(RestrictedCategoriesList));
            }
        }
    }

    public List<string> RestrictedCategoriesList =>
        string.IsNullOrWhiteSpace(_restrictedCategoriesCsv)
            ? []
            : _restrictedCategoriesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    public bool IsVariantsEnabled
    {
        get => _isVariantsEnabled;
        set { if (_isVariantsEnabled != value) { _isVariantsEnabled = value; OnPropertyChanged(); } }
    }

    public bool IsAutomaticReceiptPrintingEnabled
    {
        get => _isAutomaticReceiptPrintingEnabled;
        set { if (_isAutomaticReceiptPrintingEnabled != value) { _isAutomaticReceiptPrintingEnabled = value; OnPropertyChanged(); } }
    }

    public bool IsPreventLineMergingEnabled
    {
        get => _isPreventLineMergingEnabled;
        set { if (_isPreventLineMergingEnabled != value) { _isPreventLineMergingEnabled = value; OnPropertyChanged(); } }
    }

    public bool IsPrintLastReceiptEnabled
    {
        get => _isPrintLastReceiptEnabled;
        set { if (_isPrintLastReceiptEnabled != value) { _isPrintLastReceiptEnabled = value; OnPropertyChanged(); } }
    }

    public long? LastReceiptDesignId
    {
        get => _lastReceiptDesignId;
        set { if (_lastReceiptDesignId != value) { _lastReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public bool IsPrintButtonEnabled
    {
        get => _isPrintButtonEnabled;
        set { if (_isPrintButtonEnabled != value) { _isPrintButtonEnabled = value; OnPropertyChanged(); } }
    }

    public long? PrintButtonReceiptDesignId
    {
        get => _printButtonReceiptDesignId;
        set { if (_printButtonReceiptDesignId != value) { _printButtonReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public bool IsCustomOrderReceiptsEnabled
    {
        get => _isCustomOrderReceiptsEnabled;
        set { if (_isCustomOrderReceiptsEnabled != value) { _isCustomOrderReceiptsEnabled = value; OnPropertyChanged(); } }
    }

    public long? CustomOrderReceiptDesignId
    {
        get => _customOrderReceiptDesignId;
        set { if (_customOrderReceiptDesignId != value) { _customOrderReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public bool IsHideOpeningCashControlEnabled
    {
        get => _isHideOpeningCashControlEnabled;
        set { if (_isHideOpeningCashControlEnabled != value) { _isHideOpeningCashControlEnabled = value; OnPropertyChanged(); } }
    }

    public decimal DefaultOpeningCashAmount
    {
        get => _defaultOpeningCashAmount;
        set { if (_defaultOpeningCashAmount != value) { _defaultOpeningCashAmount = value; OnPropertyChanged(); } }
    }

    public bool IsSecondReceiptEnabled
    {
        get => _isSecondReceiptEnabled;
        set { if (_isSecondReceiptEnabled != value) { _isSecondReceiptEnabled = value; OnPropertyChanged(); } }
    }

    public long? SecondReceiptDesignId
    {
        get => _secondReceiptDesignId;
        set { if (_secondReceiptDesignId != value) { _secondReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public bool IsHideClosingRegisterEnabled
    {
        get => _isHideClosingRegisterEnabled;
        set { if (_isHideClosingRegisterEnabled != value) { _isHideClosingRegisterEnabled = value; OnPropertyChanged(); } }
    }

    public long? CustomSalesReceiptDesignId
    {
        get => _customSalesReceiptDesignId;
        set { if (_customSalesReceiptDesignId != value) { _customSalesReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public bool IsHideReviewOrdersEnabled
    {
        get => _isHideReviewOrdersEnabled;
        set { if (_isHideReviewOrdersEnabled != value) { _isHideReviewOrdersEnabled = value; OnPropertyChanged(); } }
    }

    public string NumbersFirstOrProducts
    {
        get => _numbersFirstOrProducts;
        set
        {
            if (_numbersFirstOrProducts != value)
            {
                _numbersFirstOrProducts = string.IsNullOrWhiteSpace(value) ? "products" : value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNumbersFirst));
            }
        }
    }

    public bool IsNumbersFirst => string.Equals(_numbersFirstOrProducts, "numbers", StringComparison.OrdinalIgnoreCase);

    public string PosLayout
    {
        get => _posLayout;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? "standard" : value.Trim().ToLowerInvariant();
            if (_posLayout != normalized)
            {
                _posLayout = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsStandardLayout));
                OnPropertyChanged(nameof(IsSplitLayout));
            }
        }
    }

    public bool IsStandardLayout => !IsSplitLayout;
    public bool IsSplitLayout => string.Equals(_posLayout, "split", StringComparison.OrdinalIgnoreCase);

    // POS Payment View Layout: "standard" (split left numpad / right total) or "centered"
    public string PaymentLayout
    {
        get => _paymentLayout;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? "standard" : value.Trim().ToLowerInvariant();
            if (_paymentLayout != normalized)
            {
                _paymentLayout = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsStandardPaymentLayout));
                OnPropertyChanged(nameof(IsCenteredPaymentLayout));
            }
        }
    }

    public bool IsStandardPaymentLayout => !IsCenteredPaymentLayout;
    public bool IsCenteredPaymentLayout => string.Equals(_paymentLayout, "centered", StringComparison.OrdinalIgnoreCase);

    // POS Interface Layout: "odoo" (default) or "unicenta"
    public string PosAppLayout
    {
        get => _posAppLayout;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? "odoo" : value.Trim().ToLowerInvariant();
            if (_posAppLayout != normalized)
            {
                _posAppLayout = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsOdooAppLayout));
                OnPropertyChanged(nameof(IsUnicentaLayout));
            }
        }
    }

    public bool IsOdooAppLayout => !IsUnicentaLayout;
    public bool IsUnicentaLayout => string.Equals(_posAppLayout, "unicenta", StringComparison.OrdinalIgnoreCase);

    // Hide the price line on POS product cards (Standard and Split layouts)
    public bool IsHideProductPriceEnabled
    {
        get => _isHideProductPriceEnabled;
        set { if (_isHideProductPriceEnabled != value) { _isHideProductPriceEnabled = value; OnPropertyChanged(); } }
    }

    // Show or hide Cash & Change info on POS order cards
    private bool _isShowCashChangeEnabled = true;
    public bool IsShowCashChangeEnabled
    {
        get => _isShowCashChangeEnabled;
        set { if (_isShowCashChangeEnabled != value) { _isShowCashChangeEnabled = value; OnPropertyChanged(); } }
    }

    // Enable or disable popup toast notifications in POS
    public bool IsToastNotificationsEnabled
    {
        get => _isToastNotificationsEnabled;
        set { if (_isToastNotificationsEnabled != value) { _isToastNotificationsEnabled = value; OnPropertyChanged(); } }
    }

    // Generate a MikroTik Wi-Fi voucher on each order (when enabled)
    public bool IsWifiVoucherEnabled
    {
        get => _isWifiVoucherEnabled;
        set { if (_isWifiVoucherEnabled != value) { _isWifiVoucherEnabled = value; OnPropertyChanged(); } }
    }

    // Show the standalone "Print Wi-Fi Voucher" button in the POS register
    public bool IsPrintWifiVoucherButtonEnabled
    {
        get => _isPrintWifiVoucherButtonEnabled;
        set { if (_isPrintWifiVoucherButtonEnabled != value) { _isPrintWifiVoucherButtonEnabled = value; OnPropertyChanged(); } }
    }

    // Enable the Wastage (Loss) & Remaining Stock feature in POS
    public bool IsWastageStockEnabled
    {
        get => _isWastageStockEnabled;
        set { if (_isWastageStockEnabled != value) { _isWastageStockEnabled = value; OnPropertyChanged(); } }
    }

    // Restrict the wastage product picker to a specific product list
    public bool IsWastageRestrictProductsEnabled
    {
        get => _isWastageRestrictProductsEnabled;
        set { if (_isWastageRestrictProductsEnabled != value) { _isWastageRestrictProductsEnabled = value; OnPropertyChanged(); } }
    }

    public string WastageProductIdsCsv
    {
        get => _wastageProductIdsCsv;
        set
        {
            string normalized = value ?? string.Empty;
            if (_wastageProductIdsCsv != normalized)
            {
                _wastageProductIdsCsv = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WastageProductIdsSet));
            }
        }
    }

    public HashSet<int> WastageProductIdsSet
    {
        get
        {
            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(_wastageProductIdsCsv)) return set;
            foreach (var part in _wastageProductIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(part, out int id)) set.Add(id);
            }
            return set;
        }
    }

    // Print a receipt after every completed Remaining Stock update
    public bool IsWastagePrintReceiptEnabled
    {
        get => _isWastagePrintReceiptEnabled;
        set { if (_isWastagePrintReceiptEnabled != value) { _isWastagePrintReceiptEnabled = value; OnPropertyChanged(); } }
    }

    // Selected Receipt Design used for Remaining Stock receipts
    public long? WastageReceiptDesignId
    {
        get => _wastageReceiptDesignId;
        set { if (_wastageReceiptDesignId != value) { _wastageReceiptDesignId = value; OnPropertyChanged(); } }
    }

    public ObservableCollection<SparklineDataPoint> SparklinePoints { get; } = [];

    private static SolidColorBrush CreateFrozenBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public long Id
    {
        get => _id;
        set { if (_id != value) { _id = value; OnPropertyChanged(); } }
    }

    public int OdooId
    {
        get => _odooId;
        set { if (_odooId != value) { _odooId = value; OnPropertyChanged(); } }
    }

    public string Name
    {
        get => _name;
        set { if (_name != value) { _name = value; OnPropertyChanged(); } }
    }

    public int? CurrentSessionId
    {
        get => _currentSessionId;
        set { if (_currentSessionId != value) { _currentSessionId = value; OnPropertyChanged(); } }
    }

    public string? CurrentSessionName
    {
        get => _currentSessionName;
        set { if (_currentSessionName != value) { _currentSessionName = value; OnPropertyChanged(); } }
    }

    public string CurrentSessionState
    {
        get => _currentSessionState;
        set
        {
            if (_currentSessionState != value)
            {
                _currentSessionState = value;
                OnPropertyChanged();
                NotifyStatePropertiesChanged();
            }
        }
    }

    public DateTime? LastClosingDate
    {
        get => _lastClosingDate;
        set
        {
            if (_lastClosingDate != value)
            {
                _lastClosingDate = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLastClosingHistory));
                OnPropertyChanged(nameof(LastClosingDateDisplay));
                OnPropertyChanged(nameof(LastClosingBalanceDisplay));
                OnPropertyChanged(nameof(ActiveSessionDateDisplay));
                GenerateSparklineGeometries();
            }
        }
    }

    public decimal LastClosingBalance
    {
        get => _lastClosingBalance;
        set
        {
            if (_lastClosingBalance != value)
            {
                _lastClosingBalance = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLastClosingHistory));
                OnPropertyChanged(nameof(LastClosingBalanceDisplay));
            }
        }
    }

    public decimal OpeningBalance
    {
        get => _openingBalance;
        set
        {
            if (_openingBalance != value)
            {
                _openingBalance = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OpeningBalanceDisplay));
            }
        }
    }

    public int? ActiveUserId
    {
        get => _activeUserId;
        set { if (_activeUserId != value) { _activeUserId = value; OnPropertyChanged(); } }
    }

    public string? ActiveUserName
    {
        get => _activeUserName;
        set
        {
            if (_activeUserName != value)
            {
                _activeUserName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasActiveUser));
                OnPropertyChanged(nameof(ActiveUserInitials));
            }
        }
    }

    public string? ActiveUserAvatarBase64
    {
        get => _activeUserAvatarBase64;
        set
        {
            if (_activeUserAvatarBase64 != value)
            {
                _activeUserAvatarBase64 = value;
                ActiveUserAvatarBitmap = PosImageUtils.Base64ToBitmapSource(value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasActiveUserAvatar));
                OnPropertyChanged(nameof(HasActiveUser));
            }
        }
    }

    public BitmapSource? ActiveUserAvatarBitmap
    {
        get => _activeUserAvatarBitmap;
        set
        {
            if (_activeUserAvatarBitmap != value)
            {
                _activeUserAvatarBitmap = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasActiveUserAvatar));
            }
        }
    }

    public string RecentSalesPointsJson
    {
        get => _recentSalesPointsJson;
        set
        {
            if (_recentSalesPointsJson != value)
            {
                _recentSalesPointsJson = value;
                OnPropertyChanged();
                ParseAndGenerateSparkline();
            }
        }
    }

    public List<double> RecentSalesPoints
    {
        get => _recentSalesPoints;
        set
        {
            _recentSalesPoints = value ?? [];
            OnPropertyChanged();
            GenerateSparklineGeometries();
        }
    }

    // =========================================================================
    // DYNAMIC STATES & PROPERTIES (Odoo 20 Design System - Screenshot 10)
    // =========================================================================
    public bool IsClosed =>
        string.IsNullOrWhiteSpace(CurrentSessionState) ||
        string.Equals(CurrentSessionState, "closed", StringComparison.OrdinalIgnoreCase);

    public bool IsOpeningControl =>
        string.Equals(CurrentSessionState, "opening_control", StringComparison.OrdinalIgnoreCase);

    public bool IsToClose =>
        string.Equals(CurrentSessionState, "opened", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(CurrentSessionState, "to_close", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(CurrentSessionState, "closing_control", StringComparison.OrdinalIgnoreCase);

    public Visibility StatusBadgeVisibility =>
        (IsOpeningControl || string.Equals(CurrentSessionState, "to_close", StringComparison.OrdinalIgnoreCase) || string.Equals(CurrentSessionState, "closing_control", StringComparison.OrdinalIgnoreCase))
            ? Visibility.Visible
            : Visibility.Collapsed;

    public string StatusBadgeText =>
        IsOpeningControl ? "Opening Control" : (IsToClose ? "To Close" : "");

    public Brush StatusBadgeBackground =>
        IsOpeningControl ? OpeningControlBadgeBrush : (IsToClose ? ToCloseBadgeBrush : Brushes.Transparent);

    public Brush StatusBadgeForeground => Brushes.White;

    public string PrimaryActionButtonText =>
        (IsClosed || IsOpeningControl) ? "Open Register" : "Continue Selling";

    public bool HasActiveUser => !IsClosed && (!string.IsNullOrWhiteSpace(ActiveUserName) || HasActiveUserAvatar);
    public bool HasActiveUserAvatar => ActiveUserAvatarBitmap != null;

    public string ActiveUserInitials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ActiveUserName))
                return "U";
            var parts = ActiveUserName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
                return parts[0][0].ToString().ToUpperInvariant();
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
        }
    }

    public bool HasLastClosingHistory => LastClosingDate.HasValue || LastClosingBalance > 0m;

    // Matches Screenshot 10: "Nov 2" when closed history exists, empty when never opened/closed (like Furniture Shop)
    public string LastClosingDateDisplay =>
        LastClosingDate.HasValue
            ? LastClosingDate.Value.ToString("MMM d", CultureInfo.InvariantCulture)
            : string.Empty;

    public string ActiveSessionDateDisplay =>
        LastClosingDate.HasValue
            ? LastClosingDate.Value.ToString("MMM d", CultureInfo.InvariantCulture)
            : DateTime.Now.ToString("MMM d", CultureInfo.InvariantCulture);

    public string LastClosingBalanceDisplay =>
        HasLastClosingHistory
            ? CurrencyFormatter.Format(LastClosingBalance)
            : string.Empty;

    public string OpeningBalanceDisplay =>
        CurrencyFormatter.Format(OpeningBalance);

    public Visibility ClosedMetricsVisibility => IsClosed ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OpeningControlMetricsVisibility => IsOpeningControl ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ToCloseMetricsVisibility => IsToClose ? Visibility.Visible : Visibility.Collapsed;

    // =========================================================================
    // SALES SPARKLINE AREA CHART PROPERTIES
    // =========================================================================
    public bool IsZeroActivity =>
        RecentSalesPoints.Count == 0 || RecentSalesPoints.All(p => p <= 0.0001);

    public string StrokeGeometryString
    {
        get => _strokeGeometryString;
        private set { _strokeGeometryString = value; OnPropertyChanged(); }
    }

    public string AreaGeometryString
    {
        get => _areaGeometryString;
        private set { _areaGeometryString = value; OnPropertyChanged(); }
    }

    public string MarkerGeometryString
    {
        get => _markerGeometryString;
        private set { _markerGeometryString = value; OnPropertyChanged(); }
    }

    public Brush SparklineStrokeBrush =>
        IsZeroActivity ? InactiveSparklineBrush : ActiveSparklineBrush;

    public Brush SparklineMarkerBrush =>
        IsZeroActivity ? InactiveMarkerBrush : ActiveSparklineBrush;

    public Visibility SparklineAreaVisibility =>
        IsZeroActivity ? Visibility.Collapsed : Visibility.Visible;

    private void NotifyStatePropertiesChanged()
    {
        OnPropertyChanged(nameof(IsClosed));
        OnPropertyChanged(nameof(IsOpeningControl));
        OnPropertyChanged(nameof(IsToClose));
        OnPropertyChanged(nameof(StatusBadgeVisibility));
        OnPropertyChanged(nameof(StatusBadgeText));
        OnPropertyChanged(nameof(StatusBadgeBackground));
        OnPropertyChanged(nameof(PrimaryActionButtonText));
        OnPropertyChanged(nameof(HasActiveUser));
        OnPropertyChanged(nameof(ClosedMetricsVisibility));
        OnPropertyChanged(nameof(OpeningControlMetricsVisibility));
        OnPropertyChanged(nameof(ToCloseMetricsVisibility));
    }

    public void Set7DaySalesPoints(List<double> points7, DateTime? anchor = null)
    {
        if (points7 == null || points7.Count == 0)
        {
            _recentSalesPoints = [0, 0, 0, 0, 0, 0, 0];
        }
        else if (points7.Count == 7)
        {
            _recentSalesPoints = [.. points7];
        }
        else
        {
            var list = points7.TakeLast(7).ToList();
            while (list.Count < 7) list.Insert(0, 0);
            _recentSalesPoints = list;
        }

        try
        {
            _recentSalesPointsJson = JsonSerializer.Serialize(_recentSalesPoints);
        }
        catch { }

        GenerateSparklineGeometries(anchor ?? DateTime.Today);
    }

    private void ParseAndGenerateSparkline()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_recentSalesPointsJson))
            {
                var list = JsonSerializer.Deserialize<List<double>>(_recentSalesPointsJson);
                if (list != null && list.Count > 0)
                {
                    while (list.Count < 7) list.Insert(0, 0);
                    _recentSalesPoints = list.TakeLast(7).ToList();
                }
                else
                {
                    _recentSalesPoints = [0, 0, 0, 0, 0, 0, 0];
                }
            }
            else
            {
                _recentSalesPoints = [0, 0, 0, 0, 0, 0, 0];
            }
        }
        catch
        {
            _recentSalesPoints = [0, 0, 0, 0, 0, 0, 0];
        }

        GenerateSparklineGeometries(DateTime.Today);
    }

    public void GenerateSparklineGeometries(DateTime? anchor = null)
    {
        const double width = 300.0;
        const double height = 80.0;
        const double baselineY = 74.0;

        OnPropertyChanged(nameof(IsZeroActivity));
        OnPropertyChanged(nameof(SparklineStrokeBrush));
        OnPropertyChanged(nameof(SparklineMarkerBrush));
        OnPropertyChanged(nameof(SparklineAreaVisibility));

        SparklinePoints.Clear();
        DateTime anchorDate = anchor ?? LastClosingDate?.Date ?? DateTime.Today;

        if (_recentSalesPoints == null || _recentSalesPoints.Count != 7)
        {
            if (_recentSalesPoints != null && _recentSalesPoints.Count > 0)
            {
                var list = _recentSalesPoints.TakeLast(7).ToList();
                while (list.Count < 7) list.Insert(0, 0);
                _recentSalesPoints = list;
            }
            else
            {
                _recentSalesPoints = [0, 0, 0, 0, 0, 0, 0];
            }
        }

        int n = 7;
        double maxVal = _recentSalesPoints.Max();
        bool isFlat = maxVal <= 0.001;
        if (isFlat) maxVal = 1.0;

        var points = new Point[n];
        double padX = 18.0;
        double usableWidth = width - (padX * 2.0);
        double xStep = usableWidth / (n - 1);

        for (int i = 0; i < n; i++)
        {
            double val = _recentSalesPoints[i];
            double py = isFlat ? baselineY : (baselineY - (Math.Clamp(val / maxVal, 0.0, 1.0) * 58.0));
            double px = padX + (i * xStep);
            points[i] = new Point(px, py);

            DateTime ptDate = anchorDate.AddDays(-(n - 1 - i));
            SparklinePoints.Add(new SparklineDataPoint
            {
                X = px,
                Y = py,
                Value = val,
                DateLabel = ptDate.ToString("d MMM", CultureInfo.InvariantCulture)
            });
        }

        var strokeSb = new StringBuilder();
        var areaSb = new StringBuilder();
        var markersSb = new StringBuilder();

        // Stroke line
        strokeSb.Append(string.Format(CultureInfo.InvariantCulture, "M 0,{0:F1} L {1:F1},{2:F1}", baselineY, points[0].X, points[0].Y));
        areaSb.Append(string.Format(CultureInfo.InvariantCulture, "M 0,{0:F1} L {1:F1},{2:F1}", height, points[0].X, points[0].Y));

        for (int i = 1; i < n; i++)
        {
            var p0 = points[i - 1];
            var p1 = points[i];
            double midX = (p0.X + p1.X) / 2.0;

            strokeSb.Append(string.Format(CultureInfo.InvariantCulture,
                " C {0:F1},{1:F1} {0:F1},{2:F1} {3:F1},{2:F1}",
                midX, p0.Y, p1.Y, p1.X));

            areaSb.Append(string.Format(CultureInfo.InvariantCulture,
                " C {0:F1},{1:F1} {0:F1},{2:F1} {3:F1},{2:F1}",
                midX, p0.Y, p1.Y, p1.X));
        }

        strokeSb.Append(string.Format(CultureInfo.InvariantCulture, " L {0:F1},{1:F1}", width, baselineY));
        areaSb.Append(string.Format(CultureInfo.InvariantCulture, " L {0:F1},{1:F1} L 0,{1:F1} Z", width, height));

        for (int i = 0; i < n; i++)
        {
            markersSb.Append(string.Format(CultureInfo.InvariantCulture,
                "M {0:F1},{1:F1} m -2.6,0 a 2.6,2.6 0 1,0 5.2,0 a 2.6,2.6 0 1,0 -5.2,0 ",
                points[i].X, points[i].Y));
        }

        StrokeGeometryString = strokeSb.ToString();
        AreaGeometryString = isFlat ? string.Empty : areaSb.ToString();
        MarkerGeometryString = markersSb.ToString();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}