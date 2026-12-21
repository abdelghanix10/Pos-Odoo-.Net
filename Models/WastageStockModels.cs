using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace OdooPosLogin;

public class WastageSelectableProductItem : INotifyPropertyChanged
{
    private bool _isSelected;
    public int ProductKey { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string PriceDisplay { get; set; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public class PosWastageLineItem : INotifyPropertyChanged
{
    private decimal _previousQty;
    private decimal _remainingQty;

    public ProductRecord Product { get; }
    public long ProductLocalId => Product.Id;
    public int? ProductOdooId => Product.OdooId;
    public string ProductName => Product.Name;
    public string UomName => string.IsNullOrWhiteSpace(Product.UomName) ? "Units" : Product.UomName;
    public bool IsStorable => Product.TrackInventory;

    public PosWastageLineItem(ProductRecord product)
    {
        Product = product;
        _previousQty = product.QtyAvailable;
        _remainingQty = Math.Max(0m, product.QtyAvailable);
    }

    public decimal PreviousQty
    {
        get => _previousQty;
        set { if (_previousQty != value) { _previousQty = value; OnPropertyChanged(); OnPropertyChanged(nameof(PreviousQtyDisplay)); } }
    }

    // Kept as 0 for backward compatibility with SQLite schema; Odoo calculates loss automatically
    public decimal WastageQty => 0m;

    public decimal RemainingQty
    {
        get => _remainingQty;
        set
        {
            decimal clean = Math.Max(0m, Math.Round(value, 2));
            if (_remainingQty != clean)
            {
                _remainingQty = clean;
                OnPropertyChanged();
                OnPropertyChanged(nameof(RemainingQtyText));
            }
        }
    }

    public string PreviousQtyDisplay => $"{_previousQty:0.##} {UomName}";

    public string RemainingQtyText
    {
        get => _remainingQty.ToString("0.##", CultureInfo.InvariantCulture);
        set
        {
            if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
                RemainingQty = parsed;
            else if (string.IsNullOrWhiteSpace(value))
                RemainingQty = 0m;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public record WastageLineSyncPayload(
    int? ProductOdooId,
    long ProductLocalId,
    string ProductName,
    decimal PreviousQty,
    decimal WastageQty,
    decimal RemainingQty
);

public record WastageStockSyncPayload(
    string ReportUuid,
    long LocalReportId,
    int ConfigOdooId,
    string PosConfigName,
    int? SessionOdooId,
    string SessionName,
    int? UserId,
    string CashierName,
    DateTime CreatedAt,
    string Notes,
    List<WastageLineSyncPayload> Lines
);

// ==================== DASHBOARD: INVENTORY TRACKING ====================

public class LocalProductStockRecord
{
    public long Id { get; set; }
    public long ProductLocalId { get; set; }
    public int? ProductOdooId { get; set; }
    public long? ReportId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal CurrentStock { get; set; }
    public string UomName { get; set; } = "Units";
    public string PosConfigName { get; set; } = string.Empty;
    public string CashierName { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    public bool IsSynced { get; set; }
    public BitmapSource? ImageBitmap { get; set; }

    public bool HasImage => ImageBitmap != null;
    public bool HasNoImage => ImageBitmap == null;
    public string StockDisplay => $"{CurrentStock:0.##} {UomName}";
    public string UpdatedAtDisplay => UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    public string UpdatedTimeDisplay => UpdatedAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public string SyncStatusText => IsSynced ? "Synced" : "Pending";
}

public class LocalStockDayGroup : INotifyPropertyChanged
{
    private bool _isExpanded = true;

    public DateTime Date { get; init; }
    public string DayTitle { get; init; } = string.Empty;
    public ObservableCollection<LocalProductStockRecord> Items { get; } = [];

    public int Count => Items.Count;
    public string CountDisplay => Count == 1 ? "1 entry" : $"{Count} entries";

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded != value)
            {
                _isExpanded = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Chevron));
                OnPropertyChanged(nameof(ItemsVisibility));
            }
        }
    }

    public string Chevron => _isExpanded ? "▾" : "▸";
    public Visibility ItemsVisibility => _isExpanded ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? propName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public class InventoryMoveHistoryRecord
{
    public long Id { get; set; }
    public int? OdooId { get; set; }
    public DateTime? MoveDate { get; set; }
    public string Reference { get; set; } = string.Empty;
    public int? ProductOdooId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string FromLocation { get; set; } = string.Empty;
    public string ToLocation { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string UomName { get; set; } = "Units";
    public string State { get; set; } = "done";
    public BitmapSource? ImageBitmap { get; set; }

    public bool HasImage => ImageBitmap != null;
    public bool HasNoImage => ImageBitmap == null;
    public string MoveDateDisplay => MoveDate.HasValue ? MoveDate.Value.ToString("MMM d, h:mm tt") : "—";
    public string QuantityDisplay => $"{Quantity:0.00}";
    public bool IsIncomingToStock => ToLocation.Contains("Stock", StringComparison.OrdinalIgnoreCase);
}

// ==================== REMAINING STOCK RECEIPT TEMPLATE DATA ====================

public sealed class StockReportLine
{
    public string ProductName { get; init; } = string.Empty;
    public string RemainingQty { get; init; } = string.Empty;
}

public sealed class StockReportInfo
{
    public string Shop { get; init; } = string.Empty;
    public string Cashier { get; init; } = string.Empty;
    public string Date { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
    public List<StockReportLine> Lines { get; init; } = [];
    public int TotalItems => Lines.Count;
}

