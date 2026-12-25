using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;

namespace OdooPosLogin;

public record OdooConfigRecord(
    string ServerUrl,
    string DatabaseName,
    string Username,
    string ApiKey,
    string? LastSyncedAt,
    string? LastStatus
);

public record OdooUserDto(
    int OdooId,
    string Name,
    string Login,
    string Email,
    string Phone,
    string? AvatarBase64,
    string Role = "User",
    string Status = "Confirmed",
    string Language = "English (US)"
);

public record PosCategoryDto(
    int OdooId,
    string Name,
    int? ParentCategoryId,
    string? ParentCategoryName,
    string? LinkedPosConfigs,
    int ColorIndex,
    string ColorHex,
    int Sequence,
    string? ImageBase64
);

public record ProductAttributeDto(
    int OdooId,
    string Name,
    string DisplayType,
    string CreateVariant,
    int NumberRelatedProducts,
    List<int> ValueIds
);

public record ProductAttributeValueDto(
    int OdooId,
    int AttributeOdooId,
    string Name,
    bool IsCustom,
    string? HtmlColor,
    string? ImageBase64,
    double DefaultExtraPrice
);

public record ProductTagDto(
    int OdooId,
    string Name,
    int ColorIndex,
    int ProductsCount
);

public record ProductDto(
    int OdooId,
    string Name,
    string ProductType,
    decimal ListPrice,
    decimal StandardPrice,
    string DefaultCode,
    string Barcode,
    int? PosCategoryId,
    string? PosCategoryName,
    int VariantCount,
    string? ImageBase64,
    string? TagsJson,
    string? AttributesJson,
    string? ComboChoicesJson,
    string InternalCategoryName = "All",
    decimal QtyAvailable = 0.00m,
    bool SaleOk = true,
    bool PurchaseOk = true,
    bool AvailableInPos = true,
    bool TrackInventory = false,
    bool ToWeight = false,
    string SalesTaxLabel = "15%",
    decimal SalesTaxRate = 15.0m,
    string PurchaseTaxLabel = "15%",
    string UomName = "Units",
    string CompanyName = "",
    string PosDescription = "",
    bool IsSalesTaxIncluded = false,
    int PosSequence = 0
);

public record ComboChoiceDto(
    int OdooId,
    string Name,
    List<int> LineIds
);

public record ComboChoiceLineDto(
    int OdooId,
    int ComboId,
    int? ProductId,
    string ProductName,
    decimal OriginalPrice,
    decimal ExtraPrice
);

public record PosSessionDto(
    int OdooId,
    string Name,
    int? PosConfigId,
    string? PosConfigName,
    int? UserId,
    string? UserName,
    string? UserAvatarBase64,
    DateTime? StartAt,
    DateTime? StopAt,
    string State,
    decimal OpeningBalance,
    decimal ClosingBalance,
    int OrdersCount,
    decimal TotalPaymentsAmount,
    string Employees
);

public record PosOrderDto(
    int OdooId,
    string Name,
    string PosReference,
    string TrackingNumber,
    int? SessionId,
    int? SessionOdooId,
    string SessionName,
    string PosConfigName,
    DateTime? DateOrder,
    int? CashierId,
    string CashierName,
    string? CashierAvatarBase64,
    string FiscalPosition,
    decimal AmountTotal,
    decimal AmountTax,
    decimal AmountPaid,
    decimal Margin,
    decimal MarginRatio,
    string State,
    bool IsEdited,
    string Company,
    string Note,
    string? LinesJson,
    string? PaymentsJson
);

public record PosOrderLineDto(
    int OdooId,
    int OrderOdooId,
    int? ProductId,
    string ProductName,
    bool IsEdited,
    decimal Qty,
    decimal PriceUnit,
    decimal Discount,
    string Taxes,
    decimal PriceSubtotal,
    decimal PriceSubtotalIncl
);

public record PosPaymentDto(
    int OdooId,
    int? OrderOdooId,
    string OrderName,
    int? SessionOdooId,
    string SessionName,
    string CashierName,
    int? PaymentMethodId,
    string PaymentMethodName,
    decimal Amount,
    string CurrencyName,
    string ForeignCurrency,
    DateTime? PaymentDate
);

public record PosConfigDto(
    int OdooId,
    string Name,
    int? CurrentSessionId,
    string? CurrentSessionName,
    string? CurrentSessionState,
    DateTime? LastClosingDate,
    decimal LastClosingBalance,
    decimal OpeningBalance,
    int? ActiveUserId,
    string? ActiveUserName,
    string? ActiveUserAvatar,
    string? RecentSalesPointsJson,
    string SelectedPaymentMethodsCsv = "Cash,Card,Customer Account",
    bool IsOneClickPaymentEnabled = false,
    string OneClickPaymentMethod = "Cash",
    bool IsRestrictCategoriesEnabled = false,
    string RestrictedCategoriesCsv = "",
    bool IsVariantsEnabled = true,
    bool IsAutomaticReceiptPrintingEnabled = false
);

public record DatabaseCountsSummary(
    int UsersCount,
    int CategoriesCount,
    int AttributesCount,
    int TagsCount,
    int CombosCount,
    int ProductsCount,
    int PosConfigsCount,
    int SessionsCount,
    int OrdersCount,
    int PaymentsCount,
    int CompaniesCount = 0,
    int PaymentMethodsCount = 0,
    int PendingSyncCount = 0
);

// =========================================================================
// OFFLINE SEQUENTIAL SYNC QUEUE RECORDS & PAYLOADS
// =========================================================================
public record PendingSyncItemRecord(
    long Id,
    string OperationType,
    string EntityUuid,
    long? LocalEntityId,
    int? PosConfigOdooId,
    int? SessionOdooId,
    string PayloadJson,
    string Status,
    int RetryCount,
    string? LastError,
    string CreatedAt
);

public record OpenSessionSyncPayload(
    int ConfigOdooId,
    string ConfigName,
    long LocalSessionId,
    int? ExistingSessionOdooId,
    decimal OpeningBalance,
    string? OpeningNote,
    int? UserId,
    string CashierName,
    DateTime OpenedAt
);

public record PosOrderLineSyncPayload(
    int? ProductOdooId,
    string ProductName,
    decimal Qty,
    decimal PriceUnit,
    decimal Discount,
    string Taxes,
    decimal TaxRate,
    decimal PriceSubtotal,
    decimal PriceSubtotalIncl,
    string? CustomerNote
);

public record PosPaymentSyncPayload(
    int? PaymentMethodOdooId,
    string PaymentMethodName,
    decimal Amount,
    DateTime PaymentDate
);

public record CreateOrderSyncPayload(
    string OrderUuid,
    long LocalOrderId,
    int ConfigOdooId,
    int? SessionOdooId,
    long? LocalSessionId,
    string Name,
    string PosReference,
    string TrackingNumber,
    DateTime DateOrder,
    int? CashierId,
    string CashierName,
    int? PartnerId,
    string CustomerName,
    bool IsToInvoice,
    decimal AmountTotal,
    decimal AmountTax,
    decimal AmountPaid,
    string Note,
    List<PosOrderLineSyncPayload> Lines,
    List<PosPaymentSyncPayload> Payments
);

public record CashInOutSyncPayload(
    int ConfigOdooId,
    int? SessionOdooId,
    long? LocalSessionId,
    decimal Amount,
    string Reason,
    DateTime CreatedAt
);

public record CloseSessionSyncPayload(
    int ConfigOdooId,
    int? SessionOdooId,
    long? LocalSessionId,
    decimal ClosingCashCount,
    string? ClosingNote,
    DateTime ClosedAt,
    decimal OpeningBalance = 0m,
    DateTime? OpenedAt = null
);

public class SqliteDatabaseService
{
    private static readonly Lazy<SqliteDatabaseService> _instance = new(() => new SqliteDatabaseService());
    public static SqliteDatabaseService Instance => _instance.Value;

    private readonly string _connectionString;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly object _cacheSync = new();
    private const int CurrentSchemaVersion = 2;

    // In-memory caches (2GB RAM target: avoid re-reading the mechanical HDD on every view switch)
    private List<ProductRecord>? _cachedProducts;
    private List<PosCategoryRecord>? _cachedCategories;
    private List<PosUserRecord>? _cachedUsers;
    private List<CompanyRecord>? _cachedCompanies;
    private List<PosPaymentMethodRecord>? _cachedPaymentMethods;
    private List<PosConfigRecord>? _cachedPosConfigs;
    private List<PosOrderRecord>? _cachedAllOrders;
    private GeneralSettingsRecord? _cachedGeneralSettings;
    private MikroTikSettingsRecord? _cachedMikroTikSettings;

    public void InvalidateAllCaches()
    {
        _cachedProducts = null;
        _cachedCategories = null;
        _cachedUsers = null;
        _cachedCompanies = null;
        _cachedPaymentMethods = null;
        _cachedPosConfigs = null;
        _cachedAllOrders = null;
        _cachedGeneralSettings = null;
        _cachedMikroTikSettings = null;
        PosImageUtils.TrimDeadCacheEntries();
    }

    public async Task WarmupCacheAsync()
    {
        try
        {
            await GetGeneralSettingsAsync();
            await LoadAllUsersAsync();
            await LoadAllPosConfigsAsync();
            await LoadAllCategoriesAsync();
            await LoadAllProductsAsync();
            await LoadAllPaymentMethodsAsync();
            await LoadAllOrdersAsync();
        }
        catch { }
    }

    private SqliteDatabaseService()
    {
        string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pos_data.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
            DefaultTimeout = 15
        }.ToString();

        InitializeDatabase();
    }

    /// <summary>
    /// Opens a connection with the per-connection PRAGMAs already applied.
    /// synchronous/temp_store are connection-scoped in SQLite, so setting them once in
    /// InitializeDatabase does not carry over to new connections; without this every
    /// order save fell back to synchronous = FULL and paid an extra fsync per commit.
    /// </summary>
    private async Task<SqliteConnection> OpenFastConnectionAsync()
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var pragma = connection.CreateCommand();
        pragma.CommandText = """
            PRAGMA synchronous = NORMAL;
            PRAGMA temp_store = MEMORY;
            PRAGMA cache_size = -2000;
            PRAGMA busy_timeout = 15000;
            PRAGMA mmap_size = 0;
            PRAGMA journal_size_limit = 8388608;
            """;
        await pragma.ExecuteNonQueryAsync();
        return connection;
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var pragmaCmd = connection.CreateCommand())
        {
            pragmaCmd.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA temp_store = MEMORY;
                PRAGMA cache_size = -2000;
                PRAGMA busy_timeout = 15000;
                PRAGMA mmap_size = 0;
                PRAGMA journal_size_limit = 8388608;
                PRAGMA wal_autocheckpoint = 1000;
                """;
            pragmaCmd.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS OdooConfig (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                ServerUrl TEXT NOT NULL,
                DatabaseName TEXT NOT NULL,
                Username TEXT NOT NULL,
                ApiKey TEXT,
                LastSyncedAt TEXT,
                LastStatus TEXT
            );

            CREATE TABLE IF NOT EXISTS Companies (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                Street TEXT,
                Street2 TEXT,
                City TEXT,
                StateName TEXT,
                Zip TEXT,
                CountryName TEXT,
                Vat TEXT,
                Ice TEXT,
                CurrencyName TEXT DEFAULT 'MAD',
                Phone TEXT,
                Email TEXT,
                Website TEXT,
                EmailDomain TEXT,
                ColorIndex INTEGER DEFAULT 2,
                ColorHex TEXT DEFAULT '#D97736',
                ParentId INTEGER,
                ParentName TEXT,
                LogoBase64 TEXT,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER,
                Name TEXT NOT NULL,
                Login TEXT NOT NULL UNIQUE,
                Email TEXT,
                Phone TEXT,
                Password TEXT,
                Pin TEXT,
                Role TEXT DEFAULT 'User',
                Status TEXT DEFAULT 'Confirmed',
                Language TEXT DEFAULT 'English (US)',
                AvatarBase64 TEXT,
                IsVisibleInPos INTEGER DEFAULT 1,
                IsPurpleTheme INTEGER DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS PosPaymentMethods (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                MethodType TEXT DEFAULT 'cash',
                JournalId INTEGER,
                JournalName TEXT,
                CompanyId INTEGER,
                CompanyName TEXT,
                LinkedPosConfigs TEXT,
                Integration TEXT DEFAULT 'None required',
                ImageBase64 TEXT,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosCategories (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                ParentCategoryId INTEGER,
                ParentCategoryName TEXT,
                LinkedPosConfigs TEXT,
                ColorIndex INTEGER DEFAULT 0,
                ColorHex TEXT DEFAULT '#9CA3AF',
                Sequence INTEGER DEFAULT 10,
                ImageBase64 TEXT,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS ProductAttributes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                DisplayType TEXT DEFAULT 'radio',
                CreateVariant TEXT DEFAULT 'always',
                NumberRelatedProducts INTEGER DEFAULT 0,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS ProductAttributeValues (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                AttributeOdooId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                IsCustom INTEGER DEFAULT 0,
                HtmlColor TEXT,
                ImageBase64 TEXT,
                DefaultExtraPrice REAL DEFAULT 0.0,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS ProductTags (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                ColorIndex INTEGER DEFAULT 0,
                ProductsCount INTEGER DEFAULT 0,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS Products (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                ProductType TEXT DEFAULT 'consu',
                ListPrice REAL DEFAULT 0.0,
                StandardPrice REAL DEFAULT 0.0,
                DefaultCode TEXT,
                Barcode TEXT,
                PosCategoryId INTEGER,
                PosCategoryName TEXT,
                InternalCategoryName TEXT DEFAULT 'All',
                VariantCount INTEGER DEFAULT 1,
                QtyAvailable REAL DEFAULT 0.0,
                SaleOk INTEGER DEFAULT 1,
                PurchaseOk INTEGER DEFAULT 1,
                AvailableInPos INTEGER DEFAULT 1,
                TrackInventory INTEGER DEFAULT 0,
                ToWeight INTEGER DEFAULT 0,
                SalesTaxLabel TEXT DEFAULT '15%',
                SalesTaxRate REAL DEFAULT 15.0,
                PurchaseTaxLabel TEXT DEFAULT '15%',
                UomName TEXT DEFAULT 'Units',
                CompanyName TEXT DEFAULT '',
                PosDescription TEXT DEFAULT '',
                PosSequence INTEGER DEFAULT 0,
                DisplayOrder INTEGER DEFAULT 0,
                HasCustomOrder INTEGER DEFAULT 0,
                ImageBase64 TEXT,
                TagsJson TEXT,
                AttributesJson TEXT,
                ComboChoicesJson TEXT,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS ComboChoices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS ComboChoiceLines (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                ComboId INTEGER NOT NULL,
                ProductId INTEGER,
                ProductName TEXT NOT NULL,
                OriginalPrice REAL DEFAULT 0.0,
                ExtraPrice REAL DEFAULT 0.0,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosSessions (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                PosConfigId INTEGER,
                PosConfigName TEXT,
                UserId INTEGER,
                UserName TEXT,
                UserAvatarBase64 TEXT,
                StartAt TEXT,
                StopAt TEXT,
                State TEXT DEFAULT 'opened',
                OpeningBalance REAL DEFAULT 0.0,
                ClosingBalance REAL DEFAULT 0.0,
                CashInOutTotal REAL DEFAULT 0.0,
                OpeningNote TEXT,
                ClosingNote TEXT,
                OrdersCount INTEGER DEFAULT 0,
                TotalPaymentsAmount REAL DEFAULT 0.0,
                Employees TEXT,
                IsSynced INTEGER DEFAULT 1,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosOrders (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Uuid TEXT,
                Name TEXT NOT NULL,
                PosReference TEXT,
                TrackingNumber TEXT,
                SessionId INTEGER,
                SessionOdooId INTEGER,
                SessionName TEXT,
                PosConfigName TEXT,
                DateOrder TEXT,
                CashierId INTEGER,
                CashierName TEXT,
                CashierAvatarBase64 TEXT,
                PartnerId INTEGER,
                CustomerName TEXT,
                IsToInvoice INTEGER DEFAULT 0,
                FiscalPosition TEXT DEFAULT '—',
                AmountTotal REAL DEFAULT 0.0,
                AmountTax REAL DEFAULT 0.0,
                AmountPaid REAL DEFAULT 0.0,
                Margin REAL DEFAULT 0.0,
                MarginRatio REAL DEFAULT 0.0,
                State TEXT DEFAULT 'paid',
                IsEdited INTEGER DEFAULT 0,
                Company TEXT DEFAULT 'My Company',
                Note TEXT,
                LinesJson TEXT,
                PaymentsJson TEXT,
                IsSynced INTEGER DEFAULT 1,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosOrderLines (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                OrderId INTEGER,
                OrderOdooId INTEGER,
                ProductId INTEGER,
                ProductName TEXT NOT NULL,
                IsEdited INTEGER DEFAULT 0,
                Qty REAL DEFAULT 1.0,
                PriceUnit REAL DEFAULT 0.0,
                Discount REAL DEFAULT 0.0,
                Taxes TEXT DEFAULT '15%',
                PriceSubtotal REAL DEFAULT 0.0,
                PriceSubtotalIncl REAL DEFAULT 0.0,
                CustomerNote TEXT,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosPayments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                OrderId INTEGER,
                OrderOdooId INTEGER,
                OrderName TEXT,
                SessionId INTEGER,
                SessionOdooId INTEGER,
                SessionName TEXT,
                CashierName TEXT,
                PaymentMethodId INTEGER,
                PaymentMethodName TEXT DEFAULT 'Cash',
                Amount REAL DEFAULT 0.0,
                CurrencyName TEXT DEFAULT 'MAD',
                ForeignCurrency TEXT DEFAULT '—',
                PaymentDate TEXT,
                IsSynced INTEGER DEFAULT 1,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosConfigs (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                Name TEXT NOT NULL,
                CurrentSessionId INTEGER,
                CurrentSessionName TEXT,
                CurrentSessionState TEXT DEFAULT 'closed',
                LastClosingDate TEXT,
                LastClosingBalance REAL DEFAULT 0.0,
                OpeningBalance REAL DEFAULT 0.0,
                ActiveUserId INTEGER,
                ActiveUserName TEXT,
                ActiveUserAvatar TEXT,
                RecentSalesPointsJson TEXT,
                SelectedPaymentMethodsCsv TEXT DEFAULT 'Cash,Card,Customer Account',
                IsOneClickPaymentEnabled INTEGER DEFAULT 0,
                OneClickPaymentMethodsCsv TEXT DEFAULT 'Cash',
                IsRestrictCategoriesEnabled INTEGER DEFAULT 0,
                RestrictedCategoriesCsv TEXT DEFAULT '',
                IsVariantsEnabled INTEGER DEFAULT 1,
                IsAutomaticReceiptPrintingEnabled INTEGER DEFAULT 0,
                IsPreventLineMergingEnabled INTEGER DEFAULT 0,
                IsPrintLastReceiptEnabled INTEGER DEFAULT 0,
                LastReceiptDesignId INTEGER,
                IsPrintButtonEnabled INTEGER DEFAULT 1,
                PrintButtonReceiptDesignId INTEGER,
                IsCustomOrderReceiptsEnabled INTEGER DEFAULT 0,
                CustomOrderReceiptDesignId INTEGER,
                IsHideOpeningCashControlEnabled INTEGER DEFAULT 0,
                DefaultOpeningCashAmount REAL DEFAULT 0.0,
                IsSecondReceiptEnabled INTEGER DEFAULT 0,
                SecondReceiptDesignId INTEGER,
                IsHideClosingRegisterEnabled INTEGER DEFAULT 0,
                CustomSalesReceiptDesignId INTEGER,
                IsHideReviewOrdersEnabled INTEGER DEFAULT 0,
                NumbersFirstOrProducts TEXT DEFAULT 'products',
                IsHideProductPriceEnabled INTEGER DEFAULT 0,
                IsShowCashChangeEnabled INTEGER DEFAULT 1,
                IsWastageStockEnabled INTEGER DEFAULT 0,
                IsWastageRestrictProductsEnabled INTEGER DEFAULT 0,
                WastageProductIdsCsv TEXT DEFAULT '',
                IsWastagePrintReceiptEnabled INTEGER DEFAULT 1,
                WastageReceiptDesignId INTEGER,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosReceiptDesigns (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                OpenCashDrawerOnly INTEGER DEFAULT 0,
                ReceiptXml TEXT DEFAULT '',
                CompanyId INTEGER,
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS GeneralSettings (
                Id INTEGER PRIMARY KEY,
                ScreenMode TEXT DEFAULT 'Window',
                DefaultCompanyId INTEGER,
                DefaultPrinterName TEXT DEFAULT '',
                PaperWidth TEXT DEFAULT '80mm',
                AutoPrintReceipt INTEGER DEFAULT 0,
                CashDrawerPulse INTEGER DEFAULT 0,
                PrintHeaderLogo INTEGER DEFAULT 1,
                PrinterEncoding TEXT DEFAULT 'UTF-8',
                AutoPurgeOldDataEnabled INTEGER DEFAULT 1,
                DataRetentionMonths INTEGER DEFAULT 2,
                LastPurgeAt TEXT,
                PosZoomScale REAL DEFAULT 1.0,
                ProductZoomScale REAL DEFAULT 1.0,
                Currency TEXT DEFAULT '$',
                AutoPurgeFrequency TEXT DEFAULT 'Daily',
                AutoPurgeTime TEXT DEFAULT '23:00',
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PendingSyncQueue (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OperationType TEXT NOT NULL,
                EntityUuid TEXT NOT NULL,
                LocalEntityId INTEGER,
                PosConfigOdooId INTEGER,
                SessionOdooId INTEGER,
                PayloadJson TEXT NOT NULL,
                Status TEXT DEFAULT 'Pending',
                RetryCount INTEGER DEFAULT 0,
                LastError TEXT,
                CreatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS MikroTikSettings (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                Host TEXT DEFAULT '192.168.88.1',
                Protocol TEXT DEFAULT 'BinaryApi',
                Port INTEGER DEFAULT 8728,
                Username TEXT DEFAULT 'admin',
                Password TEXT DEFAULT '',
                HotspotServer TEXT DEFAULT 'all',
                CodeComposition TEXT DEFAULT 'alphanumeric',
                CodeLength INTEGER DEFAULT 6,
                CodePrefix TEXT DEFAULT '',
                AuthMode TEXT DEFAULT 'username_only',
                DurationMode TEXT DEFAULT 'usage',
                DurationHours REAL DEFAULT 2.0,
                SharedUsers INTEGER DEFAULT 1,
                PosTimeoutSeconds INTEGER DEFAULT 4,
                LoginUrl TEXT DEFAULT 'http://wifi.local/login',
                VoucherLayoutXml TEXT DEFAULT '',
                ProductFilterMode TEXT DEFAULT 'include',
                SelectedProductIdsCsv TEXT DEFAULT '',
                UpdatedAt TEXT DEFAULT CURRENT_TIMESTAMP
            );

            CREATE TABLE IF NOT EXISTS PosWastageReports (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Uuid TEXT NOT NULL,
                PosConfigOdooId INTEGER,
                PosConfigName TEXT,
                SessionOdooId INTEGER,
                SessionName TEXT,
                UserId INTEGER,
                CashierName TEXT,
                Notes TEXT,
                CreatedAt TEXT NOT NULL,
                IsSynced INTEGER DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS PosWastageLines (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ReportId INTEGER NOT NULL,
                ProductLocalId INTEGER,
                ProductOdooId INTEGER,
                ProductName TEXT NOT NULL,
                PreviousQty REAL DEFAULT 0.0,
                WastageQty REAL DEFAULT 0.0,
                RemainingQty REAL DEFAULT 0.0
            );

            CREATE TABLE IF NOT EXISTS LocalProductStocks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ProductLocalId INTEGER NOT NULL,
                ProductOdooId INTEGER,
                ProductName TEXT NOT NULL,
                CurrentStock REAL DEFAULT 0.0,
                UomName TEXT DEFAULT 'Units',
                PosConfigName TEXT DEFAULT '',
                CashierName TEXT DEFAULT '',
                UpdatedAt TEXT NOT NULL,
                IsSynced INTEGER DEFAULT 0,
                ReportId INTEGER
            );

            CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_UpdatedAt
                ON LocalProductStocks(UpdatedAt DESC);
            CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_ProductLocalId
                ON LocalProductStocks(ProductLocalId);

            CREATE TABLE IF NOT EXISTS InventoryMovesHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OdooId INTEGER UNIQUE,
                MoveDate TEXT,
                Reference TEXT,
                ProductId INTEGER,
                ProductName TEXT,
                FromLocation TEXT,
                ToLocation TEXT,
                Quantity REAL DEFAULT 0.0,
                UomName TEXT DEFAULT 'Units',
                State TEXT DEFAULT 'done'
            );

            CREATE INDEX IF NOT EXISTS IX_InventoryMovesHistory_MoveDate
                ON InventoryMovesHistory(MoveDate DESC);
            """;
        command.ExecuteNonQuery();

        string[] migrations =
        [
            "ALTER TABLE OdooConfig ADD COLUMN LastCategoriesSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastAttributesSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastTagsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastProductsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastCombosSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastSessionsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastOrdersSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastPaymentsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastPosConfigsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastCompaniesSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN LastPaymentMethodsSyncedAt TEXT;",
            "ALTER TABLE OdooConfig ADD COLUMN HasPurgedLegacyDemoData INTEGER DEFAULT 0;",
            "ALTER TABLE Users ADD COLUMN Role TEXT DEFAULT 'User';",
            "ALTER TABLE Users ADD COLUMN Language TEXT DEFAULT 'English (US)';",
            "ALTER TABLE Users ADD COLUMN IsPosOnly INTEGER DEFAULT 0;",
            "ALTER TABLE Users ADD COLUMN AssignedPosConfigId INTEGER;",
            "ALTER TABLE Users ADD COLUMN AssignedPosConfigName TEXT DEFAULT '';",
            "ALTER TABLE Users ADD COLUMN OdooServerUrl TEXT DEFAULT '';",
            "ALTER TABLE Users ADD COLUMN OdooDatabase TEXT DEFAULT '';",
            "ALTER TABLE Products ADD COLUMN InternalCategoryName TEXT DEFAULT 'All';",
            "ALTER TABLE Products ADD COLUMN QtyAvailable REAL DEFAULT 0.0;",
            "ALTER TABLE Products ADD COLUMN SaleOk INTEGER DEFAULT 1;",
            "ALTER TABLE Products ADD COLUMN PurchaseOk INTEGER DEFAULT 1;",
            "ALTER TABLE Products ADD COLUMN AvailableInPos INTEGER DEFAULT 1;",
            "ALTER TABLE Products ADD COLUMN TrackInventory INTEGER DEFAULT 0;",
            "ALTER TABLE Products ADD COLUMN ToWeight INTEGER DEFAULT 0;",
            "ALTER TABLE Products ADD COLUMN SalesTaxLabel TEXT DEFAULT '15%';",
            "ALTER TABLE Products ADD COLUMN SalesTaxRate REAL DEFAULT 15.0;",
            "ALTER TABLE Products ADD COLUMN PurchaseTaxLabel TEXT DEFAULT '15%';",
            "ALTER TABLE Products ADD COLUMN UomName TEXT DEFAULT 'Units';",
            "ALTER TABLE Products ADD COLUMN CompanyName TEXT DEFAULT '';",
            "ALTER TABLE Products ADD COLUMN PosDescription TEXT DEFAULT '';",
            "ALTER TABLE Products ADD COLUMN IsSalesTaxIncluded INTEGER DEFAULT 0;",
            "ALTER TABLE Products ADD COLUMN PosSequence INTEGER DEFAULT 0;",
            "ALTER TABLE Products ADD COLUMN DisplayOrder INTEGER DEFAULT 0;",
            "ALTER TABLE Products ADD COLUMN HasCustomOrder INTEGER DEFAULT 0;",
            "CREATE INDEX IF NOT EXISTS IX_Products_SortOrder ON Products(DisplayOrder, PosSequence, Name);",
            "ALTER TABLE PosSessions ADD COLUMN CashInOutTotal REAL DEFAULT 0.0;",
            "ALTER TABLE PosSessions ADD COLUMN OpeningNote TEXT;",
            "ALTER TABLE PosSessions ADD COLUMN ClosingNote TEXT;",
            "ALTER TABLE PosSessions ADD COLUMN IsSynced INTEGER DEFAULT 1;",
            "ALTER TABLE PosOrders ADD COLUMN Uuid TEXT;",
            "ALTER TABLE PosOrders ADD COLUMN PartnerId INTEGER;",
            "ALTER TABLE PosOrders ADD COLUMN CustomerName TEXT;",
            "ALTER TABLE PosOrders ADD COLUMN IsToInvoice INTEGER DEFAULT 0;",
            "ALTER TABLE PosOrders ADD COLUMN IsSynced INTEGER DEFAULT 1;",
            "ALTER TABLE PosOrderLines ADD COLUMN CustomerNote TEXT;",
            "ALTER TABLE PosPayments ADD COLUMN IsSynced INTEGER DEFAULT 1;",
            "ALTER TABLE PosConfigs ADD COLUMN SelectedPaymentMethodsCsv TEXT DEFAULT 'Cash,Card,Customer Account';",
            "ALTER TABLE PosConfigs ADD COLUMN IsOneClickPaymentEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN OneClickPaymentMethodsCsv TEXT DEFAULT 'Cash';",
            "ALTER TABLE PosConfigs ADD COLUMN IsRestrictCategoriesEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN RestrictedCategoriesCsv TEXT DEFAULT '';",
            "ALTER TABLE PosConfigs ADD COLUMN IsVariantsEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE PosConfigs ADD COLUMN IsAutomaticReceiptPrintingEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsPreventLineMergingEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsPrintLastReceiptEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN LastReceiptDesignId INTEGER;",
            "ALTER TABLE PosConfigs ADD COLUMN IsPrintButtonEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE PosConfigs ADD COLUMN PrintButtonReceiptDesignId INTEGER;",
            "ALTER TABLE PosConfigs ADD COLUMN PosLayout TEXT DEFAULT 'standard';",
            "ALTER TABLE GeneralSettings ADD COLUMN BackupFolderPath TEXT DEFAULT '';",
            "ALTER TABLE GeneralSettings ADD COLUMN AutoBackupEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE GeneralSettings ADD COLUMN BackupFrequency TEXT DEFAULT 'Daily';",
            "ALTER TABLE GeneralSettings ADD COLUMN BackupTime TEXT DEFAULT '23:00';",
            "ALTER TABLE GeneralSettings ADD COLUMN PosLanguage TEXT DEFAULT 'English';",
            "ALTER TABLE GeneralSettings ADD COLUMN ShowUnsyncedButtonInPos INTEGER DEFAULT 1;",
            "ALTER TABLE GeneralSettings ADD COLUMN ShowSetupButtonOnLogin INTEGER DEFAULT 1;",
            "ALTER TABLE GeneralSettings ADD COLUMN LastBackupAt TEXT;",
            "ALTER TABLE GeneralSettings ADD COLUMN AutoPurgeOldDataEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE GeneralSettings ADD COLUMN DataRetentionMonths INTEGER DEFAULT 2;",
            "ALTER TABLE GeneralSettings ADD COLUMN LastPurgeAt TEXT;",
            "ALTER TABLE GeneralSettings ADD COLUMN SyncDataRetrievalPeriod TEXT DEFAULT 'Week';",
            "ALTER TABLE GeneralSettings ADD COLUMN AutoPurgeOlderThanPeriod TEXT DEFAULT '3Months';",
            "ALTER TABLE GeneralSettings ADD COLUMN AutoPurgeFrequency TEXT DEFAULT 'Daily';",
            "ALTER TABLE GeneralSettings ADD COLUMN AutoPurgeTime TEXT DEFAULT '23:00';",
            "ALTER TABLE GeneralSettings ADD COLUMN PosZoomScale REAL DEFAULT 1.0;",
            "ALTER TABLE GeneralSettings ADD COLUMN ProductZoomScale REAL DEFAULT 1.0;",
            "ALTER TABLE GeneralSettings ADD COLUMN ProductTitleZoomScale REAL DEFAULT 1.0;",
            "ALTER TABLE GeneralSettings ADD COLUMN Currency TEXT DEFAULT '$';",
            "ALTER TABLE GeneralSettings ADD COLUMN PrinterCutMode TEXT DEFAULT 'Standard';",
            "ALTER TABLE PosConfigs ADD COLUMN IsCustomOrderReceiptsEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN CustomOrderReceiptDesignId INTEGER;",
            "ALTER TABLE PosConfigs ADD COLUMN IsHideOpeningCashControlEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN DefaultOpeningCashAmount REAL DEFAULT 0.0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsSecondReceiptEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN SecondReceiptDesignId INTEGER;",
            "ALTER TABLE PosConfigs ADD COLUMN IsHideClosingRegisterEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN CustomSalesReceiptDesignId INTEGER;",
            "ALTER TABLE PosConfigs ADD COLUMN IsHideReviewOrdersEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN NumbersFirstOrProducts TEXT DEFAULT 'products';",
            "ALTER TABLE PosConfigs ADD COLUMN PaymentLayout TEXT DEFAULT 'standard';",
            "ALTER TABLE PosConfigs ADD COLUMN IsHideProductPriceEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsShowCashChangeEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE PosConfigs ADD COLUMN PosAppLayout TEXT DEFAULT 'odoo';",
            "ALTER TABLE PosConfigs ADD COLUMN IsToastNotificationsEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE PosReceiptDesigns ADD COLUMN CompanyId INTEGER;",
            "ALTER TABLE PosReceiptDesigns ADD COLUMN IncludeWifiVoucher INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsWifiVoucherEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsPrintWifiVoucherButtonEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE MikroTikSettings ADD COLUMN ProductFilterMode TEXT DEFAULT 'include';",
            "ALTER TABLE MikroTikSettings ADD COLUMN SelectedProductIdsCsv TEXT DEFAULT '';",
            "ALTER TABLE PosConfigs ADD COLUMN IsWastageStockEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN IsWastageRestrictProductsEnabled INTEGER DEFAULT 0;",
            "ALTER TABLE PosConfigs ADD COLUMN WastageProductIdsCsv TEXT DEFAULT '';",
            "ALTER TABLE PosConfigs ADD COLUMN IsWastagePrintReceiptEnabled INTEGER DEFAULT 1;",
            "ALTER TABLE PosConfigs ADD COLUMN WastageReceiptDesignId INTEGER;",
            "ALTER TABLE LocalProductStocks ADD COLUMN ReportId INTEGER;"
        ];

        foreach (string sql in migrations)
        {
            try
            {
                using var alterCmd = connection.CreateCommand();
                alterCmd.CommandText = sql;
                alterCmd.ExecuteNonQuery();
            }
            catch { }
        }

        // One-time migration: rebuild LocalProductStocks without UNIQUE(ProductLocalId)
        // so every stock count entry is preserved as history instead of overwriting.
        try
        {
            string? localStocksSql = null;
            using (var schemaCmd = connection.CreateCommand())
            {
                schemaCmd.CommandText = "SELECT sql FROM sqlite_master WHERE type='table' AND name='LocalProductStocks';";
                localStocksSql = schemaCmd.ExecuteScalar() as string;
            }

            if (!string.IsNullOrWhiteSpace(localStocksSql) &&
                localStocksSql.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
            {
                using var migrateCmd = connection.CreateCommand();
                migrateCmd.CommandText = """
                    CREATE TABLE LocalProductStocks_new (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ProductLocalId INTEGER NOT NULL,
                        ProductOdooId INTEGER,
                        ProductName TEXT NOT NULL,
                        CurrentStock REAL DEFAULT 0.0,
                        UomName TEXT DEFAULT 'Units',
                        PosConfigName TEXT DEFAULT '',
                        CashierName TEXT DEFAULT '',
                        UpdatedAt TEXT NOT NULL,
                        IsSynced INTEGER DEFAULT 0,
                        ReportId INTEGER
                    );
                    INSERT INTO LocalProductStocks_new
                        (Id, ProductLocalId, ProductOdooId, ProductName, CurrentStock, UomName, PosConfigName, CashierName, UpdatedAt, IsSynced, ReportId)
                    SELECT
                        Id, ProductLocalId, ProductOdooId, ProductName, CurrentStock, UomName, PosConfigName, CashierName, UpdatedAt, IsSynced, ReportId
                    FROM LocalProductStocks;
                    DROP TABLE LocalProductStocks;
                    ALTER TABLE LocalProductStocks_new RENAME TO LocalProductStocks;
                    CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_UpdatedAt
                        ON LocalProductStocks(UpdatedAt DESC);
                    CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_ProductLocalId
                        ON LocalProductStocks(ProductLocalId);
                    CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_ReportId
                        ON LocalProductStocks(ReportId);
                    """;
                migrateCmd.ExecuteNonQuery();
            }
        }
        catch { }

        // ReportId index is created here, after the column is guaranteed to exist
        // (the schema script above runs before the ALTER TABLE migration adds it).
        try
        {
            using var idxCmd = connection.CreateCommand();
            idxCmd.CommandText = "CREATE INDEX IF NOT EXISTS IX_LocalProductStocks_ReportId ON LocalProductStocks(ReportId);";
            idxCmd.ExecuteNonQuery();
        }
        catch { }

        // Seed default Receipt Designs if table is empty
        using (var checkDesignsCmd = connection.CreateCommand())
        {
            checkDesignsCmd.CommandText = "SELECT COUNT(*) FROM PosReceiptDesigns;";
            long designsCount = Convert.ToInt64(checkDesignsCmd.ExecuteScalar() ?? 0L);
            if (designsCount == 0)
            {
                using var seedDesignCmd = connection.CreateCommand();
                seedDesignCmd.CommandText = """
                    INSERT INTO PosReceiptDesigns (Name, OpenCashDrawerOnly, ReceiptXml)
                    VALUES ('Open Cash Drawer Pulse Only', 1, '<receipt open-cashdrawer="true" />');
                    """;
                seedDesignCmd.ExecuteNonQuery();
            }
        }

        // Ensure the built-in receipt designs exist.
        void EnsureDesignSeeded(string name, string xml)
        {
            try
            {
                using var chkCmd = connection.CreateCommand();
                chkCmd.CommandText = "SELECT COUNT(*) FROM PosReceiptDesigns WHERE LOWER(Name) = LOWER(@name);";
                chkCmd.Parameters.AddWithValue("@name", name);
                long exists = Convert.ToInt64(chkCmd.ExecuteScalar() ?? 0L);
                if (exists == 0)
                {
                    using var insCmd = connection.CreateCommand();
                    insCmd.CommandText = "INSERT INTO PosReceiptDesigns (Name, OpenCashDrawerOnly, ReceiptXml) VALUES (@name, 0, @xml);";
                    insCmd.Parameters.AddWithValue("@name", name);
                    insCmd.Parameters.AddWithValue("@xml", xml);
                    insCmd.ExecuteNonQuery();
                }
            }
            catch { }
        }

        EnsureDesignSeeded(ReceiptTemplateService.PastryReceiptName, ReceiptTemplateService.GetPastryDefaultXml());
        EnsureDesignSeeded(ReceiptTemplateService.CafeReceiptName, ReceiptTemplateService.GetCafeDefaultXml());
        EnsureDesignSeeded(ReceiptTemplateService.SaleDetailsReportName, ReceiptTemplateService.GetSaleDetailsReportDefaultXml());
        EnsureDesignSeeded(ReceiptTemplateService.SecondReceiptName, ReceiptTemplateService.GetSecondReceiptDefaultXml());
        EnsureDesignSeeded(ReceiptTemplateService.RemainingStockReceiptName, ReceiptTemplateService.GetRemainingStockDefaultXml());

        try
        {
            using var fixPastryCmd = connection.CreateCommand();
            fixPastryCmd.CommandText = """
                UPDATE PosReceiptDesigns
                SET ReceiptXml = REPLACE(
                        REPLACE(
                            REPLACE(
                                REPLACE(ReceiptXml,
                                    '<th style="text-align:center;">Qty</th>',
                                    '<th style="text-align:center; padding:5px 0;">Qty</th>'),
                                '<th style="text-align:right;">Price</th>',
                                '<th style="text-align:right; padding:5px 0;">Price</th>'),
                            '<td style="text-align:center;">',
                            '<td style="padding:8px 0; text-align:center;">'),
                        '<td style="text-align:right; font-weight:500;">',
                        '<td style="padding:8px 0; text-align:right; font-weight:500;">'),
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE LOWER(Name) IN (LOWER(@pastry), LOWER(@cafe));
                """;
            fixPastryCmd.Parameters.AddWithValue("@pastry", ReceiptTemplateService.PastryReceiptName);
            fixPastryCmd.Parameters.AddWithValue("@cafe", ReceiptTemplateService.CafeReceiptName);
            fixPastryCmd.ExecuteNonQuery();
        }
        catch { }

        try
        {
            using var fixSecondCmd = connection.CreateCommand();
            fixSecondCmd.CommandText = """
                UPDATE PosReceiptDesigns
                SET ReceiptXml = @secondXml, UpdatedAt = CURRENT_TIMESTAMP
                WHERE LOWER(Name) = LOWER(@secondName)
                  AND (ReceiptXml IS NULL OR ReceiptXml = '' OR ReceiptXml NOT LIKE '%order.datetime%');
                """;
            fixSecondCmd.Parameters.AddWithValue("@secondXml", ReceiptTemplateService.GetSecondReceiptDefaultXml());
            fixSecondCmd.Parameters.AddWithValue("@secondName", ReceiptTemplateService.SecondReceiptName);
            fixSecondCmd.ExecuteNonQuery();
        }
        catch { }

        // Logo rendering is XML-driven (no implicit injection), so existing Pastry/Cafe rows
        // seeded before the <img> block existed would never print a logo. Inject it once.
        try
        {
            var rowsToAddLogo = new List<(long Id, string Xml)>();
            using (var selCmd = connection.CreateCommand())
            {
                selCmd.CommandText = """
                    SELECT Id, ReceiptXml
                    FROM PosReceiptDesigns
                    WHERE LOWER(Name) IN (LOWER(@pastry), LOWER(@cafe))
                      AND ReceiptXml IS NOT NULL
                      AND LOWER(ReceiptXml) NOT LIKE '%<img%';
                    """;
                selCmd.Parameters.AddWithValue("@pastry", ReceiptTemplateService.PastryReceiptName);
                selCmd.Parameters.AddWithValue("@cafe", ReceiptTemplateService.CafeReceiptName);
                using var reader = selCmd.ExecuteReader();
                while (reader.Read())
                    rowsToAddLogo.Add((reader.GetInt64(0), reader.GetString(1)));
            }

            const string logoTag = """
                    <t t-if="receipt.company.logo">
                        <img class="pos-receipt-logo" t-att-src="receipt.company.logo" alt="Logo"/>
                    </t>
                """;

            foreach (var (id, xml) in rowsToAddLogo)
            {
                string updatedXml = System.Text.RegularExpressions.Regex.Replace(
                    xml,
                    @"<div\b[^>]*class\s*=\s*[""'][^""']*pos-receipt[^""']*[""'][^>]*>",
                    m => m.Value + "\n" + logoTag,
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (updatedXml == xml)
                    updatedXml = logoTag + "\n" + xml;

                using var updCmd = connection.CreateCommand();
                updCmd.CommandText = "UPDATE PosReceiptDesigns SET ReceiptXml = @xml, UpdatedAt = CURRENT_TIMESTAMP WHERE Id = @id;";
                updCmd.Parameters.AddWithValue("@xml", updatedXml);
                updCmd.Parameters.AddWithValue("@id", id);
                updCmd.ExecuteNonQuery();
            }
        }
        catch { }

        try
        {
            using var cleanupDesignsCmd = connection.CreateCommand();
            cleanupDesignsCmd.CommandText = """
                UPDATE PosConfigs
                SET LastReceiptDesignId = NULL
                WHERE LastReceiptDesignId IN (
                    SELECT Id FROM PosReceiptDesigns
                    WHERE Name IN ('Standard Order Receipt', 'Simplified Kitchen / Second Receipt')
                );

                UPDATE PosConfigs
                SET CustomOrderReceiptDesignId = (SELECT Id FROM PosReceiptDesigns WHERE Name = @pastryName LIMIT 1)
                WHERE CustomOrderReceiptDesignId IN (
                    SELECT Id FROM PosReceiptDesigns
                    WHERE Name IN ('Standard Order Receipt', 'Simplified Kitchen / Second Receipt')
                );

                UPDATE PosConfigs
                SET SecondReceiptDesignId = (SELECT Id FROM PosReceiptDesigns WHERE Name = @secondName LIMIT 1)
                WHERE SecondReceiptDesignId IN (
                    SELECT Id FROM PosReceiptDesigns
                    WHERE Name IN ('Standard Order Receipt', 'Simplified Kitchen / Second Receipt')
                );

                DELETE FROM PosReceiptDesigns
                WHERE Name IN ('Standard Order Receipt', 'Simplified Kitchen / Second Receipt');
                """;
            cleanupDesignsCmd.Parameters.AddWithValue("@pastryName", ReceiptTemplateService.PastryReceiptName);
            cleanupDesignsCmd.Parameters.AddWithValue("@secondName", ReceiptTemplateService.SecondReceiptName);
            cleanupDesignsCmd.ExecuteNonQuery();
        }
        catch { }

        using var checkConfig = connection.CreateCommand();
        checkConfig.CommandText = "SELECT COUNT(*) FROM OdooConfig WHERE Id = 1;";
        long configCount = (long)(checkConfig.ExecuteScalar() ?? 0L);
        if (configCount == 0)
        {
            using var seedConfig = connection.CreateCommand();
            seedConfig.CommandText = """
                INSERT INTO OdooConfig (Id, ServerUrl, DatabaseName, Username, ApiKey, LastSyncedAt, LastStatus, HasPurgedLegacyDemoData)
                VALUES (1, 'http://localhost:8069', '', '', '', NULL, 'Not Configured', 1);
                """;
            seedConfig.ExecuteNonQuery();
        }
        else
        {
            using var checkPurgedCmd = connection.CreateCommand();
            checkPurgedCmd.CommandText = "SELECT COALESCE(HasPurgedLegacyDemoData, 0) FROM OdooConfig WHERE Id = 1;";
            long hasPurged = Convert.ToInt64(checkPurgedCmd.ExecuteScalar() ?? 0L);
            if (hasPurged == 0)
            {
                PurgeAllEntityTablesInternal(connection);
                using var markPurgedCmd = connection.CreateCommand();
                markPurgedCmd.CommandText = "UPDATE OdooConfig SET HasPurgedLegacyDemoData = 1 WHERE Id = 1;";
                markPurgedCmd.ExecuteNonQuery();
            }
        }

        using (var versionCommand = connection.CreateCommand())
        {
            versionCommand.CommandText = "PRAGMA user_version;";
            long dbVersion = Convert.ToInt64(versionCommand.ExecuteScalar() ?? 0L);
            if (dbVersion < CurrentSchemaVersion)
            {
                using var indexCommand = connection.CreateCommand();
                indexCommand.CommandText = """
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_SessionId ON PosOrders(SessionId);
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_SessionOdooId ON PosOrders(SessionOdooId);
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_SessionName ON PosOrders(SessionName);
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_PosConfig_State ON PosOrders(PosConfigName, State);
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_PosRef ON PosOrders(PosReference);
                    CREATE INDEX IF NOT EXISTS IX_PosOrders_Uuid ON PosOrders(Uuid);
                    CREATE INDEX IF NOT EXISTS IX_PosOrderLines_OrderId ON PosOrderLines(OrderId);
                    CREATE INDEX IF NOT EXISTS IX_PosOrderLines_OrderOdooId ON PosOrderLines(OrderOdooId);
                    CREATE INDEX IF NOT EXISTS IX_PosPayments_OrderId ON PosPayments(OrderId);
                    CREATE INDEX IF NOT EXISTS IX_PosPayments_SessionId ON PosPayments(SessionId);
                    CREATE INDEX IF NOT EXISTS IX_PosPayments_Date ON PosPayments(PaymentDate);
                    CREATE INDEX IF NOT EXISTS IX_PosSessions_Config_State ON PosSessions(PosConfigId, State);
                    CREATE INDEX IF NOT EXISTS IX_Products_Avail_Cat ON Products(AvailableInPos, PosCategoryId);
                    CREATE INDEX IF NOT EXISTS IX_PendingSyncQueue_Status_Id ON PendingSyncQueue(Status, Id);
                    """;
                indexCommand.ExecuteNonQuery();

                using var setVersionCommand = connection.CreateCommand();
                setVersionCommand.CommandText = $"PRAGMA user_version = {CurrentSchemaVersion};";
                setVersionCommand.ExecuteNonQuery();
            }
        }
    }

    private static void PurgeAllEntityTablesInternal(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            DELETE FROM PendingSyncQueue;
            DELETE FROM Companies;
            DELETE FROM Users;
            DELETE FROM PosPaymentMethods;
            DELETE FROM PosCategories;
            DELETE FROM ProductAttributeValues;
            DELETE FROM ProductAttributes;
            DELETE FROM ProductTags;
            DELETE FROM ComboChoiceLines;
            DELETE FROM ComboChoices;
            DELETE FROM Products;
            DELETE FROM PosOrderLines;
            DELETE FROM PosPayments;
            DELETE FROM PosOrders;
            DELETE FROM PosSessions;
            DELETE FROM PosConfigs;

            UPDATE OdooConfig
            SET LastSyncedAt = NULL,
                LastCategoriesSyncedAt = NULL,
                LastAttributesSyncedAt = NULL,
                LastTagsSyncedAt = NULL,
                LastProductsSyncedAt = NULL,
                LastCombosSyncedAt = NULL,
                LastSessionsSyncedAt = NULL,
                LastOrdersSyncedAt = NULL,
                LastPaymentsSyncedAt = NULL,
                LastPosConfigsSyncedAt = NULL,
                LastCompaniesSyncedAt = NULL,
                LastPaymentMethodsSyncedAt = NULL
            WHERE Id = 1;
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task ClearAllLocalDataAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        PurgeAllEntityTablesInternal(connection);
        InvalidateAllCaches();
    }

    public async Task<DatabaseCountsSummary> GetDatabaseCountsAsync()
    {
        await using var connection = await OpenFastConnectionAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM Users),
                (SELECT COUNT(*) FROM PosCategories),
                (SELECT COUNT(*) FROM ProductAttributes),
                (SELECT COUNT(*) FROM ProductTags),
                (SELECT COUNT(*) FROM ComboChoices),
                (SELECT COUNT(*) FROM Products),
                (SELECT COUNT(*) FROM PosConfigs),
                (SELECT COUNT(*) FROM PosSessions),
                (SELECT COUNT(*) FROM PosOrders),
                (SELECT COUNT(*) FROM PosPayments),
                (SELECT COUNT(*) FROM Companies),
                (SELECT COUNT(*) FROM PosPaymentMethods),
                (SELECT COUNT(*) FROM PendingSyncQueue WHERE Status != 'Completed');
            """;

        await using var r = await cmd.ExecuteReaderAsync();
        if (await r.ReadAsync())
        {
            return new DatabaseCountsSummary(
                r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3),
                r.GetInt32(4), r.GetInt32(5), r.GetInt32(6), r.GetInt32(7),
                r.GetInt32(8), r.GetInt32(9), r.GetInt32(10), r.GetInt32(11),
                r.GetInt32(12));
        }
        return new DatabaseCountsSummary(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    // =========================================================================
    // ODOO CONFIG REPOSITORY
    // =========================================================================
    public async Task<OdooConfigRecord> GetOdooConfigAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ServerUrl, DatabaseName, Username, ApiKey, LastSyncedAt, LastStatus
            FROM OdooConfig WHERE Id = 1;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new OdooConfigRecord(
                reader.IsDBNull(0) ? "" : reader.GetString(0),
                reader.IsDBNull(1) ? "" : reader.GetString(1),
                reader.IsDBNull(2) ? "" : reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5)
            );
        }

        return new OdooConfigRecord("http://localhost:8069", "", "", "", null, "Not Configured");
    }

    public async Task SaveOdooConfigAsync(OdooConfigRecord config)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO OdooConfig (Id, ServerUrl, DatabaseName, Username, ApiKey, LastSyncedAt, LastStatus, HasPurgedLegacyDemoData)
            VALUES (1, @url, @db, @user, @key, @synced, @status, 1)
            ON CONFLICT(Id) DO UPDATE SET
                ServerUrl = excluded.ServerUrl,
                DatabaseName = excluded.DatabaseName,
                Username = excluded.Username,
                ApiKey = excluded.ApiKey;
            """;
        command.Parameters.AddWithValue("@url", config.ServerUrl.Trim());
        command.Parameters.AddWithValue("@db", config.DatabaseName.Trim());
        command.Parameters.AddWithValue("@user", config.Username.Trim());
        command.Parameters.AddWithValue("@key", config.ApiKey ?? "");
        command.Parameters.AddWithValue("@synced", (object?)config.LastSyncedAt ?? DBNull.Value);
        command.Parameters.AddWithValue("@status", (object?)config.LastStatus ?? "Saved");

        await command.ExecuteNonQueryAsync();
    }

    public async Task UpdateSyncStatusAsync(DateTime syncTime, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE OdooConfig
            SET LastSyncedAt = @synced, LastStatus = @status
            WHERE Id = 1;
            """;
        command.Parameters.AddWithValue("@synced", syncTime.ToString("yyyy-MM-dd HH:mm:ss"));
        command.Parameters.AddWithValue("@status", status);

        await command.ExecuteNonQueryAsync();
    }

    // =========================================================================
    // 1. COMPANIES REPOSITORY (res.company)
    // =========================================================================
    public async Task<List<CompanyRecord>> LoadAllCompaniesAsync()
    {
        if (_cachedCompanies != null) return _cachedCompanies;
        var list = new List<CompanyRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, Name, Street, Street2, City, StateName, Zip, CountryName,
                   Vat, Ice, CurrencyName, Phone, Email, Website, EmailDomain,
                   ColorIndex, ColorHex, ParentId, ParentName, LogoBase64
            FROM Companies
            ORDER BY COALESCE(OdooId, Id) ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new CompanyRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                Name = reader.GetString(2),
                Street = reader.IsDBNull(3) ? "" : reader.GetString(3),
                Street2 = reader.IsDBNull(4) ? "" : reader.GetString(4),
                City = reader.IsDBNull(5) ? "" : reader.GetString(5),
                StateName = reader.IsDBNull(6) ? "" : reader.GetString(6),
                Zip = reader.IsDBNull(7) ? "" : reader.GetString(7),
                CountryName = reader.IsDBNull(8) ? "" : reader.GetString(8),
                Vat = reader.IsDBNull(9) ? "" : reader.GetString(9),
                Ice = reader.IsDBNull(10) ? "" : reader.GetString(10),
                CurrencyName = reader.IsDBNull(11) ? "MAD" : reader.GetString(11),
                Phone = reader.IsDBNull(12) ? "" : reader.GetString(12),
                Email = reader.IsDBNull(13) ? "" : reader.GetString(13),
                Website = reader.IsDBNull(14) ? "" : reader.GetString(14),
                EmailDomain = reader.IsDBNull(15) ? "" : reader.GetString(15),
                ColorIndex = reader.IsDBNull(16) ? 2 : reader.GetInt32(16),
                ColorHex = reader.IsDBNull(17) ? "#D97736" : reader.GetString(17),
                ParentId = reader.IsDBNull(18) ? null : reader.GetInt32(18),
                ParentName = reader.IsDBNull(19) ? "" : reader.GetString(19),
                LogoBitmap = reader.IsDBNull(20) ? null : PosImageUtils.Base64ToBitmapSource(reader.GetString(20), 320)
            });
        }

        var byOdooId = list.Where(c => c.OdooId > 0).ToDictionary(c => c.OdooId, c => c);
        foreach (var comp in list)
        {
            if (comp.ParentId.HasValue && byOdooId.TryGetValue(comp.ParentId.Value, out var parent))
            {
                parent.Branches.Add(comp);
            }
        }

        _cachedCompanies = list;
        return list;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooCompaniesAsync(List<OdooCompanyDto> companies)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = companies.Select(c => c.OdooId).ToHashSet();

        foreach (var c in companies)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM Companies WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", c.OdooId);
            var existingObj = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingObj != null && existingObj != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE Companies
                    SET Name = @name, Street = @street, Street2 = @street2, City = @city,
                        StateName = @state, Zip = @zip, CountryName = @country,
                        Vat = @vat, Ice = @ice, CurrencyName = @currency,
                        Phone = @phone, Email = @email, Website = @website,
                        EmailDomain = @domain, ColorIndex = @colorIdx, ColorHex = @colorHex,
                        ParentId = @parentId, ParentName = @parentName, LogoBase64 = COALESCE(@logo, LogoBase64),
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO Companies (OdooId, Name, Street, Street2, City, StateName, Zip, CountryName,
                                           Vat, Ice, CurrencyName, Phone, Email, Website, EmailDomain,
                                           ColorIndex, ColorHex, ParentId, ParentName, LogoBase64)
                    VALUES (@odooId, @name, @street, @street2, @city, @state, @zip, @country,
                            @vat, @ice, @currency, @phone, @email, @website, @domain,
                            @colorIdx, @colorHex, @parentId, @parentName, @logo);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", c.OdooId);
            cmd.Parameters.AddWithValue("@name", c.Name);
            cmd.Parameters.AddWithValue("@street", c.Street ?? "");
            cmd.Parameters.AddWithValue("@street2", c.Street2 ?? "");
            cmd.Parameters.AddWithValue("@city", c.City ?? "");
            cmd.Parameters.AddWithValue("@state", c.StateName ?? "");
            cmd.Parameters.AddWithValue("@zip", c.Zip ?? "");
            cmd.Parameters.AddWithValue("@country", c.CountryName ?? "");
            cmd.Parameters.AddWithValue("@vat", c.Vat ?? "");
            cmd.Parameters.AddWithValue("@ice", c.Ice ?? "");
            cmd.Parameters.AddWithValue("@currency", c.CurrencyName ?? "MAD");
            cmd.Parameters.AddWithValue("@phone", c.Phone ?? "");
            cmd.Parameters.AddWithValue("@email", c.Email ?? "");
            cmd.Parameters.AddWithValue("@website", c.Website ?? "");
            cmd.Parameters.AddWithValue("@domain", c.EmailDomain ?? "");
            cmd.Parameters.AddWithValue("@colorIdx", c.ColorIndex);
            cmd.Parameters.AddWithValue("@colorHex", c.ColorHex ?? "#D97736");
            cmd.Parameters.AddWithValue("@parentId", (object?)c.ParentId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@parentName", c.ParentName ?? "");
            cmd.Parameters.AddWithValue("@logo", (object?)c.LogoBase64 ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM Companies;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooIds.Contains(oId.Value)) delIds.Add(id);
            }
        }

        foreach (long delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Companies WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedCompanies = null;
        return (imported, updated, deleted);
    }

    public async Task UpdateCompanySyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastCompaniesSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastCompanySyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastCompaniesSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 2. USERS REPOSITORY (res.users)
    // =========================================================================
    public async Task<List<PosUserRecord>> LoadAllUsersAsync()
    {
        if (_cachedUsers != null) return _cachedUsers;
        var globalConfig = await GetOdooConfigAsync();
        var users = new List<PosUserRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT OdooId, Name, Login, Email, Phone, Password, Pin, Status, AvatarBase64, IsVisibleInPos, IsPurpleTheme,
                   COALESCE(Role, 'User'), COALESCE(Language, 'English (US)'),
                   COALESCE(IsPosOnly, 0), AssignedPosConfigId, COALESCE(AssignedPosConfigName, ''),
                   COALESCE(OdooServerUrl, ''), COALESCE(OdooDatabase, '')
            FROM Users
            ORDER BY Name ASC;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int? odooId = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            string name = reader.GetString(1);
            string login = reader.GetString(2);
            string email = reader.IsDBNull(3) ? "" : reader.GetString(3);
            string phone = reader.IsDBNull(4) ? "" : reader.GetString(4);
            string password = reader.IsDBNull(5) ? "••••••••" : reader.GetString(5);
            string pin = reader.IsDBNull(6) ? "" : reader.GetString(6);
            string status = reader.IsDBNull(7) ? "Confirmed" : reader.GetString(7);
            string? avatarBase64 = reader.IsDBNull(8) ? null : reader.GetString(8);
            bool isVisible = reader.IsDBNull(9) || reader.GetInt32(9) == 1;
            bool isPurple = reader.IsDBNull(10) || reader.GetInt32(10) == 1;
            string role = reader.IsDBNull(11) ? "User" : reader.GetString(11);
            string language = reader.IsDBNull(12) ? "English (US)" : reader.GetString(12);
            bool isPosOnly = !reader.IsDBNull(13) && reader.GetInt32(13) == 1;
            int? assignedConfigId = reader.IsDBNull(14) ? null : reader.GetInt32(14);
            string assignedConfigName = reader.IsDBNull(15) ? "" : reader.GetString(15);
            string userServerUrl = reader.IsDBNull(16) ? "" : reader.GetString(16);
            string userDatabase = reader.IsDBNull(17) ? "" : reader.GetString(17);

            // If this user matches the global config username and has no custom password yet, inherit it
            if ((string.IsNullOrWhiteSpace(password) || password == "••••••••") &&
                !string.IsNullOrWhiteSpace(globalConfig.Username) &&
                string.Equals(login, globalConfig.Username, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(globalConfig.ApiKey))
            {
                password = globalConfig.ApiKey;
            }

            if (isPosOnly && !string.Equals(role, "POS Only", StringComparison.OrdinalIgnoreCase))
            {
                role = "POS Only";
            }

            users.Add(new PosUserRecord
            {
                OdooId = odooId,
                Name = name,
                Login = login,
                Email = email,
                Phone = phone,
                Password = password,
                Pin = pin,
                Role = role,
                IsPosOnly = isPosOnly,
                AssignedPosConfigId = assignedConfigId,
                AssignedPosConfigName = assignedConfigName,
                OdooServerUrl = string.IsNullOrWhiteSpace(userServerUrl) ? globalConfig.ServerUrl : userServerUrl,
                OdooDatabase = string.IsNullOrWhiteSpace(userDatabase) ? globalConfig.DatabaseName : userDatabase,
                Status = status,
                Language = language,
                AvatarBase64 = avatarBase64,
                IsVisibleInPos = isVisible,
                IsPurpleTheme = isPurple
            });
        }

        _cachedUsers = users;
        return users;
    }

    public async Task SaveUserRecordAsync(PosUserRecord user)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Users (OdooId, Name, Login, Email, Phone, Password, Pin, Role, IsPosOnly, AssignedPosConfigId, AssignedPosConfigName, OdooServerUrl, OdooDatabase, Status, Language, AvatarBase64, IsVisibleInPos, IsPurpleTheme)
            VALUES (@odooId, @name, @login, @email, @phone, @pass, @pin, @role, @isPosOnly, @posCfgId, @posCfgName, @serverUrl, @dbName, @status, @lang, @avatar, @visible, @theme)
            ON CONFLICT(Login) DO UPDATE SET
                OdooId = COALESCE(excluded.OdooId, Users.OdooId),
                Name = excluded.Name,
                Email = excluded.Email,
                Phone = excluded.Phone,
                Password = excluded.Password,
                Pin = excluded.Pin,
                Role = excluded.Role,
                IsPosOnly = excluded.IsPosOnly,
                AssignedPosConfigId = excluded.AssignedPosConfigId,
                AssignedPosConfigName = excluded.AssignedPosConfigName,
                OdooServerUrl = excluded.OdooServerUrl,
                OdooDatabase = excluded.OdooDatabase,
                Status = excluded.Status,
                Language = excluded.Language,
                AvatarBase64 = excluded.AvatarBase64,
                IsVisibleInPos = excluded.IsVisibleInPos,
                IsPurpleTheme = excluded.IsPurpleTheme;
            """;

        command.Parameters.AddWithValue("@odooId", (object?)user.OdooId ?? DBNull.Value);
        command.Parameters.AddWithValue("@name", user.Name);
        command.Parameters.AddWithValue("@login", user.Login);
        command.Parameters.AddWithValue("@email", user.Email);
        command.Parameters.AddWithValue("@phone", user.Phone);
        command.Parameters.AddWithValue("@pass", user.Password);
        command.Parameters.AddWithValue("@pin", user.Pin);
        command.Parameters.AddWithValue("@role", user.IsPosOnly ? "POS Only" : (user.Role ?? "Administrator"));
        command.Parameters.AddWithValue("@isPosOnly", user.IsPosOnly ? 1 : 0);
        command.Parameters.AddWithValue("@posCfgId", (object?)user.AssignedPosConfigId ?? DBNull.Value);
        command.Parameters.AddWithValue("@posCfgName", user.AssignedPosConfigName ?? "");
        command.Parameters.AddWithValue("@serverUrl", user.OdooServerUrl?.Trim() ?? "");
        command.Parameters.AddWithValue("@dbName", user.OdooDatabase?.Trim() ?? "");
        command.Parameters.AddWithValue("@status", user.Status);
        command.Parameters.AddWithValue("@lang", user.Language ?? "English (US)");
        command.Parameters.AddWithValue("@avatar", (object?)user.AvatarBase64 ?? DBNull.Value);
        command.Parameters.AddWithValue("@visible", user.IsVisibleInPos ? 1 : 0);
        command.Parameters.AddWithValue("@theme", user.IsPurpleTheme ? 1 : 0);

        await command.ExecuteNonQueryAsync();
        _cachedUsers = null;
    }

    public async Task<OdooConfigRecord?> GetUserSpecificOdooConfigAsync(int? userOdooId, string? userNameOrLogin)
    {
        var globalConfig = await GetOdooConfigAsync();
        var users = await LoadAllUsersAsync();

        PosUserRecord? matched = null;
        if (userOdooId.HasValue && userOdooId.Value > 0)
        {
            matched = users.FirstOrDefault(u => u.OdooId == userOdooId.Value);
        }
        if (matched == null && !string.IsNullOrWhiteSpace(userNameOrLogin))
        {
            matched = users.FirstOrDefault(u =>
                string.Equals(u.Login, userNameOrLogin.Trim(), StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Name, userNameOrLogin.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (matched != null && matched.HasConfiguredOdooCredentials)
        {
            string serverUrl = !string.IsNullOrWhiteSpace(matched.OdooServerUrl)
                ? matched.OdooServerUrl.Trim()
                : globalConfig.ServerUrl;
            string dbName = !string.IsNullOrWhiteSpace(matched.OdooDatabase)
                ? matched.OdooDatabase.Trim()
                : globalConfig.DatabaseName;

            return new OdooConfigRecord(
                serverUrl,
                dbName,
                matched.Login.Trim(),
                matched.Password,
                globalConfig.LastSyncedAt,
                globalConfig.LastStatus
            );
        }

        return null;
    }

    public async Task<(int? UserId, string? UserName)> GetSessionUserAsync(long? localSessionId, int? odooSessionId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT UserId, UserName
            FROM PosSessions
            WHERE (@localId IS NOT NULL AND Id = @localId)
               OR (@odooId IS NOT NULL AND OdooId = @odooId)
            ORDER BY Id DESC
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@localId", (object?)localSessionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@odooId", (object?)odooSessionId ?? DBNull.Value);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            int? uid = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            string? uname = reader.IsDBNull(1) ? null : reader.GetString(1);
            return (uid, uname);
        }
        return (null, null);
    }

    public async Task DeleteUserRecordAsync(string login)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Users WHERE Login = @login;";
        command.Parameters.AddWithValue("@login", login);

        await command.ExecuteNonQueryAsync();
        _cachedUsers = null;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooUsersAsync(List<OdooUserDto> odooUsers)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = odooUsers.Select(u => u.OdooId).ToHashSet();
        var odooLogins = odooUsers
            .Where(u => !string.IsNullOrWhiteSpace(u.Login))
            .Select(u => u.Login.Trim().ToLowerInvariant())
            .ToHashSet();

        foreach (var odooUser in odooUsers)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = """
                SELECT Id
                FROM Users
                WHERE (OdooId IS NOT NULL AND OdooId = @odooId) OR LOWER(Login) = @login
                LIMIT 1;
                """;
            checkCmd.Parameters.AddWithValue("@odooId", odooUser.OdooId);
            checkCmd.Parameters.AddWithValue("@login", odooUser.Login.Trim().ToLowerInvariant());

            var existingObj = await checkCmd.ExecuteScalarAsync();
            if (existingObj != null && existingObj != DBNull.Value)
            {
                long existingId = Convert.ToInt64(existingObj);
                await using var updateCmd = connection.CreateCommand();
                updateCmd.Transaction = transaction;
                updateCmd.CommandText = """
                    UPDATE Users
                    SET OdooId = @odooId,
                        Name = @name,
                        Login = @login,
                        Email = @email,
                        Phone = @phone,
                        Role = CASE WHEN COALESCE(IsPosOnly, 0) = 1 THEN 'POS Only' ELSE @role END,
                        Status = @status,
                        Language = @lang,
                        AvatarBase64 = @avatar
                    WHERE Id = @id;
                    """;
                updateCmd.Parameters.AddWithValue("@odooId", odooUser.OdooId);
                updateCmd.Parameters.AddWithValue("@name", odooUser.Name);
                updateCmd.Parameters.AddWithValue("@login", odooUser.Login);
                updateCmd.Parameters.AddWithValue("@email", odooUser.Email);
                updateCmd.Parameters.AddWithValue("@phone", odooUser.Phone);
                updateCmd.Parameters.AddWithValue("@role", odooUser.Role);
                updateCmd.Parameters.AddWithValue("@status", odooUser.Status);
                updateCmd.Parameters.AddWithValue("@lang", odooUser.Language);
                updateCmd.Parameters.AddWithValue("@avatar", (object?)odooUser.AvatarBase64 ?? DBNull.Value);
                updateCmd.Parameters.AddWithValue("@id", existingId);

                await updateCmd.ExecuteNonQueryAsync();
                updated++;
            }
            else
            {
                bool defaultPosOnly = !string.Equals(odooUser.Role, "Administrator", StringComparison.OrdinalIgnoreCase);
                await using var insertCmd = connection.CreateCommand();
                insertCmd.Transaction = transaction;
                insertCmd.CommandText = """
                    INSERT INTO Users (OdooId, Name, Login, Email, Phone, Password, Pin, Role, IsPosOnly, Status, Language, AvatarBase64, IsVisibleInPos, IsPurpleTheme)
                    VALUES (@odooId, @name, @login, @email, @phone, @pass, @pin, @role, @isPosOnly, @status, @lang, @avatar, 1, @theme);
                    """;
                insertCmd.Parameters.AddWithValue("@odooId", odooUser.OdooId);
                insertCmd.Parameters.AddWithValue("@name", odooUser.Name);
                insertCmd.Parameters.AddWithValue("@login", odooUser.Login);
                insertCmd.Parameters.AddWithValue("@email", odooUser.Email);
                insertCmd.Parameters.AddWithValue("@phone", odooUser.Phone);
                insertCmd.Parameters.AddWithValue("@pass", "••••••••");
                insertCmd.Parameters.AddWithValue("@pin", "");
                insertCmd.Parameters.AddWithValue("@role", defaultPosOnly ? "POS Only" : odooUser.Role);
                insertCmd.Parameters.AddWithValue("@isPosOnly", defaultPosOnly ? 1 : 0);
                insertCmd.Parameters.AddWithValue("@status", odooUser.Status);
                insertCmd.Parameters.AddWithValue("@lang", odooUser.Language);
                insertCmd.Parameters.AddWithValue("@avatar", (object?)odooUser.AvatarBase64 ?? DBNull.Value);
                insertCmd.Parameters.AddWithValue("@theme", odooUser.OdooId % 2 == 1 ? 1 : 0);

                await insertCmd.ExecuteNonQueryAsync();
                imported++;
            }
        }

        var usersToDelete = new List<long>();
        await using (var fetchAllCmd = connection.CreateCommand())
        {
            fetchAllCmd.Transaction = transaction;
            fetchAllCmd.CommandText = "SELECT Id, OdooId, Login FROM Users;";
            await using var reader = await fetchAllCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? odooId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                string login = reader.IsDBNull(2) ? "" : reader.GetString(2).Trim().ToLowerInvariant();

                bool existsInOdoo = (odooId.HasValue && odooIds.Contains(odooId.Value)) ||
                                    (!string.IsNullOrEmpty(login) && odooLogins.Contains(login));

                if (!existsInOdoo)
                {
                    usersToDelete.Add(id);
                }
            }
        }

        foreach (long deleteId in usersToDelete)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Users WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", deleteId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedUsers = null;
        return (imported, updated, deleted);
    }

    // =========================================================================
    // 3. POS PAYMENT METHODS REPOSITORY (pos.payment.method)
    // =========================================================================
    public async Task<List<PosPaymentMethodRecord>> LoadAllPaymentMethodsAsync()
    {
        if (_cachedPaymentMethods != null) return _cachedPaymentMethods;
        var list = new List<PosPaymentMethodRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, Name, MethodType, JournalId, JournalName, CompanyId, CompanyName,
                   LinkedPosConfigs, Integration, ImageBase64
            FROM PosPaymentMethods
            ORDER BY COALESCE(OdooId, Id) ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new PosPaymentMethodRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                Name = reader.GetString(2),
                MethodType = reader.IsDBNull(3) ? "cash" : reader.GetString(3),
                JournalId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                JournalName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                CompanyId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                CompanyName = reader.IsDBNull(7) ? "" : reader.GetString(7),
                LinkedPosConfigs = reader.IsDBNull(8) ? "" : reader.GetString(8),
                Integration = reader.IsDBNull(9) ? "None required" : reader.GetString(9),
                ImageBase64 = reader.IsDBNull(10) ? null : reader.GetString(10)
            });
        }

        _cachedPaymentMethods = list;
        return list;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooPaymentMethodsAsync(List<PosPaymentMethodDto> methods)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = methods.Select(m => m.OdooId).ToHashSet();

        foreach (var m in methods)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM PosPaymentMethods WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", m.OdooId);
            var existingObj = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingObj != null && existingObj != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE PosPaymentMethods
                    SET Name = @name, MethodType = @type, JournalId = @journalId, JournalName = @journalName,
                        CompanyId = @companyId, CompanyName = @companyName, LinkedPosConfigs = @shops,
                        Integration = @integration, ImageBase64 = @image, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosPaymentMethods (OdooId, Name, MethodType, JournalId, JournalName,
                                                   CompanyId, CompanyName, LinkedPosConfigs, Integration, ImageBase64)
                    VALUES (@odooId, @name, @type, @journalId, @journalName,
                            @companyId, @companyName, @shops, @integration, @image);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", m.OdooId);
            cmd.Parameters.AddWithValue("@name", m.Name);
            cmd.Parameters.AddWithValue("@type", m.MethodType ?? "cash");
            cmd.Parameters.AddWithValue("@journalId", (object?)m.JournalId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@journalName", m.JournalName ?? "");
            cmd.Parameters.AddWithValue("@companyId", (object?)m.CompanyId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@companyName", m.CompanyName ?? "");
            cmd.Parameters.AddWithValue("@shops", m.LinkedPosConfigs ?? "");
            cmd.Parameters.AddWithValue("@integration", m.Integration ?? "None required");
            cmd.Parameters.AddWithValue("@image", (object?)m.ImageBase64 ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM PosPaymentMethods;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooIds.Contains(oId.Value)) delIds.Add(id);
            }
        }

        foreach (long delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM PosPaymentMethods WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedPaymentMethods = null;
        return (imported, updated, deleted);
    }

    public async Task UpdatePaymentMethodSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastPaymentMethodsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastPaymentMethodSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastPaymentMethodsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 4. POS CATEGORIES REPOSITORY (pos.category)
    // =========================================================================
    public async Task<List<PosCategoryRecord>> LoadAllCategoriesAsync()
    {
        if (_cachedCategories != null) return _cachedCategories;
        var list = new List<PosCategoryRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, Name, ParentCategoryId, ParentCategoryName, LinkedPosConfigs, ColorIndex, ColorHex, Sequence, ImageBase64
            FROM PosCategories
            ORDER BY Sequence ASC, Name ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int colorIndex = reader.IsDBNull(6) ? 0 : reader.GetInt32(6);
            string? imgBase64 = reader.IsDBNull(9) ? null : reader.GetString(9);

            list.Add(new PosCategoryRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                Name = reader.GetString(2),
                ParentCategoryId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                ParentCategoryName = reader.IsDBNull(4) ? null : reader.GetString(4),
                LinkedPosConfigs = reader.IsDBNull(5) ? null : reader.GetString(5),
                ColorIndex = colorIndex,
                ColorHex = reader.IsDBNull(7) ? PosCategoryRecord.GetOdooColorHex(colorIndex) : reader.GetString(7),
                Sequence = reader.IsDBNull(8) ? 10 : reader.GetInt32(8),
                ImageBitmap = PosImageUtils.Base64ToBitmapSource(imgBase64, 128)
            });
        }

        _cachedCategories = list;
        return list;
    }

    public async Task SaveCategoryAsync(PosCategoryRecord category)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        if (category.Id > 0)
        {
            cmd.CommandText = """
                UPDATE PosCategories
                SET Name = @name, ParentCategoryId = @parentId, ParentCategoryName = @parentName,
                    LinkedPosConfigs = @shops, ColorIndex = @colorIndex, ColorHex = @colorHex,
                    Sequence = @sequence, ImageBase64 = COALESCE(@image, ImageBase64), UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @id;
                """;
            cmd.Parameters.AddWithValue("@id", category.Id);
        }
        else
        {
            cmd.CommandText = """
                INSERT INTO PosCategories (OdooId, Name, ParentCategoryId, ParentCategoryName, LinkedPosConfigs, ColorIndex, ColorHex, Sequence, ImageBase64)
                VALUES (@odooId, @name, @parentId, @parentName, @shops, @colorIndex, @colorHex, @sequence, @image);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("@odooId", (object?)category.OdooId ?? DBNull.Value);
        }

        cmd.Parameters.AddWithValue("@name", category.Name);
        cmd.Parameters.AddWithValue("@parentId", (object?)category.ParentCategoryId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@parentName", (object?)category.ParentCategoryName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@shops", (object?)category.LinkedPosConfigs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@colorIndex", category.ColorIndex);
        cmd.Parameters.AddWithValue("@colorHex", category.ColorHex);
        cmd.Parameters.AddWithValue("@sequence", category.Sequence);
        cmd.Parameters.AddWithValue("@image", (object?)category.ImageBase64 ?? DBNull.Value);

        if (category.Id > 0)
        {
            await cmd.ExecuteNonQueryAsync();
        }
        else
        {
            var newId = await cmd.ExecuteScalarAsync();
            if (newId != null && long.TryParse(newId.ToString(), out long generatedId))
                category.Id = generatedId;
        }
        _cachedCategories = null;
        _cachedProducts = null;
    }

    public async Task DeleteCategoryAsync(long id)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM PosCategories WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
        _cachedCategories = null;
        _cachedProducts = null;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooCategoriesAsync(List<PosCategoryDto> categories)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = categories.Select(c => c.OdooId).ToHashSet();

        foreach (var cat in categories)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM PosCategories WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", cat.OdooId);
            var existingObj = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingObj != null && existingObj != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE PosCategories
                    SET Name = @name, ParentCategoryId = @parentId, ParentCategoryName = @parentName,
                        LinkedPosConfigs = @shops, ColorIndex = @colorIndex, ColorHex = @colorHex,
                        Sequence = @sequence, ImageBase64 = COALESCE(@image, ImageBase64), UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosCategories (OdooId, Name, ParentCategoryId, ParentCategoryName, LinkedPosConfigs, ColorIndex, ColorHex, Sequence, ImageBase64)
                    VALUES (@odooId, @name, @parentId, @parentName, @shops, @colorIndex, @colorHex, @sequence, @image);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", cat.OdooId);
            cmd.Parameters.AddWithValue("@name", cat.Name);
            cmd.Parameters.AddWithValue("@parentId", (object?)cat.ParentCategoryId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@parentName", (object?)cat.ParentCategoryName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@shops", (object?)cat.LinkedPosConfigs ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@colorIndex", cat.ColorIndex);
            cmd.Parameters.AddWithValue("@colorHex", cat.ColorHex);
            cmd.Parameters.AddWithValue("@sequence", cat.Sequence);
            cmd.Parameters.AddWithValue("@image", (object?)cat.ImageBase64 ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        var toDelete = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM PosCategories;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? odooId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!odooId.HasValue || !odooIds.Contains(odooId.Value))
                    toDelete.Add(id);
            }
        }

        foreach (var delId in toDelete)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM PosCategories WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedCategories = null;
        _cachedProducts = null;
        return (imported, updated, deleted);
    }

    public async Task UpdateCategorySyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastCategoriesSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastCategorySyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastCategoriesSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 5. PRODUCT ATTRIBUTES & VALUES REPOSITORY
    // =========================================================================
    public async Task<List<ProductAttributeRecord>> LoadAllAttributesAsync()
    {
        var result = new List<ProductAttributeRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, Name, DisplayType, CreateVariant, NumberRelatedProducts
            FROM ProductAttributes
            ORDER BY Id ASC;
            """;

        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Add(new ProductAttributeRecord
                {
                    Id = reader.GetInt64(0),
                    OdooId = reader.GetInt32(1),
                    Name = reader.GetString(2),
                    DisplayType = reader.IsDBNull(3) ? "radio" : reader.GetString(3),
                    CreateVariant = reader.IsDBNull(4) ? "always" : reader.GetString(4),
                    NumberRelatedProducts = reader.IsDBNull(5) ? 0 : reader.GetInt32(5)
                });
            }
        }

        foreach (var attr in result)
        {
            attr.Values = await LoadAttributeValuesInternalAsync(connection, attr.OdooId);
        }

        return result;
    }

    private static async Task<List<ProductAttributeValueRecord>> LoadAttributeValuesInternalAsync(SqliteConnection connection, int attributeOdooId)
    {
        var values = new List<ProductAttributeValueRecord>();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, AttributeOdooId, Name, IsCustom, HtmlColor, ImageBase64, DefaultExtraPrice
            FROM ProductAttributeValues
            WHERE AttributeOdooId = @attrId
            ORDER BY Id ASC;
            """;
        cmd.Parameters.AddWithValue("@attrId", attributeOdooId);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(new ProductAttributeValueRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.GetInt32(1),
                AttributeOdooId = reader.GetInt32(2),
                Name = reader.GetString(3),
                IsCustom = !reader.IsDBNull(4) && reader.GetInt32(4) == 1,
                HtmlColor = reader.IsDBNull(5) ? null : reader.GetString(5),
                ImageBase64 = reader.IsDBNull(6) ? null : reader.GetString(6),
                DefaultExtraPrice = reader.IsDBNull(7) ? 0.0 : reader.GetDouble(7)
            });
        }

        return values;
    }

    public async Task<List<ProductAttributeValueRecord>> LoadAttributeValuesAsync(int attributeOdooId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        return await LoadAttributeValuesInternalAsync(connection, attributeOdooId);
    }

    public async Task<(int attrsImported, int attrsUpdated, int attrsDeleted, int valsImported, int valsUpdated, int valsDeleted)>
        UpsertOdooAttributesAsync(List<ProductAttributeDto> attributes, List<ProductAttributeValueDto> values)
    {
        int attrsImported = 0, attrsUpdated = 0, attrsDeleted = 0;
        int valsImported = 0, valsUpdated = 0, valsDeleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooAttrIds = attributes.Select(a => a.OdooId).ToHashSet();
        var odooValIds = values.Select(v => v.OdooId).ToHashSet();

        foreach (var attr in attributes)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM ProductAttributes WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", attr.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE ProductAttributes
                    SET Name = @name, DisplayType = @displayType, CreateVariant = @createVariant,
                        NumberRelatedProducts = @relatedProducts, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                attrsUpdated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO ProductAttributes (OdooId, Name, DisplayType, CreateVariant, NumberRelatedProducts)
                    VALUES (@odooId, @name, @displayType, @createVariant, @relatedProducts);
                    """;
                attrsImported++;
            }

            cmd.Parameters.AddWithValue("@odooId", attr.OdooId);
            cmd.Parameters.AddWithValue("@name", attr.Name);
            cmd.Parameters.AddWithValue("@displayType", attr.DisplayType);
            cmd.Parameters.AddWithValue("@createVariant", attr.CreateVariant);
            cmd.Parameters.AddWithValue("@relatedProducts", attr.NumberRelatedProducts);
            await cmd.ExecuteNonQueryAsync();
        }

        foreach (var val in values)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM ProductAttributeValues WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", val.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE ProductAttributeValues
                    SET AttributeOdooId = @attrId, Name = @name, IsCustom = @custom,
                        HtmlColor = @color, ImageBase64 = @image, DefaultExtraPrice = @extra,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                valsUpdated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO ProductAttributeValues (OdooId, AttributeOdooId, Name, IsCustom, HtmlColor, ImageBase64, DefaultExtraPrice)
                    VALUES (@odooId, @attrId, @name, @custom, @color, @image, @extra);
                    """;
                valsImported++;
            }

            cmd.Parameters.AddWithValue("@odooId", val.OdooId);
            cmd.Parameters.AddWithValue("@attrId", val.AttributeOdooId);
            cmd.Parameters.AddWithValue("@name", val.Name);
            cmd.Parameters.AddWithValue("@custom", val.IsCustom ? 1 : 0);
            cmd.Parameters.AddWithValue("@color", (object?)val.HtmlColor ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@image", (object?)val.ImageBase64 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@extra", val.DefaultExtraPrice);
            await cmd.ExecuteNonQueryAsync();
        }

        var delAttrs = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM ProductAttributes;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooAttrIds.Contains(oId.Value)) delAttrs.Add(id);
            }
        }

        foreach (var delId in delAttrs)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM ProductAttributes WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            attrsDeleted++;
        }

        var delVals = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM ProductAttributeValues;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooValIds.Contains(oId.Value)) delVals.Add(id);
            }
        }

        foreach (var delId in delVals)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM ProductAttributeValues WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            valsDeleted++;
        }

        await transaction.CommitAsync();
        return (attrsImported, attrsUpdated, attrsDeleted, valsImported, valsUpdated, valsDeleted);
    }

    public async Task UpdateAttributeSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastAttributesSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastAttributeSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastAttributesSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 6. PRODUCT TAGS REPOSITORY
    // =========================================================================
    public async Task<List<ProductTagRecord>> LoadAllTagsAsync()
    {
        var result = new List<ProductTagRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, Name, ColorIndex, ProductsCount
            FROM ProductTags
            ORDER BY Id ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ProductTagRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.GetInt32(1),
                Name = reader.GetString(2),
                ColorIndex = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                ProductsCount = reader.IsDBNull(4) ? 0 : reader.GetInt32(4)
            });
        }

        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooTagsAsync(List<ProductTagDto> tags)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooTagIds = tags.Select(t => t.OdooId).ToHashSet();

        foreach (var tag in tags)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM ProductTags WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", tag.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE ProductTags
                    SET Name = @name, ColorIndex = @color, ProductsCount = @count, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO ProductTags (OdooId, Name, ColorIndex, ProductsCount)
                    VALUES (@odooId, @name, @color, @count);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", tag.OdooId);
            cmd.Parameters.AddWithValue("@name", tag.Name);
            cmd.Parameters.AddWithValue("@color", tag.ColorIndex);
            cmd.Parameters.AddWithValue("@count", tag.ProductsCount);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM ProductTags;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooTagIds.Contains(oId.Value)) delIds.Add(id);
            }
        }

        foreach (var delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM ProductTags WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        return (imported, updated, deleted);
    }

    public async Task UpdateTagSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastTagsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastTagSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastTagsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 7. PRODUCTS REPOSITORY (product.template)
    // =========================================================================
    public async Task<List<ProductRecord>> LoadAllProductsAsync()
    {
        if (_cachedProducts != null) return _cachedProducts;
        var result = new List<ProductRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.Id, p.OdooId, p.Name, p.ProductType, p.ListPrice, p.StandardPrice, p.DefaultCode, p.Barcode,
                   p.PosCategoryId, p.PosCategoryName, p.VariantCount, p.ImageBase64, p.TagsJson, p.AttributesJson, p.ComboChoicesJson,
                   COALESCE(c.ColorIndex, 0),
                   COALESCE(p.InternalCategoryName, 'All'),
                   COALESCE(p.QtyAvailable, 0.0),
                   COALESCE(p.SaleOk, 1),
                   COALESCE(p.PurchaseOk, 1),
                   COALESCE(p.AvailableInPos, 1),
                   COALESCE(p.TrackInventory, 0),
                   COALESCE(p.ToWeight, 0),
                   COALESCE(p.SalesTaxLabel, '15%'),
                   COALESCE(p.SalesTaxRate, 15.0),
                   COALESCE(p.PurchaseTaxLabel, '15%'),
                   COALESCE(p.UomName, 'Units'),
                   COALESCE(p.CompanyName, ''),
                   COALESCE(p.PosDescription, ''),
                   COALESCE(p.IsSalesTaxIncluded, 0),
                   COALESCE(p.PosSequence, 0),
                   COALESCE(p.DisplayOrder, 0),
                   COALESCE(p.HasCustomOrder, 0),
                   ls.CurrentStock,
                   ls.UpdatedAt
            FROM Products p
            LEFT JOIN PosCategories c ON p.PosCategoryId = c.OdooId
            LEFT JOIN LocalProductStocks ls ON ls.Id = (
                SELECT Id FROM LocalProductStocks
                WHERE ProductLocalId = p.Id
                ORDER BY UpdatedAt DESC, Id DESC
                LIMIT 1
            )
            ORDER BY CASE WHEN COALESCE(p.HasCustomOrder, 0) = 1 THEN p.DisplayOrder ELSE p.PosSequence END ASC,
                     p.DisplayOrder ASC, p.Name ASC, COALESCE(p.OdooId, p.Id) ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new ProductRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                Name = reader.GetString(2),
                ProductType = reader.IsDBNull(3) ? "consu" : reader.GetString(3),
                ListPrice = reader.IsDBNull(4) ? 0.00m : Convert.ToDecimal(reader.GetDouble(4)),
                StandardPrice = reader.IsDBNull(5) ? 0.00m : Convert.ToDecimal(reader.GetDouble(5)),
                DefaultCode = reader.IsDBNull(6) ? "" : reader.GetString(6),
                Barcode = reader.IsDBNull(7) ? "" : reader.GetString(7),
                PosCategoryId = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                PosCategoryName = reader.IsDBNull(9) ? null : reader.GetString(9),
                VariantCount = reader.IsDBNull(10) ? 1 : reader.GetInt32(10),
                ImageBitmap = reader.IsDBNull(11) ? null : PosImageUtils.Base64ToBitmapSource(reader.GetString(11), 128),
                TagsJson = reader.IsDBNull(12) ? null : reader.GetString(12),
                AttributesJson = reader.IsDBNull(13) ? null : reader.GetString(13),
                ComboChoicesJson = reader.IsDBNull(14) ? null : reader.GetString(14),
                CategoryColorHex = PosCategoryRecord.GetOdooColorHex(reader.IsDBNull(15) ? 0 : reader.GetInt32(15)),
                InternalCategoryName = reader.IsDBNull(16) ? "All" : reader.GetString(16),
                QtyAvailable = reader.IsDBNull(17) ? 0.00m : Convert.ToDecimal(reader.GetDouble(17)),
                SaleOk = reader.IsDBNull(18) || reader.GetInt32(18) != 0,
                PurchaseOk = reader.IsDBNull(19) || reader.GetInt32(19) != 0,
                AvailableInPos = reader.IsDBNull(20) || reader.GetInt32(20) != 0,
                TrackInventory = !reader.IsDBNull(21) && reader.GetInt32(21) != 0,
                ToWeight = !reader.IsDBNull(22) && reader.GetInt32(22) != 0,
                SalesTaxLabel = reader.IsDBNull(23) ? "15%" : reader.GetString(23),
                SalesTaxRate = reader.IsDBNull(24) ? 15.0m : Convert.ToDecimal(reader.GetDouble(24)),
                PurchaseTaxLabel = reader.IsDBNull(25) ? "15%" : reader.GetString(25),
                UomName = reader.IsDBNull(26) ? "Units" : reader.GetString(26),
                CompanyName = reader.IsDBNull(27) ? "" : reader.GetString(27),
                PosDescription = reader.IsDBNull(28) ? "" : reader.GetString(28),
                IsSalesTaxIncluded = !reader.IsDBNull(29) && reader.GetInt32(29) != 0,
                PosSequence = reader.IsDBNull(30) ? 0 : reader.GetInt32(30),
                DisplayOrder = reader.IsDBNull(31) ? 0 : reader.GetInt32(31),
                HasCustomOrder = !reader.IsDBNull(32) && reader.GetInt32(32) != 0,
                LocalStockQty = reader.IsDBNull(33) ? null : Convert.ToDecimal(reader.GetDouble(33)),
                LocalStockUpdatedAt = reader.IsDBNull(34)
                    ? null
                    : (DateTime.TryParse(reader.GetString(34), CultureInfo.InvariantCulture, DateTimeStyles.None, out var localStockDt) ? localStockDt : null)
            });
        }

        _cachedProducts = result;
        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooProductsAsync(List<ProductDto> products)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var orderedProducts = products
            .OrderBy(p => p.PosSequence)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.OdooId)
            .ToList();
        var odooProductIds = orderedProducts.Select(p => p.OdooId).ToHashSet();

        int odooRank = 1;
        foreach (var p in orderedProducts)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM Products WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", p.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE Products
                    SET Name = @name, ProductType = @type, ListPrice = @listPrice, StandardPrice = @stdPrice,
                        DefaultCode = @sku, Barcode = @barcode, PosCategoryId = @catId, PosCategoryName = @catName,
                        InternalCategoryName = @internalCat, VariantCount = @variants, QtyAvailable = @qty,
                        SaleOk = @saleOk, PurchaseOk = @purchaseOk, AvailableInPos = @availPos,
                        TrackInventory = @trackInv, ToWeight = @toWeight,
                        SalesTaxLabel = @sTaxLbl, SalesTaxRate = @sTaxRate, PurchaseTaxLabel = @pTaxLbl,
                        UomName = @uom, CompanyName = @company, PosDescription = @posDesc, IsSalesTaxIncluded = @isTaxIncl,
                        ImageBase64 = COALESCE(@image, ImageBase64), TagsJson = @tags, AttributesJson = @attrs, ComboChoicesJson = @combos,
                        PosSequence = @posSequence,
                        DisplayOrder = CASE WHEN COALESCE(HasCustomOrder, 0) = 1 THEN DisplayOrder ELSE @odooRank END,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO Products (OdooId, Name, ProductType, ListPrice, StandardPrice, DefaultCode, Barcode,
                                         PosCategoryId, PosCategoryName, InternalCategoryName, VariantCount, QtyAvailable,
                                         SaleOk, PurchaseOk, AvailableInPos, TrackInventory, ToWeight,
                                         SalesTaxLabel, SalesTaxRate, PurchaseTaxLabel, UomName, CompanyName, PosDescription,
                                         IsSalesTaxIncluded, PosSequence, DisplayOrder, ImageBase64, TagsJson, AttributesJson, ComboChoicesJson)
                    VALUES (@odooId, @name, @type, @listPrice, @stdPrice, @sku, @barcode,
                            @catId, @catName, @internalCat, @variants, @qty,
                            @saleOk, @purchaseOk, @availPos, @trackInv, @toWeight,
                            @sTaxLbl, @sTaxRate, @pTaxLbl, @uom, @company, @posDesc,
                            @isTaxIncl, @posSequence, @odooRank, @image, @tags, @attrs, @combos);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", p.OdooId);
            cmd.Parameters.AddWithValue("@name", p.Name);
            cmd.Parameters.AddWithValue("@type", p.ProductType);
            cmd.Parameters.AddWithValue("@listPrice", (double)p.ListPrice);
            cmd.Parameters.AddWithValue("@stdPrice", (double)p.StandardPrice);
            cmd.Parameters.AddWithValue("@sku", p.DefaultCode ?? "");
            cmd.Parameters.AddWithValue("@barcode", p.Barcode ?? "");
            cmd.Parameters.AddWithValue("@catId", (object?)p.PosCategoryId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@catName", (object?)p.PosCategoryName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@internalCat", p.InternalCategoryName ?? "All");
            cmd.Parameters.AddWithValue("@variants", p.VariantCount);
            cmd.Parameters.AddWithValue("@qty", (double)p.QtyAvailable);
            cmd.Parameters.AddWithValue("@saleOk", p.SaleOk ? 1 : 0);
            cmd.Parameters.AddWithValue("@purchaseOk", p.PurchaseOk ? 1 : 0);
            cmd.Parameters.AddWithValue("@availPos", p.AvailableInPos ? 1 : 0);
            cmd.Parameters.AddWithValue("@trackInv", p.TrackInventory ? 1 : 0);
            cmd.Parameters.AddWithValue("@toWeight", p.ToWeight ? 1 : 0);
            cmd.Parameters.AddWithValue("@sTaxLbl", p.SalesTaxLabel ?? "15%");
            cmd.Parameters.AddWithValue("@sTaxRate", (double)p.SalesTaxRate);
            cmd.Parameters.AddWithValue("@pTaxLbl", p.PurchaseTaxLabel ?? "15%");
            cmd.Parameters.AddWithValue("@uom", p.UomName ?? "Units");
            cmd.Parameters.AddWithValue("@company", p.CompanyName ?? "");
            cmd.Parameters.AddWithValue("@posDesc", p.PosDescription ?? "");
            cmd.Parameters.AddWithValue("@isTaxIncl", p.IsSalesTaxIncluded ? 1 : 0);
            cmd.Parameters.AddWithValue("@image", (object?)p.ImageBase64 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@tags", (object?)p.TagsJson ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@attrs", (object?)p.AttributesJson ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@combos", (object?)p.ComboChoicesJson ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@posSequence", p.PosSequence);
            cmd.Parameters.AddWithValue("@odooRank", odooRank++);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM Products;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooProductIds.Contains(oId.Value)) delIds.Add(id);
            }
        }

        foreach (var delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Products WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        // Drop local stock snapshots whose product no longer exists in Odoo.
        await using (var cleanStocksCmd = connection.CreateCommand())
        {
            cleanStocksCmd.Transaction = transaction;
            cleanStocksCmd.CommandText = "DELETE FROM LocalProductStocks WHERE ProductLocalId NOT IN (SELECT Id FROM Products);";
            await cleanStocksCmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        _cachedProducts = null;
        return (imported, updated, deleted);
    }

    public async Task SaveProductsDisplayOrderAsync(IReadOnlyList<ProductRecord> orderedProducts, bool isCustomOrder = true)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "UPDATE Products SET DisplayOrder = @order, HasCustomOrder = @custom WHERE Id = @id;";
        var orderParam = cmd.Parameters.Add("@order", SqliteType.Integer);
        var customParam = cmd.Parameters.Add("@custom", SqliteType.Integer);
        var idParam = cmd.Parameters.Add("@id", SqliteType.Integer);
        for (int i = 0; i < orderedProducts.Count; i++)
        {
            orderedProducts[i].DisplayOrder = i + 1;
            orderedProducts[i].HasCustomOrder = isCustomOrder;
            orderParam.Value = i + 1;
            customParam.Value = isCustomOrder ? 1 : 0;
            idParam.Value = orderedProducts[i].Id;
            await cmd.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        _cachedProducts = null;
    }

    public async Task ResetProductsToOdooOrderAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE Products SET HasCustomOrder = 0, DisplayOrder = PosSequence;";
        await cmd.ExecuteNonQueryAsync();
        _cachedProducts = null;
    }

    public async Task UpdateProductSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastProductsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastProductSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastProductsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 8. COMBO CHOICES REPOSITORY
    // =========================================================================
    public async Task<List<ComboChoiceRecord>> LoadAllComboChoicesAsync()
    {
        var result = new List<ComboChoiceRecord>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, OdooId, Name FROM ComboChoices ORDER BY Id ASC;";

        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Add(new ComboChoiceRecord
                {
                    Id = reader.GetInt64(0),
                    OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    Name = reader.GetString(2)
                });
            }
        }

        foreach (var combo in result)
        {
            if (combo.OdooId.HasValue)
            {
                await using var lineCmd = connection.CreateCommand();
                lineCmd.CommandText = """
                    SELECT Id, OdooId, ComboId, ProductId, ProductName, OriginalPrice, ExtraPrice
                    FROM ComboChoiceLines
                    WHERE ComboId = @comboId
                    ORDER BY Id ASC;
                    """;
                lineCmd.Parameters.AddWithValue("@comboId", combo.OdooId.Value);

                await using var lineReader = await lineCmd.ExecuteReaderAsync();
                while (await lineReader.ReadAsync())
                {
                    combo.Lines.Add(new ComboChoiceLineRecord
                    {
                        Id = lineReader.GetInt64(0),
                        OdooId = lineReader.IsDBNull(1) ? null : lineReader.GetInt32(1),
                        ComboId = lineReader.IsDBNull(2) ? null : lineReader.GetInt32(2),
                        ProductId = lineReader.IsDBNull(3) ? null : lineReader.GetInt32(3),
                        ProductName = lineReader.GetString(4),
                        OriginalPrice = lineReader.IsDBNull(5) ? 0.00m : Convert.ToDecimal(lineReader.GetDouble(5)),
                        ExtraPrice = lineReader.IsDBNull(6) ? 0.00m : Convert.ToDecimal(lineReader.GetDouble(6))
                    });
                }
                combo.NotifyLinesChanged();
            }
        }

        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooCombosAsync(List<ComboChoiceDto> combos, List<ComboChoiceLineDto> lines)
    {
        int imported = 0, updated = 0, deleted = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooComboIds = combos.Select(c => c.OdooId).ToHashSet();
        var odooLineIds = lines.Select(l => l.OdooId).ToHashSet();

        foreach (var c in combos)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM ComboChoices WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", c.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = "UPDATE ComboChoices SET Name = @name, UpdatedAt = CURRENT_TIMESTAMP WHERE OdooId = @odooId;";
                updated++;
            }
            else
            {
                cmd.CommandText = "INSERT INTO ComboChoices (OdooId, Name) VALUES (@odooId, @name);";
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", c.OdooId);
            cmd.Parameters.AddWithValue("@name", c.Name);
            await cmd.ExecuteNonQueryAsync();
        }

        foreach (var l in lines)
        {
            await using var checkLine = connection.CreateCommand();
            checkLine.Transaction = transaction;
            checkLine.CommandText = "SELECT Id FROM ComboChoiceLines WHERE OdooId = @odooId LIMIT 1;";
            checkLine.Parameters.AddWithValue("@odooId", l.OdooId);
            var existingLineId = await checkLine.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingLineId != null && existingLineId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE ComboChoiceLines
                    SET ComboId = @comboId, ProductId = @productId, ProductName = @productName,
                        OriginalPrice = @origPrice, ExtraPrice = @extraPrice, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO ComboChoiceLines (OdooId, ComboId, ProductId, ProductName, OriginalPrice, ExtraPrice)
                    VALUES (@odooId, @comboId, @productId, @productName, @origPrice, @extraPrice);
                    """;
            }

            cmd.Parameters.AddWithValue("@odooId", l.OdooId);
            cmd.Parameters.AddWithValue("@comboId", l.ComboId);
            cmd.Parameters.AddWithValue("@productId", (object?)l.ProductId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@productName", l.ProductName);
            cmd.Parameters.AddWithValue("@origPrice", (double)l.OriginalPrice);
            cmd.Parameters.AddWithValue("@extraPrice", (double)l.ExtraPrice);
            await cmd.ExecuteNonQueryAsync();
        }

        var delLineIds = new List<long>();
        await using (var fetchLinesCmd = connection.CreateCommand())
        {
            fetchLinesCmd.Transaction = transaction;
            fetchLinesCmd.CommandText = "SELECT Id, OdooId FROM ComboChoiceLines;";
            await using var reader = await fetchLinesCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooLineIds.Contains(oId.Value)) delLineIds.Add(id);
            }
        }

        foreach (var delLineId in delLineIds)
        {
            await using var delLineCmd = connection.CreateCommand();
            delLineCmd.Transaction = transaction;
            delLineCmd.CommandText = "DELETE FROM ComboChoiceLines WHERE Id = @id;";
            delLineCmd.Parameters.AddWithValue("@id", delLineId);
            await delLineCmd.ExecuteNonQueryAsync();
        }

        var delComboIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM ComboChoices;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooComboIds.Contains(oId.Value)) delComboIds.Add(id);
            }
        }

        foreach (var delId in delComboIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM ComboChoices WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        return (imported, updated, deleted);
    }

    public async Task UpdateComboSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastCombosSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastComboSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastCombosSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 9. POS SESSIONS REPOSITORY (pos.session)
    // =========================================================================
    public async Task<List<PosSessionRecord>> LoadAllSessionsAsync()
    {
        var result = new List<PosSessionRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        // Ensure any active session on PosConfigs has a corresponding row in PosSessions
        try
        {
            await using var syncCfgSessCmd = connection.CreateCommand();
            syncCfgSessCmd.CommandText = """
                INSERT INTO PosSessions (OdooId, Name, PosConfigId, PosConfigName, UserId, UserName, StartAt, State, OpeningBalance, IsSynced)
                SELECT c.CurrentSessionId,
                       COALESCE(NULLIF(c.CurrentSessionName, ''), c.Name || '/00001'),
                       c.OdooId,
                       c.Name,
                       c.ActiveUserId,
                       COALESCE(NULLIF(c.ActiveUserName, ''), 'Mitchell Admin'),
                       COALESCE(c.UpdatedAt, CURRENT_TIMESTAMP),
                       COALESCE(NULLIF(c.CurrentSessionState, ''), 'opened'),
                       COALESCE(c.OpeningBalance, 0.0),
                       0
                FROM PosConfigs c
                WHERE LOWER(COALESCE(c.CurrentSessionState, 'closed')) != 'closed'
                  AND NOT EXISTS (
                      SELECT 1 FROM PosSessions s
                      WHERE (c.CurrentSessionId IS NOT NULL AND (s.OdooId = c.CurrentSessionId OR s.Id = c.CurrentSessionId))
                         OR (s.PosConfigId = c.OdooId AND LOWER(COALESCE(s.State, 'opened')) != 'closed')
                         OR (c.CurrentSessionName IS NOT NULL AND c.CurrentSessionName != '' AND s.Name = c.CurrentSessionName)
                  );
                """;
            await syncCfgSessCmd.ExecuteNonQueryAsync();
        }
        catch { }

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT s.Id, s.OdooId, s.Name, s.PosConfigId, s.PosConfigName, s.UserId, s.UserName,
                   COALESCE(s.UserAvatarBase64, u.AvatarBase64),
                   s.StartAt, s.StopAt, s.State, s.OpeningBalance, s.ClosingBalance,
                   s.OrdersCount, s.TotalPaymentsAmount, s.Employees
            FROM PosSessions s
            LEFT JOIN Users u ON s.UserId = u.OdooId
            ORDER BY COALESCE(s.OdooId, s.Id) DESC;
            """;

        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Add(new PosSessionRecord
                {
                    Id = reader.GetInt64(0),
                    OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    Name = reader.GetString(2),
                    PosConfigId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    PosConfigName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    UserId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    UserName = reader.IsDBNull(6) ? "" : reader.GetString(6),
                    UserAvatarBitmap = reader.IsDBNull(7) ? null : PosImageUtils.Base64ToBitmapSource(reader.GetString(7), 64),
                    StartAt = reader.IsDBNull(8) ? null : (DateTime.TryParse(reader.GetString(8), out var st) ? st : null),
                    StopAt = reader.IsDBNull(9) ? null : (DateTime.TryParse(reader.GetString(9), out var sp) ? sp : null),
                    State = reader.IsDBNull(10) ? "opened" : reader.GetString(10),
                    OpeningBalance = reader.IsDBNull(11) ? 0.00m : Convert.ToDecimal(reader.GetDouble(11)),
                    ClosingBalance = reader.IsDBNull(12) ? 0.00m : Convert.ToDecimal(reader.GetDouble(12)),
                    OrdersCount = reader.IsDBNull(13) ? 0 : reader.GetInt32(13),
                    TotalPaymentsAmount = reader.IsDBNull(14) ? 0.00m : Convert.ToDecimal(reader.GetDouble(14)),
                    Employees = reader.IsDBNull(15) ? "" : reader.GetString(15)
                });
            }
        }

        // One grouped query replaces one full table scan per session.
        var statsByOdooId = new Dictionary<int, (int Count, decimal Total)>();
        var statsBySessionId = new Dictionary<long, (int Count, decimal Total)>();
        var statsByName = new Dictionary<string, (int Count, decimal Total)>(StringComparer.OrdinalIgnoreCase);
        await using (var aggCmd = connection.CreateCommand())
        {
            aggCmd.CommandText = """
                SELECT SessionId, SessionOdooId, SessionName, COUNT(*), COALESCE(SUM(AmountTotal), 0.0)
                FROM PosOrders
                WHERE LOWER(COALESCE(State, 'paid')) NOT IN ('draft', 'ongoing', 'new', 'cancel', 'cancelled')
                GROUP BY SessionId, SessionOdooId, SessionName;
                """;
            await using var reader = await aggCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                int count = reader.GetInt32(3);
                decimal total = reader.IsDBNull(4) ? 0m : Convert.ToDecimal(reader.GetDouble(4));
                if (!reader.IsDBNull(0))
                {
                    long sessionId = reader.GetInt64(0);
                    statsBySessionId[sessionId] = (count, total);
                }
                if (!reader.IsDBNull(1))
                {
                    int odooId = reader.GetInt32(1);
                    statsByOdooId[odooId] = (count, total);
                }
                if (!reader.IsDBNull(2))
                {
                    string name = reader.GetString(2);
                    if (!string.IsNullOrWhiteSpace(name)) statsByName[name] = (count, total);
                }
            }
        }

        foreach (var sess in result)
        {
            (int Count, decimal Total) stats = default;
            if (sess.OdooId.HasValue) statsByOdooId.TryGetValue(sess.OdooId.Value, out stats);
            if (stats.Count == 0) statsBySessionId.TryGetValue(sess.Id, out stats);
            if (stats.Count == 0 && !string.IsNullOrWhiteSpace(sess.Name)) statsByName.TryGetValue(sess.Name, out stats);
            sess.OrdersCount = Math.Max(sess.OrdersCount, stats.Count);
            sess.TotalPaymentsAmount = Math.Max(sess.TotalPaymentsAmount, stats.Total);
        }

        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooSessionsAsync(List<PosSessionDto> sessions)
    {
        int imported = 0, updated = 0, deleted = 0;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = sessions.Select(s => s.OdooId).ToHashSet();

        foreach (var s in sessions)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id, COALESCE(IsSynced, 1) FROM PosSessions WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", s.OdooId);

            long? existingId = null;
            bool isLocalUnsynced = false;
            await using (var r = await checkCmd.ExecuteReaderAsync())
            {
                if (await r.ReadAsync())
                {
                    existingId = r.GetInt64(0);
                    isLocalUnsynced = r.GetInt32(1) == 0;
                }
            }

            if (isLocalUnsynced)
            {
                continue;
            }

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId.HasValue)
            {
                cmd.CommandText = """
                    UPDATE PosSessions
                    SET Name = @name, PosConfigId = @posConfigId, PosConfigName = @posConfigName,
                        UserId = @userId, UserName = @userName, UserAvatarBase64 = COALESCE(@avatar, UserAvatarBase64),
                        StartAt = @startAt, StopAt = @stopAt, State = @state,
                        OpeningBalance = @openBal, ClosingBalance = @closeBal,
                        OrdersCount = @ordersCount, TotalPaymentsAmount = @totalPayments,
                        Employees = @employees, IsSynced = 1, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosSessions (OdooId, Name, PosConfigId, PosConfigName, UserId, UserName, UserAvatarBase64,
                                            StartAt, StopAt, State, OpeningBalance, ClosingBalance, OrdersCount, TotalPaymentsAmount, Employees, IsSynced)
                    VALUES (@odooId, @name, @posConfigId, @posConfigName, @userId, @userName, @avatar,
                            @startAt, @stopAt, @state, @openBal, @closeBal, @ordersCount, @totalPayments, @employees, 1);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", s.OdooId);
            cmd.Parameters.AddWithValue("@name", s.Name);
            cmd.Parameters.AddWithValue("@posConfigId", (object?)s.PosConfigId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@posConfigName", s.PosConfigName ?? "");
            cmd.Parameters.AddWithValue("@userId", (object?)s.UserId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@userName", s.UserName ?? "");
            cmd.Parameters.AddWithValue("@avatar", (object?)s.UserAvatarBase64 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@startAt", s.StartAt.HasValue ? s.StartAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
            cmd.Parameters.AddWithValue("@stopAt", s.StopAt.HasValue ? s.StopAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
            cmd.Parameters.AddWithValue("@state", s.State);
            cmd.Parameters.AddWithValue("@openBal", (double)s.OpeningBalance);
            cmd.Parameters.AddWithValue("@closeBal", (double)s.ClosingBalance);
            cmd.Parameters.AddWithValue("@ordersCount", s.OrdersCount);
            cmd.Parameters.AddWithValue("@totalPayments", (double)s.TotalPaymentsAmount);
            cmd.Parameters.AddWithValue("@employees", s.Employees ?? "");
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        var genSettings = await GetGeneralSettingsAsync();
        DateTime? reconciliationCutoffUtc = GeneralSettingsRecord.GetRetrievalCutoffUtc(genSettings.SyncDataRetrievalPeriod);
        string? reconciliationCutoff = reconciliationCutoffUtc?.ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = """
                SELECT Id, OdooId, COALESCE(IsSynced, 1)
                FROM PosSessions
                WHERE COALESCE(StopAt, StartAt) IS NULL OR @cutoff IS NULL OR COALESCE(StopAt, StartAt) >= @cutoff;
                """;
            fetchCmd.Parameters.AddWithValue("@cutoff", (object?)reconciliationCutoff ?? DBNull.Value);
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                bool isSynced = reader.GetInt32(2) != 0;
                // Keep local sessions (where OdooId is null); only delete synced Odoo sessions that no longer exist on the server
                if (isSynced && oId.HasValue && !odooIds.Contains(oId.Value))
                    delIds.Add(id);
            }
        }

        foreach (var delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM PosSessions WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        return (imported, updated, deleted);
    }

    public async Task UpdateSessionSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastSessionsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastSessionSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastSessionsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 10. POS ORDERS & ORDER LINES REPOSITORY (pos.order & pos.order.line)
    // =========================================================================
    public async Task<Dictionary<string, double[]>> LoadLast7DaysSalesByShopAsync()
    {
        var result = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        DateTime start = DateTime.Today.AddDays(-6);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT PosConfigName, substr(DateOrder, 1, 10) AS DayStr, COALESCE(SUM(AmountTotal), 0.0)
            FROM PosOrders
            WHERE LOWER(COALESCE(State, 'paid')) NOT IN ('cancel', 'cancelled', 'draft', 'ongoing', 'new')
              AND DateOrder >= @startDate
            GROUP BY PosConfigName, substr(DateOrder, 1, 10);
            """;
        cmd.Parameters.AddWithValue("@startDate", start.ToString("yyyy-MM-dd 00:00:00", CultureInfo.InvariantCulture));

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (reader.IsDBNull(0) || reader.IsDBNull(1)) continue;
            string shop = reader.GetString(0);
            string dayStr = reader.GetString(1);
            double sum = reader.IsDBNull(2) ? 0.0 : reader.GetDouble(2);
            if (string.IsNullOrWhiteSpace(shop) || !DateTime.TryParse(dayStr, out var day)) continue;
            int index = (day.Date - start).Days;
            if (index is < 0 or > 6) continue;
            if (!result.TryGetValue(shop, out var points))
            {
                points = new double[7];
                result[shop] = points;
            }
            points[index] += sum;
        }
        return result;
    }

    public async Task LoadOrderDetailsAsync(PosOrderRecord order)
    {
        if (order == null) return;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        order.Lines.Clear();
        await using (var lineCmd = connection.CreateCommand())
        {
            lineCmd.CommandText = """
                SELECT Id, OdooId, OrderId, OrderOdooId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl
                FROM PosOrderLines
                WHERE (@orderId IS NOT NULL AND OrderId = @orderId)
                   OR (@odooId IS NOT NULL AND OrderOdooId = @odooId)
                LIMIT 500;
                """;
            lineCmd.Parameters.AddWithValue("@orderId", order.Id);
            lineCmd.Parameters.AddWithValue("@odooId", (object?)order.OdooId ?? DBNull.Value);
            await using var reader = await lineCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                order.Lines.Add(new PosOrderLineRecord
                {
                    Id = reader.GetInt64(0),
                    OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    OrderId = reader.IsDBNull(2) ? order.Id : reader.GetInt64(2),
                    OrderOdooId = reader.IsDBNull(3) ? order.OdooId : reader.GetInt32(3),
                    ProductId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    ProductName = reader.IsDBNull(5) ? "" : reader.GetString(5),
                    IsEdited = !reader.IsDBNull(6) && reader.GetInt32(6) == 1,
                    Qty = reader.IsDBNull(7) ? 1m : Convert.ToDecimal(reader.GetDouble(7)),
                    PriceUnit = reader.IsDBNull(8) ? 0m : Convert.ToDecimal(reader.GetDouble(8)),
                    Discount = reader.IsDBNull(9) ? 0m : Convert.ToDecimal(reader.GetDouble(9)),
                    Taxes = reader.IsDBNull(10) ? "15%" : reader.GetString(10),
                    PriceSubtotal = reader.IsDBNull(11) ? 0m : Convert.ToDecimal(reader.GetDouble(11)),
                    PriceSubtotalIncl = reader.IsDBNull(12) ? 0m : Convert.ToDecimal(reader.GetDouble(12))
                });
            }
        }

        order.Payments.Clear();
        await using (var payCmd = connection.CreateCommand())
        {
            payCmd.CommandText = """
                SELECT Id, OdooId, OrderId, OrderOdooId, OrderName, SessionId, SessionOdooId, SessionName,
                       CashierName, PaymentMethodId, PaymentMethodName, Amount, CurrencyName, ForeignCurrency, PaymentDate
                FROM PosPayments
                WHERE (@orderId IS NOT NULL AND OrderId = @orderId)
                   OR (@odooId IS NOT NULL AND OrderOdooId = @odooId)
                   OR (@orderName != '' AND OrderName = @orderName)
                LIMIT 500;
                """;
            payCmd.Parameters.AddWithValue("@orderId", order.Id);
            payCmd.Parameters.AddWithValue("@odooId", (object?)order.OdooId ?? DBNull.Value);
            payCmd.Parameters.AddWithValue("@orderName", order.Name ?? "");
            await using var reader = await payCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                order.Payments.Add(new PosPaymentRecord
                {
                    Id = reader.GetInt64(0),
                    OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    OrderId = reader.IsDBNull(2) ? order.Id : reader.GetInt64(2),
                    OrderOdooId = reader.IsDBNull(3) ? order.OdooId : reader.GetInt32(3),
                    OrderName = reader.IsDBNull(4) ? (order.Name ?? "") : reader.GetString(4),
                    SessionId = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                    SessionOdooId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    SessionName = reader.IsDBNull(7) ? "" : reader.GetString(7),
                    CashierName = reader.IsDBNull(8) ? "" : reader.GetString(8),
                    PaymentMethodId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    PaymentMethodName = reader.IsDBNull(10) ? "Cash" : reader.GetString(10),
                    Amount = reader.IsDBNull(11) ? 0m : Convert.ToDecimal(reader.GetDouble(11)),
                    CurrencyName = reader.IsDBNull(12) ? "MAD" : reader.GetString(12),
                    ForeignCurrency = reader.IsDBNull(13) ? "—" : reader.GetString(13),
                    PaymentDate = reader.IsDBNull(14) ? null : (DateTime.TryParse(reader.GetString(14), out var date) ? date : null)
                });
            }
        }
    }

    public async Task<List<PosOrderRecord>> LoadDraftOrdersForShopAsync(string shopName)
    {
        var drafts = new List<PosOrderRecord>();
        await using var connection = await OpenFastConnectionAsync();

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT Id, OdooId, Name, PosReference, TrackingNumber, SessionId, SessionOdooId, SessionName, PosConfigName,
                       DateOrder, CashierId, CashierName, AmountTotal, AmountTax, AmountPaid, State, Company, Note,
                       COALESCE(Uuid, ''), COALESCE(CustomerName, '')
                FROM PosOrders
                WHERE PosConfigName = @shop
                  AND LOWER(COALESCE(State, 'paid')) IN ('draft', 'ongoing', 'new')
                ORDER BY Id ASC;
                """;
            cmd.Parameters.AddWithValue("@shop", shopName ?? "");

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                drafts.Add(new PosOrderRecord
                {
                    Id = r.GetInt64(0),
                    OdooId = r.IsDBNull(1) ? null : r.GetInt32(1),
                    Name = r.GetString(2),
                    PosReference = r.IsDBNull(3) ? "" : r.GetString(3),
                    TrackingNumber = r.IsDBNull(4) ? "" : r.GetString(4),
                    SessionId = r.IsDBNull(5) ? null : r.GetInt32(5),
                    SessionOdooId = r.IsDBNull(6) ? null : r.GetInt32(6),
                    SessionName = r.IsDBNull(7) ? "" : r.GetString(7),
                    PosConfigName = r.IsDBNull(8) ? "" : r.GetString(8),
                    DateOrder = r.IsDBNull(9) ? null : (DateTime.TryParse(r.GetString(9), out var d) ? d : null),
                    CashierId = r.IsDBNull(10) ? null : r.GetInt32(10),
                    CashierName = r.IsDBNull(11) ? "" : r.GetString(11),
                    AmountTotal = r.IsDBNull(12) ? 0m : Convert.ToDecimal(r.GetDouble(12)),
                    AmountTax = r.IsDBNull(13) ? 0m : Convert.ToDecimal(r.GetDouble(13)),
                    AmountPaid = r.IsDBNull(14) ? 0m : Convert.ToDecimal(r.GetDouble(14)),
                    State = r.IsDBNull(15) ? "draft" : r.GetString(15),
                    Company = r.IsDBNull(16) ? "My Company" : r.GetString(16),
                    Note = r.IsDBNull(17) ? "" : r.GetString(17),
                    Uuid = string.IsNullOrWhiteSpace(r.GetString(18)) ? Guid.NewGuid().ToString() : r.GetString(18),
                    CustomerName = r.GetString(19),
                    IsSynced = false
                });
            }
        }

        if (drafts.Count == 0) return drafts;

        var byId = drafts.ToDictionary(d => d.Id, d => d);
        string inClause = string.Join(",", byId.Keys);
        await using var lineCmd = connection.CreateCommand();
        lineCmd.CommandText = $"""
            SELECT Id, OdooId, OrderId, OrderOdooId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl
            FROM PosOrderLines
            WHERE OrderId IN ({inClause});
            """;
        await using var lr = await lineCmd.ExecuteReaderAsync();
        while (await lr.ReadAsync())
        {
            long ordId = lr.GetInt64(2);
            if (byId.TryGetValue(ordId, out var parent))
            {
                parent.Lines.Add(new PosOrderLineRecord
                {
                    Id = lr.GetInt64(0),
                    OdooId = lr.IsDBNull(1) ? null : lr.GetInt32(1),
                    OrderId = ordId,
                    OrderOdooId = lr.IsDBNull(3) ? null : lr.GetInt32(3),
                    ProductId = lr.IsDBNull(4) ? null : lr.GetInt32(4),
                    ProductName = lr.GetString(5),
                    IsEdited = !lr.IsDBNull(6) && lr.GetInt32(6) == 1,
                    Qty = lr.IsDBNull(7) ? 1m : Convert.ToDecimal(lr.GetDouble(7)),
                    PriceUnit = lr.IsDBNull(8) ? 0m : Convert.ToDecimal(lr.GetDouble(8)),
                    Discount = lr.IsDBNull(9) ? 0m : Convert.ToDecimal(lr.GetDouble(9)),
                    Taxes = lr.IsDBNull(10) ? "15%" : lr.GetString(10),
                    PriceSubtotal = lr.IsDBNull(11) ? 0m : Convert.ToDecimal(lr.GetDouble(11)),
                    PriceSubtotalIncl = lr.IsDBNull(12) ? 0m : Convert.ToDecimal(lr.GetDouble(12))
                });
            }
        }

        return drafts;
    }

    public async Task<List<PosOrderRecord>> LoadCurrentSessionOrdersAsync(
        long? sessionId, int? sessionOdooId, string? sessionName)
    {
        var orders = new List<PosOrderRecord>();
        await using var connection = await OpenFastConnectionAsync();

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT Id, OdooId, Name, PosReference, TrackingNumber, SessionId, SessionOdooId, SessionName, PosConfigName,
                       DateOrder, CashierId, CashierName, FiscalPosition, AmountTotal, AmountTax, AmountPaid,
                       State, IsEdited, Company, Note, COALESCE(Uuid, ''), COALESCE(IsSynced, 1), COALESCE(CustomerName, '')
                FROM PosOrders
                WHERE LOWER(COALESCE(State, 'paid')) NOT IN ('draft', 'ongoing', 'new', 'cancel', 'cancelled')
                  AND (
                        (@sessId IS NOT NULL AND (SessionId = @sessId OR SessionOdooId = @sessId))
                     OR (@sessOdooId IS NOT NULL AND (SessionOdooId = @sessOdooId OR SessionId = @sessOdooId))
                     OR (@sessName != '' AND SessionName = @sessName)
                  )
                ORDER BY COALESCE(OdooId, Id) DESC;
                """;
            cmd.Parameters.AddWithValue("@sessId", (object?)sessionId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sessOdooId", (object?)sessionOdooId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sessName", sessionName?.Trim() ?? "");

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                orders.Add(new PosOrderRecord
                {
                    Id = r.GetInt64(0),
                    OdooId = r.IsDBNull(1) ? null : r.GetInt32(1),
                    Name = r.GetString(2),
                    PosReference = r.IsDBNull(3) ? "" : r.GetString(3),
                    TrackingNumber = r.IsDBNull(4) ? "" : r.GetString(4),
                    SessionId = r.IsDBNull(5) ? null : r.GetInt32(5),
                    SessionOdooId = r.IsDBNull(6) ? null : r.GetInt32(6),
                    SessionName = r.IsDBNull(7) ? "" : r.GetString(7),
                    PosConfigName = r.IsDBNull(8) ? "" : r.GetString(8),
                    DateOrder = r.IsDBNull(9) ? null : (DateTime.TryParse(r.GetString(9), out var d) ? d : null),
                    CashierId = r.IsDBNull(10) ? null : r.GetInt32(10),
                    CashierName = r.IsDBNull(11) ? "" : r.GetString(11),
                    FiscalPosition = r.IsDBNull(12) ? "Standard Tax" : r.GetString(12),
                    AmountTotal = r.IsDBNull(13) ? 0m : Convert.ToDecimal(r.GetDouble(13)),
                    AmountTax = r.IsDBNull(14) ? 0m : Convert.ToDecimal(r.GetDouble(14)),
                    AmountPaid = r.IsDBNull(15) ? 0m : Convert.ToDecimal(r.GetDouble(15)),
                    State = r.IsDBNull(16) ? "paid" : r.GetString(16),
                    IsEdited = !r.IsDBNull(17) && r.GetInt32(17) == 1,
                    Company = r.IsDBNull(18) ? "My Company" : r.GetString(18),
                    Note = r.IsDBNull(19) ? "" : r.GetString(19),
                    Uuid = string.IsNullOrWhiteSpace(r.GetString(20)) ? Guid.NewGuid().ToString() : r.GetString(20),
                    IsSynced = r.IsDBNull(21) || r.GetInt32(21) != 0,
                    CustomerName = r.GetString(22)
                });
            }
        }

        if (orders.Count == 0) return orders;

        var byId = orders.ToDictionary(o => o.Id, o => o);
        var byOdooId = orders.Where(o => o.OdooId.HasValue).GroupBy(o => o.OdooId!.Value).ToDictionary(g => g.Key, g => g.First());
        string idIn = string.Join(",", byId.Keys);
        string odooIn = byOdooId.Count > 0 ? string.Join(",", byOdooId.Keys) : "-1";

        await using (var lineCmd = connection.CreateCommand())
        {
            lineCmd.CommandText = $"""
                SELECT Id, OdooId, OrderId, OrderOdooId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl
                FROM PosOrderLines
                WHERE OrderId IN ({idIn}) OR OrderOdooId IN ({odooIn});
                """;
            await using var lr = await lineCmd.ExecuteReaderAsync();
            while (await lr.ReadAsync())
            {
                long? ordId = lr.IsDBNull(2) ? null : lr.GetInt64(2);
                int? ordOdooId = lr.IsDBNull(3) ? null : lr.GetInt32(3);
                PosOrderRecord? parent = (ordId.HasValue && byId.TryGetValue(ordId.Value, out var p1)) ? p1
                    : (ordOdooId.HasValue && byOdooId.TryGetValue(ordOdooId.Value, out var p2) ? p2 : null);

                if (parent != null)
                {
                    parent.Lines.Add(new PosOrderLineRecord
                    {
                        Id = lr.GetInt64(0),
                        OdooId = lr.IsDBNull(1) ? null : lr.GetInt32(1),
                        OrderId = ordId ?? parent.Id,
                        OrderOdooId = ordOdooId ?? parent.OdooId,
                        ProductId = lr.IsDBNull(4) ? null : lr.GetInt32(4),
                        ProductName = lr.GetString(5),
                        IsEdited = !lr.IsDBNull(6) && lr.GetInt32(6) == 1,
                        Qty = lr.IsDBNull(7) ? 1m : Convert.ToDecimal(lr.GetDouble(7)),
                        PriceUnit = lr.IsDBNull(8) ? 0m : Convert.ToDecimal(lr.GetDouble(8)),
                        Discount = lr.IsDBNull(9) ? 0m : Convert.ToDecimal(lr.GetDouble(9)),
                        Taxes = lr.IsDBNull(10) ? "15%" : lr.GetString(10),
                        PriceSubtotal = lr.IsDBNull(11) ? 0m : Convert.ToDecimal(lr.GetDouble(11)),
                        PriceSubtotalIncl = lr.IsDBNull(12) ? 0m : Convert.ToDecimal(lr.GetDouble(12))
                    });
                }
            }
        }

        await using (var payCmd = connection.CreateCommand())
        {
            payCmd.CommandText = $"""
                SELECT Id, OdooId, OrderId, OrderOdooId, OrderName, SessionId, SessionOdooId, SessionName, CashierName,
                       PaymentMethodId, PaymentMethodName, Amount, CurrencyName, ForeignCurrency, PaymentDate
                FROM PosPayments
                WHERE OrderId IN ({idIn}) OR OrderOdooId IN ({odooIn});
                """;
            await using var pr = await payCmd.ExecuteReaderAsync();
            while (await pr.ReadAsync())
            {
                long? ordId = pr.IsDBNull(2) ? null : pr.GetInt64(2);
                int? ordOdooId = pr.IsDBNull(3) ? null : pr.GetInt32(3);
                PosOrderRecord? parent = (ordId.HasValue && byId.TryGetValue(ordId.Value, out var p1)) ? p1
                    : (ordOdooId.HasValue && byOdooId.TryGetValue(ordOdooId.Value, out var p2) ? p2 : null);

                if (parent != null)
                {
                    parent.Payments.Add(new PosPaymentRecord
                    {
                        Id = pr.GetInt64(0),
                        OdooId = pr.IsDBNull(1) ? null : pr.GetInt32(1),
                        OrderId = ordId ?? parent.Id,
                        OrderOdooId = ordOdooId ?? parent.OdooId,
                        OrderName = pr.IsDBNull(4) ? parent.Name : pr.GetString(4),
                        SessionId = pr.IsDBNull(5) ? null : pr.GetInt64(5),
                        SessionOdooId = pr.IsDBNull(6) ? null : pr.GetInt32(6),
                        SessionName = pr.IsDBNull(7) ? "" : pr.GetString(7),
                        CashierName = pr.IsDBNull(8) ? "" : pr.GetString(8),
                        PaymentMethodId = pr.IsDBNull(9) ? null : pr.GetInt32(9),
                        PaymentMethodName = pr.IsDBNull(10) ? "Cash" : pr.GetString(10),
                        Amount = pr.IsDBNull(11) ? 0m : Convert.ToDecimal(pr.GetDouble(11)),
                        CurrencyName = pr.IsDBNull(12) ? "MAD" : pr.GetString(12),
                        ForeignCurrency = pr.IsDBNull(13) ? "—" : pr.GetString(13),
                        PaymentDate = pr.IsDBNull(14) ? null : (DateTime.TryParse(pr.GetString(14), out var pd) ? pd : null)
                    });
                }
            }
        }

        return orders;
    }

    public async Task<List<PosOrderRecord>> LoadAllOrdersAsync(string? sessionFilter = null)
    {
        if (_cachedAllOrders == null)
        {
            var allOrders = new List<PosOrderRecord>();
            var users = await LoadAllUsersAsync();
            var userAvatarByOdooId = users
                .Where(u => u.OdooId.HasValue && !string.IsNullOrWhiteSpace(u.AvatarBase64))
                .GroupBy(u => u.OdooId!.Value)
                .ToDictionary(g => g.Key, g => PosImageUtils.Base64ToBitmapSource(g.First().AvatarBase64, 64));

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            // Query 1: Load all orders in 1 query (without joining large AvatarBase64 blobs on every row)
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT o.Id, o.OdooId, o.Name, o.PosReference, o.TrackingNumber, o.SessionId, o.SessionOdooId, o.SessionName, o.PosConfigName,
                           o.DateOrder, o.CashierId, o.CashierName, o.CashierAvatarBase64, o.FiscalPosition,
                           o.AmountTotal, o.AmountTax, o.AmountPaid, o.Margin, o.MarginRatio, o.State, o.IsEdited, o.Company, o.Note, o.LinesJson,
                           COALESCE(o.Uuid, ''), COALESCE(o.IsSynced, 1), COALESCE(o.CustomerName, '')
                    FROM PosOrders o
                    ORDER BY COALESCE(o.OdooId, o.Id) DESC;
                    """;

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    int? cashierId = reader.IsDBNull(10) ? null : reader.GetInt32(10);
                    string? avatarB64 = !reader.IsDBNull(12) ? reader.GetString(12) : null;
                    BitmapSource? avatarBitmap = null;
                    if (!string.IsNullOrWhiteSpace(avatarB64))
                    {
                        avatarBitmap = PosImageUtils.Base64ToBitmapSource(avatarB64, 64);
                    }
                    else if (cashierId.HasValue && userAvatarByOdooId.TryGetValue(cashierId.Value, out var uAv))
                    {
                        avatarBitmap = uAv;
                    }

                    string uuid = reader.IsDBNull(24) || string.IsNullOrWhiteSpace(reader.GetString(24))
                        ? Guid.NewGuid().ToString()
                        : reader.GetString(24);

                    allOrders.Add(new PosOrderRecord
                    {
                        Id = reader.GetInt64(0),
                        OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                        Name = reader.GetString(2),
                        PosReference = reader.IsDBNull(3) ? "" : reader.GetString(3),
                        TrackingNumber = reader.IsDBNull(4) ? "" : reader.GetString(4),
                        SessionId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                        SessionOdooId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                        SessionName = reader.IsDBNull(7) ? "" : reader.GetString(7),
                        PosConfigName = reader.IsDBNull(8) ? "" : reader.GetString(8),
                        DateOrder = reader.IsDBNull(9) ? null : (DateTime.TryParse(reader.GetString(9), out var d) ? d : null),
                        CashierId = cashierId,
                        CashierName = reader.IsDBNull(11) ? "" : reader.GetString(11),
                        CashierAvatarBitmap = avatarBitmap,
                        FiscalPosition = reader.IsDBNull(13) ? "Standard Tax" : reader.GetString(13),
                        AmountTotal = reader.IsDBNull(14) ? 0.00m : Convert.ToDecimal(reader.GetDouble(14)),
                        AmountTax = reader.IsDBNull(15) ? 0.00m : Convert.ToDecimal(reader.GetDouble(15)),
                        AmountPaid = reader.IsDBNull(16) ? 0.00m : Convert.ToDecimal(reader.GetDouble(16)),
                        Margin = reader.IsDBNull(17) ? 0.00m : Convert.ToDecimal(reader.GetDouble(17)),
                        MarginRatio = reader.IsDBNull(18) ? 0.00m : Convert.ToDecimal(reader.GetDouble(18)),
                        State = reader.IsDBNull(19) ? "paid" : reader.GetString(19),
                        IsEdited = !reader.IsDBNull(20) && reader.GetInt32(20) == 1,
                        Company = reader.IsDBNull(21) ? "My Company" : reader.GetString(21),
                        Note = reader.IsDBNull(22) ? "" : reader.GetString(22),
                        RefundedOrderIdsJson = reader.IsDBNull(23) ? null : reader.GetString(23),
                        Uuid = uuid,
                        IsSynced = reader.IsDBNull(25) || reader.GetInt32(25) != 0,
                        CustomerName = reader.IsDBNull(26) ? "" : reader.GetString(26)
                    });
                }
            }

            var byLocalId = allOrders.ToDictionary(o => o.Id, o => o);
            var byOdooId = allOrders.Where(o => o.OdooId.HasValue).GroupBy(o => o.OdooId!.Value).ToDictionary(g => g.Key, g => g.First());
            var byName = allOrders.Where(o => !string.IsNullOrWhiteSpace(o.Name)).GroupBy(o => o.Name.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            // Query 2: Load all order lines in 1 single query and attach in memory
            await using (var lineCmd = connection.CreateCommand())
            {
                lineCmd.CommandText = """
                    SELECT Id, OdooId, OrderId, OrderOdooId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl
                    FROM PosOrderLines;
                    """;
                await using var lr = await lineCmd.ExecuteReaderAsync();
                while (await lr.ReadAsync())
                {
                    long? ordId = lr.IsDBNull(2) ? null : lr.GetInt64(2);
                    int? ordOdooId = lr.IsDBNull(3) ? null : lr.GetInt32(3);

                    PosOrderRecord? parent = null;
                    if (ordId.HasValue && byLocalId.TryGetValue(ordId.Value, out var p1))
                        parent = p1;
                    else if (ordOdooId.HasValue && byOdooId.TryGetValue(ordOdooId.Value, out var p2))
                        parent = p2;

                    if (parent != null)
                    {
                        parent.Lines.Add(new PosOrderLineRecord
                        {
                            Id = lr.GetInt64(0),
                            OdooId = lr.IsDBNull(1) ? null : lr.GetInt32(1),
                            OrderId = ordId ?? parent.Id,
                            OrderOdooId = ordOdooId ?? parent.OdooId,
                            ProductId = lr.IsDBNull(4) ? null : lr.GetInt32(4),
                            ProductName = lr.GetString(5),
                            IsEdited = !lr.IsDBNull(6) && lr.GetInt32(6) == 1,
                            Qty = lr.IsDBNull(7) ? 1.00m : Convert.ToDecimal(lr.GetDouble(7)),
                            PriceUnit = lr.IsDBNull(8) ? 0.00m : Convert.ToDecimal(lr.GetDouble(8)),
                            Discount = lr.IsDBNull(9) ? 0.00m : Convert.ToDecimal(lr.GetDouble(9)),
                            Taxes = lr.IsDBNull(10) ? "15%" : lr.GetString(10),
                            PriceSubtotal = lr.IsDBNull(11) ? 0.00m : Convert.ToDecimal(lr.GetDouble(11)),
                            PriceSubtotalIncl = lr.IsDBNull(12) ? 0.00m : Convert.ToDecimal(lr.GetDouble(12))
                        });
                    }
                }
            }

            // Query 3: Load all payments in 1 single query and attach in memory
            await using (var payCmd = connection.CreateCommand())
            {
                payCmd.CommandText = """
                    SELECT Id, OdooId, OrderId, OrderOdooId, OrderName, SessionId, SessionOdooId, SessionName, CashierName,
                           PaymentMethodId, PaymentMethodName, Amount, CurrencyName, ForeignCurrency, PaymentDate
                    FROM PosPayments;
                    """;
                await using var pr = await payCmd.ExecuteReaderAsync();
                while (await pr.ReadAsync())
                {
                    long? ordId = pr.IsDBNull(2) ? null : pr.GetInt64(2);
                    int? ordOdooId = pr.IsDBNull(3) ? null : pr.GetInt32(3);
                    string ordName = pr.IsDBNull(4) ? "" : pr.GetString(4);

                    PosOrderRecord? parent = null;
                    if (ordId.HasValue && byLocalId.TryGetValue(ordId.Value, out var p1))
                        parent = p1;
                    else if (ordOdooId.HasValue && byOdooId.TryGetValue(ordOdooId.Value, out var p2))
                        parent = p2;
                    else if (!string.IsNullOrWhiteSpace(ordName) && byName.TryGetValue(ordName, out var p3))
                        parent = p3;

                    if (parent != null)
                    {
                        parent.Payments.Add(new PosPaymentRecord
                        {
                            Id = pr.GetInt64(0),
                            OdooId = pr.IsDBNull(1) ? null : pr.GetInt32(1),
                            OrderId = ordId ?? parent.Id,
                            OrderOdooId = ordOdooId ?? parent.OdooId,
                            OrderName = string.IsNullOrWhiteSpace(ordName) ? parent.Name : ordName,
                            SessionId = pr.IsDBNull(5) ? null : pr.GetInt64(5),
                            SessionOdooId = pr.IsDBNull(6) ? null : pr.GetInt32(6),
                            SessionName = pr.IsDBNull(7) ? "" : pr.GetString(7),
                            CashierName = pr.IsDBNull(8) ? "" : pr.GetString(8),
                            PaymentMethodId = pr.IsDBNull(9) ? null : pr.GetInt32(9),
                            PaymentMethodName = pr.IsDBNull(10) ? "Cash" : pr.GetString(10),
                            Amount = pr.IsDBNull(11) ? 0.00m : Convert.ToDecimal(pr.GetDouble(11)),
                            CurrencyName = pr.IsDBNull(12) ? "MAD" : pr.GetString(12),
                            ForeignCurrency = pr.IsDBNull(13) ? "—" : pr.GetString(13),
                            PaymentDate = pr.IsDBNull(14) ? null : (DateTime.TryParse(pr.GetString(14), out var pd) ? pd : null)
                        });
                    }
                }
            }

            // Link Original Orders <-> Refund Orders bidirectionally
            var linkByOdooId = allOrders.Where(o => o.OdooId.HasValue).ToDictionary(o => o.OdooId!.Value, o => o);
            var linkByName = allOrders
                .Where(o => !string.IsNullOrWhiteSpace(o.Name) && o.Name != "/")
                .GroupBy(o => o.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            static void AddLink(PosOrderRecord a, PosOrderRecord b)
            {
                if (a == b) return;
                if (!a.LinkedRefundOrders.Contains(b)) a.LinkedRefundOrders.Add(b);
                if (!b.LinkedRefundOrders.Contains(a)) b.LinkedRefundOrders.Add(a);
            }

            foreach (var order in allOrders)
            {
                if (!string.IsNullOrWhiteSpace(order.RefundedOrderIdsJson))
                {
                    try
                    {
                        var ids = JsonSerializer.Deserialize<List<int>>(order.RefundedOrderIdsJson);
                        if (ids != null)
                        {
                            foreach (int targetId in ids)
                            {
                                if (linkByOdooId.TryGetValue(targetId, out var origOrder))
                                    AddLink(order, origOrder);
                            }
                        }
                    }
                    catch { }
                }

                if (order.Name.EndsWith(" REFUND", StringComparison.OrdinalIgnoreCase))
                {
                    string baseName = order.Name[..^" REFUND".Length].Trim();
                    if (linkByName.TryGetValue(baseName, out var origByName))
                        AddLink(order, origByName);
                }
            }

            foreach (var order in allOrders)
            {
                order.NotifyLinkedRefundsChanged();
            }

            _cachedAllOrders = allOrders;
        }

        if (string.IsNullOrWhiteSpace(sessionFilter))
            return [.. _cachedAllOrders];

        string filter = sessionFilter.Trim();
        return _cachedAllOrders
            .Where(o => string.Equals(o.SessionName, filter, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(o.PosConfigName, filter, StringComparison.OrdinalIgnoreCase) ||
                        (o.SessionOdooId.HasValue && o.SessionOdooId.Value.ToString() == filter))
            .ToList();
    }

    // Fixed device digit for this desktop app. It is deliberately NOT copied from
    // Odoo Web POS orders: the desktop app is its own device, so its
    // pos_reference / tracking_number values can never collide with the web POS.
    //
    // 4 is the only digit with zero references in the existing PosOrders data
    // (2, 8 and 9 are all live in the last 30 days; 3, 6 and 9 dominate 2026).
    // Change this only after checking that the new digit is unused.
    private const int DesktopDeviceDigit = 4;

    public async Task<(int NextSequence, int DeviceDigit)> GetNextOrderSequenceForShopAsync(
        string shopName,
        int configOdooId,
        int? sessionOdooId = null)
    {
        int maxSeq = 0;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Name, PosReference, TrackingNumber
            FROM PosOrders
            WHERE (PosConfigName = @shop OR (@sessId IS NOT NULL AND SessionOdooId = @sessId))
              AND (COALESCE(IsSynced, 1) = 0 OR LOWER(COALESCE(State, 'paid')) IN ('draft', 'ongoing', 'new'))

            UNION ALL

            SELECT Name, PosReference, TrackingNumber
            FROM (
                SELECT Name, PosReference, TrackingNumber
                FROM PosOrders
                WHERE PosConfigName = @shop
                   OR (@sessId IS NOT NULL AND SessionOdooId = @sessId)
                ORDER BY COALESCE(DateOrder, '') DESC, COALESCE(OdooId, 0) DESC, Id DESC
                LIMIT 100
            );
            """;
        cmd.Parameters.AddWithValue("@shop", shopName ?? "");
        cmd.Parameters.AddWithValue("@sessId", (object?)sessionOdooId ?? DBNull.Value);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string name = reader.IsDBNull(0) ? "" : reader.GetString(0);
            string posRef = reader.IsDBNull(1) ? "" : reader.GetString(1);

            // 1. Parse sequence from Name (e.g. "Furniture Shop - 000002" -> 2)
            int dashIdx = name.LastIndexOf('-');
            if (dashIdx >= 0 && dashIdx + 1 < name.Length)
            {
                string tail = name[(dashIdx + 1)..].Trim();
                if (int.TryParse(tail, NumberStyles.Integer, CultureInfo.InvariantCulture, out int nameSeq) && nameSeq > maxSeq)
                {
                    maxSeq = nameSeq;
                }
            }

            // 2. Parse sequence from PosReference (e.g. "262-1-000002")
            if (!string.IsNullOrWhiteSpace(posRef))
            {
                string[] parts = posRef.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length >= 3 &&
                    int.TryParse(parts[^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int refSeq) &&
                    refSeq > maxSeq)
                {
                    maxSeq = refSeq;
                }
            }
        }

        return (maxSeq + 1, DesktopDeviceDigit);
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooOrdersAsync(
        List<PosOrderDto> orders,
        List<PosOrderLineDto> lines,
        List<PosPaymentDto>? payments = null)
    {
        _cachedAllOrders = null;
        int imported = 0, updated = 0, deleted = 0;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooOrderIds = orders.Select(o => o.OdooId).ToHashSet();
        var odooLineIds = lines.Select(l => l.OdooId).ToHashSet();

        foreach (var o in orders)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = """
                SELECT Id FROM PosOrders
                WHERE OdooId = @odooId
                   OR (PosReference IS NOT NULL AND PosReference != '' AND PosReference = @refNum)
                LIMIT 1;
                """;
            checkCmd.Parameters.AddWithValue("@odooId", o.OdooId);
            checkCmd.Parameters.AddWithValue("@refNum", o.PosReference ?? "");
            var existingIdObj = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingIdObj != null && existingIdObj != DBNull.Value)
            {
                long existingId = Convert.ToInt64(existingIdObj);
                cmd.CommandText = """
                    UPDATE PosOrders
                    SET OdooId = @odooId, Name = @name, PosReference = @refNum, TrackingNumber = @trackNum,
                        SessionOdooId = @sessOdooId, SessionName = @sessName, PosConfigName = @cfgName,
                        DateOrder = @dateOrder, CashierId = @cashierId, CashierName = @cashierName,
                        CashierAvatarBase64 = @avatar, FiscalPosition = @fiscal,
                        AmountTotal = @total, AmountTax = @tax, AmountPaid = @paid,
                        Margin = @margin, MarginRatio = @marginRatio, State = @state,
                        IsEdited = @isEdited, Company = @company, Note = @note,
                        LinesJson = @linesJson, IsSynced = 1, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE Id = @id;
                    """;
                cmd.Parameters.AddWithValue("@id", existingId);
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosOrders (OdooId, Uuid, Name, PosReference, TrackingNumber, SessionOdooId, SessionName, PosConfigName,
                                          DateOrder, CashierId, CashierName, CashierAvatarBase64, FiscalPosition, AmountTotal, AmountTax,
                                          AmountPaid, Margin, MarginRatio, State, IsEdited, Company, Note, LinesJson, IsSynced)
                    VALUES (@odooId, @uuid, @name, @refNum, @trackNum, @sessOdooId, @sessName, @cfgName,
                            @dateOrder, @cashierId, @cashierName, @avatar, @fiscal, @total, @tax,
                            @paid, @margin, @marginRatio, @state, @isEdited, @company, @note, @linesJson, 1);
                    """;
                cmd.Parameters.AddWithValue("@uuid", Guid.NewGuid().ToString());
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", o.OdooId);
            cmd.Parameters.AddWithValue("@name", o.Name);
            cmd.Parameters.AddWithValue("@refNum", o.PosReference);
            cmd.Parameters.AddWithValue("@trackNum", o.TrackingNumber);
            cmd.Parameters.AddWithValue("@sessOdooId", (object?)o.SessionOdooId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sessName", o.SessionName);
            cmd.Parameters.AddWithValue("@cfgName", o.PosConfigName);
            cmd.Parameters.AddWithValue("@dateOrder", o.DateOrder.HasValue ? o.DateOrder.Value.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
            cmd.Parameters.AddWithValue("@cashierId", (object?)o.CashierId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@cashierName", o.CashierName);
            cmd.Parameters.AddWithValue("@avatar", (object?)o.CashierAvatarBase64 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@fiscal", o.FiscalPosition);
            cmd.Parameters.AddWithValue("@total", (double)o.AmountTotal);
            cmd.Parameters.AddWithValue("@tax", (double)o.AmountTax);
            cmd.Parameters.AddWithValue("@paid", (double)o.AmountPaid);
            cmd.Parameters.AddWithValue("@margin", (double)o.Margin);
            cmd.Parameters.AddWithValue("@marginRatio", (double)o.MarginRatio);
            cmd.Parameters.AddWithValue("@state", o.State);
            cmd.Parameters.AddWithValue("@isEdited", o.IsEdited ? 1 : 0);
            cmd.Parameters.AddWithValue("@company", o.Company);
            cmd.Parameters.AddWithValue("@note", o.Note);
            cmd.Parameters.AddWithValue("@linesJson", (object?)o.LinesJson ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        await using (var cleanSyncedLinesCmd = connection.CreateCommand())
        {
            cleanSyncedLinesCmd.Transaction = transaction;
            cleanSyncedLinesCmd.CommandText = """
                DELETE FROM PosOrderLines
                WHERE OdooId IS NULL
                  AND OrderId IN (SELECT Id FROM PosOrders WHERE OdooId IS NOT NULL AND COALESCE(IsSynced, 1) = 1);
                """;
            await cleanSyncedLinesCmd.ExecuteNonQueryAsync();
        }

        foreach (var l in lines)
        {
            await using var checkLine = connection.CreateCommand();
            checkLine.Transaction = transaction;
            checkLine.CommandText = "SELECT Id FROM PosOrderLines WHERE OdooId = @odooId LIMIT 1;";
            checkLine.Parameters.AddWithValue("@odooId", l.OdooId);
            var existingLine = await checkLine.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingLine != null && existingLine != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE PosOrderLines
                    SET OrderOdooId = @orderOdooId, ProductId = @prodId, ProductName = @prodName, IsEdited = @isEdited,
                        Qty = @qty, PriceUnit = @unitPrice, Discount = @disc, Taxes = @taxes,
                        PriceSubtotal = @subtotal, PriceSubtotalIncl = @subtotalIncl, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosOrderLines (OdooId, OrderOdooId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl)
                    VALUES (@odooId, @orderOdooId, @prodId, @prodName, @isEdited, @qty, @unitPrice, @disc, @taxes, @subtotal, @subtotalIncl);
                    """;
            }

            cmd.Parameters.AddWithValue("@odooId", l.OdooId);
            cmd.Parameters.AddWithValue("@orderOdooId", l.OrderOdooId);
            cmd.Parameters.AddWithValue("@prodId", (object?)l.ProductId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@prodName", l.ProductName);
            cmd.Parameters.AddWithValue("@isEdited", l.IsEdited ? 1 : 0);
            cmd.Parameters.AddWithValue("@qty", (double)l.Qty);
            cmd.Parameters.AddWithValue("@unitPrice", (double)l.PriceUnit);
            cmd.Parameters.AddWithValue("@disc", (double)l.Discount);
            cmd.Parameters.AddWithValue("@taxes", l.Taxes);
            cmd.Parameters.AddWithValue("@subtotal", (double)l.PriceSubtotal);
            cmd.Parameters.AddWithValue("@subtotalIncl", (double)l.PriceSubtotalIncl);
            await cmd.ExecuteNonQueryAsync();
        }

        var delLineIds = new List<long>();
        var genSettings = await GetGeneralSettingsAsync();
        DateTime? reconciliationCutoffUtc = GeneralSettingsRecord.GetRetrievalCutoffUtc(genSettings.SyncDataRetrievalPeriod);
        string? reconciliationCutoff = reconciliationCutoffUtc?.ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        await using (var fetchLinesCmd = connection.CreateCommand())
        {
            fetchLinesCmd.Transaction = transaction;
            fetchLinesCmd.CommandText = """
                SELECT l.Id, l.OdooId
                FROM PosOrderLines l
                INNER JOIN PosOrders o ON o.OdooId = l.OrderOdooId
                WHERE l.OdooId IS NOT NULL
                  AND (@cutoff IS NULL OR o.DateOrder IS NULL OR o.DateOrder >= @cutoff);
                """;
            fetchLinesCmd.Parameters.AddWithValue("@cutoff", (object?)reconciliationCutoff ?? DBNull.Value);
            await using var reader = await fetchLinesCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int oId = reader.GetInt32(1);
                if (!odooLineIds.Contains(oId)) delLineIds.Add(id);
            }
        }

        foreach (var delLineId in delLineIds)
        {
            await using var delLineCmd = connection.CreateCommand();
            delLineCmd.Transaction = transaction;
            delLineCmd.CommandText = "DELETE FROM PosOrderLines WHERE Id = @id;";
            delLineCmd.Parameters.AddWithValue("@id", delLineId);
            await delLineCmd.ExecuteNonQueryAsync();
        }

        var delOrderIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = """
                SELECT Id, OdooId, COALESCE(IsSynced, 1), LOWER(COALESCE(State, 'paid'))
                FROM PosOrders
                WHERE @cutoff IS NULL OR DateOrder IS NULL OR DateOrder >= @cutoff;
                """;
            fetchCmd.Parameters.AddWithValue("@cutoff", (object?)reconciliationCutoff ?? DBNull.Value);
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                bool isSynced = reader.GetInt32(2) != 0;
                string state = reader.GetString(3);
                bool isDraft = state is "draft" or "ongoing" or "new";

                if (isSynced && !isDraft && (!oId.HasValue || !odooOrderIds.Contains(oId.Value)))
                    delOrderIds.Add(id);
            }
        }

        foreach (var delId in delOrderIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = """
                DELETE FROM PosOrderLines WHERE OrderId = @id;
                DELETE FROM PosOrders WHERE Id = @id;
                """;
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedAllOrders = null;

        if (payments != null)
        {
            await UpsertOdooPaymentsAsync(payments);
        }

        return (imported, updated, deleted);
    }

    public async Task UpdateOrderSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        await using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = transaction;
            cmd.CommandText = "UPDATE OdooConfig SET LastOrdersSyncedAt = @syncedAt WHERE Id = 1;";
            cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        lock (_cacheSync) _cachedAllOrders = null;
    }

    public async Task<string?> GetLastOrderSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastOrdersSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 11. POS PAYMENTS REPOSITORY (pos.payment)
    // =========================================================================
    public async Task<List<PosPaymentRecord>> LoadAllPaymentsAsync(string? sessionFilter = null)
    {
        var result = new List<PosPaymentRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        if (!string.IsNullOrWhiteSpace(sessionFilter))
        {
            cmd.CommandText = """
                SELECT p.Id, p.OdooId, p.OrderId, p.OrderOdooId, p.OrderName,
                       p.SessionId,
                       COALESCE(s.OdooId, o.SessionOdooId, p.SessionOdooId),
                       COALESCE(s.Name, o.SessionName, p.SessionName),
                       p.CashierName, p.PaymentMethodId, p.PaymentMethodName,
                       p.Amount, p.CurrencyName, p.ForeignCurrency, p.PaymentDate
                FROM PosPayments p
                LEFT JOIN PosOrders o ON o.Id = p.OrderId
                LEFT JOIN PosSessions s ON s.Id = p.SessionId
                WHERE p.SessionName = @filter
                   OR o.SessionName = @filter
                   OR s.Name = @filter
                   OR CAST(p.SessionOdooId AS TEXT) = @filter
                   OR p.OrderName LIKE @likeFilter
                ORDER BY p.PaymentDate DESC, p.Id DESC;
                """;
            cmd.Parameters.AddWithValue("@filter", sessionFilter.Trim());
            cmd.Parameters.AddWithValue("@likeFilter", $"{sessionFilter.Trim()}%");
        }
        else
        {
            cmd.CommandText = """
                SELECT p.Id, p.OdooId, p.OrderId, p.OrderOdooId, p.OrderName,
                       p.SessionId,
                       COALESCE(s.OdooId, o.SessionOdooId, p.SessionOdooId),
                       COALESCE(s.Name, o.SessionName, p.SessionName),
                       p.CashierName, p.PaymentMethodId, p.PaymentMethodName,
                       p.Amount, p.CurrencyName, p.ForeignCurrency, p.PaymentDate
                FROM PosPayments p
                LEFT JOIN PosOrders o ON o.Id = p.OrderId
                LEFT JOIN PosSessions s ON s.Id = p.SessionId
                ORDER BY p.PaymentDate DESC, p.Id DESC;
                """;
        }

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new PosPaymentRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                OrderId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                OrderOdooId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                OrderName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                SessionId = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                SessionOdooId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                SessionName = reader.IsDBNull(7) ? "" : reader.GetString(7),
                CashierName = reader.IsDBNull(8) ? "" : reader.GetString(8),
                PaymentMethodId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                PaymentMethodName = reader.IsDBNull(10) ? "Cash" : reader.GetString(10),
                Amount = reader.IsDBNull(11) ? 0.00m : Convert.ToDecimal(reader.GetDouble(11)),
                CurrencyName = reader.IsDBNull(12) ? "MAD" : reader.GetString(12),
                ForeignCurrency = reader.IsDBNull(13) ? "—" : reader.GetString(13),
                PaymentDate = reader.IsDBNull(14) ? null : (DateTime.TryParse(reader.GetString(14), out var dt) ? dt : null)
            });
        }

        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooPaymentsAsync(List<PosPaymentDto> payments)
    {
        int imported = 0, updated = 0, deleted = 0;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = payments.Select(p => p.OdooId).ToHashSet();

        foreach (var p in payments)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM PosPayments WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", p.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE PosPayments
                    SET OrderOdooId = @orderOdooId, OrderName = @orderName, SessionOdooId = @sessOdooId, SessionName = @sessName,
                        CashierName = @cashier, PaymentMethodId = @methodId, PaymentMethodName = @methodName, Amount = @amount,
                        CurrencyName = @curr, ForeignCurrency = @foreignCurr, PaymentDate = @date, IsSynced = 1, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosPayments (OdooId, OrderOdooId, OrderName, SessionOdooId, SessionName, CashierName,
                                            PaymentMethodId, PaymentMethodName, Amount, CurrencyName, ForeignCurrency, PaymentDate, IsSynced)
                    VALUES (@odooId, @orderOdooId, @orderName, @sessOdooId, @sessName, @cashier,
                            @methodId, @methodName, @amount, @curr, @foreignCurr, @date, 1);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", p.OdooId);
            cmd.Parameters.AddWithValue("@orderOdooId", (object?)p.OrderOdooId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@orderName", p.OrderName);
            cmd.Parameters.AddWithValue("@sessOdooId", (object?)p.SessionOdooId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sessName", p.SessionName);
            cmd.Parameters.AddWithValue("@cashier", p.CashierName);
            cmd.Parameters.AddWithValue("@methodId", (object?)p.PaymentMethodId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@methodName", p.PaymentMethodName);
            cmd.Parameters.AddWithValue("@amount", (double)p.Amount);
            cmd.Parameters.AddWithValue("@curr", p.CurrencyName);
            cmd.Parameters.AddWithValue("@foreignCurr", p.ForeignCurrency);
            cmd.Parameters.AddWithValue("@date", p.PaymentDate.HasValue ? p.PaymentDate.Value.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        var genSettings = await GetGeneralSettingsAsync();
        DateTime? reconciliationCutoffUtc = GeneralSettingsRecord.GetRetrievalCutoffUtc(genSettings.SyncDataRetrievalPeriod);
        string? reconciliationCutoff = reconciliationCutoffUtc?.ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = """
                SELECT Id, OdooId, COALESCE(IsSynced, 1)
                FROM PosPayments
                WHERE @cutoff IS NULL OR PaymentDate IS NULL OR PaymentDate >= @cutoff;
                """;
            fetchCmd.Parameters.AddWithValue("@cutoff", (object?)reconciliationCutoff ?? DBNull.Value);
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                bool isSynced = reader.GetInt32(2) != 0;
                if (isSynced && (!oId.HasValue || !odooIds.Contains(oId.Value)))
                    delIds.Add(id);
            }
        }

        foreach (var delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM PosPayments WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedAllOrders = null;
        return (imported, updated, deleted);
    }

    public async Task UpdatePaymentSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastPaymentsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastPaymentSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastPaymentsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    // =========================================================================
    // 12. POS CONFIGURATIONS (pos.config) REPOSITORY
    // =========================================================================
    public async Task<List<PosConfigRecord>> LoadAllPosConfigsAsync()
    {
        if (_cachedPosConfigs != null) return _cachedPosConfigs;
        var result = new List<PosConfigRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT c.Id, c.OdooId, c.Name, c.CurrentSessionId, c.CurrentSessionName, c.CurrentSessionState,
                   c.LastClosingDate, c.LastClosingBalance, c.OpeningBalance,
                   c.ActiveUserId, c.ActiveUserName, COALESCE(c.ActiveUserAvatar, u.AvatarBase64), c.RecentSalesPointsJson,
                   COALESCE(c.SelectedPaymentMethodsCsv, 'Cash,Card,Customer Account'),
                   COALESCE(c.IsOneClickPaymentEnabled, 0),
                   COALESCE(c.OneClickPaymentMethodsCsv, 'Cash'),
                   COALESCE(c.IsRestrictCategoriesEnabled, 0),
                   COALESCE(c.RestrictedCategoriesCsv, ''),
                   COALESCE(c.IsVariantsEnabled, 1),
                   COALESCE(c.IsAutomaticReceiptPrintingEnabled, 0),
                   COALESCE(c.IsPreventLineMergingEnabled, 0),
                   COALESCE(c.IsPrintLastReceiptEnabled, 0),
                   COALESCE(c.IsCustomOrderReceiptsEnabled, 0),
                   c.CustomOrderReceiptDesignId,
                   COALESCE(c.IsHideOpeningCashControlEnabled, 0),
                   COALESCE(c.DefaultOpeningCashAmount, 0.0),
                   COALESCE(c.IsSecondReceiptEnabled, 0),
                   c.SecondReceiptDesignId,
                   COALESCE(c.IsHideClosingRegisterEnabled, 0),
                   c.CustomSalesReceiptDesignId,
                   COALESCE(c.IsHideReviewOrdersEnabled, 0),
                   COALESCE(c.NumbersFirstOrProducts, 'products'),
                   c.LastReceiptDesignId,
                   COALESCE(c.IsPrintButtonEnabled, 1),
                   COALESCE(c.PosLayout, 'standard'),
                   COALESCE(c.PaymentLayout, 'standard'),
                   COALESCE(c.IsHideProductPriceEnabled, 0),
                   COALESCE(c.IsShowCashChangeEnabled, 1),
                   c.PrintButtonReceiptDesignId,
                   COALESCE(c.PosAppLayout, 'odoo'),
                   COALESCE(c.IsToastNotificationsEnabled, 1),
                   COALESCE(c.IsWifiVoucherEnabled, 0),
                   COALESCE(c.IsPrintWifiVoucherButtonEnabled, 0),
                   COALESCE(c.IsWastageStockEnabled, 0),
                   COALESCE(c.IsWastageRestrictProductsEnabled, 0),
                   COALESCE(c.WastageProductIdsCsv, ''),
                   COALESCE(c.IsWastagePrintReceiptEnabled, 1),
                   c.WastageReceiptDesignId
            FROM PosConfigs c
            LEFT JOIN Users u ON c.ActiveUserId = u.OdooId
            ORDER BY COALESCE(c.OdooId, c.Id) ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new PosConfigRecord
            {
                Id = reader.GetInt64(0),
                OdooId = reader.GetInt32(1),
                Name = reader.GetString(2),
                CurrentSessionId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                CurrentSessionName = reader.IsDBNull(4) ? null : reader.GetString(4),
                CurrentSessionState = reader.IsDBNull(5) ? "closed" : reader.GetString(5),
                LastClosingDate = reader.IsDBNull(6) ? null : (DateTime.TryParse(reader.GetString(6), out var dt) ? dt : null),
                LastClosingBalance = reader.IsDBNull(7) ? 0.00m : Convert.ToDecimal(reader.GetDouble(7)),
                OpeningBalance = reader.IsDBNull(8) ? 0.00m : Convert.ToDecimal(reader.GetDouble(8)),
                ActiveUserId = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                ActiveUserName = reader.IsDBNull(10) ? null : reader.GetString(10),
                ActiveUserAvatarBitmap = reader.IsDBNull(11) ? null : PosImageUtils.Base64ToBitmapSource(reader.GetString(11), 64),
                RecentSalesPointsJson = reader.IsDBNull(12) ? "[]" : reader.GetString(12),
                SelectedPaymentMethodsCsv = reader.IsDBNull(13) ? "Cash,Card,Customer Account" : reader.GetString(13),
                IsOneClickPaymentEnabled = !reader.IsDBNull(14) && reader.GetInt32(14) != 0,
                OneClickPaymentMethodsCsv = reader.IsDBNull(15) ? "Cash" : reader.GetString(15),
                IsRestrictCategoriesEnabled = !reader.IsDBNull(16) && reader.GetInt32(16) != 0,
                RestrictedCategoriesCsv = reader.IsDBNull(17) ? "" : reader.GetString(17),
                IsVariantsEnabled = reader.IsDBNull(18) || reader.GetInt32(18) != 0,
                IsAutomaticReceiptPrintingEnabled = !reader.IsDBNull(19) && reader.GetInt32(19) != 0,
                IsPreventLineMergingEnabled = !reader.IsDBNull(20) && reader.GetInt32(20) != 0,
                IsPrintLastReceiptEnabled = !reader.IsDBNull(21) && reader.GetInt32(21) != 0,
                IsCustomOrderReceiptsEnabled = !reader.IsDBNull(22) && reader.GetInt32(22) != 0,
                CustomOrderReceiptDesignId = reader.IsDBNull(23) ? null : reader.GetInt64(23),
                IsHideOpeningCashControlEnabled = !reader.IsDBNull(24) && reader.GetInt32(24) != 0,
                DefaultOpeningCashAmount = reader.IsDBNull(25) ? 0.00m : Convert.ToDecimal(reader.GetDouble(25)),
                IsSecondReceiptEnabled = !reader.IsDBNull(26) && reader.GetInt32(26) != 0,
                SecondReceiptDesignId = reader.IsDBNull(27) ? null : reader.GetInt64(27),
                IsHideClosingRegisterEnabled = !reader.IsDBNull(28) && reader.GetInt32(28) != 0,
                CustomSalesReceiptDesignId = reader.IsDBNull(29) ? null : reader.GetInt64(29),
                IsHideReviewOrdersEnabled = !reader.IsDBNull(30) && reader.GetInt32(30) != 0,
                NumbersFirstOrProducts = reader.IsDBNull(31) ? "products" : reader.GetString(31),
                LastReceiptDesignId = reader.IsDBNull(32) ? null : reader.GetInt64(32),
                IsPrintButtonEnabled = reader.IsDBNull(33) || reader.GetInt32(33) != 0,
                PosLayout = reader.IsDBNull(34) ? "standard" : reader.GetString(34),
                PaymentLayout = reader.IsDBNull(35) ? "standard" : reader.GetString(35),
                IsHideProductPriceEnabled = !reader.IsDBNull(36) && reader.GetInt32(36) != 0,
                IsShowCashChangeEnabled = reader.IsDBNull(37) || reader.GetInt32(37) != 0,
                PrintButtonReceiptDesignId = reader.IsDBNull(38) ? null : reader.GetInt64(38),
                PosAppLayout = reader.IsDBNull(39) ? "odoo" : reader.GetString(39),
                IsToastNotificationsEnabled = reader.IsDBNull(40) || reader.GetInt32(40) != 0,
                IsWifiVoucherEnabled = !reader.IsDBNull(41) && reader.GetInt32(41) != 0,
                IsPrintWifiVoucherButtonEnabled = !reader.IsDBNull(42) && reader.GetInt32(42) != 0,
                IsWastageStockEnabled = !reader.IsDBNull(43) && reader.GetInt32(43) != 0,
                IsWastageRestrictProductsEnabled = !reader.IsDBNull(44) && reader.GetInt32(44) != 0,
                WastageProductIdsCsv = reader.IsDBNull(45) ? "" : reader.GetString(45),
                IsWastagePrintReceiptEnabled = reader.IsDBNull(46) || reader.GetInt32(46) != 0,
                WastageReceiptDesignId = reader.IsDBNull(47) ? null : reader.GetInt64(47)
            });
        }

        _cachedPosConfigs = result;
        return result;
    }

    public async Task<(int imported, int updated, int deleted)> UpsertOdooPosConfigsAsync(List<PosConfigDto> configs)
    {
        int imported = 0, updated = 0, deleted = 0;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        var odooIds = configs.Select(c => c.OdooId).ToHashSet();

        var pendingConfigIds = new HashSet<int>();
        await using (var pendCmd = connection.CreateCommand())
        {
            pendCmd.Transaction = transaction;
            pendCmd.CommandText = """
                SELECT DISTINCT PosConfigOdooId
                FROM PendingSyncQueue
                WHERE Status != 'Completed' AND PosConfigOdooId IS NOT NULL;
                """;
            await using var pr = await pendCmd.ExecuteReaderAsync();
            while (await pr.ReadAsync())
            {
                if (!pr.IsDBNull(0)) pendingConfigIds.Add(pr.GetInt32(0));
            }
        }

        foreach (var c in configs)
        {
            await using var checkCmd = connection.CreateCommand();
            checkCmd.Transaction = transaction;
            checkCmd.CommandText = "SELECT Id FROM PosConfigs WHERE OdooId = @odooId LIMIT 1;";
            checkCmd.Parameters.AddWithValue("@odooId", c.OdooId);
            var existingId = await checkCmd.ExecuteScalarAsync();

            if (existingId != null && existingId != DBNull.Value && pendingConfigIds.Contains(c.OdooId))
            {
                await using var sparkCmd = connection.CreateCommand();
                sparkCmd.Transaction = transaction;
                sparkCmd.CommandText = """
                    UPDATE PosConfigs
                    SET Name = @name, RecentSalesPointsJson = @salesPoints,
                        SelectedPaymentMethodsCsv = @payMethods,
                        IsOneClickPaymentEnabled = @oneClickEnabled,
                        OneClickPaymentMethodsCsv = @oneClickMethods,
                        IsRestrictCategoriesEnabled = @restrictCatEnabled,
                        RestrictedCategoriesCsv = @restrictedCats,
                        IsVariantsEnabled = @variantsEnabled,
                        IsAutomaticReceiptPrintingEnabled = @autoPrint,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                sparkCmd.Parameters.AddWithValue("@name", c.Name);
                sparkCmd.Parameters.AddWithValue("@salesPoints", c.RecentSalesPointsJson ?? "[]");
                sparkCmd.Parameters.AddWithValue("@payMethods", c.SelectedPaymentMethodsCsv ?? "Cash,Card,Customer Account");
                sparkCmd.Parameters.AddWithValue("@oneClickEnabled", c.IsOneClickPaymentEnabled ? 1 : 0);
                sparkCmd.Parameters.AddWithValue("@oneClickMethods", c.OneClickPaymentMethod ?? "Cash");
                sparkCmd.Parameters.AddWithValue("@restrictCatEnabled", c.IsRestrictCategoriesEnabled ? 1 : 0);
                sparkCmd.Parameters.AddWithValue("@restrictedCats", c.RestrictedCategoriesCsv ?? "");
                sparkCmd.Parameters.AddWithValue("@variantsEnabled", c.IsVariantsEnabled ? 1 : 0);
                sparkCmd.Parameters.AddWithValue("@autoPrint", c.IsAutomaticReceiptPrintingEnabled ? 1 : 0);
                sparkCmd.Parameters.AddWithValue("@odooId", c.OdooId);
                await sparkCmd.ExecuteNonQueryAsync();
                updated++;
                continue;
            }

            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;

            if (existingId != null && existingId != DBNull.Value)
            {
                cmd.CommandText = """
                    UPDATE PosConfigs
                    SET Name = @name, CurrentSessionId = @sessId, CurrentSessionName = @sessName,
                        CurrentSessionState = @state, LastClosingDate = @closingDate,
                        LastClosingBalance = @closingBal, OpeningBalance = @openBal,
                        ActiveUserId = @userId, ActiveUserName = @userName, ActiveUserAvatar = COALESCE(@avatar, ActiveUserAvatar),
                        RecentSalesPointsJson = @salesPoints,
                        SelectedPaymentMethodsCsv = @payMethods,
                        IsOneClickPaymentEnabled = @oneClickEnabled,
                        OneClickPaymentMethodsCsv = @oneClickMethods,
                        IsRestrictCategoriesEnabled = @restrictCatEnabled,
                        RestrictedCategoriesCsv = @restrictedCats,
                        IsVariantsEnabled = @variantsEnabled,
                        IsAutomaticReceiptPrintingEnabled = @autoPrint,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @odooId;
                    """;
                updated++;
            }
            else
            {
                cmd.CommandText = """
                    INSERT INTO PosConfigs (OdooId, Name, CurrentSessionId, CurrentSessionName, CurrentSessionState,
                                           LastClosingDate, LastClosingBalance, OpeningBalance,
                                           ActiveUserId, ActiveUserName, ActiveUserAvatar, RecentSalesPointsJson,
                                           SelectedPaymentMethodsCsv, IsOneClickPaymentEnabled, OneClickPaymentMethodsCsv,
                                           IsRestrictCategoriesEnabled, RestrictedCategoriesCsv, IsVariantsEnabled,
                                           IsAutomaticReceiptPrintingEnabled)
                    VALUES (@odooId, @name, @sessId, @sessName, @state,
                            @closingDate, @closingBal, @openBal,
                            @userId, @userName, @avatar, @salesPoints,
                            @payMethods, @oneClickEnabled, @oneClickMethods,
                            @restrictCatEnabled, @restrictedCats, @variantsEnabled,
                            @autoPrint);
                    """;
                imported++;
            }

            cmd.Parameters.AddWithValue("@odooId", c.OdooId);
            cmd.Parameters.AddWithValue("@name", c.Name);
            cmd.Parameters.AddWithValue("@sessId", (object?)c.CurrentSessionId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sessName", (object?)c.CurrentSessionName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@state", c.CurrentSessionState ?? "closed");
            cmd.Parameters.AddWithValue("@closingDate", c.LastClosingDate.HasValue ? c.LastClosingDate.Value.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
            cmd.Parameters.AddWithValue("@closingBal", (double)c.LastClosingBalance);
            cmd.Parameters.AddWithValue("@openBal", (double)c.OpeningBalance);
            cmd.Parameters.AddWithValue("@userId", (object?)c.ActiveUserId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@userName", (object?)c.ActiveUserName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@avatar", (object?)c.ActiveUserAvatar ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@salesPoints", c.RecentSalesPointsJson ?? "[]");
            cmd.Parameters.AddWithValue("@payMethods", c.SelectedPaymentMethodsCsv ?? "Cash,Card,Customer Account");
            cmd.Parameters.AddWithValue("@oneClickEnabled", c.IsOneClickPaymentEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("@oneClickMethods", c.OneClickPaymentMethod ?? "Cash");
            cmd.Parameters.AddWithValue("@restrictCatEnabled", c.IsRestrictCategoriesEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("@restrictedCats", c.RestrictedCategoriesCsv ?? "");
            cmd.Parameters.AddWithValue("@variantsEnabled", c.IsVariantsEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("@autoPrint", c.IsAutomaticReceiptPrintingEnabled ? 1 : 0);
            await cmd.ExecuteNonQueryAsync();
        }

        var delIds = new List<long>();
        await using (var fetchCmd = connection.CreateCommand())
        {
            fetchCmd.Transaction = transaction;
            fetchCmd.CommandText = "SELECT Id, OdooId FROM PosConfigs;";
            await using var reader = await fetchCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                long id = reader.GetInt64(0);
                int? oId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
                if (!oId.HasValue || !odooIds.Contains(oId.Value)) delIds.Add(id);
            }
        }

        foreach (var delId in delIds)
        {
            await using var delCmd = connection.CreateCommand();
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM PosConfigs WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", delId);
            await delCmd.ExecuteNonQueryAsync();
            deleted++;
        }

        await transaction.CommitAsync();
        _cachedPosConfigs = null;
        return (imported, updated, deleted);
    }

    public async Task UpdatePosConfigSyncStatusAsync(DateTime syncedAt, string status)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE OdooConfig SET LastPosConfigsSyncedAt = @syncedAt WHERE Id = 1;";
        cmd.Parameters.AddWithValue("@syncedAt", syncedAt.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetLastPosConfigSyncStatusAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT LastPosConfigsSyncedAt FROM OdooConfig WHERE Id = 1;";
        var res = await cmd.ExecuteScalarAsync();
        return res is DBNull or null ? null : res.ToString();
    }

    public async Task SavePosConfigSettingsAsync(PosConfigRecord config)
    {
        _cachedPosConfigs = null;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE PosConfigs
            SET IsPreventLineMergingEnabled = @preventMerge,
                IsPrintLastReceiptEnabled = @printLast,
                LastReceiptDesignId = @lastReceiptId,
                IsPrintButtonEnabled = @printButtonEnabled,
                PrintButtonReceiptDesignId = @printButtonDesignId,
                IsCustomOrderReceiptsEnabled = @customReceiptEnabled,
                CustomOrderReceiptDesignId = @customReceiptId,
                IsHideOpeningCashControlEnabled = @hideOpening,
                DefaultOpeningCashAmount = @defaultCash,
                IsSecondReceiptEnabled = @secondReceiptEnabled,
                SecondReceiptDesignId = @secondReceiptId,
                IsHideClosingRegisterEnabled = @hideClosing,
                CustomSalesReceiptDesignId = @customSalesReceiptId,
                IsHideReviewOrdersEnabled = @hideReviewOrders,
                NumbersFirstOrProducts = @numbersFirst,
                PosLayout = @posLayout,
                PaymentLayout = @paymentLayout,
                IsHideProductPriceEnabled = @hideProductPrice,
                IsShowCashChangeEnabled = @showCashChange,
                IsToastNotificationsEnabled = @toastNotificationsEnabled,
                IsWifiVoucherEnabled = @wifiVoucherEnabled,
                IsPrintWifiVoucherButtonEnabled = @printWifiBtnEnabled,
                IsWastageStockEnabled = @wastageEnabled,
                IsWastageRestrictProductsEnabled = @wastageRestrict,
                WastageProductIdsCsv = @wastageProdIds,
                IsWastagePrintReceiptEnabled = @wastagePrintReceipt,
                WastageReceiptDesignId = @wastageReceiptDesignId,
                PosAppLayout = @posAppLayout,
                UpdatedAt = CURRENT_TIMESTAMP
            WHERE Id = @id OR OdooId = @odooId;
            """;

        cmd.Parameters.AddWithValue("@preventMerge", config.IsPreventLineMergingEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@printLast", config.IsPrintLastReceiptEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@lastReceiptId", (object?)config.LastReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@printButtonEnabled", config.IsPrintButtonEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@printButtonDesignId", (object?)config.PrintButtonReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@customReceiptEnabled", config.IsCustomOrderReceiptsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@customReceiptId", (object?)config.CustomOrderReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@hideOpening", config.IsHideOpeningCashControlEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@defaultCash", (double)config.DefaultOpeningCashAmount);
        cmd.Parameters.AddWithValue("@secondReceiptEnabled", config.IsSecondReceiptEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@secondReceiptId", (object?)config.SecondReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@hideClosing", config.IsHideClosingRegisterEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@customSalesReceiptId", (object?)config.CustomSalesReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@hideReviewOrders", config.IsHideReviewOrdersEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@numbersFirst", config.NumbersFirstOrProducts ?? "products");
        cmd.Parameters.AddWithValue("@posLayout", config.PosLayout ?? "standard");
        cmd.Parameters.AddWithValue("@paymentLayout", config.PaymentLayout ?? "standard");
        cmd.Parameters.AddWithValue("@hideProductPrice", config.IsHideProductPriceEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@showCashChange", config.IsShowCashChangeEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@toastNotificationsEnabled", config.IsToastNotificationsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@wifiVoucherEnabled", config.IsWifiVoucherEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@printWifiBtnEnabled", config.IsPrintWifiVoucherButtonEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@wastageEnabled", config.IsWastageStockEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@wastageRestrict", config.IsWastageRestrictProductsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@wastageProdIds", config.WastageProductIdsCsv ?? "");
        cmd.Parameters.AddWithValue("@wastagePrintReceipt", config.IsWastagePrintReceiptEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@wastageReceiptDesignId", (object?)config.WastageReceiptDesignId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@posAppLayout", config.PosAppLayout ?? "odoo");
        cmd.Parameters.AddWithValue("@id", config.Id);
        cmd.Parameters.AddWithValue("@odooId", config.OdooId);

        await cmd.ExecuteNonQueryAsync();
    }

    // =========================================================================
    // 12B. RECEIPT DESIGNS REPOSITORY (pos.receipt.design)
    // =========================================================================
    public async Task<List<ReceiptDesignRecord>> LoadAllReceiptDesignsAsync()
    {
        var list = new List<ReceiptDesignRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT d.Id, d.Name, COALESCE(d.OpenCashDrawerOnly, 0), COALESCE(d.ReceiptXml, ''), COALESCE(d.UpdatedAt, ''),
                   d.CompanyId, c.Name AS CompanyName, COALESCE(d.IncludeWifiVoucher, 0)
            FROM PosReceiptDesigns d
            LEFT JOIN Companies c ON d.CompanyId = c.OdooId OR d.CompanyId = c.Id
            ORDER BY d.Id ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new ReceiptDesignRecord
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                OpenCashDrawerOnly = reader.GetInt32(2) != 0,
                ReceiptXml = reader.GetString(3),
                UpdatedAt = reader.GetString(4),
                CompanyId = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                CompanyName = reader.IsDBNull(6) ? null : reader.GetString(6),
                IncludeWifiVoucher = reader.GetInt32(7) != 0
            });
        }

        return list;
    }

    public async Task SaveReceiptDesignAsync(ReceiptDesignRecord design)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();

        if (design.Id > 0)
        {
            cmd.CommandText = """
                UPDATE PosReceiptDesigns
                SET Name = @name,
                    OpenCashDrawerOnly = @openDrawerOnly,
                    ReceiptXml = @xml,
                    CompanyId = @companyId,
                    IncludeWifiVoucher = @includeWifiVoucher,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @id;
                """;
            cmd.Parameters.AddWithValue("@id", design.Id);
        }
        else
        {
            cmd.CommandText = """
                INSERT INTO PosReceiptDesigns (Name, OpenCashDrawerOnly, ReceiptXml, CompanyId, IncludeWifiVoucher, UpdatedAt)
                VALUES (@name, @openDrawerOnly, @xml, @companyId, @includeWifiVoucher, CURRENT_TIMESTAMP);
                SELECT last_insert_rowid();
                """;
        }

        cmd.Parameters.AddWithValue("@name", string.IsNullOrWhiteSpace(design.Name) ? "New Receipt Design" : design.Name.Trim());
        cmd.Parameters.AddWithValue("@openDrawerOnly", design.OpenCashDrawerOnly ? 1 : 0);
        cmd.Parameters.AddWithValue("@includeWifiVoucher", design.IncludeWifiVoucher ? 1 : 0);
        cmd.Parameters.AddWithValue("@xml", design.ReceiptXml ?? string.Empty);
        cmd.Parameters.AddWithValue("@companyId", (object?)design.CompanyId ?? DBNull.Value);

        if (design.Id > 0)
        {
            await cmd.ExecuteNonQueryAsync();
        }
        else
        {
            var newId = await cmd.ExecuteScalarAsync();
            if (newId != null && long.TryParse(newId.ToString(), out long generatedId))
            {
                design.Id = generatedId;
            }
        }
    }

    public async Task DeleteReceiptDesignAsync(long id)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM PosReceiptDesigns WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // =========================================================================
    // 12C. GENERAL & PRINTER SETTINGS REPOSITORY
    // =========================================================================
    public async Task<GeneralSettingsRecord> GetGeneralSettingsAsync()
    {
        if (_cachedGeneralSettings != null) return _cachedGeneralSettings;
        var record = new GeneralSettingsRecord();
        string defaultBackupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups");
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT g.ScreenMode, g.DefaultCompanyId, c.Name AS CompanyName,
                   g.DefaultPrinterName, g.PaperWidth, g.AutoPrintReceipt,
                   g.CashDrawerPulse, g.PrintHeaderLogo, g.PrinterEncoding,
                   COALESCE(g.BackupFolderPath, ''), COALESCE(g.AutoBackupEnabled, 0),
                   COALESCE(g.BackupFrequency, 'Daily'), g.LastBackupAt,
                   COALESCE(g.BackupTime, '23:00'),
                   COALESCE(g.PosLanguage, 'English'),
                   COALESCE(g.ShowUnsyncedButtonInPos, 1),
                   COALESCE(g.ShowSetupButtonOnLogin, 1),
                   COALESCE(g.AutoPurgeOldDataEnabled, 1),
                   COALESCE(g.DataRetentionMonths, 2),
                   g.LastPurgeAt,
                   COALESCE(g.SyncDataRetrievalPeriod, 'Week'),
                   COALESCE(g.AutoPurgeOlderThanPeriod, '3Months'),
                   COALESCE(g.PosZoomScale, 1.0),
                   COALESCE(g.Currency, '$'),
                   COALESCE(g.AutoPurgeFrequency, 'Daily'),
                   COALESCE(g.AutoPurgeTime, '23:00'),
                   COALESCE(g.PrinterCutMode, 'Standard'),
                   COALESCE(g.ProductZoomScale, 1.0),
                   COALESCE(g.ProductTitleZoomScale, 1.0)
            FROM GeneralSettings g
            LEFT JOIN Companies c ON g.DefaultCompanyId = c.OdooId OR g.DefaultCompanyId = c.Id
            WHERE g.Id = 1;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            record.ScreenMode = reader.IsDBNull(0) ? "Window" : reader.GetString(0);
            record.DefaultCompanyId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            record.DefaultCompanyName = reader.IsDBNull(2) ? null : reader.GetString(2);
            record.DefaultPrinterName = reader.IsDBNull(3) ? "" : reader.GetString(3);
            record.PaperWidth = reader.IsDBNull(4) ? "80mm" : reader.GetString(4);
            record.AutoPrintReceipt = !reader.IsDBNull(5) && reader.GetInt32(5) != 0;
            record.CashDrawerPulse = !reader.IsDBNull(6) && reader.GetInt32(6) != 0;
            record.PrintHeaderLogo = reader.IsDBNull(7) || reader.GetInt32(7) != 0;
            record.PrinterEncoding = reader.IsDBNull(8) ? "UTF-8" : reader.GetString(8);

            string folder = reader.IsDBNull(9) ? "" : reader.GetString(9);
            record.BackupFolderPath = string.IsNullOrWhiteSpace(folder) ? defaultBackupDir : folder;
            record.AutoBackupEnabled = !reader.IsDBNull(10) && reader.GetInt32(10) != 0;
            string freq = reader.IsDBNull(11) ? "Daily" : reader.GetString(11);
            record.BackupFrequency = string.IsNullOrWhiteSpace(freq) ? "Daily" : freq;
            record.LastBackupAt = reader.IsDBNull(12) ? null : reader.GetString(12);
            string bTime = reader.IsDBNull(13) ? "23:00" : reader.GetString(13);
            record.BackupTime = string.IsNullOrWhiteSpace(bTime) ? "23:00" : bTime;
            string posLang = reader.IsDBNull(14) ? "English" : reader.GetString(14);
            record.PosLanguage = string.IsNullOrWhiteSpace(posLang) ? "English" : posLang;
            record.ShowUnsyncedButtonInPos = reader.IsDBNull(15) || reader.GetInt32(15) != 0;
            record.ShowSetupButtonOnLogin = reader.IsDBNull(16) || reader.GetInt32(16) != 0;
            record.AutoPurgeOldDataEnabled = reader.IsDBNull(17) || reader.GetInt32(17) != 0;
            record.DataRetentionMonths = reader.IsDBNull(18) ? 2 : reader.GetInt32(18);
            record.LastPurgeAt = reader.IsDBNull(19) ? null : reader.GetString(19);
            record.SyncDataRetrievalPeriod = reader.IsDBNull(20) ? "Week" : reader.GetString(20);
            record.AutoPurgeOlderThanPeriod = reader.IsDBNull(21) ? "3Months" : reader.GetString(21);
            record.PosZoomScale = reader.IsDBNull(22) ? 1.0 : reader.GetDouble(22);
            record.Currency = reader.IsDBNull(23) ? "$" : reader.GetString(23);
            string purgeFreq = reader.IsDBNull(24) ? "Daily" : reader.GetString(24);
            record.AutoPurgeFrequency = string.IsNullOrWhiteSpace(purgeFreq) ? "Daily" : purgeFreq;
            string purgeTime = reader.IsDBNull(25) ? "23:00" : reader.GetString(25);
            record.AutoPurgeTime = string.IsNullOrWhiteSpace(purgeTime) ? "23:00" : purgeTime;
            record.PrinterCutMode = reader.IsDBNull(26) ? "Standard" : reader.GetString(26);
            record.ProductZoomScale = reader.IsDBNull(27) ? 1.0 : reader.GetDouble(27);
            record.ProductTitleZoomScale = reader.IsDBNull(28) ? 1.0 : reader.GetDouble(28);
        }
        else
        {
            // Seed default general settings row
            record.DefaultPrinterName = PosPrinterService.GetDefaultPrinter();
            record.BackupFolderPath = defaultBackupDir;
            record.BackupTime = "23:00";
            await SaveGeneralSettingsAsync(record);
        }

        _cachedGeneralSettings = record;
        CurrencyFormatter.SetCurrency(record.Currency);
        return record;
    }

    public async Task SaveGeneralSettingsAsync(GeneralSettingsRecord settings)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO GeneralSettings (Id, ScreenMode, DefaultCompanyId, DefaultPrinterName, PaperWidth,
                                         AutoPrintReceipt, CashDrawerPulse, PrintHeaderLogo, PrinterEncoding,
                                         BackupFolderPath, AutoBackupEnabled, BackupFrequency, BackupTime, LastBackupAt,
                                         PosLanguage, ShowUnsyncedButtonInPos, ShowSetupButtonOnLogin, AutoPurgeOldDataEnabled,
                                         DataRetentionMonths, LastPurgeAt, SyncDataRetrievalPeriod, AutoPurgeOlderThanPeriod,
                                         PosZoomScale, Currency, AutoPurgeFrequency, AutoPurgeTime, PrinterCutMode, ProductZoomScale, ProductTitleZoomScale, UpdatedAt)
            VALUES (1, @screenMode, @companyId, @printerName, @paperWidth,
                    @autoPrint, @drawerPulse, @printLogo, @encoding,
                    @backupFolder, @autoBackup, @backupFreq, @backupTime, @lastBackupAt,
                    @posLanguage, @showUnsyncedPos, @showSetupLogin, @autoPurge,
                    @retentionMonths, @lastPurgeAt, @syncRetrieval, @autoPurgePeriod,
                    @posZoomScale, @currency, @autoPurgeFreq, @autoPurgeTime, @printerCutMode, @productZoomScale, @productTitleZoomScale, CURRENT_TIMESTAMP)
            ON CONFLICT(Id) DO UPDATE SET
                ScreenMode = @screenMode,
                DefaultCompanyId = @companyId,
                DefaultPrinterName = @printerName,
                PaperWidth = @paperWidth,
                AutoPrintReceipt = @autoPrint,
                CashDrawerPulse = @drawerPulse,
                PrintHeaderLogo = @printLogo,
                PrinterEncoding = @encoding,
                BackupFolderPath = @backupFolder,
                AutoBackupEnabled = @autoBackup,
                BackupFrequency = @backupFreq,
                BackupTime = @backupTime,
                LastBackupAt = COALESCE(@lastBackupAt, GeneralSettings.LastBackupAt),
                PosLanguage = @posLanguage,
                ShowUnsyncedButtonInPos = @showUnsyncedPos,
                ShowSetupButtonOnLogin = @showSetupLogin,
                AutoPurgeOldDataEnabled = @autoPurge,
                DataRetentionMonths = @retentionMonths,
                LastPurgeAt = COALESCE(@lastPurgeAt, GeneralSettings.LastPurgeAt),
                SyncDataRetrievalPeriod = @syncRetrieval,
                AutoPurgeOlderThanPeriod = @autoPurgePeriod,
                PosZoomScale = @posZoomScale,
                Currency = @currency,
                AutoPurgeFrequency = @autoPurgeFreq,
                AutoPurgeTime = @autoPurgeTime,
                PrinterCutMode = @printerCutMode,
                ProductZoomScale = @productZoomScale,
                ProductTitleZoomScale = @productTitleZoomScale,
                UpdatedAt = CURRENT_TIMESTAMP;
            """;

        cmd.Parameters.AddWithValue("@screenMode", settings.ScreenMode ?? "Window");
        cmd.Parameters.AddWithValue("@companyId", (object?)settings.DefaultCompanyId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@printerName", settings.DefaultPrinterName ?? "");
        cmd.Parameters.AddWithValue("@paperWidth", settings.PaperWidth ?? "80mm");
        cmd.Parameters.AddWithValue("@autoPrint", settings.AutoPrintReceipt ? 1 : 0);
        cmd.Parameters.AddWithValue("@drawerPulse", settings.CashDrawerPulse ? 1 : 0);
        cmd.Parameters.AddWithValue("@printLogo", settings.PrintHeaderLogo ? 1 : 0);
        cmd.Parameters.AddWithValue("@encoding", settings.PrinterEncoding ?? "UTF-8");
        cmd.Parameters.AddWithValue("@backupFolder", settings.BackupFolderPath ?? "");
        cmd.Parameters.AddWithValue("@autoBackup", settings.AutoBackupEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@backupFreq", settings.BackupFrequency ?? "Daily");
        cmd.Parameters.AddWithValue("@backupTime", settings.BackupTime ?? "23:00");
        cmd.Parameters.AddWithValue("@lastBackupAt", (object?)settings.LastBackupAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@posLanguage", settings.PosLanguage ?? "English");
        cmd.Parameters.AddWithValue("@showUnsyncedPos", settings.ShowUnsyncedButtonInPos ? 1 : 0);
        cmd.Parameters.AddWithValue("@showSetupLogin", settings.ShowSetupButtonOnLogin ? 1 : 0);
        cmd.Parameters.AddWithValue("@autoPurge", settings.AutoPurgeOldDataEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@retentionMonths", settings.DataRetentionMonths);
        cmd.Parameters.AddWithValue("@lastPurgeAt", (object?)settings.LastPurgeAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@syncRetrieval", settings.SyncDataRetrievalPeriod ?? "Week");
        cmd.Parameters.AddWithValue("@autoPurgePeriod", settings.AutoPurgeOlderThanPeriod ?? "3Months");
        cmd.Parameters.AddWithValue("@posZoomScale", settings.PosZoomScale);
        cmd.Parameters.AddWithValue("@currency", CurrencyFormatter.Normalize(settings.Currency));
        cmd.Parameters.AddWithValue("@autoPurgeFreq", settings.AutoPurgeFrequency ?? "Daily");
        cmd.Parameters.AddWithValue("@autoPurgeTime", settings.AutoPurgeTime ?? "23:00");
        cmd.Parameters.AddWithValue("@printerCutMode", settings.PrinterCutMode ?? "Standard");
        cmd.Parameters.AddWithValue("@productZoomScale", settings.ProductZoomScale);
        cmd.Parameters.AddWithValue("@productTitleZoomScale", settings.ProductTitleZoomScale);

        await cmd.ExecuteNonQueryAsync();
        CurrencyFormatter.SetCurrency(settings.Currency);
        _cachedGeneralSettings = null;
    }

    public async Task SavePosZoomScaleAsync(double zoomScale)
    {
        double clamped = Math.Clamp(Math.Round(zoomScale, 2), 0.6, 1.8);
        await _writeLock.WaitAsync();
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO GeneralSettings (Id, PosZoomScale, UpdatedAt)
                VALUES (1, @posZoomScale, CURRENT_TIMESTAMP)
                ON CONFLICT(Id) DO UPDATE SET
                    PosZoomScale = @posZoomScale,
                    UpdatedAt = CURRENT_TIMESTAMP;
                """;
            cmd.Parameters.AddWithValue("@posZoomScale", clamped);
            await cmd.ExecuteNonQueryAsync();

            if (_cachedGeneralSettings != null)
            {
                _cachedGeneralSettings.PosZoomScale = clamped;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SaveProductZoomScaleAsync(double zoomScale)
    {
        double clamped = Math.Clamp(Math.Round(zoomScale, 2), 0.6, 1.8);
        await _writeLock.WaitAsync();
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO GeneralSettings (Id, ProductZoomScale, UpdatedAt)
                VALUES (1, @productZoomScale, CURRENT_TIMESTAMP)
                ON CONFLICT(Id) DO UPDATE SET
                    ProductZoomScale = @productZoomScale,
                    UpdatedAt = CURRENT_TIMESTAMP;
                """;
            cmd.Parameters.AddWithValue("@productZoomScale", clamped);
            await cmd.ExecuteNonQueryAsync();

            if (_cachedGeneralSettings != null)
            {
                _cachedGeneralSettings.ProductZoomScale = clamped;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SaveProductTitleZoomScaleAsync(double zoomScale)
    {
        double clamped = Math.Clamp(Math.Round(zoomScale, 2), 0.6, 2.0);
        await _writeLock.WaitAsync();
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO GeneralSettings (Id, ProductTitleZoomScale, UpdatedAt)
                VALUES (1, @productTitleZoomScale, CURRENT_TIMESTAMP)
                ON CONFLICT(Id) DO UPDATE SET
                    ProductTitleZoomScale = @productTitleZoomScale,
                    UpdatedAt = CURRENT_TIMESTAMP;
                """;
            cmd.Parameters.AddWithValue("@productTitleZoomScale", clamped);
            await cmd.ExecuteNonQueryAsync();

            if (_cachedGeneralSettings != null)
            {
                _cachedGeneralSettings.ProductTitleZoomScale = clamped;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<MikroTikSettingsRecord> GetMikroTikSettingsAsync()
    {
        if (_cachedMikroTikSettings != null) return _cachedMikroTikSettings;

        var rec = new MikroTikSettingsRecord();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Host, Protocol, Port, Username, Password, HotspotServer,
                   CodeComposition, CodeLength, CodePrefix, AuthMode,
                   DurationMode, DurationHours, SharedUsers, PosTimeoutSeconds,
                   LoginUrl, VoucherLayoutXml,
                   COALESCE(ProductFilterMode, 'include'),
                   COALESCE(SelectedProductIdsCsv, '')
            FROM MikroTikSettings WHERE Id = 1;
            """;

        await using var r = await cmd.ExecuteReaderAsync();
        if (await r.ReadAsync())
        {
            rec.Host = r.IsDBNull(0) ? "192.168.88.1" : r.GetString(0);
            rec.Protocol = r.IsDBNull(1) ? "BinaryApi" : r.GetString(1);
            rec.Port = r.IsDBNull(2) ? 8728 : r.GetInt32(2);
            rec.Username = r.IsDBNull(3) ? "admin" : r.GetString(3);
            rec.Password = r.IsDBNull(4) ? "" : r.GetString(4);
            rec.HotspotServer = r.IsDBNull(5) ? "all" : r.GetString(5);
            rec.CodeComposition = r.IsDBNull(6) ? "alphanumeric" : r.GetString(6);
            rec.CodeLength = r.IsDBNull(7) ? 6 : r.GetInt32(7);
            rec.CodePrefix = r.IsDBNull(8) ? "" : r.GetString(8);
            rec.AuthMode = r.IsDBNull(9) ? "username_only" : r.GetString(9);
            rec.DurationMode = r.IsDBNull(10) ? "usage" : r.GetString(10);
            rec.DurationHours = r.IsDBNull(11) ? 2.0m : Convert.ToDecimal(r.GetDouble(11));
            rec.SharedUsers = r.IsDBNull(12) ? 1 : r.GetInt32(12);
            rec.PosTimeoutSeconds = r.IsDBNull(13) ? 4 : r.GetInt32(13);
            rec.LoginUrl = r.IsDBNull(14) ? "http://wifi.local/login" : r.GetString(14);
            string xml = r.IsDBNull(15) ? "" : r.GetString(15);
            rec.VoucherLayoutXml = string.IsNullOrWhiteSpace(xml) ? MikroTikSettingsRecord.GetDefaultVoucherXml() : xml;
            rec.ProductFilterMode = r.IsDBNull(16) ? "include" : r.GetString(16);
            rec.SelectedProductIdsCsv = r.IsDBNull(17) ? "" : r.GetString(17);
        }

        _cachedMikroTikSettings = rec;
        return rec;
    }

    public async Task SaveMikroTikSettingsAsync(MikroTikSettingsRecord settings)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO MikroTikSettings (Id, Host, Protocol, Port, Username, Password, HotspotServer,
                                          CodeComposition, CodeLength, CodePrefix, AuthMode,
                                          DurationMode, DurationHours, SharedUsers, PosTimeoutSeconds,
                                          LoginUrl, VoucherLayoutXml, ProductFilterMode, SelectedProductIdsCsv, UpdatedAt)
            VALUES (1, @host, @proto, @port, @user, @pass, @srv,
                    @comp, @len, @prefix, @auth,
                    @durMode, @durHours, @shared, @timeout,
                    @url, @xml, @prodMode, @prodIds, CURRENT_TIMESTAMP)
            ON CONFLICT(Id) DO UPDATE SET
                Host = @host, Protocol = @proto, Port = @port, Username = @user, Password = @pass, HotspotServer = @srv,
                CodeComposition = @comp, CodeLength = @len, CodePrefix = @prefix, AuthMode = @auth,
                DurationMode = @durMode, DurationHours = @durHours, SharedUsers = @shared, PosTimeoutSeconds = @timeout,
                LoginUrl = @url, VoucherLayoutXml = @xml, ProductFilterMode = @prodMode, SelectedProductIdsCsv = @prodIds, UpdatedAt = CURRENT_TIMESTAMP;
            """;

        cmd.Parameters.AddWithValue("@host", settings.Host?.Trim() ?? "192.168.88.1");
        cmd.Parameters.AddWithValue("@proto", settings.Protocol ?? "BinaryApi");
        cmd.Parameters.AddWithValue("@port", settings.Port);
        cmd.Parameters.AddWithValue("@user", settings.Username?.Trim() ?? "admin");
        cmd.Parameters.AddWithValue("@pass", settings.Password ?? "");
        cmd.Parameters.AddWithValue("@srv", settings.HotspotServer?.Trim() ?? "all");
        cmd.Parameters.AddWithValue("@comp", settings.CodeComposition ?? "alphanumeric");
        cmd.Parameters.AddWithValue("@len", settings.CodeLength);
        cmd.Parameters.AddWithValue("@prefix", settings.CodePrefix ?? "");
        cmd.Parameters.AddWithValue("@auth", settings.AuthMode ?? "username_only");
        cmd.Parameters.AddWithValue("@durMode", settings.DurationMode ?? "usage");
        cmd.Parameters.AddWithValue("@durHours", (double)settings.DurationHours);
        cmd.Parameters.AddWithValue("@shared", settings.SharedUsers);
        cmd.Parameters.AddWithValue("@timeout", settings.PosTimeoutSeconds);
        cmd.Parameters.AddWithValue("@url", settings.LoginUrl?.Trim() ?? "");
        cmd.Parameters.AddWithValue("@xml", settings.VoucherLayoutXml ?? "");
        cmd.Parameters.AddWithValue("@prodMode", settings.ProductFilterMode ?? "include");
        cmd.Parameters.AddWithValue("@prodIds", settings.SelectedProductIdsCsv ?? "");

        await cmd.ExecuteNonQueryAsync();
        _cachedMikroTikSettings = null;
    }

    public async Task<long> SaveWastageStockReportAsync(
        int configOdooId,
        string posConfigName,
        int? sessionOdooId,
        string sessionName,
        int? userId,
        string cashierName,
        string notes,
        List<PosWastageLineItem> lines)
    {
        string uuid = Guid.NewGuid().ToString();
        DateTime now = DateTime.Now;
        string nowStr = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        long reportId;
        await using (var repCmd = connection.CreateCommand())
        {
            repCmd.Transaction = transaction;
            repCmd.CommandText = """
                INSERT INTO PosWastageReports (Uuid, PosConfigOdooId, PosConfigName, SessionOdooId, SessionName, UserId, CashierName, Notes, CreatedAt, IsSynced)
                VALUES (@uuid, @cfgId, @cfgName, @sessId, @sessName, @userId, @cashier, @notes, @now, 0);
                SELECT last_insert_rowid();
                """;
            repCmd.Parameters.AddWithValue("@uuid", uuid);
            repCmd.Parameters.AddWithValue("@cfgId", configOdooId);
            repCmd.Parameters.AddWithValue("@cfgName", posConfigName ?? "");
            repCmd.Parameters.AddWithValue("@sessId", (object?)sessionOdooId ?? DBNull.Value);
            repCmd.Parameters.AddWithValue("@sessName", sessionName ?? "");
            repCmd.Parameters.AddWithValue("@userId", (object?)userId ?? DBNull.Value);
            repCmd.Parameters.AddWithValue("@cashier", cashierName ?? "");
            repCmd.Parameters.AddWithValue("@notes", notes ?? "");
            repCmd.Parameters.AddWithValue("@now", nowStr);
            reportId = Convert.ToInt64(await repCmd.ExecuteScalarAsync() ?? 0L);
        }

        var syncLines = new List<WastageLineSyncPayload>(lines.Count);
        foreach (var line in lines)
        {
            await using (var lineCmd = connection.CreateCommand())
            {
                lineCmd.Transaction = transaction;
                lineCmd.CommandText = """
                    INSERT INTO PosWastageLines (ReportId, ProductLocalId, ProductOdooId, ProductName, PreviousQty, WastageQty, RemainingQty)
                    VALUES (@repId, @localId, @odooId, @name, @prev, @waste, @rem);
                    """;
                lineCmd.Parameters.AddWithValue("@repId", reportId);
                lineCmd.Parameters.AddWithValue("@localId", line.ProductLocalId);
                lineCmd.Parameters.AddWithValue("@odooId", (object?)line.ProductOdooId ?? DBNull.Value);
                lineCmd.Parameters.AddWithValue("@name", line.ProductName);
                lineCmd.Parameters.AddWithValue("@prev", (double)line.PreviousQty);
                lineCmd.Parameters.AddWithValue("@waste", (double)line.WastageQty);
                lineCmd.Parameters.AddWithValue("@rem", (double)line.RemainingQty);
                await lineCmd.ExecuteNonQueryAsync();
            }

            // Always insert a new history row so earlier counts for the same product are kept
            await using (var insLocalStock = connection.CreateCommand())
            {
                insLocalStock.Transaction = transaction;
                insLocalStock.CommandText = """
                    INSERT INTO LocalProductStocks
                        (ProductLocalId, ProductOdooId, ProductName, CurrentStock, UomName, PosConfigName, CashierName, UpdatedAt, IsSynced, ReportId)
                    VALUES
                        (@localId, @odooId, @name, @rem, @uom, @cfgName, @cashier, @now, 0, @repId);
                    """;
                insLocalStock.Parameters.AddWithValue("@localId", line.ProductLocalId);
                insLocalStock.Parameters.AddWithValue("@odooId", (object?)line.ProductOdooId ?? DBNull.Value);
                insLocalStock.Parameters.AddWithValue("@name", line.ProductName);
                insLocalStock.Parameters.AddWithValue("@rem", (double)line.RemainingQty);
                insLocalStock.Parameters.AddWithValue("@uom", line.UomName);
                insLocalStock.Parameters.AddWithValue("@cfgName", posConfigName ?? "");
                insLocalStock.Parameters.AddWithValue("@cashier", cashierName ?? "");
                insLocalStock.Parameters.AddWithValue("@now", nowStr);
                insLocalStock.Parameters.AddWithValue("@repId", reportId);
                await insLocalStock.ExecuteNonQueryAsync();
            }

            line.Product.LocalStockQty = line.RemainingQty;
            line.Product.LocalStockUpdatedAt = now;

            // Update local product remaining quantity immediately
            await using (var updProd = connection.CreateCommand())
            {
                updProd.Transaction = transaction;
                updProd.CommandText = """
                    UPDATE Products
                    SET QtyAvailable = @rem, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE Id = @localId OR (@odooId IS NOT NULL AND OdooId = @odooId);
                    """;
                updProd.Parameters.AddWithValue("@rem", (double)line.RemainingQty);
                updProd.Parameters.AddWithValue("@localId", line.ProductLocalId);
                updProd.Parameters.AddWithValue("@odooId", (object?)line.ProductOdooId ?? DBNull.Value);
                await updProd.ExecuteNonQueryAsync();
            }

            line.Product.QtyAvailable = line.RemainingQty;
            syncLines.Add(new WastageLineSyncPayload(
                line.ProductOdooId, line.ProductLocalId, line.ProductName,
                line.PreviousQty, line.WastageQty, line.RemainingQty));
        }

        var payload = new WastageStockSyncPayload(
            uuid, reportId, configOdooId, posConfigName ?? "",
            sessionOdooId, sessionName ?? "", userId, cashierName ?? "",
            now, notes ?? "", syncLines);

        await EnqueueSyncItemInternalAsync(
            connection, transaction, "WASTAGE_STOCK", uuid,
            reportId, configOdooId, sessionOdooId, JsonSerializer.Serialize(payload));

        await transaction.CommitAsync();
        _cachedProducts = null;
        return reportId;
    }

    public async Task MarkWastageReportSyncedAsync(long reportId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE PosWastageReports SET IsSynced = 1 WHERE Id = @id;
            UPDATE LocalProductStocks
            SET IsSynced = 1
            WHERE ReportId = @id
               OR (ReportId IS NULL AND ProductLocalId IN (SELECT ProductLocalId FROM PosWastageLines WHERE ReportId = @id));
            """;
        cmd.Parameters.AddWithValue("@id", reportId);
        await cmd.ExecuteNonQueryAsync();
    }

    // =========================================================================
    // 16. INVENTORY TRACKING (LOCAL STOCK LEVELS + ODOO MOVES HISTORY)
    // =========================================================================
    public async Task<List<LocalProductStockRecord>> LoadLocalProductStocksAsync()
    {
        var list = new List<LocalProductStockRecord>();
        var products = await LoadAllProductsAsync();
        var prodImageById = products
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First().ImageBitmap);
        var prodImageByOdooId = products
            .Where(p => p.OdooId.HasValue)
            .GroupBy(p => p.OdooId!.Value)
            .ToDictionary(g => g.Key, g => g.First().ImageBitmap);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, ProductLocalId, ProductOdooId, ProductName, CurrentStock, UomName,
                   PosConfigName, CashierName, UpdatedAt, IsSynced, ReportId
            FROM LocalProductStocks
            ORDER BY UpdatedAt DESC, Id DESC;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            long localId = r.GetInt64(1);
            int? odooId = r.IsDBNull(2) ? null : r.GetInt32(2);
            BitmapSource? img = prodImageById.GetValueOrDefault(localId);
            if (img == null && odooId.HasValue)
                img = prodImageByOdooId.GetValueOrDefault(odooId.Value);

            list.Add(new LocalProductStockRecord
            {
                Id = r.GetInt64(0),
                ProductLocalId = localId,
                ProductOdooId = odooId,
                ProductName = r.IsDBNull(3) ? "" : r.GetString(3),
                CurrentStock = Convert.ToDecimal(r.GetDouble(4)),
                UomName = r.IsDBNull(5) ? "Units" : r.GetString(5),
                PosConfigName = r.IsDBNull(6) ? "" : r.GetString(6),
                CashierName = r.IsDBNull(7) ? "" : r.GetString(7),
                UpdatedAt = DateTime.TryParse(r.GetString(8), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ? dt : DateTime.Now,
                IsSynced = !r.IsDBNull(9) && r.GetInt32(9) != 0,
                ReportId = r.IsDBNull(10) ? null : r.GetInt64(10),
                ImageBitmap = img
            });
        }
        return list;
    }

    private static string NormalizeProductName(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        // Odoo often prefixes display names with the internal reference: "[CODE] Product Name"
        if (trimmed.StartsWith('['))
        {
            int close = trimmed.IndexOf(']');
            if (close > 0 && close + 1 < trimmed.Length)
                trimmed = trimmed[(close + 1)..].Trim();
        }
        return trimmed;
    }

    public async Task<List<InventoryMoveHistoryRecord>> LoadInventoryMovesHistoryAsync()
    {
        var list = new List<InventoryMoveHistoryRecord>();
        var products = await LoadAllProductsAsync();
        var prodImageByName = products
            .GroupBy(p => NormalizeProductName(p.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().ImageBitmap, StringComparer.OrdinalIgnoreCase);
        var prodImageByOdooId = products
            .Where(p => p.OdooId.HasValue)
            .GroupBy(p => p.OdooId!.Value)
            .ToDictionary(g => g.Key, g => g.First().ImageBitmap);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OdooId, MoveDate, Reference, ProductId, ProductName,
                   FromLocation, ToLocation, Quantity, UomName, State
            FROM InventoryMovesHistory
            ORDER BY MoveDate DESC, COALESCE(OdooId, Id) DESC
            LIMIT 300;
            """;
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            string pName = r.IsDBNull(5) ? "" : r.GetString(5);
            int? pOdooId = r.IsDBNull(4) ? null : r.GetInt32(4);
            BitmapSource? img = pOdooId.HasValue ? prodImageByOdooId.GetValueOrDefault(pOdooId.Value) : null;
            if (img == null && !string.IsNullOrWhiteSpace(pName))
                img = prodImageByName.GetValueOrDefault(NormalizeProductName(pName));

            list.Add(new InventoryMoveHistoryRecord
            {
                Id = r.GetInt64(0),
                OdooId = r.IsDBNull(1) ? null : r.GetInt32(1),
                MoveDate = r.IsDBNull(2) ? null : (DateTime.TryParse(r.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.None, out var mdt) ? mdt : null),
                Reference = r.IsDBNull(3) ? "" : r.GetString(3),
                ProductOdooId = pOdooId,
                ProductName = pName,
                FromLocation = r.IsDBNull(6) ? "" : r.GetString(6),
                ToLocation = r.IsDBNull(7) ? "" : r.GetString(7),
                Quantity = r.IsDBNull(8) ? 0m : Convert.ToDecimal(r.GetDouble(8)),
                UomName = r.IsDBNull(9) ? "Units" : r.GetString(9),
                State = r.IsDBNull(10) ? "done" : r.GetString(10),
                ImageBitmap = img
            });
        }
        return list;
    }

    public async Task UpsertInventoryMovesHistoryAsync(List<InventoryMoveHistoryRecord> moves)
    {
        if (moves.Count == 0) return;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        foreach (var m in moves)
        {
            if (!m.OdooId.HasValue) continue;
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = """
                INSERT INTO InventoryMovesHistory
                    (OdooId, MoveDate, Reference, ProductId, ProductName, FromLocation, ToLocation, Quantity, UomName, State)
                VALUES
                    (@odooId, @date, @ref, @pid, @pname, @from, @to, @qty, @uom, @state)
                ON CONFLICT(OdooId) DO UPDATE SET
                    MoveDate = @date, Reference = @ref, ProductId = @pid, ProductName = @pname,
                    FromLocation = @from, ToLocation = @to, Quantity = @qty, UomName = @uom, State = @state;
                """;
            cmd.Parameters.AddWithValue("@odooId", m.OdooId.Value);
            cmd.Parameters.AddWithValue("@date", m.MoveDate.HasValue
                ? m.MoveDate.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : DBNull.Value);
            cmd.Parameters.AddWithValue("@ref", m.Reference ?? "");
            cmd.Parameters.AddWithValue("@pid", (object?)m.ProductOdooId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@pname", m.ProductName ?? "");
            cmd.Parameters.AddWithValue("@from", m.FromLocation ?? "");
            cmd.Parameters.AddWithValue("@to", m.ToLocation ?? "");
            cmd.Parameters.AddWithValue("@qty", (double)m.Quantity);
            cmd.Parameters.AddWithValue("@uom", m.UomName ?? "Units");
            cmd.Parameters.AddWithValue("@state", m.State ?? "done");
            await cmd.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
    }

    public Task<(int OrdersDeleted, int PaymentsDeleted, int SessionsDeleted)> PurgeDataOlderThanMonthsAsync(int months = 2) =>
        PurgeDataOlderThanCutoffAsync(DateTime.Now.AddMonths(-Math.Max(1, months)));

    public Task<(int OrdersDeleted, int PaymentsDeleted, int SessionsDeleted)> PurgeDataOlderThanPeriodAsync(string? period) =>
        PurgeDataOlderThanCutoffAsync(GeneralSettingsRecord.GetAutoPurgeCutoffLocal(period));

    private async Task<(int OrdersDeleted, int PaymentsDeleted, int SessionsDeleted)> PurgeDataOlderThanCutoffAsync(DateTime cutoffLocal)
    {
        string cutoff = cutoffLocal
            .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        async Task<int> ExecuteDeleteAsync(string sql)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            command.Parameters.AddWithValue("@cutoff", cutoff);
            return await command.ExecuteNonQueryAsync();
        }

        await ExecuteDeleteAsync("""
            DELETE FROM PosOrderLines WHERE OrderId IN (
                SELECT Id FROM PosOrders
                WHERE COALESCE(IsSynced, 1) = 1
                  AND LOWER(COALESCE(State, 'paid')) NOT IN ('draft', 'ongoing', 'new')
                  AND DateOrder IS NOT NULL AND DateOrder < @cutoff
            );
            """);
        int payments = await ExecuteDeleteAsync("""
            DELETE FROM PosPayments
            WHERE COALESCE(IsSynced, 1) = 1
              AND (
                  (PaymentDate IS NOT NULL AND PaymentDate < @cutoff)
                  OR OrderId IN (
                      SELECT Id FROM PosOrders
                      WHERE COALESCE(IsSynced, 1) = 1
                        AND LOWER(COALESCE(State, 'paid')) NOT IN ('draft', 'ongoing', 'new')
                        AND DateOrder IS NOT NULL AND DateOrder < @cutoff
                  )
              );
            """);
        int orders = await ExecuteDeleteAsync("""
            DELETE FROM PosOrders
            WHERE COALESCE(IsSynced, 1) = 1
              AND LOWER(COALESCE(State, 'paid')) NOT IN ('draft', 'ongoing', 'new')
              AND DateOrder IS NOT NULL AND DateOrder < @cutoff;
            """);
        int sessions = await ExecuteDeleteAsync("""
            DELETE FROM PosSessions
            WHERE COALESCE(IsSynced, 1) = 1
              AND LOWER(COALESCE(State, '')) = 'closed'
              AND COALESCE(StopAt, StartAt) IS NOT NULL
              AND COALESCE(StopAt, StartAt) < @cutoff
              AND Id NOT IN (SELECT DISTINCT SessionId FROM PosOrders WHERE SessionId IS NOT NULL);
            """);
        await using (var log = connection.CreateCommand())
        {
            log.Transaction = transaction;
            log.CommandText = "UPDATE GeneralSettings SET LastPurgeAt = @now WHERE Id = 1;";
            log.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            await log.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        _cachedGeneralSettings = null;
        _cachedAllOrders = null;

        // Reclaim WAL space so a small disk does not fill up after a purge
        try
        {
            await using var ckpt = connection.CreateCommand();
            ckpt.CommandText = "PRAGMA wal_checkpoint(PASSIVE);";
            await ckpt.ExecuteNonQueryAsync();
        }
        catch { }

        return (orders, payments, sessions);
    }

    public async Task<string> PerformDatabaseBackupAsync(string? overrideFolderPath = null)
    {
        var settings = await GetGeneralSettingsAsync();
        string targetFolder = !string.IsNullOrWhiteSpace(overrideFolderPath)
            ? overrideFolderPath.Trim()
            : (!string.IsNullOrWhiteSpace(settings.BackupFolderPath)
                ? settings.BackupFolderPath.Trim()
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Backups"));

        Directory.CreateDirectory(targetFolder);

        DateTime now = DateTime.Now;
        string fileName = $"pos_data_backup_{now:yyyyMMdd_HHmmss}.db";
        string backupFilePath = Path.Combine(targetFolder, fileName);

        string destConnString = new SqliteConnectionStringBuilder
        {
            DataSource = backupFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        await _writeLock.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                using var sourceConnection = new SqliteConnection(_connectionString);
                using var destinationConnection = new SqliteConnection(destConnString);
                sourceConnection.Open();
                destinationConnection.Open();
                sourceConnection.BackupDatabase(destinationConnection);
            });
        }
        finally
        {
            _writeLock.Release();
        }

        // Keep only the most recent backups and permanently delete older ones
        PruneOldBackups(targetFolder, MaxRetainedBackups);

        settings.BackupFolderPath = targetFolder;
        settings.LastBackupAt = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        await SaveGeneralSettingsAsync(settings);

        return backupFilePath;
    }

    public static DateTime GetNextScheduledBackupDateTime(GeneralSettingsRecord settings)
    {
        if (!TimeSpan.TryParseExact(settings.BackupTime, @"hh\:mm", CultureInfo.InvariantCulture, out TimeSpan scheduledTimeOfDay) &&
            !TimeSpan.TryParse(settings.BackupTime, CultureInfo.InvariantCulture, out scheduledTimeOfDay))
        {
            scheduledTimeOfDay = new TimeSpan(23, 0, 0);
        }

        DateTime now = DateTime.Now;
        DateTime todayScheduled = DateTime.Today.Add(scheduledTimeOfDay);
        bool isWeekly = string.Equals(settings.BackupFrequency, "Weekly", StringComparison.OrdinalIgnoreCase);

        bool hasLastBackup = !string.IsNullOrWhiteSpace(settings.LastBackupAt) &&
                             DateTime.TryParse(settings.LastBackupAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime lastBackup);

        if (!hasLastBackup)
        {
            return todayScheduled;
        }

        DateTime.TryParse(settings.LastBackupAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime lastDt);

        if (isWeekly)
        {
            DateTime nextWeekly = lastDt.Date.AddDays(7).Add(scheduledTimeOfDay);
            return nextWeekly;
        }
        else
        {
            // Daily: if we already backed up today at or after today's scheduled time, next is tomorrow at scheduled time
            if (lastDt >= todayScheduled)
            {
                return todayScheduled.AddDays(1);
            }
            return todayScheduled;
        }
    }

    public static DateTime GetNextScheduledPurgeDateTime(GeneralSettingsRecord settings)
    {
        if (!TimeSpan.TryParseExact(settings.AutoPurgeTime, @"hh\:mm", CultureInfo.InvariantCulture, out TimeSpan scheduledTimeOfDay) &&
            !TimeSpan.TryParse(settings.AutoPurgeTime, CultureInfo.InvariantCulture, out scheduledTimeOfDay))
        {
            scheduledTimeOfDay = new TimeSpan(23, 0, 0);
        }

        DateTime todayScheduled = DateTime.Today.Add(scheduledTimeOfDay);

        bool hasLastPurge = !string.IsNullOrWhiteSpace(settings.LastPurgeAt) &&
                            DateTime.TryParse(settings.LastPurgeAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

        if (!hasLastPurge)
        {
            return todayScheduled;
        }

        DateTime.TryParse(settings.LastPurgeAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime lastDt);

        if (string.Equals(settings.AutoPurgeFrequency, "Monthly", StringComparison.OrdinalIgnoreCase))
        {
            return lastDt.Date.AddMonths(1).Add(scheduledTimeOfDay);
        }

        if (string.Equals(settings.AutoPurgeFrequency, "Weekly", StringComparison.OrdinalIgnoreCase))
        {
            return lastDt.Date.AddDays(7).Add(scheduledTimeOfDay);
        }

        // Daily
        return lastDt >= todayScheduled ? todayScheduled.AddDays(1) : todayScheduled;
    }

    public async Task<(int OrdersDeleted, int PaymentsDeleted, int SessionsDeleted)?> CheckAndRunScheduledPurgeAsync()
    {
        try
        {
            var settings = await GetGeneralSettingsAsync();
            if (!settings.AutoPurgeOldDataEnabled)
            {
                return null;
            }

            DateTime nextScheduled = GetNextScheduledPurgeDateTime(settings);
            if (DateTime.Now >= nextScheduled)
            {
                return await PurgeDataOlderThanPeriodAsync(settings.AutoPurgeOlderThanPeriod);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScheduledPurge] Error: {ex.Message}");
        }

        return null;
    }

    private const int MaxRetainedBackups = 2;

    private static int PruneOldBackups(string targetFolder, int maxBackupsToKeep = MaxRetainedBackups)
    {
        int deletedCount = 0;
        try
        {
            if (string.IsNullOrWhiteSpace(targetFolder) || !Directory.Exists(targetFolder))
                return 0;

            var backupFiles = new DirectoryInfo(targetFolder)
                .GetFiles("pos_data_backup_*.db", SearchOption.TopDirectoryOnly)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (backupFiles.Count <= maxBackupsToKeep)
                return 0;

            foreach (var oldFile in backupFiles.Skip(maxBackupsToKeep))
            {
                try
                {
                    oldFile.Delete();
                    deletedCount++;

                    string walPath = oldFile.FullName + "-wal";
                    string shmPath = oldFile.FullName + "-shm";
                    if (File.Exists(walPath)) File.Delete(walPath);
                    if (File.Exists(shmPath)) File.Delete(shmPath);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[BackupRetention] Failed to delete '{oldFile.FullName}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BackupRetention] Error scanning '{targetFolder}': {ex.Message}");
        }

        return deletedCount;
    }

    public async Task<string?> CheckAndRunScheduledBackupAsync()
    {        try
        {
            var settings = await GetGeneralSettingsAsync();
            if (!settings.AutoBackupEnabled || string.IsNullOrWhiteSpace(settings.BackupFolderPath))
            {
                return null;
            }

            // Never fill a nearly-full disk: a backup needs room for a full DB copy.
            string root = Path.GetPathRoot(Path.GetFullPath(settings.BackupFolderPath)) ?? "";
            if (!string.IsNullOrEmpty(root))
            {
                try
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady && drive.AvailableFreeSpace < 150L * 1024L * 1024L)
                        return null;
                }
                catch { }
            }

            DateTime nextScheduled = GetNextScheduledBackupDateTime(settings);
            if (DateTime.Now >= nextScheduled)
            {
                return await PerformDatabaseBackupAsync(settings.BackupFolderPath);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScheduledBackup] Error: {ex.Message}");
        }

        return null;
    }

    public async Task RestoreDatabaseFromBackupAsync(string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
            throw new FileNotFoundException("The selected backup file does not exist.", backupFilePath);
        }

        // Preserve current backup settings so restoring an older DB doesn't lose the user's backup schedule
        var previousSettings = await GetGeneralSettingsAsync();

        string sourceConnString = new SqliteConnectionStringBuilder
        {
            DataSource = backupFilePath.Trim(),
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        await using (var backupConnection = new SqliteConnection(sourceConnString))
        {
            await backupConnection.OpenAsync();

            // Validate that this is a valid SQLite database containing POS tables
            await using (var checkCmd = backupConnection.CreateCommand())
            {
                checkCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('OdooConfig', 'Users', 'Products', 'PosConfigs');";
                long validTables = Convert.ToInt64(await checkCmd.ExecuteScalarAsync() ?? 0L);
                if (validTables == 0)
                {
                    throw new InvalidDataException("The selected file is not a valid Odoo POS SQLite backup database.");
                }
            }

            await _writeLock.WaitAsync();
            try
            {
                await Task.Run(() =>
                {
                    using var liveConnection = new SqliteConnection(_connectionString);
                    liveConnection.Open();
                    // Atomically overwrite live database pages from the backup database
                    backupConnection.BackupDatabase(liveConnection);
                });
            }
            finally
            {
                _writeLock.Release();
            }
            InvalidateAllCaches();
        }

        // Ensure all latest schema migrations exist on the restored database
        InitializeDatabase();

        // Restore backup schedule settings if the restored DB didn't have them
        var restoredSettings = await GetGeneralSettingsAsync();
        if (string.IsNullOrWhiteSpace(restoredSettings.BackupFolderPath))
            restoredSettings.BackupFolderPath = previousSettings.BackupFolderPath;
        if (string.IsNullOrWhiteSpace(restoredSettings.BackupTime))
            restoredSettings.BackupTime = previousSettings.BackupTime;
        await SaveGeneralSettingsAsync(restoredSettings);
    }

    // =========================================================================
    // 13. POS REGISTER & SELLING WORKFLOW HELPER METHODS + OFFLINE SYNC QUEUE
    // =========================================================================
    public async Task<(long LocalSessionId, int? SessionOdooId, string SessionName)> UpdateSessionOpeningControlAsync(
        int configId,
        int? sessionId,
        decimal openingBalance,
        string? openingNote,
        string? configName = null,
        int? userId = null,
        string? cashierName = null,
        bool enqueueForOdooSync = true)
    {
        await _writeLock.WaitAsync();
        try
        {
        await using var connection = await OpenFastConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        string resolvedConfigName = configName ?? "Point of Sale";
        if (string.IsNullOrWhiteSpace(configName))
        {
            await using var cfgNameCmd = connection.CreateCommand();
            cfgNameCmd.Transaction = transaction;
            cfgNameCmd.CommandText = "SELECT Name FROM PosConfigs WHERE OdooId = @cfgId OR Id = @cfgId LIMIT 1;";
            cfgNameCmd.Parameters.AddWithValue("@cfgId", configId);
            var nObj = await cfgNameCmd.ExecuteScalarAsync();
            if (nObj is string s && !string.IsNullOrWhiteSpace(s)) resolvedConfigName = s;
        }

        long localSessId = 0;
        int? odooSessId = null;
        string sessName = string.Empty;

        // ONLY match an existing session if it is NOT closed for this config
        await using (var findCmd = connection.CreateCommand())
        {
            findCmd.Transaction = transaction;
            findCmd.CommandText = """
                SELECT Id, OdooId, Name
                FROM PosSessions
                WHERE PosConfigId = @cfgId AND LOWER(COALESCE(State, 'opened')) != 'closed'
                ORDER BY Id DESC
                LIMIT 1;
                """;
            findCmd.Parameters.AddWithValue("@cfgId", configId);
            await using var r = await findCmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                localSessId = r.GetInt64(0);
                if (!r.IsDBNull(1)) odooSessId = r.GetInt32(1);
                if (!r.IsDBNull(2) && !string.IsNullOrWhiteSpace(r.GetString(2))) sessName = r.GetString(2);
            }
        }

        if (localSessId > 0)
        {
            await using var cmdSession = connection.CreateCommand();
            cmdSession.Transaction = transaction;
            cmdSession.CommandText = """
                UPDATE PosSessions
                SET OpeningBalance = @openBal,
                    OpeningNote = @note,
                    State = 'opened',
                    StartAt = COALESCE(StartAt, @now),
                    UserId = COALESCE(@userId, UserId),
                    UserName = COALESCE(@userName, UserName),
                    IsSynced = @synced,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @id;
                """;
            cmdSession.Parameters.AddWithValue("@openBal", (double)openingBalance);
            cmdSession.Parameters.AddWithValue("@note", openingNote ?? "");
            cmdSession.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmdSession.Parameters.AddWithValue("@userId", (object?)userId ?? DBNull.Value);
            cmdSession.Parameters.AddWithValue("@userName", (object?)cashierName ?? DBNull.Value);
            cmdSession.Parameters.AddWithValue("@synced", enqueueForOdooSync ? 0 : 1);
            cmdSession.Parameters.AddWithValue("@id", localSessId);
            await cmdSession.ExecuteNonQueryAsync();
        }
        else
        {
            // Compute highest sequence number for this config name to ensure strictly sequential naming
            long maxSeq = 0;
            await using (var checkCmd = connection.CreateCommand())
            {
                checkCmd.Transaction = transaction;
                checkCmd.CommandText = """
                    SELECT Name FROM PosSessions
                    WHERE PosConfigId = @cfgId OR PosConfigName = @cfgName
                    ORDER BY Id DESC LIMIT 50;
                    """;
                checkCmd.Parameters.AddWithValue("@cfgId", configId);
                checkCmd.Parameters.AddWithValue("@cfgName", resolvedConfigName);
                await using var rSeq = await checkCmd.ExecuteReaderAsync();
                while (await rSeq.ReadAsync())
                {
                    if (!rSeq.IsDBNull(0))
                    {
                        string nameStr = rSeq.GetString(0);
                        int slashIdx = nameStr.LastIndexOf('/');
                        if (slashIdx >= 0 && slashIdx + 1 < nameStr.Length)
                        {
                            string part = nameStr.Substring(slashIdx + 1);
                            if (long.TryParse(part, out long parsedVal) && parsedVal > maxSeq)
                            {
                                maxSeq = parsedVal;
                            }
                        }
                    }
                }
            }

            if (maxSeq <= 0)
            {
                await using var seqCmd = connection.CreateCommand();
                seqCmd.Transaction = transaction;
                seqCmd.CommandText = "SELECT COUNT(*) + 1 FROM PosSessions WHERE PosConfigId = @cfgId OR PosConfigName = @cfgName;";
                seqCmd.Parameters.AddWithValue("@cfgId", configId);
                seqCmd.Parameters.AddWithValue("@cfgName", resolvedConfigName);
                maxSeq = Convert.ToInt64(await seqCmd.ExecuteScalarAsync() ?? 1L);
            }
            else
            {
                maxSeq += 1;
            }

            sessName = $"{resolvedConfigName}/{maxSeq:D5}";

            await using var insSession = connection.CreateCommand();
            insSession.Transaction = transaction;
            insSession.CommandText = """
                INSERT INTO PosSessions (OdooId, Name, PosConfigId, PosConfigName, UserId, UserName,
                                        StartAt, State, OpeningBalance, OpeningNote, OrdersCount, TotalPaymentsAmount, CashInOutTotal, IsSynced)
                VALUES (NULL, @name, @cfgId, @cfgName, @userId, @userName,
                        @now, 'opened', @openBal, @note, 0, 0.0, 0.0, @synced);
                SELECT last_insert_rowid();
                """;
            insSession.Parameters.AddWithValue("@name", sessName);
            insSession.Parameters.AddWithValue("@cfgId", configId);
            insSession.Parameters.AddWithValue("@cfgName", resolvedConfigName);
            insSession.Parameters.AddWithValue("@userId", (object?)userId ?? DBNull.Value);
            insSession.Parameters.AddWithValue("@userName", cashierName ?? "Mitchell Admin");
            insSession.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            insSession.Parameters.AddWithValue("@openBal", (double)openingBalance);
            insSession.Parameters.AddWithValue("@note", openingNote ?? "");
            insSession.Parameters.AddWithValue("@synced", enqueueForOdooSync ? 0 : 1);

            localSessId = Convert.ToInt64(await insSession.ExecuteScalarAsync() ?? 0L);
            odooSessId = null;
        }

        int effectiveSessionRef = odooSessId ?? (int)localSessId;

        await using (var cmdConfig = connection.CreateCommand())
        {
            cmdConfig.Transaction = transaction;
            cmdConfig.CommandText = """
                UPDATE PosConfigs
                SET CurrentSessionId = @sessRef,
                    CurrentSessionName = @sessName,
                    OpeningBalance = @openBal,
                    CurrentSessionState = 'opened',
                    ActiveUserId = COALESCE(@userId, ActiveUserId),
                    ActiveUserName = COALESCE(@userName, ActiveUserName),
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE OdooId = @cfgId OR Id = @cfgId;
                """;
            cmdConfig.Parameters.AddWithValue("@sessRef", effectiveSessionRef);
            cmdConfig.Parameters.AddWithValue("@sessName", sessName);
            cmdConfig.Parameters.AddWithValue("@openBal", (double)openingBalance);
            cmdConfig.Parameters.AddWithValue("@userId", (object?)userId ?? DBNull.Value);
            cmdConfig.Parameters.AddWithValue("@userName", (object?)cashierName ?? DBNull.Value);
            cmdConfig.Parameters.AddWithValue("@cfgId", configId);
            await cmdConfig.ExecuteNonQueryAsync();
        }

        if (enqueueForOdooSync)
        {
            var payload = new OpenSessionSyncPayload(
                configId,
                resolvedConfigName,
                localSessId,
                odooSessId,
                openingBalance,
                openingNote,
                userId,
                cashierName ?? "Mitchell Admin",
                DateTime.Now
            );

            await EnqueueSyncItemInternalAsync(
                connection,
                transaction,
                "OPEN_SESSION",
                $"session-{localSessId}-{DateTime.UtcNow.Ticks}",
                localSessId,
                configId,
                odooSessId,
                JsonSerializer.Serialize(payload)
            );
        }

        await transaction.CommitAsync();
        _cachedPosConfigs = null;
        return (localSessId, odooSessId, sessName);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task RecordCashInOutAsync(
        int configId,
        int? sessionId,
        decimal amount,
        string reason,
        bool enqueueForOdooSync = true)
    {
        await _writeLock.WaitAsync();
        try
        {
        await using var connection = await OpenFastConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        long? localSessId = null;
        int? odooSessId = sessionId;

        await using (var findCmd = connection.CreateCommand())
        {
            findCmd.Transaction = transaction;
            findCmd.CommandText = """
                SELECT Id, OdooId FROM PosSessions
                WHERE (@sessId IS NOT NULL AND (OdooId = @sessId OR Id = @sessId))
                   OR (PosConfigId = @cfgId AND LOWER(State) != 'closed')
                ORDER BY Id DESC LIMIT 1;
                """;
            findCmd.Parameters.AddWithValue("@sessId", (object?)sessionId ?? DBNull.Value);
            findCmd.Parameters.AddWithValue("@cfgId", configId);
            await using var r = await findCmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                localSessId = r.GetInt64(0);
                if (!r.IsDBNull(1)) odooSessId = r.GetInt32(1);
            }
        }

        if (localSessId.HasValue)
        {
            await using var updCmd = connection.CreateCommand();
            updCmd.Transaction = transaction;
            updCmd.CommandText = """
                UPDATE PosSessions
                SET CashInOutTotal = COALESCE(CashInOutTotal, 0.0) + @amt,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @id;
                """;
            updCmd.Parameters.AddWithValue("@amt", (double)amount);
            updCmd.Parameters.AddWithValue("@id", localSessId.Value);
            await updCmd.ExecuteNonQueryAsync();
        }

        if (enqueueForOdooSync)
        {
            var payload = new CashInOutSyncPayload(
                configId,
                odooSessId,
                localSessId,
                amount,
                reason ?? "",
                DateTime.Now
            );

            await EnqueueSyncItemInternalAsync(
                connection,
                transaction,
                "CASH_IN_OUT",
                $"cash-{Guid.NewGuid():N}",
                localSessId,
                configId,
                odooSessId,
                JsonSerializer.Serialize(payload)
            );
        }

        await transaction.CommitAsync();
        _cachedPosConfigs = null;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<decimal> GetSessionCashInOutTotalAsync(int sessionId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(CashInOutTotal, 0.0)
            FROM PosSessions
            WHERE OdooId = @sessId OR Id = @sessId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@sessId", sessionId);
        var res = await cmd.ExecuteScalarAsync();
        return res != null && res != DBNull.Value ? Convert.ToDecimal(res) : 0.00m;
    }

    public async Task<decimal> GetSessionOpeningBalanceAsync(int sessionId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COALESCE(OpeningBalance, 0.0)
            FROM PosSessions
            WHERE OdooId = @sessId OR Id = @sessId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("@sessId", sessionId);
        var res = await cmd.ExecuteScalarAsync();
        return res != null && res != DBNull.Value ? Convert.ToDecimal(res) : 0.00m;
    }

    public async Task CloseSessionAsync(
        int configId,
        int sessionId,
        decimal closingBalance,
        string? closingNote,
        bool enqueueForOdooSync = true,
        long? localSessionId = null)
    {
        await _writeLock.WaitAsync();
        try
        {
            lock (_cacheSync) _cachedAllOrders = null;
            _cachedPosConfigs = null;

            await using var connection = await OpenFastConnectionAsync();
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

            long? localSessId = localSessionId;
            int? odooSessId = null;
            decimal openingBalance = 0m;
            DateTime? startAt = null;

            await using (var findCmd = connection.CreateCommand())
            {
                findCmd.Transaction = transaction;
                findCmd.CommandText = """
                    SELECT Id, OdooId, COALESCE(OpeningBalance, 0.0), StartAt FROM PosSessions
                    WHERE (@explicitLocalId IS NOT NULL AND Id = @explicitLocalId)
                       OR (PosConfigId = @cfgId AND LOWER(COALESCE(State, 'opened')) != 'closed')
                       OR (@sessId > 0 AND (OdooId = @sessId OR Id = @sessId))
                    ORDER BY CASE
                        WHEN (@explicitLocalId IS NOT NULL AND Id = @explicitLocalId) THEN 0
                        WHEN (PosConfigId = @cfgId AND LOWER(COALESCE(State, 'opened')) != 'closed') THEN 1
                        ELSE 2 END, Id DESC
                    LIMIT 1;
                    """;
                findCmd.Parameters.AddWithValue("@explicitLocalId", (object?)localSessionId ?? DBNull.Value);
                findCmd.Parameters.AddWithValue("@cfgId", configId);
                findCmd.Parameters.AddWithValue("@sessId", sessionId);
                await using var r = await findCmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    localSessId = r.GetInt64(0);
                    if (!r.IsDBNull(1)) odooSessId = r.GetInt32(1);
                    openingBalance = Convert.ToDecimal(r.GetDouble(2));
                    if (!r.IsDBNull(3))
                    {
                        if (DateTime.TryParse(r.GetString(3), out var dt)) startAt = dt;
                    }
                }
            }

            if (openingBalance == 0m)
            {
                await using var cfgCmd = connection.CreateCommand();
                cfgCmd.Transaction = transaction;
                cfgCmd.CommandText = "SELECT COALESCE(OpeningBalance, 0.0) FROM PosConfigs WHERE OdooId = @cfgId OR Id = @cfgId LIMIT 1;";
                cfgCmd.Parameters.AddWithValue("@cfgId", configId);
                var o = await cfgCmd.ExecuteScalarAsync();
                if (o != null && o != DBNull.Value) openingBalance = Convert.ToDecimal(o);
            }

            // odooSessId stays strictly a real Odoo pos.session ID. A local SQLite row id
            // must never be sent to Odoo: it can collide with an old, already-closed session
            // and the close request is then silently skipped.

            string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            await using (var cmdSession = connection.CreateCommand())
            {
                cmdSession.Transaction = transaction;
                cmdSession.CommandText = """
                    UPDATE PosSessions
                    SET ClosingBalance = @closeBal,
                        ClosingNote = @note,
                        StopAt = @now,
                        State = 'closed',
                        IsSynced = @synced,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE (@localId IS NOT NULL AND Id = @localId)
                       OR (PosConfigId = @cfgId AND LOWER(COALESCE(State, 'opened')) != 'closed');
                    """;
                cmdSession.Parameters.AddWithValue("@closeBal", (double)closingBalance);
                cmdSession.Parameters.AddWithValue("@note", closingNote ?? "");
                cmdSession.Parameters.AddWithValue("@now", nowStr);
                cmdSession.Parameters.AddWithValue("@synced", enqueueForOdooSync ? 0 : 1);
                cmdSession.Parameters.AddWithValue("@localId", (object?)localSessId ?? DBNull.Value);
                cmdSession.Parameters.AddWithValue("@cfgId", configId);
                await cmdSession.ExecuteNonQueryAsync();
            }

            await using (var cmdConfig = connection.CreateCommand())
            {
                cmdConfig.Transaction = transaction;
                cmdConfig.CommandText = """
                    UPDATE PosConfigs
                    SET CurrentSessionState = 'closed',
                        LastClosingBalance = @closeBal,
                        LastClosingDate = @now,
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE OdooId = @cfgId OR Id = @cfgId;
                    """;
                cmdConfig.Parameters.AddWithValue("@closeBal", (double)closingBalance);
                cmdConfig.Parameters.AddWithValue("@now", nowStr);
                cmdConfig.Parameters.AddWithValue("@cfgId", configId);
                await cmdConfig.ExecuteNonQueryAsync();
            }

            // Switch all paid orders for this session from 'paid' to 'posted'.
            // Match by real Odoo session id only when one is known.
            await using (var cmdOrders = connection.CreateCommand())
            {
                cmdOrders.Transaction = transaction;
                cmdOrders.CommandText = """
                    UPDATE PosOrders
                    SET State = 'posted',
                        UpdatedAt = CURRENT_TIMESTAMP
                    WHERE ((@localId IS NOT NULL AND SessionId = @localId)
                        OR (@odooSessId IS NOT NULL AND SessionOdooId = @odooSessId))
                      AND LOWER(State) = 'paid';
                    """;
                cmdOrders.Parameters.AddWithValue("@localId", (object?)localSessId ?? DBNull.Value);
                cmdOrders.Parameters.AddWithValue("@odooSessId", (object?)odooSessId ?? DBNull.Value);
                await cmdOrders.ExecuteNonQueryAsync();
            }

            if (enqueueForOdooSync)
            {
                var payload = new CloseSessionSyncPayload(
                    configId,
                    odooSessId,
                    localSessId ?? sessionId,
                    closingBalance,
                    closingNote,
                    DateTime.Now,
                    openingBalance,
                    startAt
                );

                await EnqueueSyncItemInternalAsync(
                    connection,
                    transaction,
                    "CLOSE_SESSION",
                    $"close-session-{localSessId ?? sessionId}-{DateTime.UtcNow.Ticks}",
                    localSessId ?? sessionId,
                    configId,
                    odooSessId,
                    JsonSerializer.Serialize(payload)
                );
            }

            await transaction.CommitAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<int> GetSessionDraftOrdersCountAsync(int sessionId, string? shopName = null)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*) FROM PosOrders
            WHERE (SessionId = @sessId OR SessionOdooId = @sessId OR (@shop IS NOT NULL AND PosConfigName = @shop))
              AND LOWER(State) IN ('draft', 'ongoing', 'new');
            """;
        cmd.Parameters.AddWithValue("@sessId", sessionId);
        cmd.Parameters.AddWithValue("@shop", (object?)shopName ?? DBNull.Value);
        var res = await cmd.ExecuteScalarAsync();
        return res is long l ? (int)l : 0;
    }

    public async Task CancelAllSessionDraftOrdersAsync(int sessionId, string? shopName = null)
    {
        _cachedAllOrders = null;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            DELETE FROM PosOrderLines
            WHERE OrderId IN (
                SELECT Id FROM PosOrders
                WHERE (SessionId = @sessId OR SessionOdooId = @sessId OR (@shop IS NOT NULL AND PosConfigName = @shop))
                  AND LOWER(State) IN ('draft', 'ongoing', 'new')
            );
            DELETE FROM PosOrders
            WHERE (SessionId = @sessId OR SessionOdooId = @sessId OR (@shop IS NOT NULL AND PosConfigName = @shop))
              AND LOWER(State) IN ('draft', 'ongoing', 'new');
            """;
        cmd.Parameters.AddWithValue("@sessId", sessionId);
        cmd.Parameters.AddWithValue("@shop", (object?)shopName ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DeleteDraftOrderAsync(long orderId)
    {
        _cachedAllOrders = null;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            DELETE FROM PosOrderLines WHERE OrderId = @orderId;
            DELETE FROM PosOrders WHERE Id = @orderId AND LOWER(State) IN ('draft', 'ongoing', 'new');
            """;
        cmd.Parameters.AddWithValue("@orderId", orderId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<long> SavePosOrderAsync(
        PosOrderRecord order,
        List<PosOrderLineRecord> lines,
        List<PosPaymentRecord> payments,
        int configOdooId = 1,
        bool isToInvoice = false,
        int? partnerId = null,
        bool enqueueForOdooSync = true)
    {
        await _writeLock.WaitAsync();
        try
        {
        lock (_cacheSync) _cachedAllOrders = null;
        await using var connection = await OpenFastConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        if (string.IsNullOrWhiteSpace(order.Uuid))
        {
            order.Uuid = Guid.NewGuid().ToString();
        }

        bool isPaidOrder = string.Equals(order.State, "paid", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(order.State, "done", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(order.State, "invoiced", StringComparison.OrdinalIgnoreCase);

        bool shouldEnqueue = isPaidOrder && enqueueForOdooSync;
        order.IsSynced = !shouldEnqueue;

        long orderId = order.Id;
        if (orderId <= 0 && !string.IsNullOrWhiteSpace(order.Uuid))
        {
            await using var findByUuidCmd = connection.CreateCommand();
            findByUuidCmd.Transaction = transaction;
            findByUuidCmd.CommandText = "SELECT Id FROM PosOrders WHERE Uuid = @uuid LIMIT 1;";
            findByUuidCmd.Parameters.AddWithValue("@uuid", order.Uuid);
            var existingObj = await findByUuidCmd.ExecuteScalarAsync();
            if (existingObj != null && existingObj != DBNull.Value)
            {
                orderId = Convert.ToInt64(existingObj);
                order.Id = orderId;
            }
        }

        if (orderId > 0)
        {
            await using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = """
                UPDATE PosOrders
                SET Uuid = @uuid, Name = @name, PosReference = @posRef, TrackingNumber = @trackNum,
                    SessionId = @sessId, SessionOdooId = @sessOdooId, SessionName = @sessName,
                    PosConfigName = @cfgName, DateOrder = @dateOrder,
                    CashierId = @cashierId, CashierName = @cashierName,
                    PartnerId = @partnerId, CustomerName = @customerName, IsToInvoice = @toInvoice,
                    AmountTotal = @total, AmountTax = @tax, AmountPaid = @paid,
                    State = @state, Note = @note, IsSynced = @isSynced, UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @id;
                """;
            updateCmd.Parameters.AddWithValue("@id", orderId);
            updateCmd.Parameters.AddWithValue("@uuid", order.Uuid);
            updateCmd.Parameters.AddWithValue("@name", order.Name);
            updateCmd.Parameters.AddWithValue("@posRef", order.PosReference);
            updateCmd.Parameters.AddWithValue("@trackNum", order.TrackingNumber);
            updateCmd.Parameters.AddWithValue("@sessId", (object?)order.SessionId ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("@sessOdooId", (object?)order.SessionOdooId ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("@sessName", order.SessionName);
            updateCmd.Parameters.AddWithValue("@cfgName", order.PosConfigName);
            updateCmd.Parameters.AddWithValue("@dateOrder", order.DateOrder.HasValue ? order.DateOrder.Value.ToString("yyyy-MM-dd HH:mm:ss") : DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            updateCmd.Parameters.AddWithValue("@cashierId", (object?)order.CashierId ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("@cashierName", order.CashierName);
            updateCmd.Parameters.AddWithValue("@partnerId", (object?)partnerId ?? DBNull.Value);
            updateCmd.Parameters.AddWithValue("@customerName", order.CustomerName ?? "");
            updateCmd.Parameters.AddWithValue("@toInvoice", isToInvoice ? 1 : 0);
            updateCmd.Parameters.AddWithValue("@total", (double)order.AmountTotal);
            updateCmd.Parameters.AddWithValue("@tax", (double)order.AmountTax);
            updateCmd.Parameters.AddWithValue("@paid", (double)order.AmountPaid);
            updateCmd.Parameters.AddWithValue("@state", order.State);
            updateCmd.Parameters.AddWithValue("@note", order.Note ?? "");
            updateCmd.Parameters.AddWithValue("@isSynced", order.IsSynced ? 1 : 0);
            await updateCmd.ExecuteNonQueryAsync();

            await using var clearLinesCmd = connection.CreateCommand();
            clearLinesCmd.Transaction = transaction;
            clearLinesCmd.CommandText = """
                DELETE FROM PosOrderLines WHERE OrderId = @orderId;
                DELETE FROM PosPayments WHERE OrderId = @orderId;
                """;
            clearLinesCmd.Parameters.AddWithValue("@orderId", orderId);
            await clearLinesCmd.ExecuteNonQueryAsync();
        }
        else
        {
            await using var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                INSERT INTO PosOrders (Uuid, Name, PosReference, TrackingNumber, SessionId, SessionOdooId, SessionName, PosConfigName,
                                       DateOrder, CashierId, CashierName, PartnerId, CustomerName, IsToInvoice,
                                       FiscalPosition, AmountTotal, AmountTax, AmountPaid,
                                       Margin, MarginRatio, State, IsEdited, Company, Note, IsSynced)
                VALUES (@uuid, @name, @posRef, @trackNum, @sessId, @sessOdooId, @sessName, @cfgName,
                        @dateOrder, @cashierId, @cashierName, @partnerId, @customerName, @toInvoice,
                        @fiscal, @total, @tax, @paid,
                        @margin, @marginRatio, @state, @isEdited, @company, @note, @isSynced);
                SELECT last_insert_rowid();
                """;
            insertCmd.Parameters.AddWithValue("@uuid", order.Uuid);
            insertCmd.Parameters.AddWithValue("@name", order.Name);
            insertCmd.Parameters.AddWithValue("@posRef", order.PosReference);
            insertCmd.Parameters.AddWithValue("@trackNum", order.TrackingNumber);
            insertCmd.Parameters.AddWithValue("@sessId", (object?)order.SessionId ?? DBNull.Value);
            insertCmd.Parameters.AddWithValue("@sessOdooId", (object?)order.SessionOdooId ?? DBNull.Value);
            insertCmd.Parameters.AddWithValue("@sessName", order.SessionName);
            insertCmd.Parameters.AddWithValue("@cfgName", order.PosConfigName);
            insertCmd.Parameters.AddWithValue("@dateOrder", order.DateOrder.HasValue ? order.DateOrder.Value.ToString("yyyy-MM-dd HH:mm:ss") : DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            insertCmd.Parameters.AddWithValue("@cashierId", (object?)order.CashierId ?? DBNull.Value);
            insertCmd.Parameters.AddWithValue("@cashierName", order.CashierName);
            insertCmd.Parameters.AddWithValue("@partnerId", (object?)partnerId ?? DBNull.Value);
            insertCmd.Parameters.AddWithValue("@customerName", order.CustomerName ?? "");
            insertCmd.Parameters.AddWithValue("@toInvoice", isToInvoice ? 1 : 0);
            insertCmd.Parameters.AddWithValue("@fiscal", order.FiscalPosition ?? "Standard Tax");
            insertCmd.Parameters.AddWithValue("@total", (double)order.AmountTotal);
            insertCmd.Parameters.AddWithValue("@tax", (double)order.AmountTax);
            insertCmd.Parameters.AddWithValue("@paid", (double)order.AmountPaid);
            insertCmd.Parameters.AddWithValue("@margin", (double)order.Margin);
            insertCmd.Parameters.AddWithValue("@marginRatio", (double)order.MarginRatio);
            insertCmd.Parameters.AddWithValue("@state", order.State);
            insertCmd.Parameters.AddWithValue("@isEdited", order.IsEdited ? 1 : 0);
            insertCmd.Parameters.AddWithValue("@company", order.Company);
            insertCmd.Parameters.AddWithValue("@note", order.Note ?? "");
            insertCmd.Parameters.AddWithValue("@isSynced", order.IsSynced ? 1 : 0);
            orderId = (long)(await insertCmd.ExecuteScalarAsync() ?? 0L);
            order.Id = orderId;
        }

        foreach (var l in lines)
        {
            await using var lineCmd = connection.CreateCommand();
            lineCmd.Transaction = transaction;
            lineCmd.CommandText = """
                INSERT INTO PosOrderLines (OrderId, ProductId, ProductName, IsEdited, Qty, PriceUnit, Discount, Taxes, PriceSubtotal, PriceSubtotalIncl)
                VALUES (@orderId, @productId, @productName, @isEdited, @qty, @unitPrice, @discount, @taxes, @subtotal, @subtotalIncl);
                """;
            lineCmd.Parameters.AddWithValue("@orderId", orderId);
            lineCmd.Parameters.AddWithValue("@productId", (object?)l.ProductId ?? DBNull.Value);
            lineCmd.Parameters.AddWithValue("@productName", l.ProductName);
            lineCmd.Parameters.AddWithValue("@isEdited", l.IsEdited ? 1 : 0);
            lineCmd.Parameters.AddWithValue("@qty", (double)l.Qty);
            lineCmd.Parameters.AddWithValue("@unitPrice", (double)l.PriceUnit);
            lineCmd.Parameters.AddWithValue("@discount", (double)l.Discount);
            lineCmd.Parameters.AddWithValue("@taxes", l.Taxes ?? "15%");
            lineCmd.Parameters.AddWithValue("@subtotal", (double)l.PriceSubtotal);
            lineCmd.Parameters.AddWithValue("@subtotalIncl", (double)l.PriceSubtotalIncl);
            await lineCmd.ExecuteNonQueryAsync();
        }

        foreach (var p in payments)
        {
            await using var payCmd = connection.CreateCommand();
            payCmd.Transaction = transaction;
            payCmd.CommandText = """
                INSERT INTO PosPayments (OrderId, OrderName, SessionId, SessionOdooId, SessionName, CashierName,
                                         PaymentMethodId, PaymentMethodName, Amount, CurrencyName, PaymentDate, IsSynced)
                VALUES (@orderId, @orderName, @sessId, @sessOdooId, @sessName, @cashier,
                        @methodId, @method, @amount, @curr, @date, @isSynced);
                """;
            payCmd.Parameters.AddWithValue("@orderId", orderId);
            payCmd.Parameters.AddWithValue("@orderName", order.Name);
            payCmd.Parameters.AddWithValue("@sessId", (object?)order.SessionId ?? DBNull.Value);
            payCmd.Parameters.AddWithValue("@sessOdooId", (object?)order.SessionOdooId ?? DBNull.Value);
            payCmd.Parameters.AddWithValue("@sessName", order.SessionName);
            payCmd.Parameters.AddWithValue("@cashier", order.CashierName);
            payCmd.Parameters.AddWithValue("@methodId", (object?)p.PaymentMethodId ?? DBNull.Value);
            payCmd.Parameters.AddWithValue("@method", p.PaymentMethodName ?? "Cash");
            payCmd.Parameters.AddWithValue("@amount", (double)p.Amount);
            payCmd.Parameters.AddWithValue("@curr", p.CurrencyName ?? "MAD");
            payCmd.Parameters.AddWithValue("@date", p.PaymentDate.HasValue ? p.PaymentDate.Value.ToString("yyyy-MM-dd HH:mm:ss") : DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            payCmd.Parameters.AddWithValue("@isSynced", order.IsSynced ? 1 : 0);
            await payCmd.ExecuteNonQueryAsync();
        }

        if (isPaidOrder && (order.SessionOdooId.HasValue || order.SessionId.HasValue))
        {
            int sId = order.SessionOdooId ?? order.SessionId!.Value;
            await using var updSessCmd = connection.CreateCommand();
            updSessCmd.Transaction = transaction;
            updSessCmd.CommandText = """
                UPDATE PosSessions
                SET OrdersCount = OrdersCount + 1,
                    TotalPaymentsAmount = TotalPaymentsAmount + @amt,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE OdooId = @sId OR Id = @sId;
                """;
            updSessCmd.Parameters.AddWithValue("@amt", (double)order.AmountTotal);
            updSessCmd.Parameters.AddWithValue("@sId", sId);
            await updSessCmd.ExecuteNonQueryAsync();
        }

        if (shouldEnqueue)
        {
            var syncLines = lines.Select(l => new PosOrderLineSyncPayload(
                l.ProductId,
                l.ProductName,
                l.Qty,
                l.PriceUnit,
                l.Discount,
                l.Taxes ?? "15%",
                15.0m,
                l.PriceSubtotal,
                l.PriceSubtotalIncl,
                null
            )).ToList();

            var syncPayments = payments.Select(p => new PosPaymentSyncPayload(
                p.PaymentMethodId,
                p.PaymentMethodName ?? "Cash",
                p.Amount,
                p.PaymentDate ?? DateTime.Now
            )).ToList();

            var orderPayload = new CreateOrderSyncPayload(
                order.Uuid,
                orderId,
                configOdooId,
                order.SessionOdooId,
                order.SessionId,
                order.Name,
                order.PosReference,
                order.TrackingNumber,
                order.DateOrder ?? DateTime.Now,
                order.CashierId,
                order.CashierName,
                partnerId,
                order.CustomerName ?? "",
                isToInvoice,
                order.AmountTotal,
                order.AmountTax,
                order.AmountTotal,
                order.Note ?? "",
                syncLines,
                syncPayments
            );

            await EnqueueSyncItemInternalAsync(
                connection,
                transaction,
                "CREATE_ORDER",
                order.Uuid,
                orderId,
                configOdooId,
                order.SessionOdooId,
                JsonSerializer.Serialize(orderPayload)
            );
        }

        await transaction.CommitAsync();
        return orderId;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    // =========================================================================
    // 14. SEQUENTIAL OFFLINE SYNC QUEUE REPOSITORY METHODS
    // =========================================================================
    private static async Task EnqueueSyncItemInternalAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string operationType,
        string entityUuid,
        long? localEntityId,
        int? posConfigOdooId,
        int? sessionOdooId,
        string payloadJson)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO PendingSyncQueue (OperationType, EntityUuid, LocalEntityId, PosConfigOdooId, SessionOdooId, PayloadJson, Status, RetryCount, CreatedAt)
            VALUES (@op, @uuid, @localId, @cfgId, @sessId, @payload, 'Pending', 0, @now);
            """;
        cmd.Parameters.AddWithValue("@op", operationType);
        cmd.Parameters.AddWithValue("@uuid", entityUuid);
        cmd.Parameters.AddWithValue("@localId", (object?)localEntityId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@cfgId", (object?)posConfigOdooId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@sessId", (object?)sessionOdooId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@payload", payloadJson);
        cmd.Parameters.AddWithValue("@now", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<PendingSyncItemRecord>> GetPendingSyncQueueAsync()
    {
        var items = new List<PendingSyncItemRecord>();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OperationType, EntityUuid, LocalEntityId, PosConfigOdooId, SessionOdooId,
                   PayloadJson, Status, RetryCount, LastError, CreatedAt
            FROM PendingSyncQueue
            WHERE Status != 'Completed'
            ORDER BY Id ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            items.Add(new PendingSyncItemRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.GetString(6),
                reader.IsDBNull(7) ? "Pending" : reader.GetString(7),
                reader.IsDBNull(8) ? 0 : reader.GetInt32(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? "" : reader.GetString(10)
            ));
        }

        return items;
    }

    public async Task<int> GetPendingSyncCountAsync()
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM PendingSyncQueue WHERE Status != 'Completed';";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }

    public async Task MarkSyncQueueItemCompletedAsync(long queueId)
    {
        await _writeLock.WaitAsync();
        try
        {
            await using var connection = await OpenFastConnectionAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM PendingSyncQueue WHERE Id = @id;";
            cmd.Parameters.AddWithValue("@id", queueId);
            await cmd.ExecuteNonQueryAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task MarkSyncQueueItemFailedAsync(long queueId, string errorMessage)
    {
        await _writeLock.WaitAsync();
        try
        {
            await using var connection = await OpenFastConnectionAsync();
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                UPDATE PendingSyncQueue
                SET Status = 'Failed',
                    RetryCount = RetryCount + 1,
                    LastError = @err
                WHERE Id = @id;
                """;
            cmd.Parameters.AddWithValue("@err", errorMessage);
            cmd.Parameters.AddWithValue("@id", queueId);
            await cmd.ExecuteNonQueryAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<int?> GetOdooSessionIdForLocalSessionAsync(long localSessionId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT OdooId FROM PosSessions WHERE Id = @id AND OdooId IS NOT NULL LIMIT 1;";
        cmd.Parameters.AddWithValue("@id", localSessionId);
        var res = await cmd.ExecuteScalarAsync();
        return res is null or DBNull ? null : Convert.ToInt32(res);
    }

    public async Task<long?> GetLocalSessionIdByOdooSessionIdAsync(int odooSessionId)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id FROM PosSessions WHERE OdooId = @odooId LIMIT 1;";
        cmd.Parameters.AddWithValue("@odooId", odooSessionId);
        var res = await cmd.ExecuteScalarAsync();
        return res is null or DBNull ? null : Convert.ToInt64(res);
    }

    public async Task BindLocalSessionToOdooSessionAsync(
        long localSessionId,
        int configOdooId,
        int odooSessionId,
        string? odooSessionName)
    {
        await _writeLock.WaitAsync();
        try
        {
        await using var connection = await OpenFastConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        // Release the Odoo session id from any other local row first so the
        // UNIQUE(OdooId) constraint cannot fail when re-binding ownership.
        await using (var clearCmd = connection.CreateCommand())
        {
            clearCmd.Transaction = transaction;
            clearCmd.CommandText = "UPDATE PosSessions SET OdooId = NULL WHERE OdooId = @odooId AND Id != @localId;";
            clearCmd.Parameters.AddWithValue("@odooId", odooSessionId);
            clearCmd.Parameters.AddWithValue("@localId", localSessionId);
            await clearCmd.ExecuteNonQueryAsync();
        }

        await using (var updSess = connection.CreateCommand())
        {
            updSess.Transaction = transaction;
            updSess.CommandText = """
                UPDATE PosSessions
                SET OdooId = @odooId,
                    Name = COALESCE(@name, Name),
                    IsSynced = 1,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @localId;
                """;
            updSess.Parameters.AddWithValue("@odooId", odooSessionId);
            updSess.Parameters.AddWithValue("@name", (object?)odooSessionName ?? DBNull.Value);
            updSess.Parameters.AddWithValue("@localId", localSessionId);
            await updSess.ExecuteNonQueryAsync();
        }

        await using (var updCfg = connection.CreateCommand())
        {
            updCfg.Transaction = transaction;
            updCfg.CommandText = """
                UPDATE PosConfigs
                SET CurrentSessionId = @odooId,
                    CurrentSessionName = COALESCE(@name, CurrentSessionName),
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE OdooId = @cfgId;
                """;
            updCfg.Parameters.AddWithValue("@odooId", odooSessionId);
            updCfg.Parameters.AddWithValue("@name", (object?)odooSessionName ?? DBNull.Value);
            updCfg.Parameters.AddWithValue("@cfgId", configOdooId);
            await updCfg.ExecuteNonQueryAsync();
        }

        await using (var updOrders = connection.CreateCommand())
        {
            updOrders.Transaction = transaction;
            updOrders.CommandText = """
                UPDATE PosOrders
                SET SessionOdooId = @odooId,
                    SessionName = COALESCE(@name, SessionName)
                WHERE SessionId = @localId;
                """;
            updOrders.Parameters.AddWithValue("@odooId", odooSessionId);
            updOrders.Parameters.AddWithValue("@name", (object?)odooSessionName ?? DBNull.Value);
            updOrders.Parameters.AddWithValue("@localId", localSessionId);
            await updOrders.ExecuteNonQueryAsync();
        }

        await using (var updPays = connection.CreateCommand())
        {
            updPays.Transaction = transaction;
            updPays.CommandText = """
                UPDATE PosPayments
                SET SessionOdooId = @odooId,
                    SessionName = COALESCE(@name, SessionName)
                WHERE SessionId = @localId;
                """;
            updPays.Parameters.AddWithValue("@odooId", odooSessionId);
            updPays.Parameters.AddWithValue("@name", (object?)odooSessionName ?? DBNull.Value);
            updPays.Parameters.AddWithValue("@localId", localSessionId);
            await updPays.ExecuteNonQueryAsync();
        }

        await using (var updQueue = connection.CreateCommand())
        {
            updQueue.Transaction = transaction;
            updQueue.CommandText = """
                UPDATE PendingSyncQueue
                SET SessionOdooId = @odooId
                WHERE Status != 'Completed'
                  AND (
                      (OperationType IN ('OPEN_SESSION', 'CLOSE_SESSION', 'CASH_IN_OUT') AND LocalEntityId = @localId)
                      OR (OperationType = 'CREATE_ORDER' AND LocalEntityId IN (
                          SELECT Id FROM PosOrders WHERE SessionId = @localId
                      ))
                  );
                """;
            updQueue.Parameters.AddWithValue("@odooId", odooSessionId);
            updQueue.Parameters.AddWithValue("@localId", localSessionId);
            await updQueue.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        _cachedPosConfigs = null;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task BindLocalOrderToOdooOrderAsync(
        long localOrderId,
        string orderUuid,
        int odooOrderId,
        string? odooOrderName = null)
    {
        await _writeLock.WaitAsync();
        try
        {
        lock (_cacheSync) _cachedAllOrders = null;
        await using var connection = await OpenFastConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

        await using (var updOrder = connection.CreateCommand())
        {
            updOrder.Transaction = transaction;
            updOrder.CommandText = """
                UPDATE PosOrders
                SET OdooId = @odooId,
                    Name = COALESCE(@odooName, Name),
                    IsSynced = 1,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = @localId OR Uuid = @uuid;
                """;
            updOrder.Parameters.AddWithValue("@odooId", odooOrderId);
            updOrder.Parameters.AddWithValue("@odooName", (object?)odooOrderName ?? DBNull.Value);
            updOrder.Parameters.AddWithValue("@localId", localOrderId);
            updOrder.Parameters.AddWithValue("@uuid", orderUuid);
            await updOrder.ExecuteNonQueryAsync();
        }

        await using (var updLines = connection.CreateCommand())
        {
            updLines.Transaction = transaction;
            updLines.CommandText = """
                UPDATE PosOrderLines
                SET OrderOdooId = @odooId
                WHERE OrderId = @localId;
                """;
            updLines.Parameters.AddWithValue("@odooId", odooOrderId);
            updLines.Parameters.AddWithValue("@localId", localOrderId);
            await updLines.ExecuteNonQueryAsync();
        }

        await using (var updPays = connection.CreateCommand())
        {
            updPays.Transaction = transaction;
            updPays.CommandText = """
                UPDATE PosPayments
                SET OrderOdooId = @odooId,
                    IsSynced = 1
                WHERE OrderId = @localId;
                """;
            updPays.Parameters.AddWithValue("@odooId", odooOrderId);
            updPays.Parameters.AddWithValue("@localId", localOrderId);
            await updPays.ExecuteNonQueryAsync();
        }

        await transaction.CommitAsync();
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
