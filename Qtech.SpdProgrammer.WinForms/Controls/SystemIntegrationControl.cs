using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class SystemIntegrationControl : UserControl
{
    private readonly TableLayoutPanel _cardsPanel;

    public SystemIntegrationControl()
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

        root.Controls.Add(QtechTheme.Heading("QTECH System Integration Status"), 0, 0);
        root.Controls.Add(QtechTheme.SubLabel("Distinguishes static source availability, verified offline runtime operation, and pending integration. Never executes backend files."), 0, 1);

        var refreshBtn = QtechTheme.PrimaryButton("Refresh Backend Status");
        refreshBtn.Dock = DockStyle.Fill;
        refreshBtn.Click += (_, _) => RefreshStatus();
        root.Controls.Add(refreshBtn, 0, 2);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = QtechTheme.Background };
        _cardsPanel = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true };
        scroll.Controls.Add(_cardsPanel);
        root.Controls.Add(scroll, 0, 3);

        root.Controls.Add(QtechTheme.SubLabel(
            "Physical UART/I2C transport: DISABLED | EEPROM programming authorization: FALSE | Production authorization: FALSE",
            QtechTheme.Warning, true), 0, 4);

        Controls.Add(root);
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        _cardsPanel.SuspendLayout();
        _cardsPanel.Controls.Clear();

        var guiCard = QtechTheme.StyledGroup("GUI and PC-Side Protocol Engine — Engineer 3 (Verified Offline)");
        guiCard.Dock = DockStyle.Top;
        guiCard.AutoSize = true;
        guiCard.Controls.Add(QtechTheme.SubLabel(
            "Application: QTECH SPD EEPROM Programmer V2.0 (C# .NET WinForms, 7 tabs active)\r\n" +
            "Verified runtime: Native C# Encoder (Encoder/CSharp/QTech.DDR4.Encoder.csproj) + Python Encoder bridge, Interactive 16x32 Byte Inspector, " +
            "Virtual EEPROM simulation, SPD Comparison, and PC-side UART protocol engine (SpdProtocol.cs — offline preview only).\r\n" +
            "Verified runtime also includes Engineer 2 Independent Decoder (GUI/decoder_bridge.py).\r\n" +
            "Pending integration: Physical TM4C1294 serial/I2C transport, UART protocol alignment, and hardware/production authorization."));
        _cardsPanel.Controls.Add(guiCard);

        foreach (var r in PythonEncoderBridge.InspectBackendsStatic())
        {
            var card = QtechTheme.StyledGroup($"{r.ModuleName} | {r.Owner}");
            card.Dock = DockStyle.Top;
            card.AutoSize = true;
            string foundLines = r.FoundFunctions.Count == 0
                ? "None"
                : string.Join("\r\n", r.FoundFunctions.Select(kv => $"  {kv.Key}: {string.Join(", ", kv.Value)}"));
            string missing = r.MissingFunctions.Count == 0 ? "None" : string.Join(", ", r.MissingFunctions);
            card.Controls.Add(QtechTheme.SubLabel(
                $"Source Availability: {r.Status}\r\n" +
                $"Python source files scanned: {r.PythonFileCount}\r\n" +
                $"Detected public functions:\r\n{foundLines}\r\n" +
                $"Missing expected functions: {missing}\r\n" +
                $"Runtime Status: {r.RuntimeSummary}\r\n" +
                $"Pending Integration: {r.PendingSummary}"));
            _cardsPanel.Controls.Add(card);
        }

        _cardsPanel.ResumeLayout();
    }
}
