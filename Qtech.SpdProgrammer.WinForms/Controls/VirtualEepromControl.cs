using System.Security.Cryptography;
using System.Text.Json;
using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class VirtualEepromControl : UserControl
{
    private VirtualEeprom _device = new(VirtualEeprom.CreateDemonstrationImage());
    private byte[]? _snapshot;
    private byte[]? _backup;
    private byte[]? _expected;
    private byte[]? _intendedImage;
    private string _sourceName = "Synthetic demonstration";
    private string? _intendedName;
    private string? _diskBackupPath;
    private bool _importedOriginal;
    private bool _recoveryAttempted;
    private ComparisonResult? _programResult;
    private ComparisonResult? _recoveryResult;

    private readonly Label _connStatus;
    private readonly Label _sourceLbl;
    private readonly Label _targetLbl;
    private readonly NumericUpDown _addrInput;
    private readonly NumericUpDown _desiredHex;
    private readonly Label _currentValLbl;
    private readonly Label _byteInfoLbl;
    private readonly Label _backupLbl;
    private readonly CheckBox _wpCheck;
    private readonly Label _diskBackupLbl;
    private readonly Label _verifyLbl;
    private readonly TextBox _logBox;

    private readonly Button _importOrigBtn, _importIntBtn, _connBtn, _readBtn, _backupBtn, _progBtn, _verifyBtn, _discBtn, _saveDiskBtn, _restoreBtn, _reportBtn;

    public VirtualEepromControl()
    {
        Dock = DockStyle.Fill;
        BackColor = QtechTheme.Background;
        Padding = new Padding(8, 6, 8, 6);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var hdr = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
        hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
        hdr.Controls.Add(QtechTheme.Heading("QTECH Virtual EEPROM — Simulation Workspace"), 0, 0);
        _connStatus = QtechTheme.SubLabel("Virtual Connection: DISCONNECTED", QtechTheme.SecondaryText, true);
        _connStatus.Anchor = AnchorStyles.Right;
        hdr.Controls.Add(_connStatus, 1, 0);
        root.Controls.Add(hdr, 0, 0);

        root.Controls.Add(QtechTheme.SubLabel("SIMULATION ONLY | 512-byte virtual memory | Physical hardware disconnected and unaffected", QtechTheme.Warning, true), 0, 1);

        var cols = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        // Left Column
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var imgGroup = QtechTheme.StyledGroup("1. SPD Binary Images (Simulation)");
        imgGroup.Dock = DockStyle.Fill; imgGroup.AutoSize = true;
        var imgStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        imgStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        imgStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        _sourceLbl = QtechTheme.SubLabel(""); imgStack.Controls.Add(_sourceLbl, 0, 0); imgStack.SetColumnSpan(_sourceLbl, 2);
        _targetLbl = QtechTheme.SubLabel(""); imgStack.Controls.Add(_targetLbl, 0, 1); imgStack.SetColumnSpan(_targetLbl, 2);
        _importOrigBtn = QtechTheme.PrimaryButton("Import Original SPD Binary"); _importOrigBtn.Dock = DockStyle.Fill;
        _importOrigBtn.Click += (_, _) => ChooseImage(isOriginal: true);
        _importIntBtn = QtechTheme.PrimaryButton("Import Intended SPD Binary"); _importIntBtn.Dock = DockStyle.Fill;
        _importIntBtn.Click += (_, _) => ChooseImage(isOriginal: false);
        imgStack.Controls.Add(_importOrigBtn, 0, 2);
        imgStack.Controls.Add(_importIntBtn, 1, 2);
        imgGroup.Controls.Add(imgStack);
        left.Controls.Add(imgGroup, 0, 0);

        var memGroup = QtechTheme.StyledGroup("2. Virtual SPD Memory and Write Protection");
        memGroup.Dock = DockStyle.Fill; memGroup.AutoSize = true;
        var memGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
        memGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
        memGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        memGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        memGrid.Controls.Add(QtechTheme.SubLabel("Byte address (0-511)"), 0, 0);
        _addrInput = new NumericUpDown { Minimum = 0, Maximum = 511, Value = 329, Dock = DockStyle.Fill };
        _addrInput.ValueChanged += (_, _) => RefreshUi();
        memGrid.Controls.Add(_addrInput, 1, 0);
        memGrid.Controls.Add(QtechTheme.SubLabel("Intended HEX (0x00–FF)"), 2, 0);
        _currentValLbl = QtechTheme.SubLabel("Not read", QtechTheme.Primary, true);
        _currentValLbl.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        memGrid.Controls.Add(_currentValLbl, 0, 1);
        _desiredHex = new NumericUpDown { Minimum = 0, Maximum = 255, Value = 0x51, Hexadecimal = true, Dock = DockStyle.Fill };
        _desiredHex.ValueChanged += (_, _) => RefreshUi();
        memGrid.Controls.Add(_desiredHex, 2, 1);
        _byteInfoLbl = QtechTheme.SubLabel(""); memGrid.Controls.Add(_byteInfoLbl, 0, 2); memGrid.SetColumnSpan(_byteInfoLbl, 3);
        _backupLbl = QtechTheme.SubLabel(""); memGrid.Controls.Add(_backupLbl, 0, 3); memGrid.SetColumnSpan(_backupLbl, 3);
        _wpCheck = new CheckBox { Text = "Virtual write protection enabled", AutoSize = true, Checked = true, Font = QtechTheme.UiFont };
        _wpCheck.Click += (_, _) => RunSafe(() =>
        {
            if (_expected is not null) throw new UnauthorizedAccessException("Programming already completed this session.");
            _device.SetWriteProtection(_wpCheck.Checked);
            Log("Virtual write protection " + (_wpCheck.Checked ? "enabled." : "disabled."));
        });
        memGrid.Controls.Add(_wpCheck, 0, 4); memGrid.SetColumnSpan(_wpCheck, 3);
        memGroup.Controls.Add(memGrid);
        left.Controls.Add(memGroup, 0, 1);

        var recGroup = QtechTheme.StyledGroup("3. Persistent Backup and Recovery (Simulation)");
        recGroup.Dock = DockStyle.Fill; recGroup.AutoSize = true;
        var recGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        recGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        recGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        _diskBackupLbl = QtechTheme.SubLabel("Disk backup: Not saved");
        recGrid.Controls.Add(_diskBackupLbl, 0, 0); recGrid.SetColumnSpan(_diskBackupLbl, 2);
        _saveDiskBtn = QtechTheme.PrimaryButton("Save Backup to Disk"); _saveDiskBtn.Dock = DockStyle.Fill;
        _saveDiskBtn.Click += (_, _) => SaveDiskBackup();
        _restoreBtn = QtechTheme.PrimaryButton("Restore Original Backup"); _restoreBtn.Dock = DockStyle.Fill;
        _restoreBtn.Click += (_, _) => RunSafe(RestoreBackup);
        _reportBtn = QtechTheme.PrimaryButton("Export Operation Report (JSON)"); _reportBtn.Dock = DockStyle.Fill;
        _reportBtn.Click += (_, _) => ExportOperationReport();
        recGrid.Controls.Add(_saveDiskBtn, 0, 1);
        recGrid.Controls.Add(_restoreBtn, 1, 1);
        recGrid.Controls.Add(_reportBtn, 0, 2); recGrid.SetColumnSpan(_reportBtn, 2);
        recGroup.Controls.Add(recGrid);
        left.Controls.Add(recGroup, 0, 2);
        cols.Controls.Add(left, 0, 0);

        // Right Column
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var actGroup = QtechTheme.StyledGroup("4. Simulated Programming Controls");
        actGroup.Dock = DockStyle.Fill; actGroup.AutoSize = true;
        var actGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        actGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        actGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        _connBtn = QtechTheme.PrimaryButton("Connect Virtual EEPROM"); _connBtn.Dock = DockStyle.Fill;
        _connBtn.Click += (_, _) => RunSafe(() => { _device.Connect(); _snapshot = _backup = _expected = null; _diskBackupPath = null; _programResult = _recoveryResult = null; _recoveryAttempted = false; Log("Virtual connection established."); });
        _readBtn = QtechTheme.PrimaryButton("Read 512 Bytes"); _readBtn.Dock = DockStyle.Fill;
        _readBtn.Click += (_, _) => RunSafe(() => { _snapshot = _device.ReadSpd(); Log("Read successful: 512 bytes."); });
        _backupBtn = QtechTheme.PrimaryButton("Save Backup in Memory"); _backupBtn.Dock = DockStyle.Fill;
        _backupBtn.Click += (_, _) => RunSafe(() => { if (_snapshot is null) throw new InvalidOperationException("Read EEPROM first."); _backup = _device.SaveBackup(); Log("Original 512-byte backup preserved in memory."); });
        _progBtn = QtechTheme.PrimaryButton("Program Virtual EEPROM"); _progBtn.Dock = DockStyle.Fill;
        _progBtn.Click += (_, _) => RunSafe(ProgramMemory);
        _verifyBtn = QtechTheme.PrimaryButton("Verify Readback"); _verifyBtn.Dock = DockStyle.Fill;
        _verifyBtn.Click += (_, _) => RunSafe(VerifyMemory);
        _discBtn = QtechTheme.PrimaryButton("Disconnect"); _discBtn.Dock = DockStyle.Fill;
        _discBtn.Click += (_, _) => RunSafe(() => { _device.Disconnect(); _snapshot = _backup = _expected = null; _diskBackupPath = null; _programResult = _recoveryResult = null; _recoveryAttempted = false; Log("Virtual EEPROM disconnected."); });
        var resetBtn = QtechTheme.PrimaryButton("Reset Demonstration"); resetBtn.Dock = DockStyle.Fill;
        resetBtn.Click += (_, _) => ResetDemo();

        actGrid.Controls.Add(_connBtn, 0, 0); actGrid.Controls.Add(_readBtn, 1, 0);
        actGrid.Controls.Add(_backupBtn, 0, 1); actGrid.Controls.Add(_progBtn, 1, 1);
        actGrid.Controls.Add(_verifyBtn, 0, 2); actGrid.Controls.Add(_discBtn, 1, 2);
        actGrid.Controls.Add(resetBtn, 0, 3); actGrid.SetColumnSpan(resetBtn, 2);
        actGroup.Controls.Add(actGrid);
        right.Controls.Add(actGroup, 0, 0);

        var verGroup = QtechTheme.StyledGroup("Verification Status");
        verGroup.Dock = DockStyle.Fill; verGroup.AutoSize = true;
        _verifyLbl = QtechTheme.SubLabel("Readback verification pending.");
        verGroup.Controls.Add(_verifyLbl);
        right.Controls.Add(verGroup, 0, 1);

        var logGroup = QtechTheme.StyledGroup("Simulation Operation Log");
        logGroup.Dock = DockStyle.Fill;
        _logBox = QtechTheme.MonoReadOnlyBox();
        _logBox.Dock = DockStyle.Fill;
        logGroup.Controls.Add(_logBox);
        right.Controls.Add(logGroup, 0, 2);
        cols.Controls.Add(right, 1, 0);

        root.Controls.Add(cols, 0, 2);
        root.Controls.Add(QtechTheme.SubLabel("One simulated programming operation per session. Disk backup and recovery are for simulation only.", QtechTheme.SecondaryText), 0, 3);
        Controls.Add(root);
        ResetDemo();
    }

    private void Log(string msg) => _logBox.AppendText($"[SIMULATION] {msg}\r\n");

    private void RunSafe(Action action)
    {
        try { action(); }
        catch (Exception ex) { Log("ERROR: " + ex.Message); }
        finally { RefreshUi(); }
    }

    private void ResetDemo()
    {
        _importedOriginal = false; _sourceName = "Synthetic demonstration"; _intendedImage = null; _intendedName = null;
        _device = new VirtualEeprom(VirtualEeprom.CreateDemonstrationImage());
        _snapshot = _backup = _expected = null; _diskBackupPath = null; _programResult = _recoveryResult = null; _recoveryAttempted = false;
        _addrInput.Value = 329; _desiredHex.Value = 0x51;
        _logBox.Clear();
        _verifyLbl.Text = "Readback verification pending."; _verifyLbl.ForeColor = QtechTheme.Text;
        Log("Virtual EEPROM reset. Disconnected.");
        Log("Synthetic starting value at byte 329: 0x4D.");
        RefreshUi();
    }

    private void ChooseImage(bool isOriginal)
    {
        using var dlg = new OpenFileDialog { Filter = "SPD Binary (*.bin;*.spd)|*.bin;*.spd|All Files (*.*)|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        RunSafe(() =>
        {
            if (_device.Connected) throw new InvalidOperationException("Disconnect before importing images.");
            byte[] data = SpdComparison.ReadBinaryFile(dlg.FileName, requireDdr4: true);
            if (isOriginal)
            {
                ResetDemo();
                _device = new VirtualEeprom(data);
                _importedOriginal = true;
                _sourceName = Path.GetFileName(dlg.FileName);
                Log("Original SPD imported: " + _sourceName);
            }
            else
            {
                if (!_importedOriginal) throw new InvalidOperationException("Import original SPD image first.");
                _intendedImage = data;
                _intendedName = Path.GetFileName(dlg.FileName);
                Log("Intended SPD imported: " + _intendedName);
            }
        });
    }

    private void ProgramMemory()
    {
        if (_snapshot is null || _backup is null) throw new UnauthorizedAccessException("Read and backup are required.");
        if (_expected is not null) throw new UnauthorizedAccessException("Only one write permitted per session.");
        int addr = (int)_addrInput.Value;
        byte[] intended;
        if (_importedOriginal)
        {
            if (_intendedImage is null) throw new UnauthorizedAccessException("Import intended SPD image first.");
            if (_diskBackupPath is null) throw new UnauthorizedAccessException("Disk backup required for full-image simulation.");
            if (!File.ReadAllBytes(_diskBackupPath).SequenceEqual(_backup)) throw new InvalidDataException("Disk backup integrity check failed.");
            intended = _intendedImage;
        }
        else
        {
            intended = (byte[])_snapshot.Clone();
            intended[addr] = (byte)_desiredHex.Value;
        }
        _device.WriteSpd(intended);
        _expected = intended;
        _snapshot = _device.ReadSpd();
        Log($"Simulated 512-byte write completed (byte {addr}: 0x{intended[addr]:X2}). Write protection restored.");
        _verifyLbl.Text = "Write completed. Readback verification required.";
        _verifyLbl.ForeColor = QtechTheme.Warning;
    }

    private void VerifyMemory()
    {
        if (_expected is null) throw new InvalidOperationException("No simulated programming image available.");
        _programResult = _device.VerifySpd(_expected);
        _snapshot = _device.ReadSpd();
        bool pass = _programResult.Identical;
        _verifyLbl.Text = $"Readback verification: {(pass ? "PASS" : "FAILED")} | Differences: {_programResult.ChangedBytes} bytes";
        _verifyLbl.ForeColor = pass ? QtechTheme.Success : QtechTheme.Error;
        Log("512-byte readback verification: " + (pass ? "PASS" : "FAILED"));
    }

    private void SaveDiskBackup()
    {
        using var dlg = new SaveFileDialog { Filter = "Binary (*.bin)|*.bin", FileName = "virtual_original_backup.bin" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        RunSafe(() =>
        {
            _device.RequireConnection();
            if (_backup is null) throw new InvalidOperationException("Create memory backup first.");
            if (File.Exists(dlg.FileName)) throw new IOException("Refusing to overwrite existing backup file.");
            File.WriteAllBytes(dlg.FileName, _backup);
            _diskBackupPath = dlg.FileName;
            Log("Original backup saved to disk: " + _diskBackupPath);
        });
    }

    private void RestoreBackup()
    {
        _device.RequireConnection();
        if (_backup is null || _diskBackupPath is null || _programResult is null || _recoveryAttempted)
            throw new UnauthorizedAccessException("Saved disk backup and verified programming required before recovery.");
        byte[] saved = File.ReadAllBytes(_diskBackupPath);
        if (!saved.SequenceEqual(_backup)) throw new InvalidDataException("Disk backup differs from original backup.");
        _recoveryAttempted = true;
        _device.SetWriteProtection(false);
        try { _device.WriteSpd(saved); } finally { _device.SetWriteProtection(true); }
        _recoveryResult = _device.VerifySpd(saved);
        _snapshot = _device.ReadSpd();
        _verifyLbl.Text = $"Original backup recovery: {(_recoveryResult.Identical ? "PASS" : "FAILED")}";
        _verifyLbl.ForeColor = _recoveryResult.Identical ? QtechTheme.Success : QtechTheme.Error;
        Log("Original backup recovery: " + (_recoveryResult.Identical ? "PASS" : "FAILED"));
    }

    private void ExportOperationReport()
    {
        if (_programResult is null || _backup is null || _expected is null) return;
        using var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "virtual_eeprom_report.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        RunSafe(() =>
        {
            if (File.Exists(dlg.FileName)) throw new IOException("Refusing to overwrite existing report.");
            var report = new
            {
                schema = "qtech-virtual-eeprom-report-v1",
                simulation_only = true,
                hardware_authorized = false,
                initial_source = _sourceName,
                intended_source = _intendedName,
                backup_sha256 = Convert.ToHexStringLower(SHA256.HashData(_backup)),
                intended_sha256 = Convert.ToHexStringLower(SHA256.HashData(_expected)),
                programming_verification = _programResult,
                recovery_attempted = _recoveryAttempted,
                recovery_verification = _recoveryResult
            };
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            Log("Operation report exported: " + dlg.FileName);
        });
    }

    private void RefreshUi()
    {
        bool conn = _device.Connected, wp = _device.WriteProtected, hasRead = _snapshot is not null, hasBackup = _backup is not null, written = _expected is not null;
        int addr = (int)_addrInput.Value;
        _connStatus.Text = "Virtual Connection: " + (conn ? "CONNECTED" : "DISCONNECTED");
        _connStatus.ForeColor = conn ? QtechTheme.Success : QtechTheme.SecondaryText;
        _sourceLbl.Text = "Initial source: " + _sourceName;
        _targetLbl.Text = "Intended image: " + (_intendedName ?? "Not loaded");
        _currentValLbl.Text = hasRead ? $"0x{_snapshot![addr]:X2}" : "Not read";
        _byteInfoLbl.Text = hasRead
            ? $"Addr 0x{addr:X3} | Dec: {_snapshot![addr]} | Bin: {Convert.ToString(_snapshot[addr], 2).PadLeft(8, '0')} | ASCII: {SpdConstants.FormatAscii(_snapshot[addr])}"
            : "Read virtual EEPROM to inspect contents.";
        _backupLbl.Text = "Original backup: " + (hasBackup ? "512 bytes preserved in memory" : "Not created");
        _diskBackupLbl.Text = "Disk backup: " + (_diskBackupPath ?? "Not saved");
        _wpCheck.Checked = wp;
        _wpCheck.Enabled = conn && hasBackup && !written;
        _connBtn.Enabled = !conn; _readBtn.Enabled = conn; _backupBtn.Enabled = conn && hasRead && !hasBackup;
        _progBtn.Enabled = conn && hasRead && hasBackup && !wp && !written && (!_importedOriginal || (_intendedImage is not null && _diskBackupPath is not null));
        _verifyBtn.Enabled = conn && written && !_recoveryAttempted;
        _discBtn.Enabled = conn;
        _importOrigBtn.Enabled = !conn; _importIntBtn.Enabled = !conn && _importedOriginal;
        _saveDiskBtn.Enabled = conn && hasBackup && _diskBackupPath is null;
        _restoreBtn.Enabled = conn && _diskBackupPath is not null && _programResult is not null && !_recoveryAttempted;
        _reportBtn.Enabled = conn && _programResult is not null;
        _addrInput.Enabled = !written; _desiredHex.Enabled = !written && !_importedOriginal;
    }
}
