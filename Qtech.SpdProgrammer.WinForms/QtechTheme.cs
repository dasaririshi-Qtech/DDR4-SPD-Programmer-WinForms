using Qtech.SpdProgrammer.Core;

namespace Qtech.SpdProgrammer.WinForms;

public sealed class BufferedGrid : DataGridView
{
    public BufferedGrid() => DoubleBuffered = true;
}

public static class QtechTheme
{
    public static readonly Color Background = ColorTranslator.FromHtml(SpdConstants.ColorBackground);
    public static readonly Color Primary = ColorTranslator.FromHtml(SpdConstants.ColorPrimary);
    public static readonly Color PrimaryHover = ColorTranslator.FromHtml(SpdConstants.ColorPrimaryHover);
    public static readonly Color Panel = ColorTranslator.FromHtml(SpdConstants.ColorPanel);
    public static readonly Color Border = ColorTranslator.FromHtml(SpdConstants.ColorBorder);
    public static readonly Color Text = ColorTranslator.FromHtml(SpdConstants.ColorText);
    public static readonly Color SecondaryText = ColorTranslator.FromHtml(SpdConstants.ColorSecondaryText);
    public static readonly Color Success = ColorTranslator.FromHtml(SpdConstants.ColorSuccess);
    public static readonly Color Warning = ColorTranslator.FromHtml(SpdConstants.ColorWarning);
    public static readonly Color Error = ColorTranslator.FromHtml(SpdConstants.ColorError);
    public static readonly Color CellNonZero = ColorTranslator.FromHtml(SpdConstants.ColorCellNonZero);
    public static readonly Color CellZero = ColorTranslator.FromHtml(SpdConstants.ColorCellZero);
    public static readonly Color DiffBack = ColorTranslator.FromHtml(SpdConstants.ColorDiffBackground);
    public static readonly Color DiffFore = ColorTranslator.FromHtml(SpdConstants.ColorDiffForeground);
    public static readonly Color DisabledBack = ColorTranslator.FromHtml("#E8EEEC");
    public static readonly Color DisabledFore = ColorTranslator.FromHtml("#85938F");

    public static readonly Font UiFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font UiBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font HeadingFont = new("Segoe UI", 12.5f, FontStyle.Bold);
    public static readonly Font MonoFont = new("Consolas", 9.5f, FontStyle.Regular);
    public static readonly Font GridFont = new("Segoe UI", 8.5f, FontStyle.Regular);

    public static Label Heading(string text) => new()
    {
        Text = text,
        Font = HeadingFont,
        ForeColor = Primary,
        AutoSize = true,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 4)
    };

    public static Label SubLabel(string text, Color? fore = null, bool bold = false) => new()
    {
        Text = text,
        Font = bold ? UiBold : UiFont,
        ForeColor = fore ?? Text,
        AutoSize = true,
        UseMnemonic = false
    };

    public static Button PrimaryButton(string text, bool enabled = true)
    {
        var btn = new Button
        {
            Text = text,
            Font = UiBold,
            FlatStyle = FlatStyle.Flat,
            Height = 32,
            AutoSize = false,
            Cursor = enabled ? Cursors.Hand : Cursors.Default,
            Enabled = enabled,
            UseMnemonic = false
        };
        btn.FlatAppearance.BorderSize = 1;
        ApplyButtonState(btn);
        btn.EnabledChanged += (_, _) => ApplyButtonState(btn);
        btn.MouseEnter += (_, _) => { if (btn.Enabled) btn.BackColor = PrimaryHover; };
        btn.MouseLeave += (_, _) => ApplyButtonState(btn);
        return btn;
    }

    public static void ApplyButtonState(Button btn)
    {
        if (btn.Enabled)
        {
            btn.BackColor = Primary;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = Primary;
        }
        else
        {
            btn.BackColor = DisabledBack;
            btn.ForeColor = DisabledFore;
            btn.FlatAppearance.BorderColor = Border;
        }
    }

    public static TextBox MonoReadOnlyBox(string placeholder = "") => new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Font = MonoFont,
        BackColor = Panel,
        ForeColor = Text,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = placeholder
    };

    public static GroupBox StyledGroup(string title) => new()
    {
        Text = title.Replace("&", "&&"),
        Font = UiBold,
        ForeColor = Primary,
        BackColor = Background,
        Padding = new Padding(8, 6, 8, 8)
    };

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Background;
        grid.GridColor = Border;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.EnableHeadersVisualStyles = false;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.MultiSelect = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#E8F0EE");
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Primary;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.RowHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#E8F0EE");
        grid.RowHeadersDefaultCellStyle.ForeColor = Primary;
        grid.RowHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        grid.DefaultCellStyle.Font = GridFont;
        grid.DefaultCellStyle.SelectionBackColor = Primary;
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
    }
}
