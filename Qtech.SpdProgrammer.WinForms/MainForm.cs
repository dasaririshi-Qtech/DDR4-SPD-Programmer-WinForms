using Qtech.SpdProgrammer.Core;
using Qtech.SpdProgrammer.WinForms.Controls;

namespace Qtech.SpdProgrammer.WinForms;

public sealed class MainForm : Form
{
    public MainForm()
    {
        Text = SpdConstants.ApplicationTitle;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = QtechTheme.UiFont;
        BackColor = QtechTheme.Background;
        ForeColor = QtechTheme.Text;
        MinimumSize = new Size(1000, 720);
        Size = new Size(1380, 880);
        StartPosition = FormStartPosition.CenterScreen;

        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(6, 5, 6, 4)
        };
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // 1. Compact Dark-Teal Header
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = QtechTheme.Primary,
            ColumnCount = 2,
            Padding = new Padding(12, 6, 12, 6),
            AutoSize = true
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 85f));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15f));
        var brandStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, BackColor = Color.Transparent, Margin = Padding.Empty };
        brandStack.Controls.Add(new Label { Text = SpdConstants.CompanyName, Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = Color.White, AutoSize = true });
        brandStack.Controls.Add(new Label { Text = "SPD EEPROM Programmer V2.0 (C# WinForms) | Firmware && Memory R&&D", Font = new Font("Segoe UI", 9.5f), ForeColor = ColorTranslator.FromHtml("#D4E6E2"), AutoSize = true });
        header.Controls.Add(brandStack, 0, 0);
        var ddrBadge = new Label
        {
            Text = "DDR4",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Padding = new Padding(8, 4, 8, 4)
        };
        header.Controls.Add(ddrBadge, 1, 0);
        shell.Controls.Add(header, 0, 0);

        // 2. Hardware Profile Panel
        var hwPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = QtechTheme.Panel,
            BorderStyle = BorderStyle.FixedSingle,
            ColumnCount = 4,
            RowCount = 2,
            Padding = new Padding(10, 4, 10, 4),
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 2)
        };
        hwPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hwPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        hwPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hwPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        hwPanel.Controls.Add(QtechTheme.SubLabel("Target EEPROM:", QtechTheme.SecondaryText, true), 0, 0);
        hwPanel.Controls.Add(QtechTheme.SubLabel(SpdConstants.TargetEeprom, QtechTheme.Primary, true), 1, 0);
        hwPanel.Controls.Add(QtechTheme.SubLabel("Target DRAM:", QtechTheme.SecondaryText, true), 2, 0);
        hwPanel.Controls.Add(QtechTheme.SubLabel(SpdConstants.TargetDram, QtechTheme.Primary, true), 3, 0);
        var hwNote = QtechTheme.SubLabel("Proposed hardware profile — BOM and datasheet verification pending. Production & physical programming: FALSE.", QtechTheme.Warning, true);
        hwPanel.Controls.Add(hwNote, 0, 1); hwPanel.SetColumnSpan(hwNote, 4);
        shell.Controls.Add(hwPanel, 0, 1);

        // 3. Offline Safety Bar
        var safetyPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = QtechTheme.Panel,
            BorderStyle = BorderStyle.FixedSingle,
            ColumnCount = 2,
            Padding = new Padding(10, 3, 10, 3),
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 4)
        };
        safetyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        safetyPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        safetyPanel.Controls.Add(QtechTheme.SubLabel("OFFLINE DEVELOPMENT MODE", QtechTheme.Warning, true), 0, 0);
        var discLbl = QtechTheme.SubLabel("Disconnected", QtechTheme.Warning, true);
        discLbl.Anchor = AnchorStyles.Right;
        safetyPanel.Controls.Add(discLbl, 1, 0);
        shell.Controls.Add(safetyPanel, 0, 2);

        // 4. Seven Industrial Tabs (Owner-Drawn QTECH Dark Teal)
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            DrawMode = TabDrawMode.OwnerDrawFixed,
            SizeMode = TabSizeMode.Fixed,
            ItemSize = new Size(138, 30),
            Font = QtechTheme.UiBold
        };
        tabs.DrawItem += (_, e) =>
        {
            bool selected = e.Index == tabs.SelectedIndex;
            using var back = new SolidBrush(selected ? QtechTheme.Primary : QtechTheme.Panel);
            using var border = new Pen(QtechTheme.Border);
            e.Graphics.FillRectangle(back, e.Bounds);
            e.Graphics.DrawRectangle(border, e.Bounds);
            TextRenderer.DrawText(
                e.Graphics,
                tabs.TabPages[e.Index].Text,
                QtechTheme.UiBold,
                e.Bounds,
                selected ? Color.White : QtechTheme.Primary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };

        var workflow = new SpdWorkflowControl();
        var viewer = new SpdViewerControl();
        var programmer = new ProgrammerControl();
        var comparison = new SpdComparisonControl();
        var integration = new SystemIntegrationControl();
        var virtualEeprom = new VirtualEepromControl();
        var memoryMap = new SpdMemoryMapControl(() => (viewer.CurrentData, viewer.CurrentFileName));

        workflow.ImageLoaded += (data, role, name, reportJson) =>
        {
            memoryMap.SetImage(data, role, name, reportJson);
            if (role == "Readback") viewer.LoadData(data, name);
        };

        void AddTab(string title, Control control)
        {
            var page = new TabPage(title) { BackColor = QtechTheme.Background };
            page.Controls.Add(control);
            tabs.TabPages.Add(page);
        }

        AddTab("SPD Workflow", workflow);
        AddTab("SPD Viewer", viewer);
        AddTab("Programmer", programmer);
        AddTab("SPD Comparison", comparison);
        AddTab("System Integration", integration);
        AddTab("Virtual EEPROM", virtualEeprom);
        AddTab("SPD Memory Map", memoryMap);

        shell.Controls.Add(tabs, 0, 3);

        // 5. Status Bar
        var statusStrip = new StatusStrip { BackColor = QtechTheme.Primary, SizingGrip = false };
        statusStrip.Items.Add(new ToolStripStatusLabel("Ready — Offline mode | Physical programming disabled") { ForeColor = Color.White, Spring = true, TextAlign = ContentAlignment.MiddleLeft });
        statusStrip.Items.Add(new ToolStripStatusLabel("V2.0 WinForms | .NET") { ForeColor = Color.White });
        shell.Controls.Add(statusStrip, 0, 4);

        Controls.Add(shell);
    }
}
