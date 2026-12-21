using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OdooPosLogin;

public class PosSettingsViewModel : INotifyPropertyChanged
{
    private PosConfigRecord? _selectedConfig;
    private bool _isLoading;
    private string _statusMessage = string.Empty;
    private bool _isReceiptDesignsSubTabSelected;

    // 1. Payment Methods
    private string? _paymentMethodToAdd;

    // 2. One-click Payment (Single Select, Synced from Odoo)
    private bool _isOneClickPaymentEnabled;
    private string? _oneClickMethodToAdd;
    private string _selectedOneClickPaymentMethod = "Cash";

    // 3. Restrict Categories
    private bool _isRestrictCategoriesEnabled;
    private string? _categoryToAdd;

    // 4. Variants
    private bool _isVariantsEnabled = true;

    // 5. Automatic Receipt Printing
    private bool _isAutomaticReceiptPrintingEnabled;

    // 6. Prevent Line Merging
    private bool _isPreventLineMergingEnabled;

    // 7. Print Last Receipt
    private bool _isPrintLastReceiptEnabled;
    private ReceiptDesignRecord? _selectedLastReceiptDesign;
    private bool _isPrintButtonEnabled = true;
    private ReceiptDesignRecord? _selectedPrintButtonReceiptDesign;

    // 8. Custom Order Receipts
    private bool _isCustomOrderReceiptsEnabled;
    private ReceiptDesignRecord? _selectedCustomOrderReceiptDesign;

    // 9. Hide Opening Cash Control
    private bool _isHideOpeningCashControlEnabled;
    private string _defaultOpeningCashAmountText = "0.00";

    // 10. Second Receipt
    private bool _isSecondReceiptEnabled;
    private ReceiptDesignRecord? _selectedSecondReceiptDesign;

    // 11. Hide Closing Register & Custom Sales Receipt
    private bool _isHideClosingRegisterEnabled;
    private ReceiptDesignRecord? _selectedCustomSalesReceiptDesign;

    // 12. Hide Review Orders
    private bool _isHideReviewOrdersEnabled;
    private bool _isHideProductPriceEnabled;
    private bool _isShowCashChangeEnabled = true;
    private bool _isToastNotificationsEnabled = true;
    private bool _isWifiVoucherEnabled;
    private bool _isPrintWifiVoucherButtonEnabled;
    private bool _isWastageStockEnabled;
    private bool _isWastageRestrictProductsEnabled;
    private bool _isWastagePrintReceiptEnabled = true;
    private ReceiptDesignRecord? _selectedWastageReceiptDesign;
    private string _wastageProductSearchText = string.Empty;

    // 13. Numbers first, or products
    private string _numbersFirstOrProducts = "products";
    private string _posLayout = "standard";
    private string _paymentLayout = "standard";
    private string _posAppLayout = "odoo";

    // Receipt Designs Editor
    private ReceiptDesignRecord? _editingReceiptDesign;
    private string _designEditorName = string.Empty;
    private bool _designEditorOpenCashDrawerOnly;
    private bool _designEditorIncludeWifiVoucher;
    private MikroTikSettingsRecord? _mikrotikSettingsForPreview;
    private string _designEditorReceiptXml = string.Empty;
    // Operating Company & Live Preview state
    private CompanyRecord? _operatingCompany;
    private bool _printHeaderLogo = true;
    private string _paperWidth = "80mm";
    private string _defaultPrinterName = string.Empty;
    private BitmapSource? _livePreviewBitmap;
    private string? _livePreviewError;
    private readonly DispatcherTimer _previewDebounceTimer;

    private List<string> _allPaymentMethodNames = [];
    private List<string> _allCategoryNames = [];

    public ObservableCollection<PosConfigRecord> PosConfigs { get; } = [];
    public ObservableCollection<string> SelectedPaymentMethodTags { get; } = [];
    public ObservableCollection<string> AvailablePaymentMethodsToAdd { get; } = [];

    public ObservableCollection<string> SelectedOneClickPaymentTags { get; } = [];
    public ObservableCollection<string> AvailableOneClickMethodsToAdd { get; } = [];
    public ObservableCollection<string> AvailableOneClickMethods { get; } = [];

    public ObservableCollection<string> SelectedCategoryTags { get; } = [];
    public ObservableCollection<string> AvailableCategoriesToAdd { get; } = [];

    public ObservableCollection<ReceiptDesignRecord> ReceiptDesigns { get; } = [];

    public ObservableCollection<WastageSelectableProductItem> FilteredWastageSelectableProducts { get; } = [];
    private readonly List<WastageSelectableProductItem> _allWastageSelectableProducts = [];

    public ICommand SelectAllWastageProductsCommand { get; }
    public ICommand ClearAllWastageProductsCommand { get; }

    public event Action? NavigateToPaymentMethodsRequested;
    public event Action? NavigateToCategoriesRequested;
    public event Action? NavigateToAttributesRequested;
    public event Action? NavigateToReceiptDesignsRequested;
    public event Action? SettingsSaved;

    public ICommand SaveSettingsCommand { get; }
    public ICommand DiscardSettingsCommand { get; }
    public ICommand RemovePaymentMethodTagCommand { get; }
    public ICommand AddPaymentMethodTagCommand { get; }
    public ICommand RemoveOneClickMethodTagCommand { get; }
    public ICommand AddOneClickMethodTagCommand { get; }
    public ICommand RemoveCategoryTagCommand { get; }
    public ICommand AddCategoryTagCommand { get; }

    public ICommand OpenPaymentMethodsLinkCommand { get; }
    public ICommand OpenCategoriesLinkCommand { get; }
    public ICommand OpenAttributesLinkCommand { get; }
    public ICommand OpenReceiptDesignsTabCommand { get; }
    public ICommand OpenPosSettingsTabCommand { get; }

    public ICommand SelectReceiptDesignCommand { get; }
    public ICommand NewReceiptDesignCommand { get; }
    public ICommand SaveReceiptDesignCommand { get; }
    public ICommand DeleteReceiptDesignCommand { get; }
    public ICommand LoadDefaultXmlTemplateCommand { get; }

    public PosSettingsViewModel()
    {
        _previewDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _previewDebounceTimer.Tick += (_, _) =>
        {
            _previewDebounceTimer.Stop();
            RefreshLivePreviewNow();
        };

        CurrencyFormatter.CurrencyChanged += () => OnPropertyChanged(nameof(CurrencySymbol));
        SaveSettingsCommand = new RelayCommand(async _ => await SaveCurrentConfigSettingsAsync(showFeedback: true));
        DiscardSettingsCommand = new RelayCommand(async _ => await LoadDataAsync(_selectedConfig?.OdooId));

        RemovePaymentMethodTagCommand = new RelayCommand(p =>
        {
            if (p is string name && SelectedPaymentMethodTags.Remove(name))
            {
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        AddPaymentMethodTagCommand = new RelayCommand(p =>
        {
            string? name = p as string ?? PaymentMethodToAdd;
            if (!string.IsNullOrWhiteSpace(name) && !SelectedPaymentMethodTags.Contains(name))
            {
                SelectedPaymentMethodTags.Add(name);
                PaymentMethodToAdd = null;
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        RemoveOneClickMethodTagCommand = new RelayCommand(p =>
        {
            if (p is string name && SelectedOneClickPaymentTags.Remove(name))
            {
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        AddOneClickMethodTagCommand = new RelayCommand(p =>
        {
            string? name = p as string ?? OneClickMethodToAdd;
            if (!string.IsNullOrWhiteSpace(name) && !SelectedOneClickPaymentTags.Contains(name))
            {
                SelectedOneClickPaymentTags.Add(name);
                OneClickMethodToAdd = null;
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        RemoveCategoryTagCommand = new RelayCommand(p =>
        {
            if (p is string name && SelectedCategoryTags.Remove(name))
            {
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        AddCategoryTagCommand = new RelayCommand(p =>
        {
            string? name = p as string ?? CategoryToAdd;
            if (!string.IsNullOrWhiteSpace(name) && !SelectedCategoryTags.Contains(name))
            {
                SelectedCategoryTags.Add(name);
                CategoryToAdd = null;
                RefreshAvailableDropdowns();
                _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
            }
        });

        OpenPaymentMethodsLinkCommand = new RelayCommand(_ => NavigateToPaymentMethodsRequested?.Invoke());
        OpenCategoriesLinkCommand = new RelayCommand(_ => NavigateToCategoriesRequested?.Invoke());
        OpenAttributesLinkCommand = new RelayCommand(_ => NavigateToAttributesRequested?.Invoke());
        OpenReceiptDesignsTabCommand = new RelayCommand(_ =>
        {
            IsReceiptDesignsSubTabSelected = true;
            NavigateToReceiptDesignsRequested?.Invoke();
        });
        OpenPosSettingsTabCommand = new RelayCommand(_ => IsReceiptDesignsSubTabSelected = false);

        SelectReceiptDesignCommand = new RelayCommand(p =>
        {
            if (p is ReceiptDesignRecord design)
            {
                EditingReceiptDesign = design;
            }
        });

        NewReceiptDesignCommand = new RelayCommand(_ => CreateNewReceiptDesign());
        SaveReceiptDesignCommand = new RelayCommand(async _ => await SaveReceiptDesignAsync());
        DeleteReceiptDesignCommand = new RelayCommand(async p => await DeleteReceiptDesignAsync(p as ReceiptDesignRecord ?? EditingReceiptDesign));

        SelectAllWastageProductsCommand = new RelayCommand(_ =>
        {
            foreach (var item in FilteredWastageSelectableProducts) item.IsSelected = true;
            OnPropertyChanged(nameof(WastageSelectedCountText));
            AutoSaveIfLoaded();
        });
        ClearAllWastageProductsCommand = new RelayCommand(_ =>
        {
            foreach (var item in _allWastageSelectableProducts) item.IsSelected = false;
            OnPropertyChanged(nameof(WastageSelectedCountText));
            AutoSaveIfLoaded();
        });
        LoadDefaultXmlTemplateCommand = new RelayCommand(_ =>
        {
            DesignEditorReceiptXml = GetDefaultXmlForDesign(EditingReceiptDesign);
            StatusMessage = $"Default XML restored for \"{EditingReceiptDesign?.Name ?? "Receipt Design"}\". Click 'Save Receipt Design' to persist.";
            _ = ClearStatusAfterDelayAsync();
        });
    }

    private static string GetDefaultXmlForDesign(ReceiptDesignRecord? design)
    {
        if (design == null)
            return ReceiptDesignRecord.GetDefaultXmlTemplate();

        if (design.OpenCashDrawerOnly || design.Name.Contains("Drawer", StringComparison.OrdinalIgnoreCase))
            return "<receipt open-cashdrawer=\"true\" />";

        if (design.Name.Contains("Pastry", StringComparison.OrdinalIgnoreCase))
            return ReceiptTemplateService.GetPastryDefaultXml();

        if (design.Name.Contains("Cafe", StringComparison.OrdinalIgnoreCase))
            return ReceiptTemplateService.GetCafeDefaultXml();

        if (design.Name.Contains("Sales Details", StringComparison.OrdinalIgnoreCase) ||
            design.Name.Contains("Sale Details", StringComparison.OrdinalIgnoreCase))
            return ReceiptTemplateService.GetSaleDetailsReportDefaultXml();

        if (design.Name.Contains("Second", StringComparison.OrdinalIgnoreCase))
            return ReceiptTemplateService.GetSecondReceiptDefaultXml();

        return ReceiptDesignRecord.GetDefaultXmlTemplate();
    }

    public bool IsReceiptDesignsSubTabSelected
    {
        get => _isReceiptDesignsSubTabSelected;
        set
        {
            if (_isReceiptDesignsSubTabSelected != value)
            {
                _isReceiptDesignsSubTabSelected = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PosSettingsSubTabVisibility));
                OnPropertyChanged(nameof(ReceiptDesignsSubTabVisibility));
            }
        }
    }

    public Visibility PosSettingsSubTabVisibility => _isReceiptDesignsSubTabSelected ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ReceiptDesignsSubTabVisibility => _isReceiptDesignsSubTabSelected ? Visibility.Visible : Visibility.Collapsed;

    public PosConfigRecord? SelectedConfig
    {
        get => _selectedConfig;
        set
        {
            if (_selectedConfig != value)
            {
                _selectedConfig = value;
                OnPropertyChanged();
                LoadConfigIntoForm(_selectedConfig);
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(_statusMessage);

    public string? PaymentMethodToAdd
    {
        get => _paymentMethodToAdd;
        set
        {
            if (_paymentMethodToAdd != value)
            {
                _paymentMethodToAdd = value;
                OnPropertyChanged();
                if (!string.IsNullOrWhiteSpace(value) && !SelectedPaymentMethodTags.Contains(value))
                {
                    SelectedPaymentMethodTags.Add(value);
                    _paymentMethodToAdd = null;
                    OnPropertyChanged();
                    RefreshAvailableDropdowns();
                    _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
                }
            }
        }
    }

    public bool IsOneClickPaymentEnabled
    {
        get => _isOneClickPaymentEnabled;
        set
        {
            if (_isOneClickPaymentEnabled != value)
            {
                _isOneClickPaymentEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OneClickPaymentDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility OneClickPaymentDetailsVisibility => _isOneClickPaymentEnabled ? Visibility.Visible : Visibility.Collapsed;

    public string SelectedOneClickPaymentMethod
    {
        get => _selectedOneClickPaymentMethod;
        set
        {
            if (_selectedOneClickPaymentMethod != value)
            {
                _selectedOneClickPaymentMethod = value ?? "Cash";
                OnPropertyChanged();
            }
        }
    }

    public string? OneClickMethodToAdd
    {
        get => _oneClickMethodToAdd;
        set
        {
            if (_oneClickMethodToAdd != value)
            {
                _oneClickMethodToAdd = value;
                OnPropertyChanged();
                if (!string.IsNullOrWhiteSpace(value) && !SelectedOneClickPaymentTags.Contains(value))
                {
                    SelectedOneClickPaymentTags.Add(value);
                    _oneClickMethodToAdd = null;
                    OnPropertyChanged();
                    RefreshAvailableDropdowns();
                    _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
                }
            }
        }
    }

    public bool IsRestrictCategoriesEnabled
    {
        get => _isRestrictCategoriesEnabled;
        set
        {
            if (_isRestrictCategoriesEnabled != value)
            {
                _isRestrictCategoriesEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(RestrictCategoriesDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility RestrictCategoriesDetailsVisibility => _isRestrictCategoriesEnabled ? Visibility.Visible : Visibility.Collapsed;

    public string? CategoryToAdd
    {
        get => _categoryToAdd;
        set
        {
            if (_categoryToAdd != value)
            {
                _categoryToAdd = value;
                OnPropertyChanged();
                if (!string.IsNullOrWhiteSpace(value) && !SelectedCategoryTags.Contains(value))
                {
                    SelectedCategoryTags.Add(value);
                    _categoryToAdd = null;
                    OnPropertyChanged();
                    RefreshAvailableDropdowns();
                    _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
                }
            }
        }
    }

    public bool IsVariantsEnabled
    {
        get => _isVariantsEnabled;
        set
        {
            if (_isVariantsEnabled != value)
            {
                _isVariantsEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VariantsDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility VariantsDetailsVisibility => _isVariantsEnabled ? Visibility.Visible : Visibility.Collapsed;

    public bool IsAutomaticReceiptPrintingEnabled
    {
        get => _isAutomaticReceiptPrintingEnabled;
        set
        {
            if (_isAutomaticReceiptPrintingEnabled != value)
            {
                _isAutomaticReceiptPrintingEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsPreventLineMergingEnabled
    {
        get => _isPreventLineMergingEnabled;
        set
        {
            if (_isPreventLineMergingEnabled != value)
            {
                _isPreventLineMergingEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsPrintLastReceiptEnabled
    {
        get => _isPrintLastReceiptEnabled;
        set
        {
            if (_isPrintLastReceiptEnabled != value)
            {
                _isPrintLastReceiptEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PrintLastReceiptDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility PrintLastReceiptDetailsVisibility => _isPrintLastReceiptEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedLastReceiptDesign
    {
        get => _selectedLastReceiptDesign;
        set
        {
            if (_selectedLastReceiptDesign != value)
            {
                _selectedLastReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsPrintButtonEnabled
    {
        get => _isPrintButtonEnabled;
        set
        {
            if (_isPrintButtonEnabled != value)
            {
                _isPrintButtonEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PrintButtonDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility PrintButtonDetailsVisibility => _isPrintButtonEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedPrintButtonReceiptDesign
    {
        get => _selectedPrintButtonReceiptDesign;
        set
        {
            if (_selectedPrintButtonReceiptDesign != value)
            {
                _selectedPrintButtonReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsCustomOrderReceiptsEnabled
    {
        get => _isCustomOrderReceiptsEnabled;
        set
        {
            if (_isCustomOrderReceiptsEnabled != value)
            {
                _isCustomOrderReceiptsEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CustomOrderReceiptsDetailsVisibility));
                if (_isCustomOrderReceiptsEnabled && _selectedCustomOrderReceiptDesign == null && ReceiptDesigns.Count > 0)
                {
                    SelectedCustomOrderReceiptDesign = ReceiptDesigns[0];
                }
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility CustomOrderReceiptsDetailsVisibility => _isCustomOrderReceiptsEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedCustomOrderReceiptDesign
    {
        get => _selectedCustomOrderReceiptDesign;
        set
        {
            if (_selectedCustomOrderReceiptDesign != value)
            {
                _selectedCustomOrderReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsHideOpeningCashControlEnabled
    {
        get => _isHideOpeningCashControlEnabled;
        set
        {
            if (_isHideOpeningCashControlEnabled != value)
            {
                _isHideOpeningCashControlEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HideOpeningCashControlDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility HideOpeningCashControlDetailsVisibility => _isHideOpeningCashControlEnabled ? Visibility.Visible : Visibility.Collapsed;

    public string CurrencySymbol => CurrencyFormatter.CurrentCurrency;

    public string DefaultOpeningCashAmountText
    {
        get => _defaultOpeningCashAmountText;
        set
        {
            if (_defaultOpeningCashAmountText != value)
            {
                _defaultOpeningCashAmountText = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsSecondReceiptEnabled
    {
        get => _isSecondReceiptEnabled;
        set
        {
            if (_isSecondReceiptEnabled != value)
            {
                _isSecondReceiptEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SecondReceiptDetailsVisibility));
                if (_isSecondReceiptEnabled && _selectedSecondReceiptDesign == null && ReceiptDesigns.Count > 0)
                {
                    SelectedSecondReceiptDesign = ReceiptDesigns.Count > 1 ? ReceiptDesigns[1] : ReceiptDesigns[0];
                }
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility SecondReceiptDetailsVisibility => _isSecondReceiptEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedSecondReceiptDesign
    {
        get => _selectedSecondReceiptDesign;
        set
        {
            if (_selectedSecondReceiptDesign != value)
            {
                _selectedSecondReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsHideClosingRegisterEnabled
    {
        get => _isHideClosingRegisterEnabled;
        set
        {
            if (_isHideClosingRegisterEnabled != value)
            {
                _isHideClosingRegisterEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CustomSalesReceiptDetailsVisibility));
                if (_isHideClosingRegisterEnabled && _selectedCustomSalesReceiptDesign == null && ReceiptDesigns.Count > 0)
                {
                    SelectedCustomSalesReceiptDesign = ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Sales Details", StringComparison.OrdinalIgnoreCase)) ?? ReceiptDesigns[0];
                }
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility CustomSalesReceiptDetailsVisibility => _isHideClosingRegisterEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedCustomSalesReceiptDesign
    {
        get => _selectedCustomSalesReceiptDesign;
        set
        {
            if (_selectedCustomSalesReceiptDesign != value)
            {
                _selectedCustomSalesReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsHideReviewOrdersEnabled
    {
        get => _isHideReviewOrdersEnabled;
        set
        {
            if (_isHideReviewOrdersEnabled != value)
            {
                _isHideReviewOrdersEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsHideProductPriceEnabled
    {
        get => _isHideProductPriceEnabled;
        set
        {
            if (_isHideProductPriceEnabled != value)
            {
                _isHideProductPriceEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsShowCashChangeEnabled
    {
        get => _isShowCashChangeEnabled;
        set
        {
            if (_isShowCashChangeEnabled != value)
            {
                _isShowCashChangeEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsToastNotificationsEnabled
    {
        get => _isToastNotificationsEnabled;
        set
        {
            if (_isToastNotificationsEnabled != value)
            {
                _isToastNotificationsEnabled = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsWifiVoucherEnabled
    {
        get => _isWifiVoucherEnabled;
        set { if (_isWifiVoucherEnabled != value) { _isWifiVoucherEnabled = value; OnPropertyChanged(); AutoSaveIfLoaded(); } }
    }

    public bool IsPrintWifiVoucherButtonEnabled
    {
        get => _isPrintWifiVoucherButtonEnabled;
        set { if (_isPrintWifiVoucherButtonEnabled != value) { _isPrintWifiVoucherButtonEnabled = value; OnPropertyChanged(); AutoSaveIfLoaded(); } }
    }

    public bool IsWastageStockEnabled
    {
        get => _isWastageStockEnabled;
        set
        {
            if (_isWastageStockEnabled != value)
            {
                _isWastageStockEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WastageStockDetailsVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility WastageStockDetailsVisibility =>
        _isWastageStockEnabled ? Visibility.Visible : Visibility.Collapsed;

    public bool IsWastageRestrictProductsEnabled
    {
        get => _isWastageRestrictProductsEnabled;
        set
        {
            if (_isWastageRestrictProductsEnabled != value)
            {
                _isWastageRestrictProductsEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WastageProductChecklistVisibility));
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility WastageProductChecklistVisibility =>
        (_isWastageStockEnabled && _isWastageRestrictProductsEnabled) ? Visibility.Visible : Visibility.Collapsed;

    public bool IsWastagePrintReceiptEnabled
    {
        get => _isWastagePrintReceiptEnabled;
        set
        {
            if (_isWastagePrintReceiptEnabled != value)
            {
                _isWastagePrintReceiptEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WastageReceiptDesignVisibility));
                if (_isWastagePrintReceiptEnabled && _selectedWastageReceiptDesign == null && ReceiptDesigns.Count > 0)
                {
                    SelectedWastageReceiptDesign =
                        ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Remaining Stock", StringComparison.OrdinalIgnoreCase))
                        ?? ReceiptDesigns[0];
                }
                AutoSaveIfLoaded();
            }
        }
    }

    public Visibility WastageReceiptDesignVisibility =>
        _isWastagePrintReceiptEnabled ? Visibility.Visible : Visibility.Collapsed;

    public ReceiptDesignRecord? SelectedWastageReceiptDesign
    {
        get => _selectedWastageReceiptDesign;
        set
        {
            if (_selectedWastageReceiptDesign != value)
            {
                _selectedWastageReceiptDesign = value;
                OnPropertyChanged();
                AutoSaveIfLoaded();
            }
        }
    }

    public string WastageProductSearchText
    {
        get => _wastageProductSearchText;
        set
        {
            if (_wastageProductSearchText != value)
            {
                _wastageProductSearchText = value ?? string.Empty;
                OnPropertyChanged();
                RefreshWastageProductFilter();
            }
        }
    }

    public string WastageSelectedCountText =>
        $"{_allWastageSelectableProducts.Count(p => p.IsSelected)} selected";

    private void RefreshWastageProductFilter()
    {
        string q = _wastageProductSearchText.Trim();
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _allWastageSelectableProducts
            : _allWastageSelectableProducts.Where(p =>
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.CategoryName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        FilteredWastageSelectableProducts.Clear();
        foreach (var item in filtered) FilteredWastageSelectableProducts.Add(item);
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
                OnPropertyChanged(nameof(IsProductsFirst));
                OnPropertyChanged(nameof(IsNumbersFirst));
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsProductsFirst
    {
        get => string.Equals(_numbersFirstOrProducts, "products", StringComparison.OrdinalIgnoreCase);
        set { if (value) NumbersFirstOrProducts = "products"; }
    }

    public bool IsNumbersFirst
    {
        get => string.Equals(_numbersFirstOrProducts, "numbers", StringComparison.OrdinalIgnoreCase);
        set { if (value) NumbersFirstOrProducts = "numbers"; }
    }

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
                OnPropertyChanged(nameof(IsStandardLayoutSelected));
                OnPropertyChanged(nameof(IsSplitLayoutSelected));
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsStandardLayoutSelected
    {
        get => !string.Equals(_posLayout, "split", StringComparison.OrdinalIgnoreCase);
        set { if (value) PosLayout = "standard"; }
    }

    public bool IsSplitLayoutSelected
    {
        get => string.Equals(_posLayout, "split", StringComparison.OrdinalIgnoreCase);
        set { if (value) PosLayout = "split"; }
    }

    // 15. POS Payment View Layout ("standard" or "centered")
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
                OnPropertyChanged(nameof(IsStandardPaymentLayoutSelected));
                OnPropertyChanged(nameof(IsCenteredPaymentLayoutSelected));
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsStandardPaymentLayoutSelected
    {
        get => !string.Equals(_paymentLayout, "centered", StringComparison.OrdinalIgnoreCase);
        set { if (value) PaymentLayout = "standard"; }
    }

    public bool IsCenteredPaymentLayoutSelected
    {
        get => string.Equals(_paymentLayout, "centered", StringComparison.OrdinalIgnoreCase);
        set { if (value) PaymentLayout = "centered"; }
    }

    // 16. POS Interface Layout ("odoo" or "unicenta")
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
                OnPropertyChanged(nameof(IsOdooAppLayoutSelected));
                OnPropertyChanged(nameof(IsUnicentaLayoutSelected));
                OnPropertyChanged(nameof(OdooLayoutSettingsVisibility));
                OnPropertyChanged(nameof(OdooLayoutSpacerHeight));
                AutoSaveIfLoaded();
            }
        }
    }

    public bool IsOdooAppLayoutSelected
    {
        get => !string.Equals(_posAppLayout, "unicenta", StringComparison.OrdinalIgnoreCase);
        set { if (value) PosAppLayout = "odoo"; }
    }

    public bool IsUnicentaLayoutSelected
    {
        get => string.Equals(_posAppLayout, "unicenta", StringComparison.OrdinalIgnoreCase);
        set { if (value) PosAppLayout = "unicenta"; }
    }

    public Visibility OdooLayoutSettingsVisibility =>
        IsOdooAppLayoutSelected ? Visibility.Visible : Visibility.Collapsed;

    // Collapses the spacer rows around the Odoo-only block so Unicenta leaves no vertical gap.
    public GridLength OdooLayoutSpacerHeight =>
        IsOdooAppLayoutSelected ? new GridLength(20) : new GridLength(0);

    // =========================================================================
    // RECEIPT DESIGNS EDITOR PROPERTIES
    // =========================================================================
    public BitmapSource? LivePreviewBitmap
    {
        get => _livePreviewBitmap;
        private set { if (_livePreviewBitmap != value) { _livePreviewBitmap = value; OnPropertyChanged(); } }
    }

    public string? LivePreviewError
    {
        get => _livePreviewError;
        private set
        {
            if (_livePreviewError != value)
            {
                _livePreviewError = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLivePreviewError));
            }
        }
    }

    public bool HasLivePreviewError => !string.IsNullOrWhiteSpace(_livePreviewError);
    public string OperatingCompanyDisplay => _operatingCompany?.Name ?? "No Operating Company";
    public string PaperWidthDisplay => PosPrinterService.FormatPaperWidthDisplay(_paperWidth, _defaultPrinterName);
    public bool IsPreviewCashDrawerOnly => _designEditorOpenCashDrawerOnly;

    public ReceiptDesignRecord? EditingReceiptDesign
    {
        get => _editingReceiptDesign;
        set
        {
            if (_editingReceiptDesign != value)
            {
                foreach (var item in ReceiptDesigns)
                    item.IsSelected = ReferenceEquals(item, value);

                _editingReceiptDesign = value;
                OnPropertyChanged();
                if (value != null)
                {
                    _designEditorName = value.Name;
                    _designEditorOpenCashDrawerOnly = value.OpenCashDrawerOnly;
                    _designEditorIncludeWifiVoucher = value.IncludeWifiVoucher;
                    _designEditorReceiptXml = value.ReceiptXml;
                    OnPropertyChanged(nameof(DesignEditorName));
                    OnPropertyChanged(nameof(DesignEditorOpenCashDrawerOnly));
                    OnPropertyChanged(nameof(DesignEditorIncludeWifiVoucher));
                    OnPropertyChanged(nameof(IsPreviewCashDrawerOnly));
                    OnPropertyChanged(nameof(DesignEditorReceiptXml));
                    RefreshLivePreviewNow();
                }
            }
        }
    }

    public string DesignEditorName
    {
        get => _designEditorName;
        set { if (_designEditorName != value) { _designEditorName = value; OnPropertyChanged(); ScheduleLivePreviewRefresh(); } }
    }

    public bool DesignEditorOpenCashDrawerOnly
    {
        get => _designEditorOpenCashDrawerOnly;
        set
        {
            if (_designEditorOpenCashDrawerOnly != value)
            {
                _designEditorOpenCashDrawerOnly = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsPreviewCashDrawerOnly));
                RefreshLivePreviewNow();
            }
        }
    }

    public bool DesignEditorIncludeWifiVoucher
    {
        get => _designEditorIncludeWifiVoucher;
        set
        {
            if (_designEditorIncludeWifiVoucher != value)
            {
                _designEditorIncludeWifiVoucher = value;
                OnPropertyChanged();
                ScheduleLivePreviewRefresh();
            }
        }
    }

    public string DesignEditorReceiptXml
    {
        get => _designEditorReceiptXml;
        set { if (_designEditorReceiptXml != value) { _designEditorReceiptXml = value; OnPropertyChanged(); ScheduleLivePreviewRefresh(); } }
    }

    private void ScheduleLivePreviewRefresh()
    {
        _previewDebounceTimer.Stop();
        _previewDebounceTimer.Start();
    }

    public void RefreshLivePreviewNow()
    {
        _previewDebounceTimer.Stop();
        if (DesignEditorOpenCashDrawerOnly)
        {
            LivePreviewBitmap = null;
            LivePreviewError = null;
            return;
        }

        int dotWidth = PosPrinterService.GetPrinterDotWidth(_paperWidth, _defaultPrinterName);
        var (bmp, err) = ReceiptBitmapRenderer.RenderLivePreview(
            DesignEditorReceiptXml,
            DesignEditorName,
            DesignEditorOpenCashDrawerOnly,
            _operatingCompany,
            _printHeaderLogo,
            dotWidth,
            DesignEditorIncludeWifiVoucher,
            _mikrotikSettingsForPreview);

        if (bmp != null)
            LivePreviewBitmap = bmp;
        LivePreviewError = err;
    }

    private void AutoSaveIfLoaded()
    {
        if (!_isLoading && _selectedConfig != null)
        {
            _ = SaveCurrentConfigSettingsAsync(showFeedback: false);
        }
    }

    public async Task LoadDataAsync(int? targetConfigOdooId = null)
    {
        _isLoading = true;
        try
        {
            var db = SqliteDatabaseService.Instance;

            // Load Payment Methods
            var paymentMethods = await db.LoadAllPaymentMethodsAsync();
            _allPaymentMethodNames = paymentMethods
                .Select(m => m.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (_allPaymentMethodNames.Count == 0)
            {
                _allPaymentMethodNames = ["Cash", "Card", "Customer Account", "Online Payment"];
            }

            // Load Categories
            var categories = await db.LoadAllCategoriesAsync();
            _allCategoryNames = categories
                .Select(c => c.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (_allCategoryNames.Count == 0)
            {
                _allCategoryNames = ["Upper body", "Lower body", "Others", "Desks", "Chairs"];
            }

            // Load Operating Company & Printer Preferences from General Settings
            var companies = await db.LoadAllCompaniesAsync();
            var genSettings = await db.GetGeneralSettingsAsync();
            _mikrotikSettingsForPreview = await db.GetMikroTikSettingsAsync();

            var allProducts = await db.LoadAllProductsAsync();
            _allWastageSelectableProducts.Clear();
            foreach (var p in allProducts.Where(x => x.TrackInventory))
            {
                var item = new WastageSelectableProductItem
                {
                    ProductKey = p.OdooId ?? (int)p.Id,
                    Name = p.Name,
                    CategoryName = string.IsNullOrWhiteSpace(p.InternalCategoryName) ? "All" : p.InternalCategoryName,
                    PriceDisplay = p.PriceDisplay
                };
                item.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(WastageSelectableProductItem.IsSelected))
                    {
                        OnPropertyChanged(nameof(WastageSelectedCountText));
                        AutoSaveIfLoaded();
                    }
                };
                _allWastageSelectableProducts.Add(item);
            }
            RefreshWastageProductFilter();
            OnPropertyChanged(nameof(WastageSelectedCountText));
            CompanyRecord? opCompany = null;
            if (genSettings.DefaultCompanyId.HasValue)
            {
                opCompany = companies.FirstOrDefault(c =>
                    c.Id == genSettings.DefaultCompanyId.Value ||
                    c.OdooId == genSettings.DefaultCompanyId.Value);
            }
            if (opCompany == null && !string.IsNullOrWhiteSpace(genSettings.DefaultCompanyName))
                opCompany = companies.FirstOrDefault(c =>
                    string.Equals(c.Name, genSettings.DefaultCompanyName, StringComparison.OrdinalIgnoreCase));
            opCompany ??= companies.FirstOrDefault(c => c.HasLogo) ?? companies.FirstOrDefault();
            if (opCompany != null && opCompany.LogoBitmap == null && !string.IsNullOrWhiteSpace(opCompany.LogoBase64))
                opCompany.LogoBitmap = PosImageUtils.Base64ToBitmapSource(opCompany.LogoBase64);

            _operatingCompany = opCompany;
            _printHeaderLogo = genSettings.PrintHeaderLogo;
            _paperWidth = string.IsNullOrWhiteSpace(genSettings.PaperWidth) ? "80mm" : genSettings.PaperWidth;
            _defaultPrinterName = genSettings.DefaultPrinterName ?? string.Empty;
            OnPropertyChanged(nameof(OperatingCompanyDisplay));
            OnPropertyChanged(nameof(PaperWidthDisplay));

            // Load Receipt Designs
            long? previousDesignId = _editingReceiptDesign?.Id;
            var designs = await db.LoadAllReceiptDesignsAsync();
            ReceiptDesigns.Clear();
            foreach (var d in designs)
            {
                ReceiptDesigns.Add(d);
            }
            if (ReceiptDesigns.Count > 0)
            {
                EditingReceiptDesign = previousDesignId.HasValue
                    ? ReceiptDesigns.FirstOrDefault(d => d.Id == previousDesignId.Value) ?? ReceiptDesigns[0]
                    : ReceiptDesigns[0];
                RefreshLivePreviewNow();
            }

            // Load POS Configs
            var configs = await db.LoadAllPosConfigsAsync();
            int? previousId = targetConfigOdooId ?? _selectedConfig?.OdooId;
            PosConfigs.Clear();
            foreach (var cfg in configs)
            {
                PosConfigs.Add(cfg);
            }

            var match = previousId.HasValue
                ? PosConfigs.FirstOrDefault(c => c.OdooId == previousId.Value) ?? PosConfigs.FirstOrDefault()
                : PosConfigs.FirstOrDefault();

            _selectedConfig = match;
            OnPropertyChanged(nameof(SelectedConfig));
            LoadConfigIntoForm(_selectedConfig);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void LoadConfigIntoForm(PosConfigRecord? config)
    {
        bool prevLoading = _isLoading;
        _isLoading = true;
        try
        {
            SelectedPaymentMethodTags.Clear();
            SelectedOneClickPaymentTags.Clear();
            SelectedCategoryTags.Clear();

            if (config == null)
            {
                RefreshAvailableDropdowns();
                return;
            }

            var payMethods = config.SelectedPaymentMethodsList;
            if (payMethods.Count == 0)
                payMethods = ["Cash", "Card", "Customer Account"];

            foreach (var pm in payMethods)
                SelectedPaymentMethodTags.Add(pm);

            IsOneClickPaymentEnabled = config.IsOneClickPaymentEnabled;
            var oneClickMethods = config.OneClickPaymentMethodsList;
            if (oneClickMethods.Count == 0 || string.IsNullOrWhiteSpace(oneClickMethods[0]))
                oneClickMethods = ["Cash"];
            string chosenOneClick = oneClickMethods[0].Trim();
            SelectedOneClickPaymentTags.Add(chosenOneClick);

            IsRestrictCategoriesEnabled = config.IsRestrictCategoriesEnabled;
            var restrictedCats = config.RestrictedCategoriesList;
            foreach (var rc in restrictedCats)
                SelectedCategoryTags.Add(rc);

            RefreshAvailableDropdowns();

            var matchedMethod = AvailableOneClickMethods.FirstOrDefault(x =>
                string.Equals(x, chosenOneClick, StringComparison.OrdinalIgnoreCase));
            if (matchedMethod == null)
            {
                AvailableOneClickMethods.Insert(0, chosenOneClick);
                matchedMethod = chosenOneClick;
            }
            _selectedOneClickPaymentMethod = matchedMethod;
            OnPropertyChanged(nameof(SelectedOneClickPaymentMethod));

            IsVariantsEnabled = config.IsVariantsEnabled;
            IsAutomaticReceiptPrintingEnabled = config.IsAutomaticReceiptPrintingEnabled;
            IsPreventLineMergingEnabled = config.IsPreventLineMergingEnabled;
            IsPrintLastReceiptEnabled = config.IsPrintLastReceiptEnabled;
            SelectedLastReceiptDesign = config.LastReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.LastReceiptDesignId.Value)
                : null;
            IsPrintButtonEnabled = config.IsPrintButtonEnabled;
            SelectedPrintButtonReceiptDesign = config.PrintButtonReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.PrintButtonReceiptDesignId.Value)
                : null;

            IsCustomOrderReceiptsEnabled = config.IsCustomOrderReceiptsEnabled;
            SelectedCustomOrderReceiptDesign = config.CustomOrderReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.CustomOrderReceiptDesignId.Value) ?? ReceiptDesigns.FirstOrDefault()
                : ReceiptDesigns.FirstOrDefault();

            IsHideOpeningCashControlEnabled = config.IsHideOpeningCashControlEnabled;
            DefaultOpeningCashAmountText = config.DefaultOpeningCashAmount.ToString("0.00", CultureInfo.InvariantCulture);

            IsSecondReceiptEnabled = config.IsSecondReceiptEnabled;
            SelectedSecondReceiptDesign = config.SecondReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.SecondReceiptDesignId.Value) ?? ReceiptDesigns.Skip(1).FirstOrDefault() ?? ReceiptDesigns.FirstOrDefault()
                : ReceiptDesigns.Skip(1).FirstOrDefault() ?? ReceiptDesigns.FirstOrDefault();

            IsHideClosingRegisterEnabled = config.IsHideClosingRegisterEnabled;
            SelectedCustomSalesReceiptDesign = config.CustomSalesReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.CustomSalesReceiptDesignId.Value) ?? ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Sales Details", StringComparison.OrdinalIgnoreCase)) ?? ReceiptDesigns.FirstOrDefault()
                : ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Sales Details", StringComparison.OrdinalIgnoreCase)) ?? ReceiptDesigns.FirstOrDefault();

            IsHideReviewOrdersEnabled = config.IsHideReviewOrdersEnabled;
            IsHideProductPriceEnabled = config.IsHideProductPriceEnabled;
            IsShowCashChangeEnabled = config.IsShowCashChangeEnabled;
            IsToastNotificationsEnabled = config.IsToastNotificationsEnabled;
            IsWifiVoucherEnabled = config.IsWifiVoucherEnabled;
            IsPrintWifiVoucherButtonEnabled = config.IsPrintWifiVoucherButtonEnabled;
            IsWastageStockEnabled = config.IsWastageStockEnabled;
            IsWastageRestrictProductsEnabled = config.IsWastageRestrictProductsEnabled;
            IsWastagePrintReceiptEnabled = config.IsWastagePrintReceiptEnabled;
            var remainingStockDesign =
                ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Remaining Stock", StringComparison.OrdinalIgnoreCase))
                ?? ReceiptDesigns.FirstOrDefault();
            SelectedWastageReceiptDesign = config.WastageReceiptDesignId.HasValue
                ? ReceiptDesigns.FirstOrDefault(d => d.Id == config.WastageReceiptDesignId.Value) ?? remainingStockDesign
                : remainingStockDesign;
            var allowedSet = config.WastageProductIdsSet;
            foreach (var item in _allWastageSelectableProducts)
                item.IsSelected = allowedSet.Contains(item.ProductKey);
            RefreshWastageProductFilter();
            OnPropertyChanged(nameof(WastageSelectedCountText));
            NumbersFirstOrProducts = string.IsNullOrWhiteSpace(config.NumbersFirstOrProducts) ? "products" : config.NumbersFirstOrProducts;
            PosLayout = string.IsNullOrWhiteSpace(config.PosLayout) ? "standard" : config.PosLayout;
            PaymentLayout = string.IsNullOrWhiteSpace(config.PaymentLayout) ? "standard" : config.PaymentLayout;
            PosAppLayout = string.IsNullOrWhiteSpace(config.PosAppLayout) ? "odoo" : config.PosAppLayout;
        }
        finally
        {
            _isLoading = prevLoading;
        }
    }

    private void RefreshAvailableDropdowns()
    {
        AvailablePaymentMethodsToAdd.Clear();
        foreach (var m in _allPaymentMethodNames)
        {
            if (!SelectedPaymentMethodTags.Any(x => string.Equals(x, m, StringComparison.OrdinalIgnoreCase)))
                AvailablePaymentMethodsToAdd.Add(m);
        }

        AvailableOneClickMethodsToAdd.Clear();
        AvailableOneClickMethods.Clear();
        var pool = SelectedPaymentMethodTags.Count > 0 ? SelectedPaymentMethodTags.ToList() : _allPaymentMethodNames;
        foreach (var m in pool)
        {
            AvailableOneClickMethods.Add(m);
            if (!SelectedOneClickPaymentTags.Any(x => string.Equals(x, m, StringComparison.OrdinalIgnoreCase)))
                AvailableOneClickMethodsToAdd.Add(m);
        }
        if (!string.IsNullOrWhiteSpace(SelectedOneClickPaymentMethod) &&
            !AvailableOneClickMethods.Any(x => string.Equals(x, SelectedOneClickPaymentMethod, StringComparison.OrdinalIgnoreCase)))
        {
            AvailableOneClickMethods.Insert(0, SelectedOneClickPaymentMethod);
        }

        AvailableCategoriesToAdd.Clear();
        foreach (var c in _allCategoryNames)
        {
            if (!SelectedCategoryTags.Any(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase)))
                AvailableCategoriesToAdd.Add(c);
        }
    }

    public async Task SaveCurrentConfigSettingsAsync(bool showFeedback = true)
    {
        if (_selectedConfig == null) return;

        // Settings 1, 2, 3, 4, 5 are synced with Odoo and read-only in the program.
        // Only local settings (6, 7, 8, 9, 10) are persisted from the program.
        _selectedConfig.IsPreventLineMergingEnabled = IsPreventLineMergingEnabled;
        _selectedConfig.IsPrintLastReceiptEnabled = IsPrintLastReceiptEnabled;
        _selectedConfig.LastReceiptDesignId = SelectedLastReceiptDesign?.Id;
        _selectedConfig.IsPrintButtonEnabled = IsPrintButtonEnabled;
        _selectedConfig.PrintButtonReceiptDesignId = SelectedPrintButtonReceiptDesign?.Id;
        _selectedConfig.IsCustomOrderReceiptsEnabled = IsCustomOrderReceiptsEnabled;
        _selectedConfig.CustomOrderReceiptDesignId = SelectedCustomOrderReceiptDesign?.Id;
        _selectedConfig.IsHideOpeningCashControlEnabled = IsHideOpeningCashControlEnabled;
        string rawCash = DefaultOpeningCashAmountText
            .Replace("$", "")
            .Replace("£", "")
            .Replace("MAD", "", StringComparison.OrdinalIgnoreCase)
            .Replace("DH", "", StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (decimal.TryParse(rawCash, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal defCash) && defCash >= 0m)
        {
            _selectedConfig.DefaultOpeningCashAmount = defCash;
        }
        _selectedConfig.IsSecondReceiptEnabled = IsSecondReceiptEnabled;
        _selectedConfig.SecondReceiptDesignId = SelectedSecondReceiptDesign?.Id;
        _selectedConfig.IsHideClosingRegisterEnabled = IsHideClosingRegisterEnabled;
        _selectedConfig.CustomSalesReceiptDesignId = SelectedCustomSalesReceiptDesign?.Id;
        _selectedConfig.IsHideReviewOrdersEnabled = IsHideReviewOrdersEnabled;
        _selectedConfig.IsHideProductPriceEnabled = IsHideProductPriceEnabled;
        _selectedConfig.IsShowCashChangeEnabled = IsShowCashChangeEnabled;
        _selectedConfig.IsToastNotificationsEnabled = IsToastNotificationsEnabled;
        _selectedConfig.IsWifiVoucherEnabled = IsWifiVoucherEnabled;
        _selectedConfig.IsPrintWifiVoucherButtonEnabled = IsPrintWifiVoucherButtonEnabled;
        _selectedConfig.IsWastageStockEnabled = IsWastageStockEnabled;
        _selectedConfig.IsWastageRestrictProductsEnabled = IsWastageRestrictProductsEnabled;
        _selectedConfig.IsWastagePrintReceiptEnabled = IsWastagePrintReceiptEnabled;
        _selectedConfig.WastageReceiptDesignId = SelectedWastageReceiptDesign?.Id;
        _selectedConfig.WastageProductIdsCsv = string.Join(",",
            _allWastageSelectableProducts.Where(p => p.IsSelected).Select(p => p.ProductKey));
        _selectedConfig.NumbersFirstOrProducts = NumbersFirstOrProducts;
        _selectedConfig.PosLayout = PosLayout;
        _selectedConfig.PaymentLayout = PaymentLayout;
        _selectedConfig.PosAppLayout = PosAppLayout;

        await SqliteDatabaseService.Instance.SavePosConfigSettingsAsync(_selectedConfig);
        SettingsSaved?.Invoke();

        if (showFeedback)
        {
            StatusMessage = $"Saved settings for {_selectedConfig.Name}";
            _ = ClearStatusAfterDelayAsync();
        }
    }

    private void CreateNewReceiptDesign()
    {
        var newDesign = new ReceiptDesignRecord
        {
            Id = 0,
            Name = $"Custom Receipt {ReceiptDesigns.Count + 1}",
            OpenCashDrawerOnly = false,
            ReceiptXml = ReceiptDesignRecord.GetDefaultXmlTemplate(),
            UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
        };
        ReceiptDesigns.Add(newDesign);
        EditingReceiptDesign = newDesign;
    }

    private async Task SaveReceiptDesignAsync()
    {
        if (EditingReceiptDesign == null)
        {
            CreateNewReceiptDesign();
        }

        if (EditingReceiptDesign == null) return;

        EditingReceiptDesign.Name = string.IsNullOrWhiteSpace(DesignEditorName) ? "Custom Receipt" : DesignEditorName.Trim();
        EditingReceiptDesign.OpenCashDrawerOnly = DesignEditorOpenCashDrawerOnly;
        EditingReceiptDesign.IncludeWifiVoucher = DesignEditorIncludeWifiVoucher;
        EditingReceiptDesign.ReceiptXml = DesignEditorReceiptXml ?? string.Empty;
        EditingReceiptDesign.CompanyId = null;
        EditingReceiptDesign.CompanyName = null;
        EditingReceiptDesign.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        await SqliteDatabaseService.Instance.SaveReceiptDesignAsync(EditingReceiptDesign);
        StatusMessage = $"Saved Receipt Design \"{EditingReceiptDesign.Name}\"";
        _ = ClearStatusAfterDelayAsync();
    }

    private async Task DeleteReceiptDesignAsync(ReceiptDesignRecord? design)
    {
        if (design == null) return;
        if (design.Id > 0)
        {
            await SqliteDatabaseService.Instance.DeleteReceiptDesignAsync(design.Id);
        }
        ReceiptDesigns.Remove(design);
        if (ReferenceEquals(SelectedWastageReceiptDesign, design))
        {
            SelectedWastageReceiptDesign =
                ReceiptDesigns.FirstOrDefault(d => d.Name.Contains("Remaining Stock", StringComparison.OrdinalIgnoreCase))
                ?? ReceiptDesigns.FirstOrDefault();
        }
        EditingReceiptDesign = ReceiptDesigns.FirstOrDefault();
        StatusMessage = $"Deleted Receipt Design \"{design.Name}\"";
        _ = ClearStatusAfterDelayAsync();
    }

    private async Task ClearStatusAfterDelayAsync()
    {
        await Task.Delay(3000);
        StatusMessage = string.Empty;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
    {
        public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
        public void Execute(object? parameter) => execute(parameter);
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
    }
}
