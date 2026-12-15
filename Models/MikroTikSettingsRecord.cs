using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OdooPosLogin;

public record WifiVoucherData(
    string Code,
    decimal DurationHours,
    string DurationMode, // "usage" or "validity"
    int SharedUsers,
    string LoginUrl,
    DateTime CreatedAt)
{
    public string HoursDisplay => DurationHours == Math.Truncate(DurationHours)
        ? ((int)DurationHours).ToString()
        : DurationHours.ToString("0.##");

    public string DurationModeDisplay =>
        string.Equals(DurationMode, "validity", StringComparison.OrdinalIgnoreCase)
            ? "Validity"
            : "Usage";

    public string DurationDisplay => $"{HoursDisplay}h ({DurationModeDisplay})";
}

public class MikroTikSettingsRecord : INotifyPropertyChanged
{
    private string _host = "192.168.88.1";
    private string _protocol = "BinaryApi"; // "BinaryApi" (v6/v7) or "RestApi" (v7.1+)
    private int _port = 8728;
    private string _username = "admin";
    private string _password = string.Empty;
    private string _hotspotServer = "all";

    private string _codeComposition = "alphanumeric"; // "numbers", "letters", "alphanumeric"
    private int _codeLength = 6;
    private string _codePrefix = string.Empty;
    private string _authMode = "username_only"; // "username_only" or "username_and_password"

    private string _durationMode = "usage"; // "usage" or "validity"
    private decimal _durationHours = 2.0m;
    private int _sharedUsers = 1;
    private int _posTimeoutSeconds = 4;
    private string _loginUrl = "http://wifi.local/login";
    private string _voucherLayoutXml = GetDefaultVoucherXml();
    private string _productFilterMode = "include"; // "include" or "exclude"
    private string _selectedProductIdsCsv = string.Empty;

    public string Host
    {
        get => _host;
        set { if (_host != value) { _host = value; OnPropertyChanged(); } }
    }

    public string Protocol
    {
        get => _protocol;
        set { if (_protocol != value) { _protocol = string.IsNullOrWhiteSpace(value) ? "BinaryApi" : value; OnPropertyChanged(); } }
    }

    public int Port
    {
        get => _port;
        set { if (_port != value) { _port = value <= 0 ? 8728 : value; OnPropertyChanged(); } }
    }

    public string Username
    {
        get => _username;
        set { if (_username != value) { _username = value; OnPropertyChanged(); } }
    }

    public string Password
    {
        get => _password;
        set { if (_password != value) { _password = value; OnPropertyChanged(); } }
    }

    public string HotspotServer
    {
        get => _hotspotServer;
        set { if (_hotspotServer != value) { _hotspotServer = value; OnPropertyChanged(); } }
    }

    public string CodeComposition
    {
        get => _codeComposition;
        set { if (_codeComposition != value) { _codeComposition = string.IsNullOrWhiteSpace(value) ? "alphanumeric" : value; OnPropertyChanged(); } }
    }

    public int CodeLength
    {
        get => _codeLength;
        set { int c = Math.Clamp(value, 4, 16); if (_codeLength != c) { _codeLength = c; OnPropertyChanged(); } }
    }

    public string CodePrefix
    {
        get => _codePrefix;
        set { if (_codePrefix != value) { _codePrefix = value ?? string.Empty; OnPropertyChanged(); } }
    }

    public string AuthMode
    {
        get => _authMode;
        set { if (_authMode != value) { _authMode = string.IsNullOrWhiteSpace(value) ? "username_only" : value; OnPropertyChanged(); } }
    }

    public string DurationMode
    {
        get => _durationMode;
        set { if (_durationMode != value) { _durationMode = string.IsNullOrWhiteSpace(value) ? "usage" : value; OnPropertyChanged(); } }
    }

    public decimal DurationHours
    {
        get => _durationHours;
        set { decimal c = Math.Max(0.25m, value); if (_durationHours != c) { _durationHours = c; OnPropertyChanged(); } }
    }

    public int SharedUsers
    {
        get => _sharedUsers;
        set { int c = Math.Clamp(value, 1, 50); if (_sharedUsers != c) { _sharedUsers = c; OnPropertyChanged(); } }
    }

    public int PosTimeoutSeconds
    {
        get => _posTimeoutSeconds;
        set { int c = Math.Clamp(value, 1, 30); if (_posTimeoutSeconds != c) { _posTimeoutSeconds = c; OnPropertyChanged(); } }
    }

    public string LoginUrl
    {
        get => _loginUrl;
        set { if (_loginUrl != value) { _loginUrl = value ?? string.Empty; OnPropertyChanged(); } }
    }

    public string VoucherLayoutXml
    {
        get => _voucherLayoutXml;
        set { if (_voucherLayoutXml != value) { _voucherLayoutXml = value ?? string.Empty; OnPropertyChanged(); } }
    }

    public string ProductFilterMode
    {
        get => _productFilterMode;
        set
        {
            string normalized = string.Equals(value, "exclude", StringComparison.OrdinalIgnoreCase)
                ? "exclude"
                : "include";
            if (_productFilterMode != normalized)
            {
                _productFilterMode = normalized;
                OnPropertyChanged();
            }
        }
    }

    public string SelectedProductIdsCsv
    {
        get => _selectedProductIdsCsv;
        set
        {
            string normalized = value ?? string.Empty;
            if (_selectedProductIdsCsv != normalized)
            {
                _selectedProductIdsCsv = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectedProductIdsSet));
            }
        }
    }

    public HashSet<int> SelectedProductIdsSet
    {
        get
        {
            var set = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(_selectedProductIdsCsv)) return set;
            foreach (var part in _selectedProductIdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(part, out int id)) set.Add(id);
            }
            return set;
        }
    }

    /// <summary>
    /// Condition 3: Checks whether the order contains eligible products for a Wi-Fi voucher.
    /// </summary>
    public bool OrderQualifiesForWifiVoucher(IEnumerable<PosCartItem> cartItems)
    {
        var selectedIds = SelectedProductIdsSet;
        if (string.Equals(ProductFilterMode, "exclude", StringComparison.OrdinalIgnoreCase))
        {
            return cartItems.Any(item =>
            {
                int key = item.ProductOdooId ?? (int)item.Product.Id;
                return !selectedIds.Contains(key);
            });
        }

        // "include" (Selected Products Only): at least one item in the cart must be selected
        if (selectedIds.Count == 0)
            return false;

        return cartItems.Any(item =>
        {
            int key = item.ProductOdooId ?? (int)item.Product.Id;
            return selectedIds.Contains(key);
        });
    }

    public static string GetDefaultVoucherXml() =>
        """
        <div class="pos-wifi-voucher" style="text-align:center; border-top:1.5px dashed #000; padding-top:8px; margin-top:8px;">
            <div style="font-size:13px; font-weight:bold; margin-bottom:4px;">FREE WI-FI ACCESS</div>
            <div style="font-size:11.5px; margin-bottom:2px;">Voucher Code:</div>
            <div style="font-size:19px; font-weight:bold; margin-bottom:4px;"><t t-esc="voucher.code"/></div>
            <div style="font-size:11px;">Duration: <t t-esc="voucher.duration"/>  •  Users: <t t-esc="voucher.shared_users"/></div>
            <div style="font-size:11px; margin-top:2px;">Login: <t t-esc="voucher.login_url"/></div>
        </div>
        """;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? propName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public class MikroTikSelectableProductItem : INotifyPropertyChanged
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
