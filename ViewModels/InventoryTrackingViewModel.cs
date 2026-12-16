using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace OdooPosLogin.ViewModels;

public partial class InventoryTrackingViewModel : ViewModelBase
{
    private readonly List<LocalProductStockRecord> _allLocalStocks = [];
    private readonly List<InventoryMoveHistoryRecord> _allMoves = [];

    public ObservableCollection<LocalProductStockRecord> LocalStocks { get; } = [];
    public ObservableCollection<InventoryMoveHistoryRecord> Moves { get; } = [];

    [ObservableProperty]
    private bool _isLocalStockTabSelected = true;

    [ObservableProperty]
    private string _localStockSearchText = string.Empty;

    [ObservableProperty]
    private string _movesSearchText = string.Empty;

    [ObservableProperty]
    private bool _isSyncingMoves;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _lastLocalUpdateText = "No stock counts yet";

    public Visibility LocalStockTabVisibility =>
        _isLocalStockTabSelected ? Visibility.Visible : Visibility.Collapsed;

    public Visibility MovesTabVisibility =>
        _isLocalStockTabSelected ? Visibility.Collapsed : Visibility.Visible;

    public string LocalStockCountText =>
        _allLocalStocks.Count == 1 ? "1 product tracked" : $"{_allLocalStocks.Count} products tracked";

    public string MovesCountText =>
        _allMoves.Count == 1 ? "1 stock move" : $"{_allMoves.Count} stock moves";

    public string SyncButtonText => _isSyncingMoves ? "Syncing..." : "↻ Sync from Odoo";

    partial void OnIsLocalStockTabSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(LocalStockTabVisibility));
        OnPropertyChanged(nameof(MovesTabVisibility));
    }

    partial void OnLocalStockSearchTextChanged(string value) => ApplyLocalStockFilter();

    partial void OnMovesSearchTextChanged(string value) => ApplyMovesFilter();

    partial void OnIsSyncingMovesChanged(bool value)
    {
        OnPropertyChanged(nameof(SyncButtonText));
    }

    [RelayCommand]
    private void ShowLocalStockTab() => IsLocalStockTabSelected = true;

    [RelayCommand]
    private void ShowMovesTab() => IsLocalStockTabSelected = false;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await ReloadAsync();
    }

    public async Task ReloadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            var stocks = await SqliteDatabaseService.Instance.LoadLocalProductStocksAsync();
            _allLocalStocks.Clear();
            _allLocalStocks.AddRange(stocks);
            ApplyLocalStockFilter();

            var moves = await SqliteDatabaseService.Instance.LoadInventoryMovesHistoryAsync();
            _allMoves.Clear();
            _allMoves.AddRange(moves);
            ApplyMovesFilter();

            OnPropertyChanged(nameof(LocalStockCountText));
            OnPropertyChanged(nameof(MovesCountText));

            var latest = stocks
                .Select(s => (DateTime?)s.UpdatedAt)
                .OrderByDescending(d => d)
                .FirstOrDefault();
            LastLocalUpdateText = latest.HasValue
                ? $"Last stock update: {latest.Value:yyyy-MM-dd HH:mm:ss}"
                : "No stock counts yet";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SyncMovesHistoryAsync()
    {
        if (IsSyncingMoves) return;
        IsSyncingMoves = true;
        StatusMessage = "Fetching stock moves from Odoo...";
        try
        {
            int count = await OdooSyncService.Instance.FetchAndSaveInventoryMovesHistoryAsync();
            await ReloadAsync();
            StatusMessage = $"Synced {count} stock move{(count == 1 ? "" : "s")} from Odoo.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Sync failed: {ex.Message}";
        }
        finally
        {
            IsSyncingMoves = false;
        }
    }

    private void ApplyLocalStockFilter()
    {
        string q = LocalStockSearchText.Trim();
        IEnumerable<LocalProductStockRecord> source = _allLocalStocks;
        if (!string.IsNullOrWhiteSpace(q))
        {
            source = source.Where(s =>
                s.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.PosConfigName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.CashierName.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        LocalStocks.Clear();
        foreach (var item in source) LocalStocks.Add(item);
    }

    private void ApplyMovesFilter()
    {
        string q = MovesSearchText.Trim();
        IEnumerable<InventoryMoveHistoryRecord> source = _allMoves;
        if (!string.IsNullOrWhiteSpace(q))
        {
            source = source.Where(m =>
                m.ProductName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Reference.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.FromLocation.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.ToLocation.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        Moves.Clear();
        foreach (var item in source) Moves.Add(item);
    }
}
