using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class SpdWorkflowControl : UserControl
{
    private static readonly (string Group, (string Key, string Label)[] Fields)[] FieldGroups =
    [
        ("Product Configuration", [
            ("capacity_gib", "Target capacity (GiB)"), ("data_rate_mts", "Data rate (MT/s)"),
            ("primary_bus_width", "Primary bus width (bits)"), ("ecc_extension_width", "ECC extension width (bits)"),
            ("ranks", "Rank count"), ("dram_device_width", "DRAM device width (bits)"),
            ("dram_density_gib", "DRAM device density (Gib)"), ("dram_device_count", "DRAM device count"),
            ("dram_part_number", "DRAM IC part number")
        ]),
        ("DRAM Geometry and Package", [
            ("row_address_bits", "Row address bits"), ("column_address_bits", "Column address bits"),
            ("bank_groups", "Bank groups"), ("banks_per_group", "Banks per group"),
            ("package_type", "DRAM package type"), ("die_count", "Die count per package"),
            ("signal_loading", "Signal loading"), ("rank_mix", "Rank mix")
        ]),
        ("Electrical Configuration", [
            ("nominal_voltage_v", "Nominal voltage (V)"), ("thermal_sensor", "Thermal sensor"),
            ("supported_features", "Supported DRAM features")
        ]),
        ("Clock and Primary Timings", [
            ("tck_min_ns", "tCK minimum (ns)"), ("tck_max_ns", "tCK maximum (ns)"),
            ("cas_latencies", "Supported CAS latencies"), ("taa_ns", "tAA minimum (ns)"),
            ("trcd_ns", "tRCD minimum (ns)"), ("trp_ns", "tRP minimum (ns)"),
            ("tras_ns", "tRAS minimum (ns)"), ("trc_ns", "tRC minimum (ns)")
        ]),
        ("Refresh and Secondary Timings", [
            ("trfc1_ns", "tRFC1 minimum (ns)"), ("trfc2_ns", "tRFC2 minimum (ns)"),
            ("trfc4_ns", "tRFC4 minimum (ns)"), ("tfaw_ns", "tFAW minimum (ns)"),
            ("trrd_s_ns", "tRRD_S minimum (ns)"), ("trrd_l_ns", "tRRD_L minimum (ns)"),
            ("tccd_l_ns", "tCCD_L minimum (ns)"), ("twr_ns", "tWR minimum (ns)"),
            ("twtr_s_ns", "tWTR_S minimum (ns)"), ("twtr_l_ns", "tWTR_L minimum (ns)")
        ]),
        ("Module Mechanical Configuration", [
            ("module_height_mm", "Module height (mm)"), ("module_thickness_mm", "Module thickness (mm)"),
            ("raw_card", "Reference raw card"), ("raw_card_revision", "Raw card revision"),
            ("address_mapping", "Address mapping")
        ]),
        ("Manufacturing Information", [
            ("module_manufacturer", "Module manufacturer"), ("module_manufacturer_id", "JEDEC module manufacturer ID"),
            ("dram_manufacturer", "DRAM manufacturer"), ("dram_manufacturer_id", "JEDEC DRAM manufacturer ID"),
            ("module_part_number", "Module part number"), ("module_serial_number", "Module serial number"),
            ("manufacturing_location", "Manufacturing location"), ("manufacturing_year", "Manufacturing year"),
            ("manufacturing_week", "Manufacturing week"), ("module_revision", "Module revision"),
            ("dram_stepping", "DRAM stepping")
        ]),
        ("Engineering References", [
            ("spd_revision", "SPD specification revision"), ("jedec_reference", "JEDEC document reference"),
            ("bom_revision", "Approved BOM revision"), ("pcb_revision", "PCB revision"),
            ("engineering_notes", "Engineering notes")
        ])
    ];

    public event Action<byte[], string, string, string?>? ImageLoaded;

    private readonly Dictionary<string, TextBox> _draftFields = new();
    private readonly Label _capacityLabel;
    private readonly Label _candidateSource;
    private readonly TextBox _encodedHex;
    private readonly Label _readbackSource;
    private readonly TextBox _rawHex;
    private readonly TextBox _decoderPreview;
    private readonly ComboBox _packetSelector;
    private readonly TextBox _packetOutput;
    private readonly Button _togglePacketBtn;
    private readonly Panel _packetContent;
    private readonly Button _toggleDraftBtn;
    private readonly Panel _draftScrollPanel;

    private readonly Button _decodeBtn;
    private readonly Button _crcBtn;
    private readonly Button _exportReportBtn;
    private byte[]? _candidateImage;
    private byte[]? _readbackImage;
    private string? _readbackName;
    private DecoderBridgeResult? _lastDecodeResult;

    public SpdWorkflowControl()
    {
        Dock = DockStyle.Fill;
        BackColor = QtechTheme.Background;
        Padding = new Padding(8, 6, 8, 6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header Row
        var headerRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        headerRow.Controls.Add(QtechTheme.Heading("QTECH SPD ENCODER / DECODER WORKFLOW"), 0, 0);
        var notice = QtechTheme.SubLabel("TM4C1294 UART / I2C / SPD EEPROM | OFFLINE DEVELOPMENT ONLY", QtechTheme.Warning, true);
        notice.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        headerRow.Controls.Add(notice, 1, 0);
        root.Controls.Add(headerRow, 0, 0);

        // Serial Port Group (Locked)
        var serialGroup = QtechTheme.StyledGroup("Serial Port — Hardware Disabled (Pending Firmware and Approval)");
        serialGroup.Dock = DockStyle.Fill;
        serialGroup.AutoSize = true;
        var serialRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
        serialRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        serialRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100f));
        serialRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
        var portBox = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
        portBox.Items.Add("No hardware transport configured (Offline)");
        portBox.SelectedIndex = 0;
        var connectBtn = QtechTheme.PrimaryButton("Connect", enabled: false);
        connectBtn.Dock = DockStyle.Fill;
        var disconnectBtn = QtechTheme.PrimaryButton("Disconnect", enabled: false);
        disconnectBtn.Dock = DockStyle.Fill;
        serialRow.Controls.Add(portBox, 0, 0);
        serialRow.Controls.Add(connectBtn, 1, 0);
        serialRow.Controls.Add(disconnectBtn, 2, 0);
        serialGroup.Controls.Add(serialRow);
        root.Controls.Add(serialGroup, 0, 1);

        // Middle Split: Encoder Left / Decoder Right
        var midSplit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        midSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        midSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

        // LEFT: SPD Encoder
        var leftGroup = QtechTheme.StyledGroup("SPD Encoder");
        leftGroup.Dock = DockStyle.Fill;
        var leftLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 115f));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var configScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = QtechTheme.Background };
        var configStack = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true };

        var refBox = QtechTheme.StyledGroup("Supported Fixed Reference Profile (Encoder API)");
        refBox.Dock = DockStyle.Top;
        refBox.AutoSize = true;
        refBox.Controls.Add(QtechTheme.SubLabel(
            "DDR4 SO-DIMM | 16 GiB | 3200 MT/s | 1Rx8 | 8x 16 Gib DRAM | 64-bit Bus\r\n" +
            $"Proposed DRAM: {SpdConstants.TargetDram} | Proposed EEPROM: {SpdConstants.TargetEeprom} | Controller: {SpdConstants.TargetController}\r\n" +
            "512-byte provisional SPD via native Encoder/CSharp/src/EncoderApi.cs (parity-checked with Python) (Production & Physical Programming: FALSE)"));
        configStack.Controls.Add(refBox);

        _capacityLabel = QtechTheme.SubLabel("Live Draft Capacity Calculator: 16 GiB (8 x 16 Gib, 64-bit, 1Rx8) — PASS", QtechTheme.Success, true);
        _capacityLabel.Margin = new Padding(2, 6, 2, 4);
        configStack.Controls.Add(_capacityLabel);

        _toggleDraftBtn = QtechTheme.PrimaryButton("Show Editable Draft Engineering Fields (59 Parameters)");
        _toggleDraftBtn.Dock = DockStyle.Top;
        configStack.Controls.Add(_toggleDraftBtn);

        _draftScrollPanel = new Panel { Dock = DockStyle.Top, AutoSize = true, Visible = false, Padding = new Padding(0, 4, 0, 4) };
        var draftInner = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true };
        foreach (var (groupTitle, fields) in FieldGroups)
        {
            var g = QtechTheme.StyledGroup(groupTitle);
            g.Dock = DockStyle.Top;
            g.AutoSize = true;
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            int row = 0;
            foreach (var (key, label) in fields)
            {
                grid.Controls.Add(QtechTheme.SubLabel(label), 0, row);
                var tb = new TextBox { Dock = DockStyle.Fill, Font = QtechTheme.UiFont, BorderStyle = BorderStyle.FixedSingle };
                tb.TextChanged += (_, _) => RecalculateDraftCapacity();
                _draftFields[key] = tb;
                grid.Controls.Add(tb, 1, row);
                row++;
            }
            g.Controls.Add(grid);
            draftInner.Controls.Add(g);
        }
        PopulateDefaultDraftValues();
        _draftScrollPanel.Controls.Add(draftInner);
        configStack.Controls.Add(_draftScrollPanel);

        _toggleDraftBtn.Click += (_, _) =>
        {
            _draftScrollPanel.Visible = !_draftScrollPanel.Visible;
            _toggleDraftBtn.Text = _draftScrollPanel.Visible
                ? "Hide Editable Draft Engineering Fields (59 Parameters)"
                : "Show Editable Draft Engineering Fields (59 Parameters)";
        };

        configScroll.Controls.Add(configStack);
        leftLayout.Controls.Add(configScroll, 0, 0);

        _candidateSource = QtechTheme.SubLabel("Encoded candidate: Not loaded — click 'Generate Reference SPD' or import an offline BIN.");
        _candidateSource.Margin = new Padding(0, 4, 0, 4);
        leftLayout.Controls.Add(_candidateSource, 0, 1);

        var candButtons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
        candButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        candButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        var genRefBtn = QtechTheme.PrimaryButton("Generate Reference SPD");
        genRefBtn.Dock = DockStyle.Fill;
        genRefBtn.Click += (_, _) => GenerateReferenceSpd();
        var importCandBtn = QtechTheme.PrimaryButton("Import Candidate BIN");
        importCandBtn.Dock = DockStyle.Fill;
        importCandBtn.Click += (_, _) => ImportBinary(isCandidate: true);
        candButtons.Controls.Add(genRefBtn, 0, 0);
        candButtons.Controls.Add(importCandBtn, 1, 0);
        leftLayout.Controls.Add(candButtons, 0, 2);

        _encodedHex = QtechTheme.MonoReadOnlyBox("Encoded data - 512 bytes");
        _encodedHex.Dock = DockStyle.Fill;
        leftLayout.Controls.Add(_encodedHex, 0, 3);

        var writeBtn = QtechTheme.PrimaryButton("SPD WRITE (Hardware Disabled)", enabled: false);
        writeBtn.Dock = DockStyle.Fill;
        leftLayout.Controls.Add(writeBtn, 0, 4);
        leftLayout.Controls.Add(QtechTheme.SubLabel($"TX: {SpdProtocol.WriteRequestSize} bytes | RX: {SpdProtocol.WriteResponseSize} bytes (proposed — offline preview only)", QtechTheme.SecondaryText), 0, 5);
        leftGroup.Controls.Add(leftLayout);
        midSplit.Controls.Add(leftGroup, 0, 0);

        // RIGHT: SPD Decoder
        var rightGroup = QtechTheme.StyledGroup("SPD Decoder");
        rightGroup.Dock = DockStyle.Fill;
        var rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 115f));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var decBtns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, AutoSize = true };
        decBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        decBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        var refreshDecBtn = QtechTheme.PrimaryButton("Refresh Imported SPD");
        refreshDecBtn.Dock = DockStyle.Fill;
        refreshDecBtn.Click += (_, _) => RunIndependentDecoder();
        _decodeBtn = QtechTheme.PrimaryButton("Decode SPD", enabled: false);
        _decodeBtn.Dock = DockStyle.Fill;
        _decodeBtn.Click += (_, _) => RunIndependentDecoder();
        _crcBtn = QtechTheme.PrimaryButton("Validate CRC", enabled: false);
        _crcBtn.Dock = DockStyle.Fill;
        _crcBtn.Click += (_, _) => ValidateDecoderCrc();
        _exportReportBtn = QtechTheme.PrimaryButton("Export Report", enabled: false);
        _exportReportBtn.Dock = DockStyle.Fill;
        _exportReportBtn.Click += (_, _) => ExportDecoderReport();
        decBtns.Controls.Add(refreshDecBtn, 0, 0);
        decBtns.Controls.Add(_decodeBtn, 1, 0);
        decBtns.Controls.Add(_crcBtn, 0, 1);
        decBtns.Controls.Add(_exportReportBtn, 1, 1);
        rightLayout.Controls.Add(decBtns, 0, 0);

        _decoderPreview = QtechTheme.MonoReadOnlyBox();
        _decoderPreview.Dock = DockStyle.Fill;
        _decoderPreview.Text = "No SPD image loaded. Generate Reference SPD or import a 512-byte BIN.\r\nEngineer 2 independent Decoder ready (offline only, not production approved).";
        rightLayout.Controls.Add(_decoderPreview, 0, 1);

        _readbackSource = QtechTheme.SubLabel("Readback image: Not loaded");
        _readbackSource.Margin = new Padding(0, 4, 0, 4);
        rightLayout.Controls.Add(_readbackSource, 0, 2);

        var importRawBtn = QtechTheme.PrimaryButton("Import Raw BIN");
        importRawBtn.Dock = DockStyle.Fill;
        importRawBtn.Click += (_, _) => ImportBinary(isCandidate: false);
        rightLayout.Controls.Add(importRawBtn, 0, 3);

        _rawHex = QtechTheme.MonoReadOnlyBox("Read raw HEX data - 512 bytes");
        _rawHex.Dock = DockStyle.Fill;
        rightLayout.Controls.Add(_rawHex, 0, 4);

        var readFooter = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };
        var readBtn = QtechTheme.PrimaryButton("SPD READ (Hardware Disabled)", enabled: false);
        readBtn.Dock = DockStyle.Fill;
        readFooter.Controls.Add(readBtn, 0, 0);
        readFooter.Controls.Add(QtechTheme.SubLabel($"TX: {SpdProtocol.ReadRequestSize} bytes | RX: {SpdProtocol.ReadResponseSize} bytes (proposed — offline preview only)", QtechTheme.SecondaryText), 0, 1);
        rightLayout.Controls.Add(readFooter, 0, 5);
        rightGroup.Controls.Add(rightLayout);
        midSplit.Controls.Add(rightGroup, 1, 0);

        root.Controls.Add(midSplit, 0, 2);

        // Collapsible UART Packet Monitor
        var packetGroup = QtechTheme.StyledGroup("UART Packet Monitor — Offline Preview (Not Transmitted)");
        packetGroup.Dock = DockStyle.Fill;
        packetGroup.AutoSize = true;
        var packetStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };
        _togglePacketBtn = QtechTheme.PrimaryButton("Show Packet Details");
        _togglePacketBtn.Dock = DockStyle.Fill;
        packetStack.Controls.Add(_togglePacketBtn, 0, 0);

        _packetContent = new Panel { Dock = DockStyle.Top, Height = 145, Visible = false, Padding = new Padding(0, 4, 0, 0) };
        _packetSelector = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        _packetSelector.Items.AddRange([
            "Write SPD request", "Write SPD response", "Read SPD request",
            "Read SPD response", "Ping request", "Ping response - example"
        ]);
        _packetSelector.SelectedIndex = 0;
        _packetSelector.SelectedIndexChanged += (_, _) => RefreshPacketPreview();
        _packetOutput = QtechTheme.MonoReadOnlyBox();
        _packetOutput.Dock = DockStyle.Fill;
        _packetContent.Controls.Add(_packetOutput);
        _packetContent.Controls.Add(_packetSelector);
        packetStack.Controls.Add(_packetContent, 0, 1);

        _togglePacketBtn.Click += (_, _) =>
        {
            _packetContent.Visible = !_packetContent.Visible;
            _togglePacketBtn.Text = _packetContent.Visible ? "Hide Packet Details" : "Show Packet Details";
            if (_packetContent.Visible) RefreshPacketPreview();
        };

        packetGroup.Controls.Add(packetStack);
        root.Controls.Add(packetGroup, 0, 3);

        Controls.Add(root);
        RefreshPacketPreview();
    }

    public int DraftFieldCount => _draftFields.Count;

    public void GenerateReferenceSpd()
    {
        try
        {
            var result = NativeCSharpEncoderBridge.GenerateReference();
            _candidateImage = result.SpdData;
            _encodedHex.Text = SpdConstants.FormatHexDump(result.SpdData);
            var stats = SpdCrc.ComputeStatistics(result.SpdData);
            var crc = SpdCrc.InspectCrc(result.SpdData);
            string crcFirst = crc.ToDisplayString().Split(Environment.NewLine)[0];
            _candidateSource.Text =
                $"C# Encoder API {result.ApiVersion} (native DLL, fixed ref, NOT draft) | {result.TotalParameterChecks} checks: PASS | {crcFirst}\r\n" +
                $"SHA-256: {stats.Sha256}";
            _decodeBtn.Enabled = true;
            _crcBtn.Enabled = true;
            RefreshPacketPreview();
            ImageLoaded?.Invoke(result.SpdData, "Candidate", "Generated reference", result.RawReportJson);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Reference Generation Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ImportBinary(bool isCandidate)
    {
        using var dlg = new OpenFileDialog { Filter = "SPD Binary (*.bin;*.spd)|*.bin;*.spd|All Files (*.*)|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            byte[] data = SpdComparison.ReadBinaryFile(dlg.FileName, requireDdr4: true);
            string name = Path.GetFileName(dlg.FileName);
            var stats = SpdCrc.ComputeStatistics(data);
            string crcFirst = SpdCrc.InspectCrc(data).ToDisplayString().Split(Environment.NewLine)[0];

            if (isCandidate)
            {
                _candidateImage = data;
                _encodedHex.Text = SpdConstants.FormatHexDump(data);
                _candidateSource.Text = $"Imported candidate: {name} | 512 bytes | {crcFirst}\r\nSHA-256: {stats.Sha256}";
                ImageLoaded?.Invoke(data, "Candidate", name, null);
            }
            else
            {
                _readbackImage = data;
                _readbackName = name;
                _rawHex.Text = SpdConstants.FormatHexDump(data);
                _readbackSource.Text = $"Imported readback: {name} | Offline (not UART RX) | {crcFirst}\r\nSHA-256: {stats.Sha256}";
                _decodeBtn.Enabled = true;
                _crcBtn.Enabled = true;
                RunIndependentDecoder();
                ImageLoaded?.Invoke(data, "Readback", name, null);
            }
            RefreshPacketPreview();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "SPD Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private (byte[]? Data, string Name) GetActiveDecoderSource() =>
        _readbackImage is not null
            ? (_readbackImage, _readbackName ?? "Readback BIN")
            : (_candidateImage, "Generated Reference SPD");

    public void RunIndependentDecoder()
    {
        var (data, name) = GetActiveDecoderSource();
        if (data is null)
        {
            _decoderPreview.Text = "No SPD image loaded. Generate Reference SPD or import a 512-byte BIN.";
            _exportReportBtn.Enabled = false;
            return;
        }
        try
        {
            _lastDecodeResult = PythonEncoderBridge.DecodeImage(data, name);
            _decoderPreview.Text = _lastDecodeResult.FormattedReport.Replace("\n", "\r\n");
            _decodeBtn.Enabled = true;
            _crcBtn.Enabled = true;
            _exportReportBtn.Enabled = true;
        }
        catch (Exception ex)
        {
            _lastDecodeResult = null;
            _exportReportBtn.Enabled = false;
            _decoderPreview.Text = "DECODER ERROR: " + ex.Message;
        }
    }

    private void ValidateDecoderCrc()
    {
        RunIndependentDecoder();
        if (_lastDecodeResult is null) return;
        var r = _lastDecodeResult;
        _decoderPreview.Text = string.Join("\r\n", [
            "CRC VERIFICATION (Engineer 2 Decoder)",
            "================================================",
            $"BASE CRC: {(r.BaseCrcValid ? "PASS" : "FAIL")}",
            $"Stored: 0x{r.BaseStoredCrc:X4}",
            $"Calculated: 0x{r.BaseCalculatedCrc:X4}",
            "",
            $"MODULE CRC: {(r.ModuleCrcValid ? "PASS" : "FAIL")}",
            $"Stored: 0x{r.ModuleStoredCrc:X4}",
            $"Calculated: 0x{r.ModuleCalculatedCrc:X4}",
            "",
            "CRC PASS does not establish production approval."
        ]);
    }

    private void ExportDecoderReport()
    {
        RunIndependentDecoder();
        var (data, _) = GetActiveDecoderSource();
        if (_lastDecodeResult is null || data is null) return;

        using var dlg = new SaveFileDialog
        {
            Title = "Export Independent Decoder Report",
            FileName = "qtech_decoder_report.txt",
            Filter = "Complete 512-Byte Text Report (*.txt)|*.txt|JSON Report (*.json)|*.json"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (File.Exists(dlg.FileName))
                throw new IOException("Refusing to overwrite existing file: " + dlg.FileName);
            string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            string content = ext == ".json"
                ? _lastDecodeResult.RawReportJson
                : _lastDecodeResult.Complete512ByteTxtReport;
            File.WriteAllText(dlg.FileName, content);
            MessageBox.Show(this, $"Report exported:\r\n{dlg.FileName}", "Report Exported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Export Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RefreshPacketPreview()
    {
        int idx = _packetSelector.SelectedIndex;
        _packetOutput.Text = idx switch
        {
            0 => _candidateImage is null
                ? "Generate or import a candidate SPD first.\r\nExpected write frame: 517 bytes."
                : SpdProtocol.DescribeOfflineFrame("WRITE SPD request", SpdProtocol.BuildWriteRequest(_candidateImage)),
            1 => SpdProtocol.DescribeOfflineFrame("WRITE success response - example", SpdProtocol.BuildPacket(SpdProtocol.WriteId, [1], PacketDirection.Response))
                 + "\r\n\r\n"
                 + SpdProtocol.DescribeOfflineFrame("WRITE failure response - example", SpdProtocol.BuildPacket(SpdProtocol.WriteId, [2], PacketDirection.Response)),
            2 => SpdProtocol.DescribeOfflineFrame("READ SPD request", SpdProtocol.BuildReadRequest()),
            3 => _readbackImage is null
                ? "Import a readback sample first.\r\nExpected read response: 517 bytes."
                : SpdProtocol.DescribeOfflineFrame("READ response - simulated from imported file", SpdProtocol.BuildPacket(SpdProtocol.ReadId, _readbackImage, PacketDirection.Response)),
            4 => SpdProtocol.DescribeOfflineFrame("PING request", SpdProtocol.BuildPingRequest()),
            _ => SpdProtocol.DescribeOfflineFrame("PING version response - example", SpdProtocol.BuildPacket(SpdProtocol.PingId, [1], PacketDirection.Response))
        };
    }

    private void PopulateDefaultDraftValues()
    {
        _draftFields["capacity_gib"].Text = "16";
        _draftFields["data_rate_mts"].Text = "3200";
        _draftFields["primary_bus_width"].Text = "64";
        _draftFields["ecc_extension_width"].Text = "0";
        _draftFields["ranks"].Text = "1";
        _draftFields["dram_device_width"].Text = "8";
        _draftFields["dram_density_gib"].Text = "16";
        _draftFields["dram_device_count"].Text = "8";
        _draftFields["dram_part_number"].Text = SpdConstants.TargetDram;
    }

    private void RecalculateDraftCapacity()
    {
        if (int.TryParse(_draftFields["primary_bus_width"].Text, out int bus) &&
            int.TryParse(_draftFields["dram_device_width"].Text, out int width) && width > 0 &&
            int.TryParse(_draftFields["ranks"].Text, out int ranks) &&
            int.TryParse(_draftFields["dram_density_gib"].Text, out int density) &&
            int.TryParse(_draftFields["capacity_gib"].Text, out int target))
        {
            int devices = (bus / width) * ranks;
            double capacity = (density / 8.0) * devices;
            bool match = Math.Abs(capacity - target) < 0.001;
            _capacityLabel.Text = $"Live Draft Capacity Calculator: {capacity:0.##} GiB ({devices} devices) vs Target {target} GiB — {(match ? "MATCH" : "MISMATCH")}";
            _capacityLabel.ForeColor = match ? QtechTheme.Success : QtechTheme.Error;
        }
        else
        {
            _capacityLabel.Text = "Live Draft Capacity Calculator: Enter numeric organization parameters.";
            _capacityLabel.ForeColor = QtechTheme.SecondaryText;
        }
    }
}
