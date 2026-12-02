using System.Runtime.InteropServices;
using RtxVideoTray.Ui;

namespace RtxVideoTray;

/// <summary>Flyout opened from the tray icon: Super Resolution on the left, RTX HDR on the right.</summary>
internal sealed class SettingsForm : Form
{
    private const int SectionWidth = 300;
    private const int PeakSliderThreshold = 400;   // the NVIDIA app hides peak brightness at or below this max

    private static readonly (int Value, string Text, string Name)[] Qualities =
    [
        (NvCplApi.VsrAuto, "Auto", "Auto"), (1, "1", "Very low"), (2, "2", "Low"), (3, "3", "Medium"), (4, "4", "High"),
    ];

    private readonly Func<bool, Task> _setVsrEnabled;
    private readonly Func<int, Task> _setVsrQuality;
    private readonly Func<bool, Task> _setHdrEnabled;
    private readonly Func<HdrLevels, Task> _setHdrLevels;
    private readonly Func<bool, Task> _setVsrIndicator;
    private readonly Func<bool, Task> _setHdrIndicator;

    private readonly Font _regular = new("Segoe UI", 9F);
    private readonly Font _bold = new("Segoe UI", 9F, FontStyle.Bold);
    private readonly Label _errorLabel;
    private readonly Label _noticeLabel;
    private readonly ToggleSwitch _vsrToggle = new();
    private readonly RadioButton[] _qualityButtons;
    private readonly Label _qualityName;
    private readonly Label _vsrStatus;
    private readonly ToggleSwitch _hdrToggle = new();
    private readonly Label _hdrWarning;
    private readonly SliderRow _peak, _middleGray, _contrast, _saturation;
    private readonly Label _hdrStatus;
    private readonly FlatCheckBox _vsrIndicator = new() { Text = "Show status indicator of video", BackColor = Theme.Panel, ForeColor = Theme.Text, Margin = new Padding(0, 12, 0, 0) };
    private readonly FlatCheckBox _hdrIndicator = new() { Text = "Show status indicator of video", BackColor = Theme.Panel, ForeColor = Theme.Text, Margin = new Padding(0, 12, 0, 0) };

    private VsrState? _vsr;
    private HdrState? _hdr;
    private string? _error;
    private bool _readOnly = true;
    private string? _notice;
    private int _vsrOnValue = NvCplApi.VsrAuto;
    private int _vsrBusy, _hdrBusy;
    private bool _applying;

    public SettingsForm(Func<bool, Task> setVsrEnabled, Func<int, Task> setVsrQuality,
        Func<bool, Task> setHdrEnabled, Func<HdrLevels, Task> setHdrLevels,
        Func<bool, Task> setVsrIndicator, Func<bool, Task> setHdrIndicator)
    {
        _setVsrEnabled = setVsrEnabled;
        _setVsrQuality = setVsrQuality;
        _setHdrEnabled = setHdrEnabled;
        _setHdrLevels = setHdrLevels;
        _setVsrIndicator = setVsrIndicator;
        _setHdrIndicator = setHdrIndicator;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "RTX Video";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Border;
        ForeColor = Theme.Text;
        Font = _regular;
        Padding = new Padding(1);

        var root = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            ColumnCount = 1, BackColor = Theme.Window, Padding = new Padding(12), Margin = Padding.Empty,
        };

        // Header
        var header = Row2(Heading("RTX Video Enhancements", 11F), CloseButton());
        header.Margin = new Padding(0, 0, 0, 8);
        root.Controls.Add(header);

        _errorLabel = Muted("", Theme.Error, 2 * SectionWidth + 12);
        _errorLabel.Visible = false;
        _errorLabel.Margin = new Padding(0, 0, 0, 8);
        root.Controls.Add(_errorLabel);

        _noticeLabel = Muted("", Theme.Warning, 2 * SectionWidth + 12);
        _noticeLabel.Visible = false;
        _noticeLabel.Margin = new Padding(0, 0, 0, 8);
        root.Controls.Add(_noticeLabel);

        // Super Resolution section
        TableLayoutPanel vsr = Section();
        vsr.Controls.Add(Row2(Heading("Super Resolution", 10.5F), _vsrToggle));
        vsr.Controls.Add(Muted("Uses AI to upscale and sharpen video in supported browsers and players.", Theme.TextMuted, SectionWidth - 32));
        vsr.Controls.Add(Spacer(8));
        vsr.Controls.Add(new Label { Text = "Quality", AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
        var qualityRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        _qualityButtons = Qualities.Select(q => QualityButton(q.Value, q.Text)).ToArray();
        qualityRow.Controls.AddRange(_qualityButtons);
        vsr.Controls.Add(qualityRow);
        _qualityName = Muted("", Theme.TextMuted, SectionWidth - 32);
        _qualityName.Margin = new Padding(0, 4, 0, 0);
        vsr.Controls.Add(_qualityName);
        vsr.Controls.Add(_vsrIndicator);
        _vsrIndicator.Toggled += async (_, _) => await RunAsync(hdr: false, () => _setVsrIndicator(_vsrIndicator.Checked));
        vsr.Controls.Add(Spacer(12));
        _vsrStatus = new Label { AutoSize = true, Margin = Padding.Empty };
        vsr.Controls.Add(_vsrStatus);
        _vsrToggle.Toggled += async (_, _) => await RunAsync(hdr: false, () => _setVsrEnabled(_vsrToggle.Checked));

        // RTX HDR section
        TableLayoutPanel hdr = Section();
        hdr.Controls.Add(Row2(Heading("RTX HDR", 10.5F), _hdrToggle));
        hdr.Controls.Add(Muted("Uses AI to convert SDR video to HDR. Needs an HDR display with HDR turned on in Windows.", Theme.TextMuted, SectionWidth - 32));
        _hdrWarning = Muted("", Theme.Warning, SectionWidth - 32);
        _hdrWarning.Margin = new Padding(0, 6, 0, 0);
        _hdrWarning.Visible = false;
        hdr.Controls.Add(_hdrWarning);
        hdr.Controls.Add(Spacer(4));
        _peak = new SliderRow("Peak brightness (nits)");
        _middleGray = new SliderRow("Middle grey (nits)");
        _middleGray.Slider.SetRange(NvCplApi.MiddleGrayMin, NvCplApi.MiddleGrayMax);
        _contrast = new SliderRow("Contrast (%)");
        _contrast.Slider.SetRange(NvCplApi.PercentMin, NvCplApi.PercentMax);
        _saturation = new SliderRow("Saturation (%)");
        _saturation.Slider.SetRange(NvCplApi.PercentMin, NvCplApi.PercentMax);
        foreach (SliderRow row in new[] { _peak, _middleGray, _contrast, _saturation })
        {
            hdr.Controls.Add(row.Panel);
            row.Slider.Committed += async (_, _) => await CommitHdrLevelsAsync();
        }
        hdr.Controls.Add(_hdrIndicator);
        _hdrIndicator.Toggled += async (_, _) => await RunAsync(hdr: true, () => _setHdrIndicator(_hdrIndicator.Checked));
        hdr.Controls.Add(Spacer(12));
        _hdrStatus = new Label { AutoSize = true, Margin = Padding.Empty };
        hdr.Controls.Add(_hdrStatus);
        _hdrToggle.Toggled += async (_, _) => await RunAsync(hdr: true, () => _setHdrEnabled(_hdrToggle.Checked));

        var columns = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty,
        };
        vsr.Margin = new Padding(0, 0, 12, 0);
        hdr.Margin = Padding.Empty;
        columns.Controls.Add(vsr, 0, 0);
        columns.Controls.Add(hdr, 1, 0);
        root.Controls.Add(columns);

        var footer = Muted("Changes apply immediately. Right-click the tray icon for more options.", Theme.TextMuted, 2 * SectionWidth + 12);
        footer.Margin = new Padding(0, 10, 0, 0);
        root.Controls.Add(footer);

        Controls.Add(root);
        ResumeLayout(false);
        PerformLayout();
        ApplyState();
    }

    /// <summary>Latest state from the poller. Controls the user is changing are left alone.</summary>
    /// <param name="readOnly">True while the compatibility check hasn't allowed changes: every control is disabled.</param>
    /// <param name="notice">Why changes are disabled, shown above the sections.</param>
    public void ShowState(VsrState? vsr, HdrState? hdr, string? error, int vsrOnValue, bool readOnly, string? notice)
    {
        (_vsr, _hdr, _error, _vsrOnValue, _readOnly, _notice) = (vsr, hdr, error, vsrOnValue, readOnly, notice);
        ApplyState();
    }

    public void ShowNearTray()
    {
        if (IsHandleCreated)
            PlaceNearTray();   // first show: OnLoad places it once the DPI scaling has run
        Show();
        Activate();
    }

    private void ApplyState()
    {
        _applying = true;
        try
        {
            _errorLabel.Visible = _error != null;
            _errorLabel.Text = _error ?? "";
            _noticeLabel.Visible = _notice != null;
            _noticeLabel.Text = _notice ?? "";
            if (_vsrBusy == 0)
                ApplyVsr();
            if (_hdrBusy == 0 && !_peak.Slider.IsInteracting && !_middleGray.Slider.IsInteracting &&
                !_contrast.Slider.IsInteracting && !_saturation.Slider.IsInteracting)
                ApplyHdr();
        }
        finally
        {
            _applying = false;
        }
    }

    private void ApplyVsr()
    {
        bool supported = _vsr?.Supported == true && !_readOnly;
        bool on = _vsr?.Enabled == true;
        int quality = on ? _vsr!.Value : _vsrOnValue;

        _vsrToggle.Enabled = supported;
        _vsrIndicator.Enabled = supported;
        _vsrIndicator.Checked = _vsr?.Indicator == true;
        _vsrToggle.Checked = on;
        foreach (RadioButton b in _qualityButtons)
        {
            b.Enabled = on && !_readOnly;
            b.Checked = (int)b.Tag! == quality;
            StyleQualityButton(b);
        }
        _qualityName.Text = Qualities.FirstOrDefault(q => q.Value == quality).Name ?? $"Level {quality}";
        _vsrStatus.Text = _vsr switch
        {
            null => "Status: unavailable",
            { Supported: false } => "Status: not supported on this system",
            { Enabled: false } => "Status: Off",
            { Status: 0 } => "Status: On, inactive (no video playing)",
            var v => $"Status: Active ({LevelName(v.Status)})",
        };
        _vsrStatus.ForeColor = _vsr is { Enabled: true, Status: not 0 } ? Theme.Accent : Theme.TextMuted;
    }

    private void ApplyHdr()
    {
        bool supported = _hdr?.Supported == true && !_readOnly;
        bool on = _hdr?.Enabled == true;

        _hdrToggle.Enabled = supported;
        _hdrIndicator.Enabled = supported;
        _hdrIndicator.Checked = _hdr?.Indicator == true;
        _hdrToggle.Checked = on;

        string? warning = _hdr?.ErrorCode switch
        {
            null or 0 => null,
            1 => "No active HDR10 display detected.",
            2 => "HDR is off. Turn it on in Windows display settings.",
            3 => "Turn off Surround to use RTX HDR.",
            int code => $"The driver reports error {code}.",
        };
        _hdrWarning.Text = warning ?? "";
        _hdrWarning.Visible = warning != null;

        bool slidersEnabled = on && _hdr!.ErrorCode == 0 && !_readOnly;
        if (_hdr is { } h)
        {
            _peak.Panel.Visible = h.PeakMax > PeakSliderThreshold && h.PeakMax > h.PeakMin;
            _peak.Slider.SetRange(h.PeakMin, h.PeakMax);
            _peak.Set(h.Levels.PeakBrightness);
            _middleGray.Set(h.Levels.MiddleGray);
            _contrast.Set(h.Levels.Contrast);
            _saturation.Set(h.Levels.Saturation);
        }
        foreach (SliderRow row in new[] { _peak, _middleGray, _contrast, _saturation })
            row.Slider.Enabled = slidersEnabled;

        _hdrStatus.Text = _hdr switch
        {
            null => "Status: unavailable",
            { Supported: false } => "Status: not supported on this system",
            { Enabled: false } => "Status: Off",
            { Status: 0 } => "Status: On, inactive (no video playing)",
            _ => "Status: Active",
        };
        _hdrStatus.ForeColor = _hdr is { Enabled: true, Status: not 0 } ? Theme.Accent : Theme.TextMuted;
    }

    private static string LevelName(int level) =>
        Qualities.FirstOrDefault(q => q.Value == level && level != NvCplApi.VsrAuto).Name ?? $"level {level}";

    private Task CommitHdrLevelsAsync()
    {
        if (_hdr is not { Enabled: true })
            return Task.CompletedTask;
        var levels = new HdrLevels(_peak.Slider.Value, _middleGray.Slider.Value, _contrast.Slider.Value, _saturation.Slider.Value);
        if (levels == _hdr.Levels)
            return Task.CompletedTask;
        return RunAsync(hdr: true, () => _setHdrLevels(levels));
    }

    private async Task RunAsync(bool hdr, Func<Task> change)
    {
        if (hdr) _hdrBusy++; else _vsrBusy++;
        try
        {
            await change();
        }
        finally
        {
            if (hdr) _hdrBusy--; else _vsrBusy--;
            ApplyState();
        }
    }

    private RadioButton QualityButton(int value, string text)
    {
        var b = new RadioButton
        {
            Text = text, Tag = value, Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
            TextAlign = ContentAlignment.MiddleCenter, Size = new Size(value == NvCplApi.VsrAuto ? 56 : 44, 28),
            Margin = new Padding(0, 0, 4, 0), Cursor = Cursors.Hand, AutoCheck = true,
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.CheckedBackColor = Theme.Accent;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(0x5A, 0x5A, 0x5A);
        b.CheckedChanged += async (_, _) =>
        {
            StyleQualityButton(b);
            if (_applying || !b.Checked)
                return;
            _qualityName.Text = Qualities.First(q => q.Value == value).Name;
            await RunAsync(hdr: false, () => _setVsrQuality(value));
        };
        return b;
    }

    private void StyleQualityButton(RadioButton b)
    {
        b.BackColor = b.Enabled ? Theme.Control : Theme.Disabled;
        b.ForeColor = b.Checked && b.Enabled ? Color.Black : b.Enabled ? Theme.Text : Theme.TextMuted;
        b.FlatAppearance.CheckedBackColor = b.Enabled ? Theme.Accent : Color.FromArgb(0x50, 0x60, 0x40);
        b.Font = b.Checked ? _bold : _regular;
    }

    // ---- layout helpers ----

    /// <summary>
    /// A fixed-width column. The width must come from the section, not its contents: rows docked to
    /// fill report their current width as their preferred width, so an auto-sized column only grows.
    /// </summary>
    private static TableLayoutPanel Section() => FixedColumn(new TableLayoutPanel
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
        BackColor = Theme.Panel, Padding = new Padding(16),
        MinimumSize = new Size(SectionWidth, 0), MaximumSize = new Size(SectionWidth, 0),
    });

    private static TableLayoutPanel FixedColumn(TableLayoutPanel panel)
    {
        panel.ColumnCount = 1;
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return panel;
    }

    private static TableLayoutPanel Row2(Control left, Control right)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 4),
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        left.Anchor = AnchorStyles.Left;
        right.Anchor = AnchorStyles.Right;
        row.Controls.Add(left, 0, 0);
        row.Controls.Add(right, 1, 0);
        return row;
    }

    private static Label Heading(string text, float size) => new()
    {
        Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", size), ForeColor = Theme.Text, Margin = Padding.Empty,
    };

    private static Label Muted(string text, Color color, int maxWidth) => new()
    {
        Text = text, AutoSize = true, ForeColor = color, MaximumSize = new Size(maxWidth, 0), Margin = Padding.Empty,
    };

    private static Control Spacer(int height) => new Panel { Height = height, Width = 1, Margin = Padding.Empty };

    private Control CloseButton()
    {
        var b = new Button
        {
            Text = "✕", FlatStyle = FlatStyle.Flat, Size = new Size(28, 24), ForeColor = Theme.TextMuted,
            BackColor = Theme.Window, Cursor = Cursors.Hand, TabStop = false, Margin = Padding.Empty,
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Control;
        b.Click += (_, _) => Hide();
        return b;
    }

    /// <summary>Label, live value and slider for one RTX HDR setting.</summary>
    private sealed class SliderRow
    {
        private readonly Label _value = new() { AutoSize = true, ForeColor = Theme.Text, Margin = Padding.Empty };

        public SliderRow(string name)
        {
            Slider.ValueChanged += (_, _) => _value.Text = Slider.Value.ToString();
            var top = Row2(new Label { Text = name, AutoSize = true, ForeColor = Theme.Text, Margin = Padding.Empty }, _value);
            top.Margin = Padding.Empty;
            Panel.Controls.Add(top);
            Panel.Controls.Add(Slider);
        }

        public FlatSlider Slider { get; } = new() { Dock = DockStyle.Fill, Height = 22, Margin = new Padding(0, 2, 0, 0), BackColor = Theme.Panel };

        public TableLayoutPanel Panel { get; } = FixedColumn(new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 0),
        });

        public void Set(int value)
        {
            Slider.Value = value;
            _value.Text = Slider.Value.ToString();
        }
    }

    // ---- window behaviour ----

    protected override CreateParams CreateParams
    {
        get
        {
            const int CS_DROPSHADOW = 0x00020000;
            CreateParams cp = base.CreateParams;
            cp.ClassStyle |= CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11: rounded corners and a DWM border; older Windows keeps the 1 px padding border.
        int round = 2;   // DWMWCP_ROUND
        if (DwmSetWindowAttribute(Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int)) == 0)
        {
            int border = ColorTranslator.ToWin32(Theme.Border);
            DwmSetWindowAttribute(Handle, 34 /* DWMWA_BORDER_COLOR */, ref border, sizeof(int));
            BackColor = Theme.Window;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        PlaceNearTray();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Hide();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
            Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Keep the instance around; the tray app disposes it on exit.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    /// <summary>Bottom-right of the work area (or the corner next to the taskbar, wherever it is).</summary>
    private void PlaceNearTray()
    {
        Screen screen = Screen.FromPoint(Cursor.Position);
        Rectangle work = screen.WorkingArea, bounds = screen.Bounds;
        int gap = LogicalToDeviceUnits(12);
        int x = work.Left > bounds.Left ? work.Left + gap : work.Right - Width - gap;
        int y = work.Top > bounds.Top ? work.Top + gap : work.Bottom - Height - gap;
        Location = new Point(x, y);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _regular.Dispose();
            _bold.Dispose();
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
