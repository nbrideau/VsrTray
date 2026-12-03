using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace RtxVideoTray.Ui;

/// <summary>On/off pill switch in the style of the NVIDIA app.</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        Size = new Size(40, 20);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    /// <summary>Raised when the user flips the switch (not when <see cref="Checked"/> is set in code).</summary>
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

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        var track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color trackColor = !Enabled ? Theme.Disabled : _checked ? Theme.Accent : Theme.Control;
        using (GraphicsPath path = Theme.Pill(track))
        using (var brush = new SolidBrush(trackColor))
            g.FillPath(brush, path);

        float inset = Height * 0.18f;
        float knob = Height - 2 * inset;
        float x = _checked ? Width - inset - knob - 1 : inset;
        using (var brush = new SolidBrush(Enabled ? Color.White : Theme.TextMuted))
            g.FillEllipse(brush, x, inset - 0.5f, knob, knob);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Text) { DashStyle = DashStyle.Dot };
            using GraphicsPath path = Theme.Pill(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2));
            g.DrawPath(pen, path);
        }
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
        if (e.KeyCode is Keys.Space or Keys.Enter)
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
