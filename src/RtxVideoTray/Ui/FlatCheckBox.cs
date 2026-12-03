using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace RtxVideoTray.Ui;

/// <summary>Checkbox with a dark box and green check, sized to its text.</summary>
internal sealed class FlatCheckBox : Control
{
    private bool _checked;

    public FlatCheckBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        AutoSize = true;
    }

    /// <summary>Raised when the user clicks it (not when <see cref="Checked"/> is set in code).</summary>
    public event EventHandler? Toggled;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;
            _checked = value;
            Invalidate();
        }
    }

    private int BoxSize => Font.Height;
    private int Gap => Font.Height / 2;

    public override Size GetPreferredSize(Size proposedSize)
    {
        Size text = TextRenderer.MeasureText(Text, Font);
        return new Size(BoxSize + Gap + text.Width, Math.Max(BoxSize, text.Height) + 2);
    }

    // Sized by the parent's layout through GetPreferredSize.
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Parent?.PerformLayout(this, nameof(Text)); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Parent?.PerformLayout(this, nameof(Font)); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int s = BoxSize;
        var box = new RectangleF(0.5f, (Height - s) / 2f + 0.5f, s - 1, s - 1);
        Color fill = !Enabled ? Theme.Disabled : _checked ? Theme.Accent : Theme.Panel;
        using (var brush = new SolidBrush(fill))
            g.FillRectangle(brush, box);
        using (var pen = new Pen(!Enabled ? Theme.Disabled : _checked ? Theme.Accent : Theme.TextMuted))
            g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
        if (_checked)
        {
            using var pen = new Pen(Enabled ? Color.Black : Theme.TextMuted, Math.Max(1.5f, s / 8f));
            g.DrawLines(pen, new[]
            {
                new PointF(box.Left + s * 0.22f, box.Top + s * 0.52f),
                new PointF(box.Left + s * 0.42f, box.Top + s * 0.72f),
                new PointF(box.Left + s * 0.78f, box.Top + s * 0.30f),
            });
        }

        var textArea = new Rectangle(s + Gap, 0, Width - s - Gap, Height);
        TextRenderer.DrawText(g, Text, Font, textArea, Enabled ? ForeColor : Theme.TextMuted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, textArea, ForeColor, BackColor);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            Flip();
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Space)
            Flip();
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    private void Flip()
    {
        if (!Enabled)
            return;
        Checked = !Checked;
        Toggled?.Invoke(this, EventArgs.Empty);
    }
}
