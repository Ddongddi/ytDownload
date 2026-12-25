using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(243, 246, 249);
    public static readonly Color Surface = Color.FromArgb(255, 255, 255);
    public static readonly Color SurfaceMuted = Color.FromArgb(248, 250, 252);
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color BorderStrong = Color.FromArgb(203, 213, 225);
    public static readonly Color Divider = Color.FromArgb(238, 242, 246);

    public static readonly Color Ink = Color.FromArgb(15, 23, 42);
    public static readonly Color InkSecondary = Color.FromArgb(71, 85, 105);
    public static readonly Color InkMuted = Color.FromArgb(148, 163, 184);

    public static readonly Color Accent = Color.FromArgb(15, 118, 110);
    public static readonly Color AccentHover = Color.FromArgb(13, 100, 93);
    public static readonly Color AccentPressed = Color.FromArgb(17, 94, 89);
    public static readonly Color AccentSoft = Color.FromArgb(234, 247, 245);
    public static readonly Color AccentBorder = Color.FromArgb(153, 216, 208);

    public static readonly Color SuccessBg = Color.FromArgb(220, 252, 231);
    public static readonly Color SuccessFg = Color.FromArgb(21, 128, 61);
    public static readonly Color WarningBg = Color.FromArgb(254, 243, 199);
    public static readonly Color WarningFg = Color.FromArgb(180, 83, 9);
    public static readonly Color DangerBg = Color.FromArgb(254, 226, 226);
    public static readonly Color DangerFg = Color.FromArgb(185, 28, 28);
    public static readonly Color DangerHover = Color.FromArgb(254, 242, 242);
    public static readonly Color DangerBorder = Color.FromArgb(252, 165, 165);
    public static readonly Color NeutralBg = Color.FromArgb(241, 245, 249);
    public static readonly Color NeutralFg = Color.FromArgb(71, 85, 105);

    public static readonly Color DisabledBg = Color.FromArgb(248, 250, 252);
    public static readonly Color DisabledFg = Color.FromArgb(148, 163, 184);
    public static readonly Color DisabledBorder = Color.FromArgb(226, 232, 240);

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (d <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        var arc = new Rectangle(bounds.Location, new Size(d, d));
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - d;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - d;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void ApplyWindowChrome(Form form)
    {
        try
        {
            int captionColor = ColorTranslator.ToWin32(Canvas);
            int textColor = ColorTranslator.ToWin32(Ink);
            DwmSetWindowAttribute(form.Handle, 35, ref captionColor, sizeof(int));
            DwmSetWindowAttribute(form.Handle, 36, ref textColor, sizeof(int));
        }
        catch (Exception) { }
    }

    public static Icon CreateAppIcon()
    {
        using (var bmp = new Bitmap(64, 64))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            var rect = new Rectangle(4, 4, 56, 56);
            using (var path = RoundedRect(rect, 15))
            using (var brush = new LinearGradientBrush(rect, Color.FromArgb(20, 148, 138), Color.FromArgb(11, 95, 89), 45f))
                g.FillPath(brush, path);

            using (var pen = new Pen(Color.White, 5.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, 32, 18, 32, 40);
                g.DrawLines(pen, new[] { new PointF(22, 31), new PointF(32, 41), new PointF(42, 31) });
                g.DrawLine(pen, 20, 48, 44, 48);
            }
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (var temp = Icon.FromHandle(hIcon))
                    return (Icon)temp.Clone();
            }
            finally { DestroyIcon(hIcon); }
        }
    }

    public static void DrawBrandBadge(Graphics g, Rectangle rect)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = RoundedRect(rect, 9))
        using (var brush = new LinearGradientBrush(rect, Color.FromArgb(20, 148, 138), Color.FromArgb(11, 95, 89), 45f))
            g.FillPath(brush, path);

        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float s = rect.Width / 32f;
        using (var pen = new Pen(Color.White, Math.Max(2f, 2.5f * s))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        })
        {
            g.DrawLine(pen, cx, cy - 6.5f * s, cx, cy + 3.5f * s);
            g.DrawLines(pen, new[] {
                new PointF(cx - 4.5f * s, cy - 0.5f * s),
                new PointF(cx, cy + 4f * s),
                new PointF(cx + 4.5f * s, cy - 0.5f * s)
            });
            g.DrawLine(pen, cx - 5.5f * s, cy + 7.5f * s, cx + 5.5f * s, cy + 7.5f * s);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

internal enum ButtonTone { Secondary, Primary, Subtle, Tinted, Danger }
internal enum ButtonGlyph { None, Download, Plus, Folder, Settings, Stop, Cancel, Retry, Trash, Paste, File }

internal sealed class CardPanel : Panel
{
    public int Radius { get; set; }
    public Color FillColor { get; set; }
    public Color BorderColor { get; set; }

    public CardPanel()
    {
        Radius = 12;
        FillColor = Theme.Surface;
        BorderColor = Theme.Border;
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color parentBg = Parent != null ? Parent.BackColor : Theme.Canvas;
        using (var bg = new SolidBrush(parentBg))
            e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 2);
        var shadow = new Rectangle(0, 1, Width - 1, Height - 2);
        using (var shadowPath = Theme.RoundedRect(shadow, Radius))
        using (var shadowPen = new Pen(Color.FromArgb(14, 15, 23, 42), 1f))
            e.Graphics.DrawPath(shadowPen, shadowPath);

        using (var path = Theme.RoundedRect(rect, Radius))
        using (var fill = new SolidBrush(FillColor))
        using (var pen = new Pen(BorderColor, 1f))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
        base.OnPaint(e);
    }
}

internal sealed class RoundedButton : Button
{
    public ButtonTone Tone { get; set; }
    public ButtonGlyph Glyph { get; set; }
    public int Radius { get; set; }
    private bool hovered;
    private bool pressed;

    public RoundedButton()
    {
        Tone = ButtonTone.Secondary;
        Glyph = ButtonGlyph.None;
        Radius = 8;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled) { hovered = false; pressed = false; }
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        Color parentBg = Parent != null ? (Parent is CardPanel ? ((CardPanel)Parent).FillColor : Parent.BackColor) : Theme.Canvas;
        using (var clear = new SolidBrush(parentBg))
            g.FillRectangle(clear, ClientRectangle);

        Color fill, border, fg;
        if (!Enabled)
        {
            fill = Tone == ButtonTone.Primary ? Color.FromArgb(203, 213, 225) : Theme.DisabledBg;
            border = Tone == ButtonTone.Primary ? Color.FromArgb(203, 213, 225) : Theme.DisabledBorder;
            fg = Tone == ButtonTone.Primary ? Color.White : Theme.DisabledFg;
        }
        else if (Tone == ButtonTone.Primary)
        {
            fill = pressed ? Theme.AccentPressed : hovered ? Theme.AccentHover : Theme.Accent;
            border = fill;
            fg = Color.White;
        }
        else if (Tone == ButtonTone.Tinted)
        {
            fill = pressed ? Color.FromArgb(204, 236, 231) : hovered ? Color.FromArgb(220, 243, 240) : Theme.AccentSoft;
            border = hovered || pressed ? Theme.Accent : Theme.AccentBorder;
            fg = Theme.Accent;
        }
        else if (Tone == ButtonTone.Subtle)
        {
            fill = pressed ? Color.FromArgb(215, 238, 234) : hovered ? Theme.AccentSoft : Theme.SurfaceMuted;
            border = hovered || pressed ? Theme.AccentBorder : Theme.Border;
            fg = hovered || pressed ? Theme.Accent : Theme.Ink;
        }
        else if (Tone == ButtonTone.Danger)
        {
            fill = pressed ? Theme.DangerBg : hovered ? Theme.DangerHover : Theme.Surface;
            border = hovered || pressed ? Theme.DangerBorder : Theme.BorderStrong;
            fg = hovered || pressed ? Theme.DangerFg : Theme.InkSecondary;
        }
        else
        {
            fill = pressed ? Color.FromArgb(236, 241, 246) : hovered ? Theme.SurfaceMuted : Theme.Surface;
            border = hovered || pressed ? Theme.BorderStrong : Theme.Border;
            fg = Theme.Ink;
        }

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = Theme.RoundedRect(rect, Radius))
        using (var fillBrush = new SolidBrush(fill))
        using (var borderPen = new Pen(border, 1f))
        {
            g.FillPath(fillBrush, path);
            g.DrawPath(borderPen, path);
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            var focusRect = new Rectangle(3, 3, Width - 7, Height - 7);
            using (var path = Theme.RoundedRect(focusRect, Math.Max(2, Radius - 2)))
            using (var pen = new Pen(Tone == ButtonTone.Primary ? Color.FromArgb(180, 255, 255, 255) : Theme.Accent, 1f) { DashStyle = DashStyle.Dot })
                g.DrawPath(pen, path);
        }

        var textSize = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        int iconSize = Glyph == ButtonGlyph.None ? 0 : 14;
        int gap = Glyph == ButtonGlyph.None ? 0 : 6;
        int totalWidth = iconSize + gap + textSize.Width;
        int startX = (Width - totalWidth) / 2;
        int cy = Height / 2;

        if (Glyph != ButtonGlyph.None)
            DrawGlyph(g, Glyph, new Rectangle(startX, cy - iconSize / 2, iconSize, iconSize), fg);

        var textRect = new Rectangle(startX + iconSize + gap, 0, textSize.Width + 4, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    private static void DrawGlyph(Graphics g, ButtonGlyph glyph, Rectangle r, Color color)
    {
        using (var pen = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            float cx = x + w / 2f, cy = y + h / 2f;
            switch (glyph)
            {
                case ButtonGlyph.Download:
                    g.DrawLine(pen, cx, y + 1.5f, cx, y + h - 4.5f);
                    g.DrawLines(pen, new[] { new PointF(cx - 3.5f, y + h - 8f), new PointF(cx, y + h - 4.5f), new PointF(cx + 3.5f, y + h - 8f) });
                    g.DrawLine(pen, x + 2f, y + h - 1.5f, x + w - 2f, y + h - 1.5f);
                    break;
                case ButtonGlyph.Plus:
                    g.DrawLine(pen, cx, y + 2.5f, cx, y + h - 2.5f);
                    g.DrawLine(pen, x + 2.5f, cy, x + w - 2.5f, cy);
                    break;
                case ButtonGlyph.Folder:
                    g.DrawLines(pen, new[] {
                        new PointF(x + 1.5f, y + 3f), new PointF(x + 5.5f, y + 3f),
                        new PointF(x + 7f, y + 5f), new PointF(x + w - 1.5f, y + 5f),
                        new PointF(x + w - 1.5f, y + h - 2f), new PointF(x + 1.5f, y + h - 2f),
                        new PointF(x + 1.5f, y + 3f)
                    });
                    break;
                case ButtonGlyph.Settings:
                    g.DrawEllipse(pen, cx - 2.5f, cy - 2.5f, 5f, 5f);
                    g.DrawEllipse(pen, x + 2f, y + 2f, w - 4f, h - 4f);
                    break;
                case ButtonGlyph.Stop:
                    using (var b = new SolidBrush(color))
                        g.FillRectangle(b, x + 3f, y + 3f, w - 6f, h - 6f);
                    break;
                case ButtonGlyph.Cancel:
                    g.DrawLine(pen, x + 3f, y + 3f, x + w - 3f, y + h - 3f);
                    g.DrawLine(pen, x + w - 3f, y + 3f, x + 3f, y + h - 3f);
                    break;
                case ButtonGlyph.Retry:
                    g.DrawArc(pen, x + 2f, y + 2f, w - 4f, h - 4f, -60, 290);
                    g.DrawLines(pen, new[] { new PointF(x + w - 4.5f, y + 1.5f), new PointF(x + w - 2f, y + 4.5f), new PointF(x + w - 5.5f, y + 5.5f) });
                    break;
                case ButtonGlyph.Trash:
                    g.DrawLine(pen, x + 2f, y + 3.5f, x + w - 2f, y + 3.5f);
                    g.DrawLine(pen, x + 5f, y + 2f, x + w - 5f, y + 2f);
                    g.DrawRectangle(pen, x + 3.5f, y + 3.5f, w - 7f, h - 5.5f);
                    break;
                case ButtonGlyph.Paste:
                    g.DrawRectangle(pen, x + 3f, y + 3.5f, w - 6f, h - 5f);
                    g.DrawLine(pen, x + 5f, y + 2f, x + w - 5f, y + 2f);
                    break;
                case ButtonGlyph.File:
                    g.DrawLines(pen, new[] {
                        new PointF(x + 3f, y + 1.5f), new PointF(x + w - 5.5f, y + 1.5f),
                        new PointF(x + w - 2.5f, y + 4.5f), new PointF(x + w - 2.5f, y + h - 1.5f),
                        new PointF(x + 3f, y + h - 1.5f), new PointF(x + 3f, y + 1.5f)
                    });
                    break;
            }
        }
    }
}

internal sealed class RoundedInputBox : Panel
{
    public readonly TextBox Inner = new TextBox();
    private readonly Label placeholderLabel;
    private bool focused;
    public int Radius { get; set; }

    public RoundedInputBox(bool multiline, string placeholder)
    {
        Radius = 8;
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Padding = multiline ? new Padding(12, 10, 10, 10) : new Padding(10, 8, 10, 6);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        Inner.BorderStyle = BorderStyle.None;
        Inner.Multiline = multiline;
        Inner.BackColor = Theme.SurfaceMuted;
        Inner.ForeColor = Theme.Ink;
        Inner.Dock = DockStyle.Fill;
        if (multiline)
        {
            Inner.ScrollBars = ScrollBars.None;
            Inner.TextChanged += delegate { UpdateScrollBar(); UpdatePlaceholder(); };
            Inner.Resize += delegate { UpdateScrollBar(); };
        }
        Inner.GotFocus += delegate { focused = true; SyncSurfaceColor(); Invalidate(); };
        Inner.LostFocus += delegate { focused = false; SyncSurfaceColor(); Invalidate(); };
        Inner.EnabledChanged += delegate { SyncSurfaceColor(); Invalidate(); };

        Controls.Add(Inner);
        if (!string.IsNullOrEmpty(placeholder))
        {
            if (multiline)
            {
                placeholderLabel = new Label
                {
                    Text = placeholder,
                    ForeColor = Theme.InkMuted,
                    BackColor = Theme.SurfaceMuted,
                    AutoSize = true,
                    Location = new Point(12, 10),
                    Cursor = Cursors.IBeam
                };
                placeholderLabel.Click += delegate { if (Inner.Enabled) Inner.Focus(); };
                Controls.Add(placeholderLabel);
                placeholderLabel.BringToFront();
            }
            else
            {
                Inner.HandleCreated += delegate
                {
                    SendMessage(Inner.Handle, 0x1501, (IntPtr)1, placeholder);
                };
            }
        }
        Click += delegate { if (Inner.Enabled) Inner.Focus(); };
    }

    private void SyncSurfaceColor()
    {
        Color bg = !Inner.Enabled ? Theme.DisabledBg : (focused ? Theme.Surface : Theme.SurfaceMuted);
        Inner.BackColor = bg;
        if (placeholderLabel != null) placeholderLabel.BackColor = bg;
    }

    private void UpdatePlaceholder()
    {
        if (placeholderLabel != null)
            placeholderLabel.Visible = Inner.TextLength == 0;
    }

    private void UpdateScrollBar()
    {
        if (!Inner.Multiline || !Inner.IsHandleCreated) return;
        int lineCount = Inner.GetLineFromCharIndex(Inner.TextLength) + 1;
        int visibleLines = Math.Max(1, Inner.ClientSize.Height / Math.Max(1, Inner.Font.Height));
        ScrollBars desired = lineCount > visibleLines ? ScrollBars.Vertical : ScrollBars.None;
        if (Inner.ScrollBars != desired) Inner.ScrollBars = desired;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color parentBg = Parent != null ? (Parent is CardPanel ? ((CardPanel)Parent).FillColor : Parent.BackColor) : Theme.Canvas;
        using (var bg = new SolidBrush(parentBg))
            e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = !Inner.Enabled ? Theme.DisabledBg : (focused ? Theme.Surface : Theme.SurfaceMuted);
        Color border = !Inner.Enabled ? Theme.DisabledBorder : (focused ? Theme.Accent : Theme.BorderStrong);
        float penWidth = focused && Inner.Enabled ? 1.5f : 1f;
        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = Theme.RoundedRect(rect, Radius))
        using (var fillBrush = new SolidBrush(fill))
        using (var pen = new Pen(border, penWidth))
        {
            e.Graphics.FillPath(fillBrush, path);
            e.Graphics.DrawPath(pen, path);
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
}

internal sealed class StatusPill : Control
{
    private Color dotColor = Theme.SuccessFg;
    private Color pillBg = Theme.SuccessBg;
    private Color pillFg = Theme.SuccessFg;

    public StatusPill()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetState(string text, Color bg, Color fg)
    {
        Text = text;
        pillBg = bg;
        pillFg = fg;
        dotColor = fg;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Color parentBg = Parent != null ? Parent.BackColor : Theme.Canvas;
        using (var bg = new SolidBrush(parentBg))
            e.Graphics.FillRectangle(bg, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundedRect(rect, Height / 2))
        using (var fill = new SolidBrush(pillBg))
            g.FillPath(fill, path);

        int dotSize = 7;
        using (var dot = new SolidBrush(dotColor))
            g.FillEllipse(dot, 11, (Height - dotSize) / 2, dotSize, dotSize);

        var textRect = new Rectangle(23, 0, Width - 30, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, pillFg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class RoundedComboBox : ComboBox
{
    private bool hovered;

    public RoundedComboBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = 28;
        BackColor = Theme.SurfaceMuted;
        ForeColor = Theme.Ink;
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        bool editBox = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        Color bg = editBox
            ? (Enabled ? (Focused ? Theme.Surface : Theme.SurfaceMuted) : Theme.DisabledBg)
            : (selected ? Theme.AccentSoft : Theme.Surface);
        Color fg = !Enabled ? Theme.DisabledFg : (selected && !editBox ? Theme.Accent : Theme.Ink);

        using (var brush = new SolidBrush(bg))
            e.Graphics.FillRectangle(brush, e.Bounds);

        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, textRect, fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F) return;
        using (var g = Graphics.FromHwnd(Handle))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? (Parent is CardPanel ? ((CardPanel)Parent).FillColor : Parent.BackColor) : Theme.Surface;
            Color fill = !Enabled ? Theme.DisabledBg : (Focused ? Theme.Surface : Theme.SurfaceMuted);
            Color border = !Enabled ? Theme.DisabledBorder : (Focused ? Theme.Accent : hovered ? Theme.InkMuted : Theme.BorderStrong);

            using (var outer = new Pen(parentBg, 3f))
                g.DrawRectangle(outer, 0, 0, Width - 1, Height - 1);

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var fillBrush = new SolidBrush(fill))
            {
                g.FillRectangle(fillBrush, Width - 26, 2, 24, Height - 4);
            }
            using (var path = Theme.RoundedRect(rect, 8))
            using (var pen = new Pen(border, Focused && Enabled ? 1.5f : 1f))
                g.DrawPath(pen, path);

            float cx = Width - 14f;
            float cy = Height / 2f;
            using (var chevron = new Pen(Enabled ? Theme.InkSecondary : Theme.DisabledFg, 1.6f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
            {
                g.DrawLines(chevron, new[] {
                    new PointF(cx - 3.5f, cy - 1.5f),
                    new PointF(cx, cy + 2f),
                    new PointF(cx + 3.5f, cy - 1.5f)
                });
            }
        }
    }
}

internal sealed class DoubleBufferedGrid : DataGridView
{
    public DoubleBufferedGrid()
    {
        DoubleBuffered = true;
    }
}
