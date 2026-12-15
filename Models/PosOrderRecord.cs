using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OdooPosLogin;

public class PosOrderLineRecord : INotifyPropertyChanged
{
    private long _id;
    private int? _odooId;
    private long _orderId;
    private int? _orderOdooId;
    private int? _productId;
    private string _productName = string.Empty;
    private bool _isEdited;
    private decimal _qty = 1.00m;
    private decimal _priceUnit = 0.00m;
    private decimal _discount = 0.00m;
    private string _taxes = "15%";
    private decimal _priceSubtotal = 0.00m; // Tax Excl.
    private decimal _priceSubtotalIncl = 0.00m; // Tax Incl.

    public long Id
    {
        get => _id;
        set { if (_id != value) { _id = value; OnPropertyChanged(); } }
    }

    public int? OdooId
    {
        get => _odooId;
        set { if (_odooId != value) { _odooId = value; OnPropertyChanged(); } }
    }

    public long OrderId
    {
        get => _orderId;
        set { if (_orderId != value) { _orderId = value; OnPropertyChanged(); } }
    }

    public int? OrderOdooId
    {
        get => _orderOdooId;
        set { if (_orderOdooId != value) { _orderOdooId = value; OnPropertyChanged(); } }
    }

    public int? ProductId
    {
        get => _productId;
        set { if (_productId != value) { _productId = value; OnPropertyChanged(); } }
    }

    public string ProductName
    {
        get => _productName;
        set { if (_productName != value) { _productName = value; OnPropertyChanged(); } }
    }

    public bool IsEdited
    {
        get => _isEdited;
        set { if (_isEdited != value) { _isEdited = value; OnPropertyChanged(); } }
    }

    public decimal Qty
    {
        get => _qty;
        set
        {
            if (_qty != value)
            {
                _qty = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(QtyDisplay));
                OnPropertyChanged(nameof(QtyShortDisplay));
            }
        }
    }

    public decimal PriceUnit
    {
        get => _priceUnit;
        set
        {
            if (_priceUnit != value)
            {
                _priceUnit = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PriceUnitDisplay));
            }
        }
    }

    public decimal Discount
    {
        get => _discount;
        set
        {
            if (_discount != value)
            {
                _discount = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DiscountDisplay));
            }
        }
    }

    public string Taxes
    {
        get => _taxes;
        set { if (_taxes != value) { _taxes = value; OnPropertyChanged(); } }
    }

    public decimal PriceSubtotal
    {
        get => _priceSubtotal;
        set
        {
            if (_priceSubtotal != value)
            {
                _priceSubtotal = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PriceSubtotalDisplay));
            }
        }
    }

    public decimal PriceSubtotalIncl
    {
        get => _priceSubtotalIncl;
        set
        {
            if (_priceSubtotalIncl != value)
            {
                _priceSubtotalIncl = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PriceSubtotalInclDisplay));
            }
        }
    }

    public string QtyDisplay => string.Format(CultureInfo.InvariantCulture, "{0:N2}", Qty);

    public string QtyShortDisplay =>
        Qty == Math.Truncate(Qty)
            ? ((int)Qty).ToString(CultureInfo.InvariantCulture)
            : Qty.ToString("0.##", CultureInfo.InvariantCulture);

    public string PriceUnitDisplay => CurrencyFormatter.Format(PriceUnit);
    public string DiscountDisplay => string.Format(CultureInfo.InvariantCulture, "{0:N1}%", Discount);
    public string PriceSubtotalDisplay => CurrencyFormatter.Format(PriceSubtotal);
    public string PriceSubtotalInclDisplay => CurrencyFormatter.Format(PriceSubtotalIncl);

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class PosOrderRecord : INotifyPropertyChanged
{
    private static readonly Brush OngoingPillBrush = CreateFrozenBrush("#319795");
    private static readonly Brush PaidPillBrush = CreateFrozenBrush("#28A745");
    private static readonly Brush CancelledPillBrush = CreateFrozenBrush("#DC3545");
    private static readonly Brush CancelledListPillBrush = CreateFrozenBrush("#E5E7EB");
    private static readonly Brush CancelledListFgBrush = CreateFrozenBrush("#374151");
    private static readonly Brush ActiveGreenBrush = CreateFrozenBrush("#10B981");
    private static readonly Brush ActiveGreenSoftBrush = CreateFrozenBrush("#ECFDF5");
    private static readonly Brush DraftTealSoftBrush = CreateFrozenBrush("#E6F4F5");
    private static readonly Brush CancelledGraySoftBrush = CreateFrozenBrush("#F3F4F6");

    private long _id;
    private int? _odooId;
    private string _uuid = Guid.NewGuid().ToString();
    private bool _isSynced = true;
    private bool _isSelectedInPos;
    private string _name = string.Empty; // Order Ref: "Bakery Shop - 000001"
    private string _posReference = string.Empty; // Receipt Number: "261-3-000002"
    private string _trackingNumber = string.Empty; // Order Number: "1002"
    private int? _sessionId;
    private int? _sessionOdooId;
    private string _sessionName = string.Empty; // "Bakery Shop/00004"
    private string _posConfigName = string.Empty; // "Bakery Shop"
    private DateTime? _dateOrder;
    private int? _cashierId;
    private string _cashierName = string.Empty;
    private string? _cashierAvatarBase64;
    private BitmapSource? _cashierAvatarBitmap;
    private string _customerName = string.Empty;
    private string _fiscalPosition = "—";
    private decimal _amountTotal = 0.00m;
    private decimal _amountTax = 0.00m;
    private decimal _amountPaid = 0.00m;
    private decimal _margin = 0.00m;
    private decimal _marginRatio = 0.00m;
    private string _state = "paid"; // draft, ongoing, paid, done, invoiced, cancel
    private bool _isEdited;
    private string _company = "My Company";
    private string _note = string.Empty;
    private string? _refundedOrderIdsJson;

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

    public int? OdooId
    {
        get => _odooId;
        set { if (_odooId != value) { _odooId = value; OnPropertyChanged(); } }
    }

    public string Uuid
    {
        get => _uuid;
        set { if (_uuid != value) { _uuid = value; OnPropertyChanged(); } }
    }

    public bool IsSynced
    {
        get => _isSynced;
        set
        {
            if (_isSynced != value)
            {
                _isSynced = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsPendingSync));
            }
        }
    }

    public bool IsPendingSync => !_isSynced;

    public bool IsSelectedInPos
    {
        get => _isSelectedInPos;
        set { if (_isSelectedInPos != value) { _isSelectedInPos = value; OnPropertyChanged(); } }
    }

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsRefundOrder));
            }
        }
    }

    public string PosReference
    {
        get => _posReference;
        set { if (_posReference != value) { _posReference = value; OnPropertyChanged(); } }
    }

    // Transient MikroTik Wi-Fi voucher generated for this order (not persisted to the orders table).
    public WifiVoucherData? WifiVoucher { get; set; }

    public string TrackingNumber
    {
        get => _trackingNumber;
        set
        {
            if (_trackingNumber != value)
            {
                _trackingNumber = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TrackingNumberDisplay));
            }
        }
    }

    public string TrackingNumberDisplay =>
        !string.IsNullOrWhiteSpace(TrackingNumber) ? TrackingNumber : Name;

    public int? SessionId
    {
        get => _sessionId;
        set { if (_sessionId != value) { _sessionId = value; OnPropertyChanged(); } }
    }

    public int? SessionOdooId
    {
        get => _sessionOdooId;
        set { if (_sessionOdooId != value) { _sessionOdooId = value; OnPropertyChanged(); } }
    }

    public string SessionName
    {
        get => _sessionName;
        set { if (_sessionName != value) { _sessionName = value; OnPropertyChanged(); } }
    }

    public string PosConfigName
    {
        get => _posConfigName;
        set { if (_posConfigName != value) { _posConfigName = value; OnPropertyChanged(); } }
    }

    public DateTime? DateOrder
    {
        get => _dateOrder;
        set
        {
            if (_dateOrder != value)
            {
                _dateOrder = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DateDisplay));
                OnPropertyChanged(nameof(DateShortDisplay));
                OnPropertyChanged(nameof(InPosDayDisplay));
                OnPropertyChanged(nameof(InPosTimeDisplay));
            }
        }
    }

    public int? CashierId
    {
        get => _cashierId;
        set { if (_cashierId != value) { _cashierId = value; OnPropertyChanged(); } }
    }

    public string CashierName
    {
        get => _cashierName;
        set
        {
            if (_cashierName != value)
            {
                _cashierName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CashierInitials));
            }
        }
    }

    public string? CashierAvatarBase64
    {
        get => _cashierAvatarBase64;
        set
        {
            if (_cashierAvatarBase64 != value)
            {
                _cashierAvatarBase64 = value;
                CashierAvatarBitmap = PosImageUtils.Base64ToBitmapSource(value);
                OnPropertyChanged();
            }
        }
    }

    public BitmapSource? CashierAvatarBitmap
    {
        get => _cashierAvatarBitmap;
        set
        {
            if (_cashierAvatarBitmap != value)
            {
                _cashierAvatarBitmap = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasCashierAvatar));
                OnPropertyChanged(nameof(HasNoCashierAvatar));
            }
        }
    }

    public string CustomerName
    {
        get => _customerName;
        set { if (_customerName != value) { _customerName = value; OnPropertyChanged(); } }
    }

    public string FiscalPosition
    {
        get => _fiscalPosition;
        set { if (_fiscalPosition != value) { _fiscalPosition = value; OnPropertyChanged(); } }
    }

    public decimal AmountTotal
    {
        get => _amountTotal;
        set
        {
            if (_amountTotal != value)
            {
                _amountTotal = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TotalDisplay));
                OnPropertyChanged(nameof(AmountTotalDisplay));
                OnPropertyChanged(nameof(IsRefundOrder));
                OnPropertyChanged(nameof(TenderedAmount));
                OnPropertyChanged(nameof(ChangeAmount));
                OnPropertyChanged(nameof(InPosCashAmountDisplay));
                OnPropertyChanged(nameof(InPosChangeAmountDisplay));
                OnPropertyChanged(nameof(InPosCashAndChangeSummary));
            }
        }
    }

    public decimal AmountTax
    {
        get => _amountTax;
        set
        {
            if (_amountTax != value)
            {
                _amountTax = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TaxDisplay));
                OnPropertyChanged(nameof(AmountTaxDisplay));
            }
        }
    }

    public decimal AmountPaid
    {
        get => _amountPaid;
        set
        {
            if (_amountPaid != value)
            {
                _amountPaid = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PaidDisplay));
                OnPropertyChanged(nameof(AmountPaidDisplay));
                OnPropertyChanged(nameof(TenderedAmount));
                OnPropertyChanged(nameof(ChangeAmount));
                OnPropertyChanged(nameof(InPosCashAmountDisplay));
                OnPropertyChanged(nameof(InPosChangeAmountDisplay));
                OnPropertyChanged(nameof(InPosCashAndChangeSummary));
            }
        }
    }

    public decimal Margin
    {
        get => _margin;
        set
        {
            if (_margin != value)
            {
                _margin = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MarginDisplay));
            }
        }
    }

    public decimal MarginRatio
    {
        get => _marginRatio;
        set
        {
            if (_marginRatio != value)
            {
                _marginRatio = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MarginDisplay));
            }
        }
    }

    public string State
    {
        get => _state;
        set
        {
            if (_state != value)
            {
                _state = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsDraft));
                OnPropertyChanged(nameof(StateDisplay));
                OnPropertyChanged(nameof(InPosStatusText));
                OnPropertyChanged(nameof(InPosStatusBackground));
                OnPropertyChanged(nameof(StatusBrush));
                OnPropertyChanged(nameof(StatusSoftBrush));
                OnPropertyChanged(nameof(ListStatusBackground));
                OnPropertyChanged(nameof(ListStatusForeground));
                OnPropertyChanged(nameof(KanbanStatusBackground));
                OnPropertyChanged(nameof(KanbanStatusForeground));
                OnPropertyChanged(nameof(IsCancelled));
                OnPropertyChanged(nameof(IsStageNew));
                OnPropertyChanged(nameof(IsStagePaid));
                OnPropertyChanged(nameof(IsStagePosted));
                OnPropertyChanged(nameof(IsStageCancelled));
                OnPropertyChanged(nameof(NormalPipelineVisibility));
                OnPropertyChanged(nameof(CancelledPipelineVisibility));
            }
        }
    }

    public bool IsEdited
    {
        get => _isEdited;
        set { if (_isEdited != value) { _isEdited = value; OnPropertyChanged(); } }
    }

    public string Company
    {
        get => _company;
        set { if (_company != value) { _company = value; OnPropertyChanged(); } }
    }

    public string Note
    {
        get => _note;
        set { if (_note != value) { _note = value; OnPropertyChanged(); } }
    }

    public string? RefundedOrderIdsJson
    {
        get => _refundedOrderIdsJson;
        set { if (_refundedOrderIdsJson != value) { _refundedOrderIdsJson = value; OnPropertyChanged(); } }
    }

    public ObservableCollection<PosOrderLineRecord> Lines { get; } = [];
    public ObservableCollection<PosPaymentRecord> Payments { get; } = [];
    public ObservableCollection<PosOrderRecord> LinkedRefundOrders { get; } = [];

    public void NotifyLinkedRefundsChanged()
    {
        OnPropertyChanged(nameof(HasLinkedRefunds));
        OnPropertyChanged(nameof(LinkedRefundsVisibility));
        OnPropertyChanged(nameof(LinkedRefundLabel));
        OnPropertyChanged(nameof(LinkedRefundSummary));
        OnPropertyChanged(nameof(LinkedRefundCountDisplay));
    }

    // ==================== REFUND / ORIGINAL ORDER LINKING ====================
    public bool IsRefundOrder =>
        AmountTotal < 0 ||
        (!string.IsNullOrWhiteSpace(Name) && Name.Contains("REFUND", StringComparison.OrdinalIgnoreCase));

    public bool HasLinkedRefunds => LinkedRefundOrders.Count > 0;
    public Visibility LinkedRefundsVisibility => HasLinkedRefunds ? Visibility.Visible : Visibility.Collapsed;

    public string LinkedRefundLabel => IsRefundOrder ? "Refunded Order" : "Refund Orders";

    public string LinkedRefundCountDisplay =>
        IsRefundOrder
            ? "Original Order"
            : $"{LinkedRefundOrders.Count} {(LinkedRefundOrders.Count == 1 ? "Refund" : "Refunds")}";

    public string LinkedRefundSummary =>
        LinkedRefundOrders.Count > 0
            ? string.Join(", ", LinkedRefundOrders.Select(o => o.Name))
            : "—";

    public bool IsDraft =>
        string.Equals(State, "draft", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(State, "ongoing", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(State, "new", StringComparison.OrdinalIgnoreCase);

    // ==================== IN-POS ORDERS SCREEN DISPLAY (Screenshot 3) ====================
    private static bool _isArabicLanguage;
    public static bool IsArabicLanguage
    {
        get => _isArabicLanguage;
        set => _isArabicLanguage = value;
    }

    public string InPosDayDisplay
    {
        get
        {
            if (!DateOrder.HasValue) return _isArabicLanguage ? "اليوم" : "Today";
            var dt = DateOrder.Value.Date;
            var today = DateTime.Now.Date;
            if (dt == today) return _isArabicLanguage ? "اليوم" : "Today";
            if (dt == today.AddDays(-1)) return _isArabicLanguage ? "أمس" : "Yesterday";
            return _isArabicLanguage
                ? DateOrder.Value.ToString("dd MMM", new CultureInfo("ar-MA"))
                : DateOrder.Value.ToString("MMM d", CultureInfo.InvariantCulture);
        }
    }

    public string InPosTimeDisplay
    {
        get
        {
            var dt = DateOrder ?? DateTime.Now;
            if (_isArabicLanguage)
            {
                string timePart = dt.ToString("h:mm", CultureInfo.InvariantCulture);
                string amPm = dt.Hour < 12 ? "صباحاً" : "مساءًا";
                return $"{timePart} {amPm}";
            }
            string time = dt.ToString("h:mm", CultureInfo.InvariantCulture);
            string period = dt.ToString("tt", CultureInfo.InvariantCulture).ToUpperInvariant();
            return $"{time} {period}";
        }
    }

    public string InPosPrintReceiptText => _isArabicLanguage ? "طباعة الإيصال" : "Print Receipt";
    public string InPosPaidText => _isArabicLanguage ? "مدفوع" : "Paid";

    // ==================== CASH & CHANGE (LIGHT-TEXT) ====================
    public decimal TenderedAmount
    {
        get
        {
            if (AmountPaid >= AmountTotal && AmountPaid > 0m)
                return AmountPaid;
            if (Payments.Count > 0)
            {
                decimal paySum = Payments.Sum(p => p.Amount);
                if (paySum >= AmountTotal && paySum > 0m)
                    return paySum;
            }
            return AmountTotal;
        }
    }

    public decimal ChangeAmount => Math.Max(0.00m, TenderedAmount - AmountTotal);

    public string PrimaryPaymentMethodLabel
    {
        get
        {
            string rawMethod = Payments.FirstOrDefault()?.PaymentMethodName ?? "Cash";
            return PosPaymentMethodRecord.LocalizeMethodName(rawMethod, null, _isArabicLanguage);
        }
    }

    public string InPosCashLabel => $"{PrimaryPaymentMethodLabel}:";
    public string InPosCashAmountDisplay => CurrencyFormatter.Format(TenderedAmount);

    public string InPosChangeLabel => _isArabicLanguage ? "الباقي:" : "Change:";
    public string InPosChangeAmountDisplay => CurrencyFormatter.Format(ChangeAmount);

    public string InPosTotalSummaryDisplay => CurrencyFormatter.Format(AmountTotal);

    public string InPosCashAndChangeSummary
    {
        get
        {
            string changeLabel = _isArabicLanguage ? "الباقي:" : "Change:";
            return $"\u200E{PrimaryPaymentMethodLabel}: \u200E{CurrencyFormatter.Format(TenderedAmount)}   •   \u200E{changeLabel} \u200E{CurrencyFormatter.Format(ChangeAmount)}";
        }
    }

    public void RefreshLanguageDisplay()
    {
        OnPropertyChanged(nameof(InPosDayDisplay));
        OnPropertyChanged(nameof(InPosTimeDisplay));
        OnPropertyChanged(nameof(InPosPrintReceiptText));
        OnPropertyChanged(nameof(InPosPaidText));
        OnPropertyChanged(nameof(PrimaryPaymentMethodLabel));
        OnPropertyChanged(nameof(InPosCashLabel));
        OnPropertyChanged(nameof(InPosCashAmountDisplay));
        OnPropertyChanged(nameof(InPosChangeLabel));
        OnPropertyChanged(nameof(InPosChangeAmountDisplay));
        OnPropertyChanged(nameof(InPosCashAndChangeSummary));
        OnPropertyChanged(nameof(InPosTotalSummaryDisplay));
    }

    public string InPosStatusText => State?.ToLowerInvariant() switch
    {
        "draft" or "ongoing" or "new" => "Ongoing",
        "cancel" => "Cancelled",
        "done" or "invoiced" => "Posted",
        _ => "Paid"
    };

    public Brush InPosStatusBackground => State?.ToLowerInvariant() switch
    {
        "draft" or "ongoing" or "new" => OngoingPillBrush,
        "cancel" => CancelledPillBrush,
        _ => PaidPillBrush
    };

    // ==================== COMPUTED & DISPLAY PROPERTIES ====================
    public string DateDisplay => DateOrder.HasValue ? DateOrder.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : "—";
    public string DateShortDisplay => DateOrder.HasValue ? DateOrder.Value.ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture) : "—";

    public string TotalDisplay => CurrencyFormatter.Format(AmountTotal);
    public string TaxDisplay => CurrencyFormatter.Format(AmountTax);
    public string PaidDisplay => CurrencyFormatter.Format(AmountPaid);

    // Aliases for XAML compatibility
    public string AmountTotalDisplay => TotalDisplay;
    public string AmountTaxDisplay => TaxDisplay;
    public string AmountPaidDisplay => PaidDisplay;

    public string MarginDisplay => $"{CurrencyFormatter.Format(Margin)} ({MarginRatio:N1}%)";

    public string StateDisplay => State?.ToLowerInvariant() switch
    {
        "draft" or "ongoing" or "new" => "New",
        "paid" => "Paid",
        "done" or "invoiced" or "posted" => "Posted",
        "cancel" => "Cancelled",
        _ => "Posted"
    };

    public Brush ListStatusBackground => State?.ToLowerInvariant() switch
    {
        "cancel" => CancelledListPillBrush,
        "draft" or "ongoing" or "new" => OngoingPillBrush,
        _ => PaidPillBrush
    };

    public Brush ListStatusForeground => State?.ToLowerInvariant() switch
    {
        "cancel" => CancelledListFgBrush,
        _ => Brushes.White
    };

    public Brush KanbanStatusBackground => State?.ToLowerInvariant() switch
    {
        "cancel" => CancelledPillBrush,
        "draft" or "ongoing" or "new" => OngoingPillBrush,
        _ => PaidPillBrush
    };

    public Brush KanbanStatusForeground => Brushes.White;

    public Brush StatusBrush => State?.ToLowerInvariant() switch
    {
        "draft" or "ongoing" or "new" => OngoingPillBrush,
        "paid" or "done" or "invoiced" => ActiveGreenBrush,
        "cancel" => CancelledPillBrush,
        _ => ActiveGreenBrush
    };

    public Brush StatusSoftBrush => State?.ToLowerInvariant() switch
    {
        "draft" or "ongoing" or "new" => DraftTealSoftBrush,
        "paid" or "done" or "invoiced" => ActiveGreenSoftBrush,
        "cancel" => CancelledGraySoftBrush,
        _ => ActiveGreenSoftBrush
    };

    public bool IsCancelled => string.Equals(State, "cancel", StringComparison.OrdinalIgnoreCase);

    public bool IsStageNew => IsDraft;
    public bool IsStagePaid => string.Equals(State, "paid", StringComparison.OrdinalIgnoreCase);
    public bool IsStagePosted => string.Equals(State, "done", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(State, "invoiced", StringComparison.OrdinalIgnoreCase);
    public bool IsStageCancelled => IsCancelled;

    public Visibility NormalPipelineVisibility => IsCancelled ? Visibility.Collapsed : Visibility.Visible;
    public Visibility CancelledPipelineVisibility => IsCancelled ? Visibility.Visible : Visibility.Collapsed;

    public bool HasCashierAvatar => CashierAvatarBitmap != null;
    public bool HasNoCashierAvatar => CashierAvatarBitmap == null;

    public string CashierInitials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(CashierName)) return "C";
            var parts = CashierName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
            return $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}