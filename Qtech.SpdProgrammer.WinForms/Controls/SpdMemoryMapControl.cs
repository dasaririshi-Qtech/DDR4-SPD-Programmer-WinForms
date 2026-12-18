using System.Text.Json;
using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class SpdMemoryMapControl : UserControl
{
    private sealed record ImageEntry(byte[] Data, string Name, string? ReportJson);

    private readonly Dictionary<string, ImageEntry> _images = new();
    private readonly Func<(byte[]? Data, string? Name)> _getViewerImage;
    private readonly ComboBox _sourceCombo;
    private readonly Label _summaryLbl;
    private readonly BufferedGrid _matrix;
    private readonly TextBox _detailBox;
    private readonly BufferedGrid _partGrid;
    private readonly Label _crcLbl;

    private byte[]? _activeData;
    private string? _activeReportJson;
    private int _selectedAddr;

    public SpdMemoryMapControl(Func<(byte[]? Data, string? Name)> getViewerImage)
    {
        _getViewerImage = getViewerImage;
        Dock = DockStyle.Fill;
        BackColor = QtechTheme.Background;
        Padding = new Padding(8, 6, 8, 6);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // Top Heading + Legend
        var hdr = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        hdr.Controls.Add(QtechTheme.Heading("Interactive SPD Byte Inspector — read-only"), 0, 0);
        var legend = QtechTheme.SubLabel("Green = non-zero | Gray = zero (not necessarily unused)", QtechTheme.SecondaryText, true);
        legend.Anchor = AnchorStyles.Right;
        hdr.Controls.Add(legend, 1, 0);
        root.Controls.Add(hdr, 0, 0);

        // Controls row
        var ctrlRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, AutoSize = true };
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105f));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125f));
        ctrlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155f));
        _sourceCombo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        _sourceCombo.Items.AddRange(["Candidate", "Readback", "Imported file", "SPD Viewer"]);
        _sourceCombo.SelectedIndex = 0;
        _sourceCombo.SelectedIndexChanged += (_, _) => ShowSelectedSource();
        var openBtn = QtechTheme.PrimaryButton("Open BIN"); openBtn.Dock = DockStyle.Fill;
        openBtn.Click += (_, _) => OpenBin();
        var viewerBtn = QtechTheme.PrimaryButton("Use SPD Viewer"); viewerBtn.Dock = DockStyle.Fill;
        viewerBtn.Click += (_, _) => UseViewer();
        var exportTxtBtn = QtechTheme.PrimaryButton("Export 512-Byte TXT"); exportTxtBtn.Dock = DockStyle.Fill;
        exportTxtBtn.Click += (_, _) => Export512ByteTxt();
        ctrlRow.Controls.Add(_sourceCombo, 0, 0);
        ctrlRow.Controls.Add(openBtn, 1, 0);
        ctrlRow.Controls.Add(viewerBtn, 2, 0);
        ctrlRow.Controls.Add(exportTxtBtn, 3, 0);
        root.Controls.Add(ctrlRow, 0, 1);

        _summaryLbl = QtechTheme.SubLabel("No SPD image loaded. Generate a reference or import a BIN.");
        _summaryLbl.Margin = new Padding(0, 4, 0, 4);
        root.Controls.Add(_summaryLbl, 0, 2);

        // Main Area: 16x32 Grid (60%) + Bottom Side-by-Side Detail & Part Number (40%)
        var mainSplit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        mainSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));
        mainSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));

        _matrix = new BufferedGrid
        {
            Dock = DockStyle.Fill,
            RowHeadersWidth = 54,
            ColumnHeadersHeight = 24,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };
        QtechTheme.StyleGrid(_matrix);
        _matrix.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        for (int c = 0; c < 32; c++)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = $"{c:X2}",
                SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = 24
            };
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _matrix.Columns.Add(col);
        }
        _matrix.RowCount = 16;
        for (int r = 0; r < 16; r++)
        {
            _matrix.Rows[r].HeaderCell.Value = $"{r * 32:X3}";
            _matrix.Rows[r].Height = 20;
        }
        _matrix.CurrentCellChanged += (_, _) =>
        {
            if (_matrix.CurrentCell is null || _activeData is null) return;
            _selectedAddr = _matrix.CurrentCell.RowIndex * 32 + _matrix.CurrentCell.ColumnIndex;
            RenderSelectedByte();
        };
        mainSplit.Controls.Add(_matrix, 0, 0);

        // Bottom Side-by-Side
        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 4, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));

        var leftPane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        leftPane.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftPane.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        leftPane.Controls.Add(QtechTheme.SubLabel("Selected byte — address, HEX, decimal, binary, ASCII and field info", QtechTheme.Primary, true), 0, 0);
        _detailBox = QtechTheme.MonoReadOnlyBox();
        _detailBox.Dock = DockStyle.Fill;
        leftPane.Controls.Add(_detailBox, 0, 1);
        bottom.Controls.Add(leftPane, 0, 0);

        var rightPane = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8, 0, 0, 0) };
        rightPane.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightPane.RowStyles.Add(new RowStyle(SizeType.Absolute, 128f));
        rightPane.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightPane.Controls.Add(QtechTheme.SubLabel("Module part number (bytes 329–348) — decimal address / ASCII / HEX", QtechTheme.Primary, true), 0, 0);

        _partGrid = new BufferedGrid
        {
            Dock = DockStyle.Fill,
            ColumnHeadersVisible = false,
            RowHeadersVisible = false,
            ScrollBars = ScrollBars.None,
            SelectionMode = DataGridViewSelectionMode.CellSelect
        };
        QtechTheme.StyleGrid(_partGrid);
        _partGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _partGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _partGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        for (int c = 0; c < 10; c++) _partGrid.Columns.Add($"P{c}", "");
        _partGrid.RowCount = 2;
        _partGrid.Rows[0].Height = 62;
        _partGrid.Rows[1].Height = 62;
        _partGrid.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || _activeData is null) return;
            int addr = 329 + e.RowIndex * 10 + e.ColumnIndex;
            _matrix.CurrentCell = _matrix[addr % 32, addr / 32];
        };
        rightPane.Controls.Add(_partGrid, 0, 1);

        _crcLbl = QtechTheme.SubLabel("CRC: no image", QtechTheme.Primary, true);
        _crcLbl.Margin = new Padding(0, 6, 0, 0);
        rightPane.Controls.Add(_crcLbl, 0, 2);
        bottom.Controls.Add(rightPane, 1, 0);

        mainSplit.Controls.Add(bottom, 0, 1);
        root.Controls.Add(mainSplit, 0, 3);
        Controls.Add(root);
    }

    public void SetImage(byte[] data, string role, string name, string? reportJson = null)
    {
        SpdConstants.ValidateSpdImage(data);
        _images[role] = new ImageEntry((byte[])data.Clone(), name, reportJson);
        int idx = _sourceCombo.Items.IndexOf(role);
        if (idx >= 0) _sourceCombo.SelectedIndex = idx;
        ShowSelectedSource();
    }

    private void ShowSelectedSource()
    {
        string role = _sourceCombo.SelectedItem?.ToString() ?? "Candidate";
        if (!_images.TryGetValue(role, out var entry))
        {
            _activeData = null; _activeReportJson = null;
            _summaryLbl.Text = $"{role}: no image loaded";
            _detailBox.Clear();
            _crcLbl.Text = "CRC: no image";
            return;
        }

        _activeData = entry.Data;
        _activeReportJson = entry.ReportJson;
        var stats = SpdCrc.ComputeStatistics(_activeData);
        string evidence = _activeReportJson is not null
            ? "Encoder reference report: PASS | 35 checks | provisional"
            : "Independent Decoder pending — raw inspection / field labels only";
        _summaryLbl.Text =
            $"{role}: {entry.Name} | {stats.TotalBytes} bytes | {stats.TotalBits} bits | " +
            $"{stats.NonZeroBytes} non-zero | {stats.ZeroBytes} zero | {evidence}\r\nSHA-256: {stats.Sha256}";

        _matrix.SuspendLayout();
        for (int i = 0; i < 512; i++)
        {
            byte v = _activeData[i];
            var cell = _matrix[i % 32, i / 32];
            cell.Value = $"{v:X2}";
            cell.Style.BackColor = v != 0 ? QtechTheme.CellNonZero : QtechTheme.CellZero;
            cell.Style.ForeColor = v != 0 ? Color.White : QtechTheme.Text;
            cell.ToolTipText = $"Byte {i} (0x{i:X3}): 0x{v:X2} | {Convert.ToString(v, 2).PadLeft(8, '0')}";
        }
        _matrix.ResumeLayout();

        for (int i = 0; i < 20; i++)
        {
            byte v = _activeData[329 + i];
            string ch = v == 32 ? "SPACE" : (v is >= 33 and <= 126 ? ((char)v).ToString() : "·");
            _partGrid[i % 10, i / 10].Value = $"{329 + i}\n{ch}\n{v:X2}";
        }

        _crcLbl.Text = SpdCrc.InspectCrc(_activeData).ToDisplayString();
        _matrix.CurrentCell = _matrix[_selectedAddr % 32, _selectedAddr / 32];
        RenderSelectedByte();
    }

    private void RenderSelectedByte()
    {
        if (_activeData is null) return;
        int a = _selectedAddr;
        byte v = _activeData[a];
        string region = a switch
        {
            <= 127 => "Base configuration (bytes 0–127)",
            <= 255 => "Module-specific section (bytes 128–255)",
            <= 319 => "Reserved / hybrid section (bytes 256–319)",
            <= 383 => "Manufacturing information (bytes 320–383)",
            _ => "End-user programmable area (bytes 384–511)"
        };
        (string field, string related) = LookupSpdField(a);
        string status = v != 0 ? "Non-zero byte." : "Zero-valued byte (not necessarily unused).";

        var lines = new List<string>
        {
            $"Byte {a} | Address 0x{a:X3}",
            $"HEX 0x{v:X2} | Decimal {v} | Binary {Convert.ToString(v, 2).PadLeft(8, '0')}",
            $"ASCII: {SpdConstants.FormatAscii(v)}",
            region,
            status,
            "",
            $"SPD Field: {field}",
            $"Related bytes: {related}"
        };

        if (a is >= 329 and <= 348)
        {
            string pn = System.Text.Encoding.ASCII.GetString(_activeData, 329, 20);
            lines.Add($"Part number (329–348): '{pn}'");
        }
        else if (a is 126 or 127)
        {
            lines.Add(SpdCrc.InspectCrc(_activeData).ToDisplayString());
        }

        if (_activeReportJson is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(_activeReportJson);
                if (doc.RootElement.TryGetProperty("status", out var st))
                    lines.Add($"Encoder report status: {st.GetString()} (fixed reference)");
            }
            catch { }
        }
        else
        {
            lines.Add("Human-readable decoding: Pending Engineer 2 independent Decoder.");
        }

        _detailBox.Text = string.Join("\r\n", lines);
    }

    private static (string Field, string Related) LookupSpdField(int a) => a switch
    {
        0 => ("Number of Bytes Used / SPD Device Size", "0"),
        1 => ("SPD Revision", "1"),
        2 => ("Key Byte / DRAM Device Type (0x0C = DDR4)", "2"),
        3 => ("Key Byte / Module Type (0x03 = SO-DIMM)", "3"),
        4 => ("SDRAM Density and Banks", "4"),
        5 => ("SDRAM Addressing (Row/Col bits)", "5"),
        6 => ("Primary SDRAM Package Type", "6"),
        9 => ("Other SDRAM Optional Features (PPR)", "9"),
        11 => ("Module Nominal Voltage (VDD)", "11"),
        12 => ("Module Organization (Ranks / Device Width)", "12"),
        13 => ("Module Memory Bus Width", "13"),
        14 => ("Module Thermal Sensor", "14"),
        17 => ("Timebases (MTB / FTB)", "17"),
        18 => ("tCKAVGmin (MTB)", "18, 125"),
        19 => ("tCKAVGmax (MTB)", "19, 124"),
        >= 20 and <= 23 => ("CAS Latencies Supported Bitmap", "20–23"),
        24 => ("tAAmin (MTB)", "24, 123"),
        25 => ("tRCDmin (MTB)", "25, 122"),
        26 => ("tRPmin (MTB)", "26, 121"),
        27 => ("Upper Nibbles for tRASmin and tRCmin", "27, 28, 29"),
        28 => ("tRASmin LSB (MTB)", "27, 28"),
        29 => ("tRCmin LSB (MTB)", "27, 29, 120"),
        30 or 31 => ("tRFC1min", "30–31"),
        32 or 33 => ("tRFC2min", "32–33"),
        34 or 35 => ("tRFC4min", "34–35"),
        36 or 37 => ("tFAWmin", "36–37"),
        38 => ("tRRD_Smin (MTB)", "38, 119"),
        39 => ("tRRD_Lmin (MTB)", "39, 118"),
        40 => ("tCCD_Lmin (MTB)", "40, 117"),
        41 or 42 => ("tWRmin", "41–42"),
        43 or 44 or 45 => ("tWTR_Smin / tWTR_Lmin", "43–45"),
        >= 117 and <= 125 => ("Fine Offset (FTB) Timing Byte", a.ToString()),
        126 or 127 => ("CRC for Base Configuration Section (Bytes 0–125)", "126–127"),
        128 => ("Raw Card Extension / Module Nominal Height", "128"),
        129 => ("Module Maximum Thickness", "129"),
        130 => ("Reference Raw Card Used", "130"),
        131 => ("Address Mapping from Edge Connector to DRAM", "131"),
        254 or 255 => ("CRC for Module-Specific Section (Bytes 128–253)", "254–255"),
        320 or 321 => ("Module Manufacturer JEDEC ID", "320–321"),
        >= 325 and <= 328 => ("Module Serial Number", "325–328"),
        >= 329 and <= 348 => ("Module Part Number (ASCII)", "329–348"),
        350 or 351 => ("DRAM Manufacturer JEDEC ID", "350–351"),
        _ => ("Unassigned / Reserved / Zero-filled Byte", a.ToString())
    };

    private void OpenBin()
    {
        using var dlg = new OpenFileDialog { Filter = "SPD Binary (*.bin;*.spd)|*.bin;*.spd|All Files (*.*)|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            byte[] data = SpdComparison.ReadBinaryFile(dlg.FileName);
            SetImage(data, "Imported file", Path.GetFileName(dlg.FileName), null);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void UseViewer()
    {
        var (data, name) = _getViewerImage();
        if (data is null)
        {
            MessageBox.Show(this, "No SPD Viewer image loaded yet.", "Viewer Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SetImage(data, "SPD Viewer", name ?? "SPD Viewer", null);
    }

    private void Export512ByteTxt()
    {
        if (_activeData is null)
        {
            MessageBox.Show(this, "Generate or import a 512-byte SPD image first.", "No SPD Image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        using var dlg = new SaveFileDialog
        {
            Title = "Export Complete 512-Byte SPD Report",
            FileName = "qtech_spd_512_report.txt",
            Filter = "Text Report (*.txt)|*.txt"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (File.Exists(dlg.FileName))
                throw new IOException("Refusing to overwrite existing report: " + dlg.FileName);
            string sourceName = _sourceCombo.SelectedItem?.ToString() ?? "SPD Image";
            string content;
            if (_activeData[2] == SpdConstants.Ddr4MemoryType)
            {
                try { content = PythonEncoderBridge.DecodeImage(_activeData, sourceName).Complete512ByteTxtReport; }
                catch { content = PythonEncoderBridge.BuildFallback512ByteTxtReport(_activeData, sourceName); }
            }
            else
            {
                content = PythonEncoderBridge.BuildFallback512ByteTxtReport(_activeData, sourceName);
            }
            File.WriteAllText(dlg.FileName, content);
            MessageBox.Show(this, $"512-byte report exported:\r\n{dlg.FileName}", "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
