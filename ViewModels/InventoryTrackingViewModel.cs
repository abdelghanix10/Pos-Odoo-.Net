using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace OdooPosLogin.ViewModels;

public partial class InventoryTrackingViewModel : ViewModelBase
{
    private readonly List<LocalProductStockRecord> _allLocalStocks = [];

    public ObservableCollection<LocalStockDayGroup> DayGroups { get; } = [];

    [ObservableProperty]
    private string _localStockSearchText = string.Empty;

    [ObservableProperty]
    private int _filteredEntriesCount;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _lastLocalUpdateText = "No stock counts yet";

    public string LocalStockCountText =>
        _filteredEntriesCount == 1 ? "1 entry" : $"{_filteredEntriesCount} entries";

    public bool HasNoLocalStocks => DayGroups.Count == 0;
    public bool HasLocalStocks => DayGroups.Count > 0;

    partial void OnLocalStockSearchTextChanged(string value) => ApplyLocalStockFilter();

    partial void OnFilteredEntriesCountChanged(int value)
    {
        OnPropertyChanged(nameof(LocalStockCountText));
    }

    [RelayCommand]
    private void ToggleDayGroup(LocalStockDayGroup? group)
    {
        if (group != null)
            group.IsExpanded = !group.IsExpanded;
    }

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
            StatusMessage = $"Failed to load stock levels: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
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
                s.CashierName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                s.UpdatedAtDisplay.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = source
            .OrderByDescending(s => s.UpdatedAt)
            .ThenByDescending(s => s.Id)
            .ToList();

        DayGroups.Clear();
        foreach (var grp in filtered.GroupBy(s => s.UpdatedAt.Date).OrderByDescending(g => g.Key))
        {
            var dayGroup = new LocalStockDayGroup
            {
                Date = grp.Key,
                DayTitle = FormatDayTitle(grp.Key),
                IsExpanded = true
            };
            foreach (var item in grp)
                dayGroup.Items.Add(item);

            DayGroups.Add(dayGroup);
        }

        FilteredEntriesCount = filtered.Count;
        OnPropertyChanged(nameof(HasNoLocalStocks));
        OnPropertyChanged(nameof(HasLocalStocks));
    }

    private static string FormatDayTitle(DateTime date)
    {
        DateTime d = date.Date;
        if (d == DateTime.Today)
            return $"Today — {d.ToString("dddd, MMM d, yyyy", CultureInfo.InvariantCulture)}";
        if (d == DateTime.Today.AddDays(-1))
            return $"Yesterday — {d.ToString("dddd, MMM d, yyyy", CultureInfo.InvariantCulture)}";
        return d.ToString("dddd, MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (DayGroups.Count == 0)
        {
            StatusMessage = "No stock entries to export.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export Local Stock Levels to Excel",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = $"LocalStockLevels_{DateTime.Now:yyyy-MM-dd}.xlsx",
            DefaultExt = ".xlsx"
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            var snapshot = DayGroups.ToList();
            StatusMessage = "Exporting Excel file...";
            await Task.Run(() => InventoryExportService.ExportLocalStockToExcel(dialog.FileName, snapshot));
            StatusMessage = $"Exported Excel: {System.IO.Path.GetFileName(dialog.FileName)}";

            if (MessageBox.Show(
                    $"Excel file saved successfully:\n{dialog.FileName}\n\nOpen it now?",
                    "Export Complete", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Excel export failed: {ex.Message}";
            MessageBox.Show($"Failed to export Excel file:\n\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (DayGroups.Count == 0)
        {
            StatusMessage = "No stock entries to export.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export Local Stock Levels to PDF",
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"LocalStockLevels_{DateTime.Now:yyyy-MM-dd}.pdf",
            DefaultExt = ".pdf"
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            var snapshot = DayGroups.ToList();
            StatusMessage = "Generating PDF report...";
            await Task.Run(() => InventoryExportService.ExportLocalStockToPdf(dialog.FileName, snapshot));
            StatusMessage = $"Exported PDF: {System.IO.Path.GetFileName(dialog.FileName)}";

            if (MessageBox.Show(
                    $"PDF file saved successfully:\n{dialog.FileName}\n\nOpen it now?",
                    "Export Complete", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"PDF export failed: {ex.Message}";
            MessageBox.Show($"Failed to export PDF file:\n\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
