using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OdooPosLogin;

public static class InventoryExportService
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    // =========================================================================
    // 1. EXCEL EXPORT (.xlsx OpenXML — zero external packages)
    // =========================================================================
    public static void ExportLocalStockToExcel(string filePath, IReadOnlyList<LocalStockDayGroup> dayGroups)
    {
        int totalEntries = dayGroups.Sum(g => g.Items.Count);
        using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false);

        WriteZipEntry(archive, "[Content_Types].xml", BuildContentTypesXml());
        WriteZipEntry(archive, "_rels/.rels", BuildRootRelsXml());
        WriteZipEntry(archive, "xl/workbook.xml", BuildWorkbookXml());
        WriteZipEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelsXml());
        WriteZipEntry(archive, "xl/styles.xml", BuildStylesXml());
        WriteZipEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheetXml(dayGroups, totalEntries));
    }

    private static void WriteZipEntry(ZipArchive archive, string entryPath, string content)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var stream = entry.Open();
        byte[] bytes = Utf8NoBom.GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string EscapeXml(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (char ch in value)
        {
            if (ch < 0x20 && ch != '\t' && ch != '\r' && ch != '\n')
                continue;

            switch (ch)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&apos;"); break;
                default: sb.Append(ch); break;
            }
        }
        return sb.ToString();
    }

    private static string InlineCell(string cellRef, string text, int styleIndex) =>
        $"<c r=\"{cellRef}\" t=\"inlineStr\" s=\"{styleIndex}\"><is><t xml:space=\"preserve\">{EscapeXml(text)}</t></is></c>";

    private static string NumberCell(string cellRef, decimal value, int styleIndex) =>
        $"<c r=\"{cellRef}\" s=\"{styleIndex}\"><v>{value.ToString("0.##", CultureInfo.InvariantCulture)}</v></c>";

    private static string BuildContentTypesXml() =>
        """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
        </Types>
        """;

    private static string BuildRootRelsXml() =>
        """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>
        """;

    private static string BuildWorkbookXml() =>
        """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                  xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
          <sheets>
            <sheet name="Local Stock Levels" sheetId="1" r:id="rId1"/>
          </sheets>
        </workbook>
        """;

    private static string BuildWorkbookRelsXml() =>
        """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;

    private static string BuildStylesXml() =>
        """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <fonts count="6">
            <font><sz val="11"/><name val="Calibri"/><color rgb="FF0F172A"/></font>
            <font><b/><sz val="14"/><name val="Calibri"/><color rgb="FF6C4663"/></font>
            <font><b/><sz val="11"/><name val="Calibri"/><color rgb="FFFFFFFF"/></font>
            <font><b/><sz val="11"/><name val="Calibri"/><color rgb="FF6C4663"/></font>
            <font><b/><sz val="10"/><name val="Calibri"/><color rgb="FF065F46"/></font>
            <font><b/><sz val="10"/><name val="Calibri"/><color rgb="FFB45309"/></font>
          </fonts>
          <fills count="6">
            <fill><patternFill patternType="none"/></fill>
            <fill><patternFill patternType="gray125"/></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF6C4663"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFF5EEF3"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFECFDF5"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFFEF3C7"/></patternFill></fill>
          </fills>
          <borders count="2">
            <border><left/><right/><top/><bottom/><diagonal/></border>
            <border>
              <left style="thin"><color rgb="FFE2E8F0"/></left>
              <right style="thin"><color rgb="FFE2E8F0"/></right>
              <top style="thin"><color rgb="FFE2E8F0"/></top>
              <bottom style="thin"><color rgb="FFE2E8F0"/></bottom>
              <diagonal/>
            </border>
          </borders>
          <cellStyleXfs count="1">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0"/>
          </cellStyleXfs>
          <cellXfs count="8">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" applyFont="1" applyBorder="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="1" fillId="0" borderId="0" applyFont="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="2" fillId="2" borderId="1" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="3" fillId="3" borderId="1" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" applyFont="1" applyBorder="1" applyAlignment="1"><alignment horizontal="right" vertical="center"/></xf>
            <xf numFmtId="0" fontId="4" fillId="4" borderId="1" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
            <xf numFmtId="0" fontId="5" fillId="5" borderId="1" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center"/></xf>
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0" applyFont="1" applyAlignment="1"><alignment vertical="center"/></xf>
          </cellXfs>
        </styleSheet>
        """;

    private static string BuildWorksheetXml(IReadOnlyList<LocalStockDayGroup> dayGroups, int totalEntries)
    {
        var rows = new StringBuilder();
        var merges = new List<string>();
        int r = 1;

        rows.AppendLine($"<row r=\"{r}\" ht=\"26\" customHeight=\"1\">{InlineCell($"A{r}", "Inventory Tracking — Local Stock Levels", 1)}</row>");
        merges.Add($"A{r}:G{r}");
        r++;

        string subtitle = $"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}   |   Days: {dayGroups.Count}   |   Total Entries: {totalEntries}";
        rows.AppendLine($"<row r=\"{r}\" ht=\"18\" customHeight=\"1\">{InlineCell($"A{r}", subtitle, 7)}</row>");
        merges.Add($"A{r}:G{r}");
        r += 2; // blank row 3

        rows.AppendLine($"<row r=\"{r}\" ht=\"24\" customHeight=\"1\">" +
                        InlineCell($"A{r}", "Product", 2) +
                        InlineCell($"B{r}", "Remaining", 2) +
                        InlineCell($"C{r}", "Unit", 2) +
                        InlineCell($"D{r}", "Shop", 2) +
                        InlineCell($"E{r}", "Cashier", 2) +
                        InlineCell($"F{r}", "Updated At", 2) +
                        InlineCell($"G{r}", "Status", 2) +
                        "</row>");
        r++;

        foreach (var group in dayGroups)
        {
            string dayBanner = $"{group.DayTitle} ({group.CountDisplay})";
            rows.AppendLine($"<row r=\"{r}\" ht=\"22\" customHeight=\"1\">" +
                            InlineCell($"A{r}", dayBanner, 3) +
                            InlineCell($"B{r}", "", 3) +
                            InlineCell($"C{r}", "", 3) +
                            InlineCell($"D{r}", "", 3) +
                            InlineCell($"E{r}", "", 3) +
                            InlineCell($"F{r}", "", 3) +
                            InlineCell($"G{r}", "", 3) +
                            "</row>");
            merges.Add($"A{r}:G{r}");
            r++;

            foreach (var item in group.Items)
            {
                int statusStyle = item.IsSynced ? 5 : 6;
                rows.AppendLine($"<row r=\"{r}\" ht=\"20\" customHeight=\"1\">" +
                                InlineCell($"A{r}", item.ProductName, 0) +
                                NumberCell($"B{r}", item.CurrentStock, 4) +
                                InlineCell($"C{r}", item.UomName, 0) +
                                InlineCell($"D{r}", item.PosConfigName, 0) +
                                InlineCell($"E{r}", item.CashierName, 0) +
                                InlineCell($"F{r}", item.UpdatedAtDisplay, 0) +
                                InlineCell($"G{r}", item.SyncStatusText, statusStyle) +
                                "</row>");
                r++;
            }
        }

        var mergeXml = new StringBuilder();
        if (merges.Count > 0)
        {
            mergeXml.AppendLine($"<mergeCells count=\"{merges.Count}\">");
            foreach (string m in merges)
                mergeXml.AppendLine($"  <mergeCell ref=\"{m}\"/>");
            mergeXml.AppendLine("</mergeCells>");
        }

        return $"""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <cols>
                <col min="1" max="1" width="34" customWidth="1"/>
                <col min="2" max="2" width="13" customWidth="1"/>
                <col min="3" max="3" width="12" customWidth="1"/>
                <col min="4" max="4" width="18" customWidth="1"/>
                <col min="5" max="5" width="18" customWidth="1"/>
                <col min="6" max="6" width="22" customWidth="1"/>
                <col min="7" max="7" width="12" customWidth="1"/>
              </cols>
              <sheetData>
            {rows}
              </sheetData>
            {mergeXml}
            </worksheet>
            """;
    }

    // =========================================================================
    // 2. PDF EXPORT (.pdf 1.4 — WPF rendered for perfect Arabic shaping)
    // =========================================================================
    private const double PageDipWidth = 794.0;   // A4 @ 96 DPI
    private const double PageDipHeight = 1123.0; // A4 @ 96 DPI
    private const double RenderScale = 1.8;      // Crisp ~173 DPI output
    private const double PageMarginH = 36.0;
    private const double PageMarginV = 34.0;

    public static void ExportLocalStockToPdf(string filePath, IReadOnlyList<LocalStockDayGroup> dayGroups)
    {
        var pageJpegs = RunOnStaThread(() => RenderAllPdfPages(dayGroups));
        WritePdfFile(filePath, pageJpegs);
    }

    private static List<(byte[] JpegBytes, int Width, int Height)> RenderAllPdfPages(IReadOnlyList<LocalStockDayGroup> dayGroups)
    {
        var pages = new List<StackPanel>();
        double contentWidth = PageDipWidth - (PageMarginH * 2);
        double usableHeight = PageDipHeight - (PageMarginV * 2) - 82.0; // reserve header + footer
        string generatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        int totalEntries = dayGroups.Sum(g => g.Items.Count);

        StackPanel StartNewPage()
        {
            var stack = new StackPanel { Width = contentWidth };
            pages.Add(stack);
            return stack;
        }

        double MeasureHeight(UIElement el)
        {
            el.Measure(new Size(contentWidth, double.PositiveInfinity));
            return el.DesiredSize.Height;
        }

        var currentStack = StartNewPage();
        double usedHeight = 0;

        foreach (var group in dayGroups)
        {
            var dayHeader = BuildDayBanner(group.DayTitle, group.CountDisplay, isContinuation: false);
            var colHeader = BuildColumnHeaderRow();
            double headerPairHeight = MeasureHeight(dayHeader) + MeasureHeight(colHeader);

            double firstRowHeight = group.Items.Count > 0 ? MeasureHeight(BuildDataRow(group.Items[0])) : 0;
            if (usedHeight > 0 && usedHeight + headerPairHeight + firstRowHeight > usableHeight)
            {
                currentStack = StartNewPage();
                usedHeight = 0;
            }

            currentStack.Children.Add(dayHeader);
            currentStack.Children.Add(colHeader);
            usedHeight += headerPairHeight;

            foreach (var item in group.Items)
            {
                var row = BuildDataRow(item);
                double rowH = MeasureHeight(row);

                if (usedHeight + rowH > usableHeight)
                {
                    currentStack = StartNewPage();
                    usedHeight = 0;

                    var contBanner = BuildDayBanner(group.DayTitle, group.CountDisplay, isContinuation: true);
                    var contColHeader = BuildColumnHeaderRow();
                    currentStack.Children.Add(contBanner);
                    currentStack.Children.Add(contColHeader);
                    usedHeight += MeasureHeight(contBanner) + MeasureHeight(contColHeader);
                }

                currentStack.Children.Add(row);
                usedHeight += rowH;
            }

            var spacer = new Border { Height = 10 };
            currentStack.Children.Add(spacer);
            usedHeight += 10;
        }

        var result = new List<(byte[] JpegBytes, int Width, int Height)>(pages.Count);
        int totalPages = pages.Count;
        int pxW = (int)Math.Round(PageDipWidth * RenderScale);
        int pxH = (int)Math.Round(PageDipHeight * RenderScale);
        double dpi = 96.0 * RenderScale;

        for (int i = 0; i < totalPages; i++)
        {
            var pageRoot = new Border
            {
                Width = PageDipWidth,
                Height = PageDipHeight,
                Background = Brushes.White,
                Padding = new Thickness(PageMarginH, PageMarginV, PageMarginH, PageMarginV)
            };

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Page Header
            var headerPanel = new Border
            {
                BorderBrush = BrushCache.Get("#6C4663"),
                BorderThickness = new Thickness(0, 0, 0, 2),
                Padding = new Thickness(0, 0, 0, 8),
                Margin = new Thickness(0, 0, 0, 12),
                Child = new Grid
                {
                    Children =
                    {
                        new StackPanel
                        {
                            HorizontalAlignment = HorizontalAlignment.Left,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = "Inventory Tracking — Local Stock Levels",
                                    FontFamily = PosFontUtils.ArabicFont,
                                    FontSize = i == 0 ? 17 : 13,
                                    FontWeight = FontWeights.Bold,
                                    Foreground = BrushCache.Get("#6C4663")
                                },
                                new TextBlock
                                {
                                    Text = $"{dayGroups.Count} day(s)  •  {totalEntries} total entries",
                                    FontFamily = PosFontUtils.ArabicFont,
                                    FontSize = 10.5,
                                    Foreground = BrushCache.Get("#475569"),
                                    Margin = new Thickness(0, 2, 0, 0)
                                }
                            }
                        },
                        new TextBlock
                        {
                            Text = $"Generated: {generatedAt}",
                            FontFamily = PosFontUtils.ArabicFont,
                            FontSize = 10,
                            Foreground = BrushCache.Get("#64748B"),
                            HorizontalAlignment = HorizontalAlignment.Right,
                            VerticalAlignment = VerticalAlignment.Bottom
                        }
                    }
                }
            };
            Grid.SetRow(headerPanel, 0);
            layout.Children.Add(headerPanel);

            // Body
            Grid.SetRow(pages[i], 1);
            layout.Children.Add(pages[i]);

            // Footer
            var footer = new Border
            {
                BorderBrush = BrushCache.Get("#E2E8F0"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 6, 0, 0),
                Margin = new Thickness(0, 8, 0, 0),
                Child = new Grid
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "Odoo 20 Point of Sale  •  Local Stock Levels Report",
                            FontFamily = PosFontUtils.ArabicFont,
                            FontSize = 9.5,
                            Foreground = BrushCache.Get("#94A3B8"),
                            HorizontalAlignment = HorizontalAlignment.Left
                        },
                        new TextBlock
                        {
                            Text = $"Page {i + 1} of {totalPages}",
                            FontFamily = PosFontUtils.ArabicFont,
                            FontSize = 9.5,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = BrushCache.Get("#475569"),
                            HorizontalAlignment = HorizontalAlignment.Right
                        }
                    }
                }
            };
            Grid.SetRow(footer, 2);
            layout.Children.Add(footer);

            pageRoot.Child = layout;
            pageRoot.Measure(new Size(PageDipWidth, PageDipHeight));
            pageRoot.Arrange(new Rect(0, 0, PageDipWidth, PageDipHeight));
            pageRoot.UpdateLayout();

            var rtb = new RenderTargetBitmap(pxW, pxH, dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(pageRoot);

            var encoder = new JpegBitmapEncoder { QualityLevel = 88 };
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            result.Add((ms.ToArray(), pxW, pxH));
        }

        return result;
    }

    private static Grid BuildColumnsGrid()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) }); // Product
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });                        // Remaining
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Shop
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) }); // Cashier
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });                        // Time
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });                        // Status
        return g;
    }

    private static Border BuildDayBanner(string dayTitle, string countDisplay, bool isContinuation) => new()
    {
        Background = BrushCache.Get("#F5EEF3"),
        BorderBrush = BrushCache.Get("#DFC9D9"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5, 5, 0, 0),
        Padding = new Thickness(10, 6, 10, 6),
        Child = new Grid
        {
            Children =
            {
                new TextBlock
                {
                    Text = isContinuation ? $"{dayTitle} (continued)" : dayTitle,
                    FontFamily = PosFontUtils.ArabicFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = BrushCache.Get("#6C4663"),
                    HorizontalAlignment = HorizontalAlignment.Left
                },
                new TextBlock
                {
                    Text = countDisplay,
                    FontFamily = PosFontUtils.ArabicFont,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = BrushCache.Get("#6C4663"),
                    HorizontalAlignment = HorizontalAlignment.Right
                }
            }
        }
    };

    private static Border BuildColumnHeaderRow()
    {
        var g = BuildColumnsGrid();
        void AddHdr(int col, string text, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontFamily = PosFontUtils.ArabicFont,
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushCache.Get("#475569"),
                HorizontalAlignment = align,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0)
            };
            Grid.SetColumn(tb, col);
            g.Children.Add(tb);
        }

        AddHdr(0, "PRODUCT");
        AddHdr(1, "REMAINING", HorizontalAlignment.Right);
        AddHdr(2, "SHOP");
        AddHdr(3, "CASHIER");
        AddHdr(4, "TIME");
        AddHdr(5, "STATUS", HorizontalAlignment.Center);

        return new Border
        {
            Background = BrushCache.Get("#F8FAFC"),
            BorderBrush = BrushCache.Get("#E2E8F0"),
            BorderThickness = new Thickness(1, 0, 1, 1),
            Padding = new Thickness(4, 5, 4, 5),
            Child = g
        };
    }

    private static Border BuildDataRow(LocalProductStockRecord item)
    {
        var g = BuildColumnsGrid();

        var prod = new TextBlock
        {
            Text = item.ProductName,
            FontFamily = PosFontUtils.ArabicFont,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = BrushCache.Get("#0F172A"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(prod, 0);
        g.Children.Add(prod);

        var qty = new TextBlock
        {
            Text = item.StockDisplay,
            FontFamily = PosFontUtils.ArabicFont,
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = BrushCache.Get("#0D7A80"),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(qty, 1);
        g.Children.Add(qty);

        var shop = new TextBlock
        {
            Text = item.PosConfigName,
            FontFamily = PosFontUtils.ArabicFont,
            FontSize = 10,
            Foreground = BrushCache.Get("#475569"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(shop, 2);
        g.Children.Add(shop);

        var cashier = new TextBlock
        {
            Text = item.CashierName,
            FontFamily = PosFontUtils.ArabicFont,
            FontSize = 10,
            Foreground = BrushCache.Get("#475569"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(cashier, 3);
        g.Children.Add(cashier);

        var time = new TextBlock
        {
            Text = item.UpdatedTimeDisplay,
            FontFamily = PosFontUtils.ArabicFont,
            FontSize = 10,
            Foreground = BrushCache.Get("#475569"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(time, 4);
        g.Children.Add(time);

        var statusBadge = new Border
        {
            Background = BrushCache.Get(item.IsSynced ? "#ECFDF5" : "#FEF3C7"),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = item.SyncStatusText,
                FontFamily = PosFontUtils.ArabicFont,
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = BrushCache.Get(item.IsSynced ? "#065F46" : "#B45309")
            }
        };
        Grid.SetColumn(statusBadge, 5);
        g.Children.Add(statusBadge);

        return new Border
        {
            Background = Brushes.White,
            BorderBrush = BrushCache.Get("#E2E8F0"),
            BorderThickness = new Thickness(1, 0, 1, 1),
            Padding = new Thickness(4, 5, 4, 5),
            Child = g
        };
    }

    private static void WritePdfFile(string filePath, List<(byte[] JpegBytes, int Width, int Height)> pages)
    {
        using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);

        void WriteAscii(string s)
        {
            byte[] b = Encoding.ASCII.GetBytes(s);
            fs.Write(b, 0, b.Length);
        }

        // PDF 1.4 header with binary comment
        WriteAscii("%PDF-1.4\n");
        fs.Write([0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A], 0, 6);

        int pageCount = pages.Count;
        int totalObjects = 2 + (pageCount * 3);
        var offsets = new long[totalObjects + 1];

        var kids = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{3 + (i * 3)} 0 R"));

        offsets[1] = fs.Position;
        WriteAscii("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        offsets[2] = fs.Position;
        WriteAscii($"2 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {pageCount} >>\nendobj\n");

        for (int i = 0; i < pageCount; i++)
        {
            int pageObjId = 3 + (i * 3);
            int contentObjId = pageObjId + 1;
            int imageObjId = pageObjId + 2;
            var (jpeg, w, h) = pages[i];

            string contentStream = $"q\n595.28 0 0 841.89 0 0 cm\n/Im{i} Do\nQ\n";
            byte[] contentBytes = Encoding.ASCII.GetBytes(contentStream);

            offsets[pageObjId] = fs.Position;
            WriteAscii(
                $"{pageObjId} 0 obj\n" +
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.28 841.89] " +
                $"/Resources << /XObject << /Im{i} {imageObjId} 0 R >> >> " +
                $"/Contents {contentObjId} 0 R >>\nendobj\n");

            offsets[contentObjId] = fs.Position;
            WriteAscii($"{contentObjId} 0 obj\n<< /Length {contentBytes.Length} >>\nstream\n");
            fs.Write(contentBytes, 0, contentBytes.Length);
            WriteAscii("endstream\nendobj\n");

            offsets[imageObjId] = fs.Position;
            WriteAscii(
                $"{imageObjId} 0 obj\n" +
                $"<< /Type /XObject /Subtype /Image /Width {w} /Height {h} " +
                $"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>\nstream\n");
            fs.Write(jpeg, 0, jpeg.Length);
            WriteAscii("\nendstream\nendobj\n");
        }

        long xrefOffset = fs.Position;
        WriteAscii($"xref\n0 {totalObjects + 1}\n");
        WriteAscii("0000000000 65535 f \n");
        for (int objId = 1; objId <= totalObjects; objId++)
        {
            WriteAscii($"{offsets[objId]:D10} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
    }

    private static T RunOnStaThread<T>(Func<T> func)
    {
        var uiDispatcher = Application.Current?.Dispatcher;
        if (uiDispatcher != null && uiDispatcher.CheckAccess())
            return func();

        if (uiDispatcher != null)
            return uiDispatcher.Invoke(func);

        T? output = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { output = func(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null) throw error;
        return output!;
    }
}
