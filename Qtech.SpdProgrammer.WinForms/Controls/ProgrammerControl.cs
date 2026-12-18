using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms.Controls;

public sealed class ProgrammerControl : UserControl
{
    public ProgrammerControl()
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

        root.Controls.Add(QtechTheme.Heading("DDR4 SPD Physical EEPROM Programmer — DISABLED"), 0, 0);

        var safetyGroup = QtechTheme.StyledGroup("Proposed Physical Hardware Path (Not Verified / Not Authorized)");
        safetyGroup.Dock = DockStyle.Fill;
        safetyGroup.AutoSize = true;
        var safetyStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoSize = true };
        safetyStack.Controls.Add(QtechTheme.SubLabel(
            "PHYSICAL PROGRAMMING DISABLED | Production Authorization: FALSE | Physical Programming Authorization: FALSE",
            QtechTheme.Error, true));
        safetyStack.Controls.Add(QtechTheme.SubLabel(
            $"Proposed controller: {SpdConstants.TargetController} (UART-to-I2C bridge — firmware integration pending)\r\n" +
            $"Proposed target EEPROM: {SpdConstants.TargetEeprom} (512-byte DDR4 SPD EEPROM)\r\n" +
            "Connection: DISCONNECTED | Addressing, voltage, page switching and write protection are not yet verified."));
        safetyStack.Controls.Add(QtechTheme.SubLabel(
            "Offline Simulation Separation: Physical controls below are locked until hardware qualification is complete. " +
            "Use the 'Virtual EEPROM' tab for simulated read, backup, program, verify, and restore workflows.",
            QtechTheme.Primary, true));
        safetyGroup.Controls.Add(safetyStack);
        root.Controls.Add(safetyGroup, 0, 1);

        var ctrlGroup = QtechTheme.StyledGroup("Physical Programmer Controls (Locked)");
        ctrlGroup.Dock = DockStyle.Fill;
        ctrlGroup.AutoSize = true;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, AutoSize = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        string[] actions =
        [
            "Connect Programmer", "Detect EEPROM",
            "Read 512 Bytes", "Save Original Backup",
            "Check Write Protection", "Program EEPROM",
            "Verify Readback", "Disconnect Programmer"
        ];
        for (int i = 0; i < actions.Length; i++)
        {
            var b = QtechTheme.PrimaryButton(actions[i], enabled: false);
            b.Dock = DockStyle.Fill;
            grid.Controls.Add(b, i % 2, i / 2);
        }
        ctrlGroup.Controls.Add(grid);
        root.Controls.Add(ctrlGroup, 0, 2);

        var logGroup = QtechTheme.StyledGroup("Physical Operation Log");
        logGroup.Dock = DockStyle.Fill;
        var log = QtechTheme.MonoReadOnlyBox();
        log.Dock = DockStyle.Fill;
        log.Text =
            "OFFLINE MODE — PHYSICAL HARDWARE LOCKED\r\n" +
            $"Proposed controller: {SpdConstants.TargetController} UART/I2C (Engineer 4 integration pending).\r\n" +
            $"Proposed EEPROM: {SpdConstants.TargetEeprom} (unverified; not presented as supported).\r\n" +
            "EEPROM read and write controls are permanently disabled in this build.\r\n" +
            "No physical hardware operation can be performed.";
        logGroup.Controls.Add(log);
        root.Controls.Add(logGroup, 0, 3);

        root.Controls.Add(QtechTheme.SubLabel(
            "Physical programming requires qualified TM4C1294 firmware, verified M34E04-FMC9TG bring-up, approved SPD data, and readback verification.",
            QtechTheme.SecondaryText), 0, 4);
        Controls.Add(root);
    }
}
