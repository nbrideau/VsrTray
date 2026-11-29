using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace RtxVideoTray.Ui;

/// <summary>
/// Horizontal slider with a filled track. <see cref="ValueChanged"/> fires while dragging;
/// <see cref="Committed"/> fires once the user lets go (mouse up, or a short pause after key presses),
/// so callers apply a setting once per gesture instead of on every pixel.
/// </summary>
internal sealed class FlatSlider : Control
{
    private readonly System.Windows.Forms.Timer _keyCommit = new() { Interval = 400 };
    private int _minimum;
    private int _maximum = 100;
    private int _value;
    private bool _dragging;

    public FlatSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
        Size = new Size(200, 20);
        TabStop = true;
        _keyCommit.Tick += (_, _) => { _keyCommit.Stop(); Committed?.Invoke(this, EventArgs.Empty); };
    }

    public event EventHandler? ValueChanged;
    public event EventHandler? Committed;

    /// <summary>True while the user is dragging or a keyboard change is waiting to be committed.</summary>
    public bool IsInteracting => _dragging || _keyCommit.Enabled;

    public int Minimum => _minimum;
    public int Maximum => _maximum;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set => SetValue(value, raise: false);
    }

    public void SetRange(int minimum, int maximum)
    {
        _minimum = minimum;
        _maximum = Math.Max(minimum, maximum);
        _value = Math.Clamp(_value, _minimum, _maximum);
        Invalidate();
    }

    private void SetValue(int value, bool raise)
    {
        value = Math.Clamp(value, _minimum, _maximum);
        if (value == _value)
            return;
        _value = value;
        Invalidate();
        if (raise)
            ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private float KnobRadius => Height * 0.3f;

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        float r = KnobRadius;
        float trackHeight = Math.Max(2f, Height * 0.15f);
        float left = r, right = Width - r - 1;
        float cy = Height / 2f;
        float fraction = _maximum == _minimum ? 0 : (float)(_value - _minimum) / (_maximum - _minimum);
        float x = left + fraction * (right - left);

        using (var brush = new SolidBrush(Theme.Control))
        using (GraphicsPath path = Theme.Pill(new RectangleF(left, cy - trackHeight / 2, right - left, trackHeight)))
            g.FillPath(brush, path);
        if (x > left)
        {
            using var brush = new SolidBrush(Enabled ? Theme.Accent : Theme.Disabled);
            using GraphicsPath path = Theme.Pill(new RectangleF(left, cy - trackHeight / 2, x - left, trackHeight));
            g.FillPath(brush, path);
        }

        using (var brush = new SolidBrush(Enabled ? Color.White : Theme.TextMuted))
            g.FillEllipse(brush, x - r, cy - r, 2 * r, 2 * r);
        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Accent, 2);
            g.DrawEllipse(pen, x - r + 1, cy - r + 1, 2 * r - 2, 2 * r - 2);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled)
            return;
        Focus();
        _dragging = true;
        Capture = true;
        SetValue(ValueAt(e.X), raise: true);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
            SetValue(ValueAt(e.X), raise: true);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging)
            return;
        _dragging = false;
        Capture = false;
        Committed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (_dragging && !Capture)
        {
            _dragging = false;
            Committed?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int page = Math.Max(1, (_maximum - _minimum) / 10);
        int? next = e.KeyCode switch
        {
            Keys.Left or Keys.Down => _value - 1,
            Keys.Right or Keys.Up => _value + 1,
            Keys.PageDown => _value - page,
            Keys.PageUp => _value + page,
            Keys.Home => _minimum,
            Keys.End => _maximum,
            _ => null,
        };
        if (next is not int v || !Enabled)
            return;
        e.Handled = true;
        int before = _value;
        SetValue(v, raise: true);
        if (_value != before)
        {
            _keyCommit.Stop();
            _keyCommit.Start();
        }
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    private int ValueAt(int mouseX)
    {
        float left = KnobRadius, right = Width - KnobRadius - 1;
        float fraction = right <= left ? 0 : Math.Clamp((mouseX - left) / (right - left), 0f, 1f);
        return _minimum + (int)MathF.Round(fraction * (_maximum - _minimum));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _keyCommit.Dispose();
        base.Dispose(disposing);
    }
}
