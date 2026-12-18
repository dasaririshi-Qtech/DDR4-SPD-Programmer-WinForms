using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class SpdComparisonControl : UserControl
{
    private byte[]? _original;
    private byte[]? _comparison;
    private string _origName = "Not loaded";
    private string _compName = "Not loaded";
    private ComparisonResult? _result;

    private readonly CheckBox _changedOnly;
    private readonly Label _summary;
    private readonly BufferedGrid _table;
    private readonly NumericUpDown _addrInput;
    private readonly Label _byteValues;
    private readonly Label _bitSummary;
    private readonly Label[,] _bitCells = new Label[2, 8];
    private readonly Button _exportBtn;

    public SpdComparisonControl()
    {
        Dock = DockStyle.Fill;
        BackColor = QtechTheme.Background;
        Padding = new Padding(8, 6, 8, 6);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var topRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
        topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
        topRow.Controls.Add(QtechTheme.Heading("QTECH SPD Binary Comparison"), 0, 0);
        _changedOnly = new CheckBox { Text = "Show changed bytes only", AutoSize = true, Anchor = AnchorStyles.Right, Font = QtechTheme.UiFont };
        _changedOnly.CheckedChanged += (_, _) => PopulateTable();
        topRow.Controls.Add(_changedOnly, 1, 0);
        root.Controls.Add(topRow, 0, 0);

        var btnRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
        for (int i = 0; i < 3; i++) btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        var loadOrig = QtechTheme.PrimaryButton("Load Original SPD"); loadOrig.Dock = DockStyle.Fill;
        loadOrig.Click += (_, _) => ChooseFile(isOriginal: true);
        var loadComp = QtechTheme.PrimaryButton("Load Comparison SPD"); loadComp.Dock = DockStyle.Fill;
        loadComp.Click += (_, _) => ChooseFile(isOriginal: false);
        var loadDemo = QtechTheme.PrimaryButton("Load Demonstration"); loadDemo.Dock = DockStyle.Fill;
        loadDemo.Click += (_, _) => LoadDemo();
        btnRow.Controls.Add(loadOrig, 0, 0);
        btnRow.Controls.Add(loadComp, 1, 0);
        btnRow.Controls.Add(loadDemo, 2, 0);
        root.Controls.Add(btnRow, 0, 1);

        _summary = QtechTheme.SubLabel("Load two 512-byte SPD binaries or click 'Load Demonstration'.");
        _summary.Margin = new Padding(0, 4, 0, 4);
        root.Controls.Add(_summary, 0, 2);

        _table = new BufferedGrid { Dock = DockStyle.Fill, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        QtechTheme.StyleGrid(_table);
        _table.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _table.Columns.Add("Addr", "Address");
        _table.Columns.Add("HexAddr", "Hex Address");
        _table.Columns.Add("Orig", "Original");
        _table.Columns.Add("Comp", "Comparison");
        _table.Columns.Add("Xor", "XOR");
        _table.Columns.Add("Bits", "Changed Bits");
        _table.SelectionChanged += (_, _) =>
        {
            if (_table.CurrentRow?.Tag is int addr && _addrInput is not null) _addrInput.Value = addr;
        };
        root.Controls.Add(_table, 0, 3);

        var bitGroup = QtechTheme.StyledGroup("Individual Byte and Bit Comparison");
        bitGroup.Dock = DockStyle.Fill;
        bitGroup.AutoSize = true;
        var bitStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };

        var addrRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        addrRow.Controls.Add(QtechTheme.SubLabel("Byte address (0-511):"));
        _addrInput = new NumericUpDown { Minimum = 0, Maximum = 511, Width = 75, Enabled = false };
        _addrInput.ValueChanged += (_, _) => InspectByte((int)_addrInput.Value);
        addrRow.Controls.Add(_addrInput);
        _byteValues = QtechTheme.SubLabel("No comparison loaded.");
        _byteValues.Margin = new Padding(10, 4, 0, 0);
        addrRow.Controls.Add(_byteValues);
        bitStack.Controls.Add(addrRow);

        var bitGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 9, RowCount = 3, AutoSize = true };
        bitGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95f));
        for (int i = 0; i < 8; i++) bitGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5f));
        bitGrid.Controls.Add(QtechTheme.SubLabel("Original", bold: true), 0, 1);
        bitGrid.Controls.Add(QtechTheme.SubLabel("Comparison", bold: true), 0, 2);
        for (int i = 0; i < 8; i++)
        {
            var hdr = QtechTheme.SubLabel($"B{7 - i}", QtechTheme.SecondaryText, true);
            hdr.Dock = DockStyle.Fill; hdr.TextAlign = ContentAlignment.MiddleCenter;
            bitGrid.Controls.Add(hdr, i + 1, 0);
            for (int r = 0; r < 2; r++)
            {
                var cell = new Label
                {
                    Text = "-",
                    Dock = DockStyle.Fill,
                    Height = 24,
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = QtechTheme.Panel,
                    ForeColor = QtechTheme.Text,
                    Font = QtechTheme.UiBold,
                    BorderStyle = BorderStyle.FixedSingle,
                    Margin = new Padding(2)
                };
                _bitCells[r, i] = cell;
                bitGrid.Controls.Add(cell, i + 1, r + 1);
            }
        }
        bitStack.Controls.Add(bitGrid);
        _bitSummary = QtechTheme.SubLabel("XOR comparison pending.", QtechTheme.SecondaryText);
        bitStack.Controls.Add(_bitSummary);
        bitGroup.Controls.Add(bitStack);
        root.Controls.Add(bitGroup, 0, 4);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
        footer.Controls.Add(QtechTheme.SubLabel("Read-only comparison | Not JEDEC validation or production approval", QtechTheme.SecondaryText), 0, 0);
        _exportBtn = QtechTheme.PrimaryButton("Export Comparison Report (JSON)", enabled: false);
        _exportBtn.Dock = DockStyle.Fill;
        _exportBtn.Click += (_, _) => ExportReport();
        footer.Controls.Add(_exportBtn, 1, 0);
        root.Controls.Add(footer, 0, 5);

        Controls.Add(root);
    }

    public void LoadDemo()
    {
        byte[] orig = VirtualEeprom.CreateDemonstrationImage();
        byte[] mod = (byte[])orig.Clone();
        mod[329] = 0x51;
        _original = orig; _origName = "Synthetic Original";
        _comparison = mod; _compName = "Synthetic Comparison";
        RefreshComparison();
        _addrInput.Value = 329;
    }

    private void ChooseFile(bool isOriginal)
    {
        using var dlg = new OpenFileDialog { Filter = "SPD Binary (*.bin;*.spd)|*.bin;*.spd|All Files (*.*)|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            byte[] data = SpdComparison.ReadBinaryFile(dlg.FileName);
            if (isOriginal) { _original = data; _origName = Path.GetFileName(dlg.FileName); }
            else { _comparison = data; _compName = Path.GetFileName(dlg.FileName); }
            RefreshComparison();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "SPD Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RefreshComparison()
    {
        if (_original is null || _comparison is null)
        {
            _summary.Text = $"Original: {_origName} | Comparison: {_compName}";
            return;
        }
        _result = SpdComparison.Compare(_original, _comparison);
        _summary.Text =
            $"Original: {_origName} | Comparison: {_compName}\r\n" +
            $"Result: {(_result.Identical ? "IDENTICAL" : "DIFFERENT")} | Matching bytes: {_result.UnchangedBytes}/512 | " +
            $"Different bytes: {_result.ChangedBytes}/512 | Changed bits: {_result.ChangedBits}/4096\r\n" +
            $"Original SHA-256: {_result.OriginalSha256} | Comparison SHA-256: {_result.ComparisonSha256}";
        _addrInput.Enabled = true;
        _exportBtn.Enabled = true;
        PopulateTable();
        InspectByte((int)_addrInput.Value);
    }

    private void PopulateTable()
    {
        if (_original is null || _comparison is null) return;
        _table.SuspendLayout();
        _table.Rows.Clear();
        for (int a = 0; a < 512; a++)
        {
            byte o = _original[a], n = _comparison[a], xor = (byte)(o ^ n);
            if (_changedOnly.Checked && xor == 0) continue;
            int idx = _table.Rows.Add(a.ToString(), $"0x{a:X3}", $"0x{o:X2}", $"0x{n:X2}", $"0x{xor:X2}", System.Numerics.BitOperations.PopCount(xor).ToString());
            var row = _table.Rows[idx];
            row.Tag = a;
            if (xor != 0)
            {
                row.DefaultCellStyle.BackColor = QtechTheme.DiffBack;
                row.DefaultCellStyle.ForeColor = QtechTheme.DiffFore;
            }
        }
        _table.ResumeLayout();
    }

    private void InspectByte(int addr)
    {
        if (_original is null || _comparison is null) return;
        byte o = _original[addr], n = _comparison[addr], xor = (byte)(o ^ n);
        _byteValues.Text = $"Addr {addr} (0x{addr:X3}) | Original: 0x{o:X2} ({o}, {SpdConstants.FormatAscii(o)}) | Comparison: 0x{n:X2} ({n}, {SpdConstants.FormatAscii(n)})";
        string ob = Convert.ToString(o, 2).PadLeft(8, '0');
        string nb = Convert.ToString(n, 2).PadLeft(8, '0');
        for (int i = 0; i < 8; i++)
        {
            _bitCells[0, i].Text = ob[i].ToString();
            _bitCells[0, i].BackColor = QtechTheme.Panel;
            _bitCells[0, i].ForeColor = QtechTheme.Text;
            bool diff = ob[i] != nb[i];
            _bitCells[1, i].Text = nb[i].ToString();
            _bitCells[1, i].BackColor = diff ? ColorTranslator.FromHtml("#B45309") : QtechTheme.Panel;
            _bitCells[1, i].ForeColor = diff ? Color.White : QtechTheme.Text;
        }
        _bitSummary.Text = $"XOR: 0x{xor:X2} | Changed bits: {System.Numerics.BitOperations.PopCount(xor)}/8 | {(xor == 0 ? "IDENTICAL" : "DIFFERENT")}";
    }

    private void ExportReport()
    {
        if (_result is null) return;
        using var dlg = new SaveFileDialog { Filter = "JSON Files (*.json)|*.json", FileName = "spd_comparison.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            SpdComparison.ExportReportNoOverwrite(dlg.FileName, _origName, _compName, _result);
            MessageBox.Show(this, $"Comparison report saved:\r\n{dlg.FileName}", "Report Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
