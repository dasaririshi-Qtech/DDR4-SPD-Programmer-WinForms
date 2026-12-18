using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class SpdViewerControl : UserControl
{
    public byte[]? CurrentData { get; private set; }
    public string? CurrentFileName { get; private set; }

    private readonly Label _fileInfo;
    private readonly TextBox _hexDump;
    private readonly NumericUpDown _addrInput;
    private readonly Label _byteDetails;
    private readonly Button[] _rowCells = new Button[16];

    public SpdViewerControl()
    {
        Dock = DockStyle.Fill;
        BackColor = QtechTheme.Background;
        Padding = new Padding(8, 6, 8, 6);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(QtechTheme.Heading("DDR4 SPD Binary Viewer"), 0, 0);

        var importBtn = QtechTheme.PrimaryButton("Import SPD Binary");
        importBtn.Dock = DockStyle.Fill;
        importBtn.Click += (_, _) => ChooseAndLoadFile();
        root.Controls.Add(importBtn, 0, 1);

        _fileInfo = QtechTheme.SubLabel("No SPD file loaded");
        _fileInfo.Margin = new Padding(0, 4, 0, 4);
        root.Controls.Add(_fileInfo, 0, 2);

        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));

        _hexDump = QtechTheme.MonoReadOnlyBox("Import a 512-byte DDR4 SPD binary to inspect its complete contents.");
        _hexDump.Dock = DockStyle.Fill;
        body.Controls.Add(_hexDump, 0, 0);

        var navGroup = QtechTheme.StyledGroup("SPD Address Navigator (0–511)");
        navGroup.Dock = DockStyle.Fill;
        var navStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        navStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        navStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        navStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var selRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        selRow.Controls.Add(QtechTheme.SubLabel("Byte address (0-511):"));
        _addrInput = new NumericUpDown { Minimum = 0, Maximum = 511, Width = 80, Font = QtechTheme.UiFont };
        _addrInput.ValueChanged += (_, _) => UpdateSelectedByte();
        selRow.Controls.Add(_addrInput);
        navStack.Controls.Add(selRow, 0, 0);

        var rowGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4, AutoSize = true };
        for (int c = 0; c < 4; c++) rowGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        for (int i = 0; i < 16; i++)
        {
            int colIdx = i;
            var cell = new Button
            {
                Text = "--",
                Dock = DockStyle.Fill,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = QtechTheme.Panel,
                ForeColor = QtechTheme.Text,
                Font = QtechTheme.MonoFont
            };
            cell.FlatAppearance.BorderColor = QtechTheme.Border;
            cell.Click += (_, _) =>
            {
                if (CurrentData is null) return;
                int rowStart = ((int)_addrInput.Value / 16) * 16;
                _addrInput.Value = rowStart + colIdx;
            };
            _rowCells[i] = cell;
            rowGrid.Controls.Add(cell, i % 4, i / 4);
        }
        navStack.Controls.Add(rowGrid, 0, 1);

        _byteDetails = QtechTheme.SubLabel("Import SPD data to inspect bytes.");
        _byteDetails.Margin = new Padding(0, 8, 0, 0);
        navStack.Controls.Add(_byteDetails, 0, 2);

        navGroup.Controls.Add(navStack);
        body.Controls.Add(navGroup, 1, 0);
        root.Controls.Add(body, 0, 3);

        root.Controls.Add(QtechTheme.SubLabel("Read-only mode | Independent JEDEC CRC and field validation pending", QtechTheme.SecondaryText), 0, 4);
        Controls.Add(root);
    }

    public void LoadData(byte[] data, string name)
    {
        SpdConstants.ValidateSpdImage(data, requireDdr4: true);
        CurrentData = (byte[])data.Clone();
        CurrentFileName = name;
        var stats = SpdCrc.ComputeStatistics(CurrentData);
        _fileInfo.Text = $"File: {name} | Size: 512 bytes | Memory type: DDR4 (0x0C) | SHA-256: {stats.Sha256}";
        _hexDump.Text = SpdConstants.FormatHexDumpWithAscii(CurrentData);
        UpdateSelectedByte();
    }

    private void ChooseAndLoadFile()
    {
        using var dlg = new OpenFileDialog { Filter = "SPD Binary (*.bin;*.spd)|*.bin;*.spd|All Files (*.*)|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            byte[] data = SpdComparison.ReadBinaryFile(dlg.FileName, requireDdr4: true);
            LoadData(data, Path.GetFileName(dlg.FileName));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message + "\r\nPrevious viewer contents unchanged.", "SPD Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void UpdateSelectedByte()
    {
        if (CurrentData is null) return;
        int addr = (int)_addrInput.Value;
        byte val = CurrentData[addr];
        int rowStart = (addr / 16) * 16;

        for (int i = 0; i < 16; i++)
        {
            int a = rowStart + i;
            byte b = CurrentData[a];
            _rowCells[i].Text = $"{b:X2}";
            _rowCells[i].BackColor = a == addr ? QtechTheme.Primary : QtechTheme.Panel;
            _rowCells[i].ForeColor = a == addr ? Color.White : QtechTheme.Text;
        }

        _byteDetails.Text =
            $"Selected Address: {addr} (0x{addr:X3})\r\n" +
            $"HEX: 0x{val:X2}\r\n" +
            $"Decimal: {val}\r\n" +
            $"Binary: {Convert.ToString(val, 2).PadLeft(8, '0')}\r\n" +
            $"ASCII: {SpdConstants.FormatAscii(val)}";
    }
}
