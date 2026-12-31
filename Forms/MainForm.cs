using System.Diagnostics;
using System.Drawing;
using LiteRec.Controls;
using ScreenRecorderLib;
using WinTimer = System.Windows.Forms.Timer;

namespace LiteRec.Forms;

internal enum UiState
{
    Idle,
    Starting,
    Recording,
    Stopping,
}

internal sealed class MainForm : Form
{
    private const int HotkeyId = 0x4C52;
    private const int LogicalWidth = 560;
    private const int LogicalHeight = 680;

    private readonly Font _fontBase = new(Theme.UiFont, 9.5f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _fontSmall = new(Theme.UiFont, 8.6f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _fontTiny = new(Theme.UiFont, 8.3f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _fontAction = new(Theme.UiFont, 9.2f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _fontActionBold = new(Theme.UiFont, 9.2f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly Font _fontTitle = new(Theme.UiFont, 15.5f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly Font _fontBrandSub = new(Theme.UiFont, 9f, FontStyle.Regular, GraphicsUnit.Point);
    private readonly Font _fontCardTitle = new(Theme.UiFont, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
    private readonly Font _fontRecord = new(Theme.UiFont, 11.5f, FontStyle.Bold, GraphicsUnit.Point);

    private readonly AppSettings _settings;
    private readonly bool _systemAudioAvailable;
    private readonly bool _microphoneAvailable;
    private readonly List<Screen> _monitors = new();
    private readonly ToolTip _toolTip = new();
    private readonly WinTimer _uiTimer;
    private readonly RecordingBarForm _recordingBar;
    private readonly Stopwatch _recordingWatch = new();

    private Screen _selectedMonitor = null!;
    private Rectangle _region = Rectangle.Empty;
    private bool _regionMode;
    private int _fps = RecordingChoices.DefaultFps;
    private int _qualityPreset = RecordingChoices.DefaultQualityPreset;

    private UiState _state = UiState.Idle;
    private RecordingEngine? _engine;
    private string _currentOutputPath = "";
    private CancellationTokenSource? _stopTimeoutCts;
    private bool _exitAfterStop;
    private bool _pendingStop;
    private bool _hotkeyRegistered;
    private bool _allowExit;

    private DropdownBox _monitorBox = null!;
    private SegmentedControl _areaModeControl = null!;
    private PillButton _selectRegionButton = null!;
    private Label _areaSummary = null!;
    private SegmentedControl _fpsControl = null!;
    private SegmentedControl _qualityControl = null!;
    private Label _qualityHint = null!;
    private Label _encoderHint = null!;
    private ToggleSwitch _systemAudioToggle = null!;
    private ToggleSwitch _microphoneToggle = null!;
    private Label _systemAudioHint = null!;
    private Label _microphoneHint = null!;
    private Label _folderLabel = null!;
    private PillButton _openFolderButton = null!;
    private PillButton _chooseFolderButton = null!;
    private Label _statusHint = null!;
    private LastFileBanner _lastFileBanner = null!;
    private AccentButton _recordButton = null!;

    private NotifyIcon _trayIcon = null!;
    private ContextMenuStrip _trayMenu = null!;
    private ToolStripMenuItem _menuToggle = null!;
    private ToolStripMenuItem _menuShow = null!;

    public MainForm()
    {
        _settings = SettingsStore.Load();
        if (string.IsNullOrWhiteSpace(_settings.OutputFolder))
        {
            _settings.OutputFolder = SettingsStore.DefaultOutputFolder;
        }
        _systemAudioAvailable = RecordingEngine.HasSystemAudioDevice();
        _microphoneAvailable = RecordingEngine.HasMicrophone();
        _fps = RecordingChoices.NormalizeFps(_settings.Fps);
        _qualityPreset = RecordingChoices.NormalizeQualityPreset(_settings.QualityPreset);

        SuspendLayout();
        InitializeWindow();
        LoadMonitorsAndState();
        BuildUi();
        ApplyLoadedStateToControls();

        _uiTimer = new WinTimer { Interval = 200 };
        _uiTimer.Tick += UiTimer_Tick;

        _recordingBar = new RecordingBarForm();
        _recordingBar.StopRequested += () =>
        {
            if (_state == UiState.Recording)
            {
                BeginStop();
            }
        };

        WireEvents();
        SetupTray();

        UpdateSummary();
        UpdateAudioHints();
        UpdateLastFileUi();
        UpdateInteraction();
        UpdateTrayState();

        ResumeLayout(false);
        PerformLayout();
    }

    private void InitializeWindow()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "LiteRec 轻录";
        Icon = AppIcons.App;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(LogicalWidth, LogicalHeight);
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Font = _fontBase;
        DoubleBuffered = true;
        KeyPreview = true;
    }

    private void LoadMonitorsAndState()
    {
        _monitors.Clear();
        _monitors.AddRange(Screen.AllScreens);
        if (_monitors.Count == 0)
        {
            _monitors.Add(Screen.PrimaryScreen!);
        }

        _selectedMonitor =
            _monitors.FirstOrDefault(m => string.Equals(m.DeviceName, _settings.MonitorDevice, StringComparison.OrdinalIgnoreCase))
            ?? _monitors.FirstOrDefault(m => m.Primary)
            ?? _monitors[0];

        _region = Rectangle.Empty;
        _regionMode = false;

        if (_settings.RegionMode &&
            string.Equals(_settings.RegionMonitor, _selectedMonitor.DeviceName, StringComparison.OrdinalIgnoreCase))
        {
            var saved = new Rectangle(_settings.RegionX, _settings.RegionY, _settings.RegionWidth & ~1, _settings.RegionHeight & ~1);
            Rectangle bounds = _selectedMonitor.Bounds;
            if (saved.Width >= RegionSelectorForm.MinRegionSize &&
                saved.Height >= RegionSelectorForm.MinRegionSize &&
                saved.Left >= 0 && saved.Top >= 0 &&
                saved.Right <= bounds.Width && saved.Bottom <= bounds.Height)
            {
                _region = saved;
                _regionMode = true;
            }
        }
    }

    private List<string> BuildMonitorItems()
    {
        var items = new List<string>();
        for (int i = 0; i < _monitors.Count; i++)
        {
            Screen m = _monitors[i];
            string suffix = m.Primary ? "  ·  主显示器" : "";
            items.Add($"显示器 {i + 1}  ·  {m.Bounds.Width} × {m.Bounds.Height}{suffix}");
        }
        return items;
    }

    private void BuildUi()
    {
        // ---------- Header ----------
        var logo = new PictureBox
        {
            Location = new Point(22, 6),
            Size = new Size(40, 40),
            BackColor = Theme.Background,
            Image = AppIcons.AppBitmap,
            SizeMode = PictureBoxSizeMode.Zoom,
            TabStop = false,
        };
        var title = new Label
        {
            Text = "LiteRec",
            AutoSize = true,
            Location = new Point(68, 5),
            Font = _fontTitle,
            ForeColor = Theme.TextPrimary,
            BackColor = Theme.Background,
            UseMnemonic = false,
        };
        var tagline = new Label
        {
            Text = "轻录  ·  高清高帧率屏幕录制",
            AutoSize = true,
            Location = new Point(70, 33),
            Font = _fontBrandSub,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Background,
            UseMnemonic = false,
        };

        // ---------- Card 1: capture area ----------
        var cardArea = new CardPanel
        {
            Location = new Point(24, 54),
            Size = new Size(512, 148),
            TabIndex = 0,
        };
        cardArea.Controls.Add(MakeLabel("录制范围", 20, 10, 220, 22, _fontCardTitle, Theme.TextPrimary, Color.White));
        cardArea.Controls.Add(MakeLabel("显示器", 20, 36, 58, 36, _fontBase, Theme.TextSecondary, Color.White));

        _monitorBox = new DropdownBox
        {
            Location = new Point(84, 36),
            Size = new Size(408, 36),
            Font = _fontBase,
            TabIndex = 0,
        };
        cardArea.Controls.Add(_monitorBox);
        cardArea.Controls.Add(MakeLabel("范围", 20, 80, 58, 36, _fontBase, Theme.TextSecondary, Color.White));

        _areaModeControl = new SegmentedControl
        {
            Location = new Point(84, 80),
            Size = new Size(190, 36),
            Font = _fontBase,
            Items = new[] { "全屏", "区域" },
            TabIndex = 1,
        };
        cardArea.Controls.Add(_areaModeControl);

        _selectRegionButton = new PillButton
        {
            Location = new Point(286, 80),
            Size = new Size(112, 36),
            Font = _fontActionBold,
            Style = PillButtonStyle.AccentSoft,
            Text = "框选区域",
            TabIndex = 2,
        };
        cardArea.Controls.Add(_selectRegionButton);

        _areaSummary = MakeLabel("", 84, 121, 408, 18, _fontSmall, Theme.TextSecondary, Color.White);
        cardArea.Controls.Add(_areaSummary);

        // ---------- Card 2: video ----------
        var cardVideo = new CardPanel
        {
            Location = new Point(24, 212),
            Size = new Size(512, 126),
            TabIndex = 1,
        };
        cardVideo.Controls.Add(MakeLabel("视频", 20, 10, 100, 22, _fontCardTitle, Theme.TextPrimary, Color.White));

        _encoderHint = MakeLabel("H.264  ·  MP4  ·  硬件编码优先", 232, 11, 260, 20, _fontTiny, Theme.TextFaint, Color.White, ContentAlignment.MiddleRight);
        cardVideo.Controls.Add(_encoderHint);
        cardVideo.Controls.Add(MakeLabel("帧率", 20, 36, 58, 36, _fontBase, Theme.TextSecondary, Color.White));

        _fpsControl = new SegmentedControl
        {
            Location = new Point(84, 36),
            Size = new Size(408, 36),
            Font = _fontBase,
            Items = RecordingChoices.Fps.Select(f => $"{f} fps").ToArray(),
            TabIndex = 0,
        };
        cardVideo.Controls.Add(_fpsControl);
        cardVideo.Controls.Add(MakeLabel("画质", 20, 80, 58, 36, _fontBase, Theme.TextSecondary, Color.White));

        _qualityControl = new SegmentedControl
        {
            Location = new Point(84, 80),
            Size = new Size(252, 36),
            Font = _fontBase,
            Items = RecordingChoices.QualityNames,
            TabIndex = 1,
        };
        cardVideo.Controls.Add(_qualityControl);

        _qualityHint = MakeLabel("", 346, 80, 146, 36, _fontSmall, Theme.TextSecondary, Color.White);
        cardVideo.Controls.Add(_qualityHint);

        // ---------- Card 3: audio ----------
        var cardAudio = new CardPanel
        {
            Location = new Point(24, 348),
            Size = new Size(512, 110),
            TabIndex = 2,
        };
        cardAudio.Controls.Add(MakeLabel("声音", 20, 10, 100, 22, _fontCardTitle, Theme.TextPrimary, Color.White));
        cardAudio.Controls.Add(MakeLabel("系统声音", 20, 36, 92, 32, _fontBase, Theme.TextPrimary, Color.White));

        _systemAudioHint = MakeLabel("", 112, 36, 322, 32, _fontSmall, Theme.TextFaint, Color.White);
        cardAudio.Controls.Add(_systemAudioHint);

        _systemAudioToggle = new ToggleSwitch
        {
            Location = new Point(446, 39),
            Size = new Size(46, 26),
            Font = _fontBase,
            TabIndex = 0,
        };
        cardAudio.Controls.Add(_systemAudioToggle);
        cardAudio.Controls.Add(MakeLabel("麦克风", 20, 70, 92, 32, _fontBase, Theme.TextPrimary, Color.White));

        _microphoneHint = MakeLabel("", 112, 70, 322, 32, _fontSmall, Theme.TextFaint, Color.White);
        cardAudio.Controls.Add(_microphoneHint);

        _microphoneToggle = new ToggleSwitch
        {
            Location = new Point(446, 73),
            Size = new Size(46, 26),
            Font = _fontBase,
            TabIndex = 1,
        };
        cardAudio.Controls.Add(_microphoneToggle);

        // ---------- Card 4: output folder ----------
        var cardFolder = new CardPanel
        {
            Location = new Point(24, 468),
            Size = new Size(512, 86),
            TabIndex = 3,
        };
        cardFolder.Controls.Add(MakeLabel("保存到", 20, 10, 120, 22, _fontCardTitle, Theme.TextPrimary, Color.White));

        _folderLabel = new Label
        {
            Location = new Point(20, 38),
            Size = new Size(290, 36),
            Font = _fontAction,
            ForeColor = Theme.TextSecondary,
            BackColor = Color.White,
            AutoEllipsis = true,
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        cardFolder.Controls.Add(_folderLabel);
        _toolTip.SetToolTip(_folderLabel, _settings.OutputFolder);

        _openFolderButton = new PillButton
        {
            Location = new Point(316, 38),
            Size = new Size(94, 36),
            Font = _fontAction,
            Style = PillButtonStyle.Quiet,
            Text = "打开文件夹",
            TabIndex = 0,
        };
        cardFolder.Controls.Add(_openFolderButton);

        _chooseFolderButton = new PillButton
        {
            Location = new Point(418, 38),
            Size = new Size(74, 36),
            Font = _fontAction,
            Style = PillButtonStyle.Secondary,
            Text = "更改…",
            TabIndex = 1,
        };
        cardFolder.Controls.Add(_chooseFolderButton);

        // ---------- Status / last file / primary action ----------
        _statusHint = new Label
        {
            Location = new Point(24, 564),
            Size = new Size(512, 42),
            Font = _fontBrandSub,
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Background,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false,
            TabStop = false,
        };
        _lastFileBanner = new LastFileBanner
        {
            Location = new Point(24, 564),
            Size = new Size(512, 42),
            Visible = false,
            TabIndex = 4,
        };

        _recordButton = new AccentButton
        {
            Location = new Point(24, 616),
            Size = new Size(512, 50),
            Font = _fontRecord,
            Text = "开始录制",
            HotkeyText = "F9",
            TabIndex = 5,
        };

        Controls.AddRange(new Control[]
        {
            logo, title, tagline,
            cardArea, cardVideo, cardAudio, cardFolder,
            _statusHint, _lastFileBanner, _recordButton,
        });
    }

    private static Label MakeLabel(
        string text,
        int x,
        int y,
        int width,
        int height,
        Font font,
        Color foreColor,
        Color backColor,
        ContentAlignment align = ContentAlignment.MiddleLeft)
    {
        return new Label
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, height),
            Font = font,
            ForeColor = foreColor,
            BackColor = backColor,
            TextAlign = align,
            AutoEllipsis = true,
            UseMnemonic = false,
            TabStop = false,
        };
    }

    private void ApplyLoadedStateToControls()
    {
        _monitorBox.SetItems(BuildMonitorItems(), Math.Max(0, _monitors.IndexOf(_selectedMonitor)));
        _areaModeControl.SelectedIndex = _regionMode ? 1 : 0;
        _fpsControl.SelectedIndex = Math.Max(0, Array.IndexOf(RecordingChoices.Fps, _fps));
        _qualityControl.SelectedIndex = _qualityPreset;
        _systemAudioToggle.Checked = _systemAudioAvailable && _settings.RecordSystemAudio;
        _microphoneToggle.Checked = _microphoneAvailable && _settings.RecordMicrophone;
    }

    private void WireEvents()
    {
        _monitorBox.SelectionChanged += (_, _) => BeginInvoke(new Action(OnMonitorChanged));
        _areaModeControl.SelectionChanged += (_, _) => OnAreaModeChanged();
        _selectRegionButton.Click += (_, _) =>
        {
            if (PickRegion() && _state == UiState.Idle)
            {
                _regionMode = true;
                UpdateSummary();
                PersistSettings();
            }
        };
        _fpsControl.SelectionChanged += (_, _) =>
        {
            int index = _fpsControl.SelectedIndex;
            if (index >= 0 && index < RecordingChoices.Fps.Length)
            {
                _fps = RecordingChoices.Fps[index];
                UpdateSummary();
                PersistSettings();
            }
        };
        _qualityControl.SelectionChanged += (_, _) =>
        {
            int index = _qualityControl.SelectedIndex;
            if (index >= 0 && index < RecordingChoices.QualityNames.Length)
            {
                _qualityPreset = index;
                UpdateSummary();
                PersistSettings();
            }
        };
        _systemAudioToggle.CheckedChanged += (_, _) =>
        {
            if (_systemAudioAvailable)
            {
                _settings.RecordSystemAudio = _systemAudioToggle.Checked;
                PersistSettings();
            }
        };
        _microphoneToggle.CheckedChanged += (_, _) =>
        {
            if (_microphoneAvailable)
            {
                _settings.RecordMicrophone = _microphoneToggle.Checked;
                PersistSettings();
            }
        };
        _chooseFolderButton.Click += (_, _) => ChooseFolder();
        _openFolderButton.Click += (_, _) => OpenFolder();
        _lastFileBanner.OpenRequested += OpenFile;
        _recordButton.Click += (_, _) => ToggleRecording();
    }

    private void SetupTray()
    {
        _trayMenu = new ContextMenuStrip
        {
            Font = _fontBase,
            ShowImageMargin = false,
            BackColor = Color.White,
            ForeColor = Theme.TextPrimary,
            Padding = new Padding(4, 4, 4, 4),
            Renderer = new ToolStripProfessionalRenderer(new TrayMenuColors()),
        };
        _menuToggle = new ToolStripMenuItem("开始录制 (F9)") { Padding = new Padding(4, 7, 12, 7) };
        _menuShow = new ToolStripMenuItem("显示主窗口") { Padding = new Padding(4, 7, 12, 7) };
        var menuExit = new ToolStripMenuItem("退出") { Padding = new Padding(4, 7, 12, 7) };
        _trayMenu.Items.Add(_menuToggle);
        _trayMenu.Items.Add(_menuShow);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(menuExit);
        _trayMenu.Opening += (_, _) => UpdateTrayState();

        _menuToggle.Click += (_, _) =>
        {
            if (_state == UiState.Idle)
            {
                _ = StartRecordingAsync();
            }
            else if (_state == UiState.Recording)
            {
                BeginStop();
            }
        };
        _menuShow.Click += (_, _) =>
        {
            if (_state == UiState.Idle)
            {
                ShowMainWindow();
            }
        };
        menuExit.Click += (_, _) => RequestExit();

        _trayIcon = new NotifyIcon
        {
            Icon = AppIcons.App,
            Text = "LiteRec 轻录",
            Visible = true,
            ContextMenuStrip = _trayMenu,
        };
        _trayIcon.DoubleClick += (_, _) =>
        {
            if (_state == UiState.Idle)
            {
                ShowMainWindow();
            }
        };
    }

    // ------------------------------------------------------------------ UI state

    private void UpdateSummary()
    {
        int width = _selectedMonitor.Bounds.Width;
        int height = _selectedMonitor.Bounds.Height;
        bool hasRegion = _regionMode && !_region.IsEmpty;
        if (hasRegion)
        {
            width = _region.Width;
            height = _region.Height;
        }

        _areaModeControl.SelectedIndex = _regionMode ? 1 : 0;
        _selectRegionButton.Visible = _regionMode;
        _selectRegionButton.Text = _region.IsEmpty ? "框选区域" : "重新框选";
        _fpsControl.SelectedIndex = Math.Max(0, Array.IndexOf(RecordingChoices.Fps, _fps));
        _qualityControl.SelectedIndex = _qualityPreset;

        if (_regionMode && _region.IsEmpty)
        {
            _areaSummary.Text = "尚未框选区域  ·  点击右侧「框选区域」在屏幕上拖动选择";
        }
        else
        {
            string kind = hasRegion ? "区域" : "整屏";
            _areaSummary.Text = $"输出 {width} × {height}  ·  {_fps} fps  ·  {kind}  ·  画质{RecordingChoices.QualityNames[_qualityPreset]}";
        }

        _qualityHint.Text = RecordingChoices.QualityHints[_qualityPreset];
        _folderLabel.Text = _settings.OutputFolder;
        _toolTip.SetToolTip(_folderLabel, _settings.OutputFolder);
    }

    private void UpdateAudioHints()
    {
        if (_systemAudioAvailable)
        {
            _systemAudioHint.Text = "录制电脑正在播放的声音";
            _systemAudioHint.ForeColor = Theme.TextFaint;
            _systemAudioToggle.Checked = _settings.RecordSystemAudio;
        }
        else
        {
            _systemAudioHint.Text = "未检测到可用的播放设备";
            _systemAudioHint.ForeColor = Theme.Warn;
            _systemAudioToggle.Checked = false;
        }

        if (_microphoneAvailable)
        {
            _microphoneHint.Text = "录制麦克风输入";
            _microphoneHint.ForeColor = Theme.TextFaint;
            _microphoneToggle.Checked = _settings.RecordMicrophone;
        }
        else
        {
            _microphoneHint.Text = "未检测到麦克风设备";
            _microphoneHint.ForeColor = Theme.Warn;
            _microphoneToggle.Checked = false;
        }
    }

    private void UpdateLastFileUi()
    {
        bool hasFile = !string.IsNullOrEmpty(_settings.LastFile) && File.Exists(_settings.LastFile);
        if (hasFile)
        {
            _lastFileBanner.FilePath = _settings.LastFile;
            _lastFileBanner.Visible = true;
            _statusHint.Visible = false;
        }
        else
        {
            _lastFileBanner.Visible = false;
            _statusHint.Visible = true;
            if (_hotkeyRegistered)
            {
                _statusHint.ForeColor = Theme.TextSecondary;
                _statusHint.Text = "按 F9 可在任意界面开始 / 停止；录制时主窗口会自动隐藏。";
            }
            else
            {
                _statusHint.ForeColor = Theme.Warn;
                _statusHint.Text = "F9 热键已被其他程序占用，请点击下方按钮或使用托盘菜单录制。";
            }
        }
    }

    private void UpdateInteraction()
    {
        bool idle = _state == UiState.Idle;
        _monitorBox.Enabled = idle;
        _areaModeControl.Enabled = idle;
        _selectRegionButton.Enabled = idle;
        _fpsControl.Enabled = idle;
        _qualityControl.Enabled = idle;
        _systemAudioToggle.Enabled = idle && _systemAudioAvailable;
        _microphoneToggle.Enabled = idle && _microphoneAvailable;
        _openFolderButton.Enabled = idle;
        _chooseFolderButton.Enabled = idle;
        _recordButton.Enabled = idle;
        _recordButton.HotkeyText = _hotkeyRegistered ? "F9" : "";
    }

    private void UpdateTrayState()
    {
        if (_trayIcon == null)
        {
            return;
        }
        _menuToggle.Text = _state switch
        {
            UiState.Idle => "开始录制 (F9)",
            UiState.Recording => "停止录制 (F9)",
            UiState.Starting => "正在准备录制…",
            _ => "正在保存视频…",
        };
        _menuToggle.Enabled = _state is UiState.Idle or UiState.Recording;
        _menuShow.Enabled = _state == UiState.Idle;

        _trayIcon.Icon = _state is UiState.Recording or UiState.Starting or UiState.Stopping
            ? AppIcons.Recording
            : AppIcons.App;

        string tip = _state switch
        {
            UiState.Starting => "LiteRec · 正在准备录制",
            UiState.Recording => "LiteRec · 录制中 " + FormatClock(_recordingWatch.Elapsed),
            UiState.Stopping => "LiteRec · 正在保存视频",
            _ => "LiteRec 轻录",
        };
        _trayIcon.Text = tip.Length > 62 ? tip[..62] : tip;
    }

    private static string FormatClock(TimeSpan elapsed)
    {
        return elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}"
            : $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
    }

    private void SetState(UiState state)
    {
        _state = state;
        UpdateInteraction();
        UpdateTrayState();
    }

    // ------------------------------------------------------------------ settings handlers

    private void OnMonitorChanged()
    {
        int index = _monitorBox.SelectedIndex;
        if (index < 0 || index >= _monitors.Count)
        {
            return;
        }
        Screen next = _monitors[index];
        if (string.Equals(next.DeviceName, _selectedMonitor.DeviceName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _selectedMonitor = next;
        _region = Rectangle.Empty;
        if (_regionMode)
        {
            if (!PickRegion())
            {
                _regionMode = false;
            }
        }
        UpdateSummary();
        PersistSettings();
    }

    private void OnAreaModeChanged()
    {
        if (_state != UiState.Idle)
        {
            return;
        }
        bool wantRegion = _areaModeControl.SelectedIndex == 1;
        if (wantRegion)
        {
            if (_region.IsEmpty && !PickRegion())
            {
                _regionMode = false;
                UpdateSummary();
                PersistSettings();
                return;
            }
            _regionMode = true;
        }
        else
        {
            _regionMode = false;
        }
        UpdateSummary();
        PersistSettings();
    }

    private bool PickRegion()
    {
        if (_state != UiState.Idle)
        {
            return false;
        }

        Cursor previous = Cursor;
        Cursor = Cursors.WaitCursor;
        RegionSelectorForm dialog;
        try
        {
            dialog = new RegionSelectorForm(_selectedMonitor.Bounds);
        }
        catch (Exception ex)
        {
            Cursor = previous;
            MessageBox.Show(this, "无法打开区域选择界面：\n" + ex.Message, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        finally
        {
            Cursor = previous;
        }

        using (dialog)
        {
            DialogResult result = dialog.ShowDialog(this);
            Activate();
            if (result == DialogResult.OK && IsValidRegion(dialog.SelectedRegion, _selectedMonitor.Bounds))
            {
                _region = dialog.SelectedRegion;
                return true;
            }
        }
        return false;
    }

    private static bool IsValidRegion(Rectangle region, Rectangle monitorBounds)
    {
        return region.Width >= RegionSelectorForm.MinRegionSize &&
               region.Height >= RegionSelectorForm.MinRegionSize &&
               region.Left >= 0 && region.Top >= 0 &&
               region.Right <= monitorBounds.Width && region.Bottom <= monitorBounds.Height;
    }

    private void ChooseFolder()
    {
        if (_state != UiState.Idle)
        {
            return;
        }
        string current = _settings.OutputFolder;
        string initial = Directory.Exists(current) ? current : Path.GetDirectoryName(current) ?? "";
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择视频保存文件夹",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };
        if (Directory.Exists(initial))
        {
            dialog.SelectedPath = initial;
        }
        if (dialog.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            _settings.OutputFolder = dialog.SelectedPath;
            UpdateSummary();
            PersistSettings();
        }
    }

    private void OpenFolder()
    {
        string folder = _settings.OutputFolder;
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "无法打开保存文件夹：\n" + ex.Message, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            MessageBox.Show(this, "文件已不存在，可能已被移动或删除。\n" + path, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _settings.LastFile = "";
            UpdateLastFileUi();
            PersistSettings();
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "无法打开视频：\n" + ex.Message, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void PersistSettings()
    {
        _settings.Fps = _fps;
        _settings.QualityPreset = _qualityPreset;
        _settings.MonitorDevice = _selectedMonitor.DeviceName;
        _settings.RegionMode = _regionMode && !_region.IsEmpty;
        _settings.RegionX = _region.X;
        _settings.RegionY = _region.Y;
        _settings.RegionWidth = _region.Width;
        _settings.RegionHeight = _region.Height;
        _settings.RegionMonitor = _region.IsEmpty ? "" : _selectedMonitor.DeviceName;
        if (_systemAudioAvailable)
        {
            _settings.RecordSystemAudio = _systemAudioToggle.Checked;
        }
        if (_microphoneAvailable)
        {
            _settings.RecordMicrophone = _microphoneToggle.Checked;
        }
        if (string.IsNullOrWhiteSpace(_settings.OutputFolder))
        {
            _settings.OutputFolder = SettingsStore.DefaultOutputFolder;
        }
        SettingsStore.Save(_settings);
    }

    // ------------------------------------------------------------------ recording flow

    private RecorderConfig BuildConfig(string outputPath)
    {
        bool region = _regionMode && !_region.IsEmpty;
        bool debug = string.Equals(Environment.GetEnvironmentVariable("LITEREC_DEBUG"), "1", StringComparison.Ordinal);
        return new RecorderConfig
        {
            DisplayDevice = _selectedMonitor.DeviceName,
            Region = region ? _region : null,
            Fps = _fps,
            VideoQuality = RecordingChoices.QualityLevels[_qualityPreset],
            CaptureSystemAudio = _systemAudioAvailable && _systemAudioToggle.Checked,
            CaptureMicrophone = _microphoneAvailable && _microphoneToggle.Checked,
            OutputPath = outputPath,
            EnableDebugLog = debug,
        };
    }

    private static string BuildOutputPath(string folder)
    {
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string path = Path.Combine(folder, $"LiteRec_{stamp}.mp4");
        int suffix = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(folder, $"LiteRec_{stamp}_{suffix}.mp4");
            suffix++;
        }
        return path;
    }

    private async Task StartRecordingAsync()
    {
        if (_state != UiState.Idle)
        {
            return;
        }

        // Make sure the selected display still exists (it may have been unplugged).
        Screen? current = Screen.AllScreens.FirstOrDefault(s =>
            string.Equals(s.DeviceName, _selectedMonitor.DeviceName, StringComparison.OrdinalIgnoreCase));
        if (current == null)
        {
            MessageBox.Show(this, "显示器配置已变化，请重新选择录制范围。", "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RefreshMonitors();
            return;
        }

        if (_regionMode)
        {
            if (_region.IsEmpty)
            {
                if (!PickRegion())
                {
                    _regionMode = false;
                    UpdateSummary();
                    PersistSettings();
                    return;
                }
            }
            if (!IsValidRegion(_region, _selectedMonitor.Bounds))
            {
                _region = Rectangle.Empty;
                _regionMode = false;
                UpdateSummary();
                PersistSettings();
                MessageBox.Show(this, "之前的录制区域已超出当前屏幕，请重新框选。", "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        string path;
        try
        {
            path = BuildOutputPath(_settings.OutputFolder);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "无法创建保存文件夹：\n" + _settings.OutputFolder + "\n\n" + ex.Message, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        PersistSettings();
        RecorderConfig config = BuildConfig(path);
        _currentOutputPath = path;
        _pendingStop = false;
        _exitAfterStop = false;

        var engine = new RecordingEngine();
        engine.StatusChanged += status => OnEngineStatusChanged(engine, status);
        engine.Completed += file => OnEngineCompleted(engine, file);
        engine.Failed += error => OnEngineFailed(engine, error);
        _engine = engine;

        SetState(UiState.Starting);
        _recordingBar.State = RecordingBarState.Preparing;
        _recordingBar.SetElapsed(TimeSpan.Zero);
        _recordingBar.ShowOn(_selectedMonitor);
        Hide();

        try
        {
            await Task.Run(() => engine.Start(config));
        }
        catch (Exception ex)
        {
            HandleFailure(engine, ex.GetBaseException().Message, path);
            return;
        }

        // If Windows refused to hide the pill from the capture, take it off screen entirely
        // rather than letting it appear in the video. F9 / tray still stop the recording.
        if (_engine == engine && !_recordingBar.ExclusionApplied)
        {
            PostToUi(() =>
            {
                if (_engine == engine)
                {
                    _recordingBar.HideBar();
                }
            });
        }
    }

    private void RefreshMonitors()
    {
        string previous = _selectedMonitor.DeviceName;
        _monitors.Clear();
        _monitors.AddRange(Screen.AllScreens);
        if (_monitors.Count == 0)
        {
            return;
        }
        _selectedMonitor = _monitors.FirstOrDefault(m => string.Equals(m.DeviceName, previous, StringComparison.OrdinalIgnoreCase))
                            ?? _monitors.FirstOrDefault(m => m.Primary)
                            ?? _monitors[0];
        _region = Rectangle.Empty;
        _regionMode = false;
        _monitorBox.SetItems(BuildMonitorItems(), Math.Max(0, _monitors.IndexOf(_selectedMonitor)));
        UpdateSummary();
        PersistSettings();
    }

    private void ToggleRecording()
    {
        if (_state == UiState.Idle)
        {
            _ = StartRecordingAsync();
        }
        else if (_state == UiState.Recording)
        {
            BeginStop();
        }
    }

    private void OnEngineStatusChanged(RecordingEngine engine, RecorderStatus status)
    {
        PostToUi(() =>
        {
            if (_engine != engine)
            {
                return;
            }
            if (status == RecorderStatus.Recording && _state == UiState.Starting)
            {
                _state = UiState.Recording;
                _recordingBar.State = RecordingBarState.Recording;
                _recordingWatch.Restart();
                _recordingBar.SetElapsed(TimeSpan.Zero);
                _uiTimer.Start();
                UpdateTrayState();

                if (_pendingStop)
                {
                    _pendingStop = false;
                    BeginStop();
                }
            }
        });
    }

    private void OnEngineCompleted(RecordingEngine engine, string filePath)
    {
        PostToUi(() => HandleCompletion(engine, string.IsNullOrWhiteSpace(filePath) ? _currentOutputPath : filePath));
    }

    private void OnEngineFailed(RecordingEngine engine, string error)
    {
        PostToUi(() => HandleFailure(engine, string.IsNullOrWhiteSpace(error) ? "未知错误" : error, _currentOutputPath));
    }

    private void BeginStop()
    {
        if (_state != UiState.Recording || _engine == null)
        {
            return;
        }
        RecordingEngine engine = _engine;
        SetState(UiState.Stopping);
        _recordingBar.State = RecordingBarState.Saving;
        _uiTimer.Stop();

        CancelStopTimeout();
        var cts = new CancellationTokenSource();
        _stopTimeoutCts = cts;
        CancellationToken token = cts.Token;

        _ = Task.Run(() =>
        {
            try
            {
                engine.Stop();
            }
            catch (Exception ex)
            {
                OnEngineFailed(engine, ex.GetBaseException().Message);
            }
        });

        _ = Task.Delay(TimeSpan.FromSeconds(20), token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                PostToUi(() =>
                {
                    if (_engine == engine && _state == UiState.Stopping)
                    {
                        HandleFailure(engine, "保存超时（超过 20 秒）。请检查磁盘空间，或视频文件是否被其他程序占用。", _currentOutputPath);
                    }
                });
            }
        }, TaskScheduler.Default);
    }

    private void CancelStopTimeout()
    {
        try
        {
            _stopTimeoutCts?.Cancel();
        }
        catch
        {
            // Ignore cancellation races.
        }
        _stopTimeoutCts?.Dispose();
        _stopTimeoutCts = null;
    }

    private void HandleCompletion(RecordingEngine engine, string filePath)
    {
        if (!ReferenceEquals(_engine, engine))
        {
            return;
        }
        CleanupSession();
        _recordingWatch.Stop();
        _settings.LastFile = filePath;
        PersistSettings();
        SetState(UiState.Idle);
        UpdateSummary();
        UpdateLastFileUi();
        UpdateTrayState();

        if (_exitAfterStop)
        {
            _exitAfterStop = false;
            _allowExit = true;
            Close();
            return;
        }

        ShowMainWindow();
        if (File.Exists(filePath))
        {
            // Make the freshly saved clip visible and easy to open.
            _lastFileBanner.FilePath = filePath;
        }
    }

    private void HandleFailure(RecordingEngine engine, string error, string filePath)
    {
        if (!ReferenceEquals(_engine, engine))
        {
            return;
        }
        bool exiting = _exitAfterStop;
        CleanupSession();
        _recordingWatch.Stop();
        _pendingStop = false;
        _exitAfterStop = false;

        string? partialPath = null;
        try
        {
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                var info = new FileInfo(filePath);
                if (info.Length == 0)
                {
                    info.Delete();
                }
                else
                {
                    partialPath = filePath;
                }
            }
        }
        catch
        {
            // Leave the file untouched if it cannot be inspected.
        }

        SetState(UiState.Idle);
        UpdateSummary();
        UpdateLastFileUi();
        UpdateTrayState();

        if (!exiting)
        {
            ShowMainWindow();
            string message = "录制失败：\n" + error;
            if (partialPath != null)
            {
                message += "\n\n未完成的文件保留在：\n" + partialPath;
            }
            message += "\n\n建议：确认显卡驱动为最新版本；如需排查，可设置环境变量 LITEREC_DEBUG=1 后重试，日志位于\n" + SettingsStore.DebugLogPath;
            MessageBox.Show(this, message, "LiteRec", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        else
        {
            _allowExit = true;
            Close();
        }
    }

    private void CleanupSession()
    {
        _uiTimer.Stop();
        CancelStopTimeout();
        _recordingBar.HideBar();

        RecordingEngine? engine = _engine;
        _engine = null;
        engine?.Dispose();
    }

    private void PostToUi(Action action)
    {
        if (IsDisposed || Disposing)
        {
            return;
        }
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window is shutting down.
            }
        }
        else
        {
            action();
        }
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        if (_state != UiState.Recording)
        {
            return;
        }
        TimeSpan elapsed = _recordingWatch.Elapsed;
        _recordingBar.SetElapsed(elapsed);
        _trayIcon.Text = $"LiteRec · 录制中 {FormatClock(elapsed)}";
    }

    private void ShowMainWindow()
    {
        if (!Visible)
        {
            Show();
        }
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        Activate();
        BringToFront();
    }

    private void RequestExit()
    {
        if (_state == UiState.Idle)
        {
            _allowExit = true;
            Close();
            return;
        }
        _exitAfterStop = true;
        if (_state == UiState.Recording)
        {
            BeginStop();
        }
        else if (_state == UiState.Starting)
        {
            _pendingStop = true;
        }
        // If already Stopping, the completion handler will see _exitAfterStop and close.
    }

    // ------------------------------------------------------------------ window / hotkey plumbing

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        BeginInvoke(new Action(() =>
        {
            if (_state == UiState.Idle)
            {
                ActiveControl = null;
            }
        }));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _hotkeyRegistered = NativeMethods.RegisterHotKey(Handle, HotkeyId, NativeMethods.ModNoRepeat, NativeMethods.VkF9);
        if (_recordButton != null)
        {
            _recordButton.HotkeyText = _hotkeyRegistered ? "F9" : "";
            UpdateLastFileUi();
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_hotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            ToggleRecording();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F9 && _state is UiState.Idle or UiState.Recording)
        {
            e.Handled = true;
            ToggleRecording();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowExit && _state != UiState.Idle)
        {
            e.Cancel = true;
            RequestExit();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _uiTimer.Stop();
        CancelStopTimeout();
        _engine?.Dispose();
        _engine = null;

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _trayMenu?.Dispose();
        _recordingBar?.Dispose();
        _toolTip.Dispose();

        PersistSettings();
        base.OnFormClosed(e);

        _fontBase.Dispose();
        _fontSmall.Dispose();
        _fontTiny.Dispose();
        _fontAction.Dispose();
        _fontActionBold.Dispose();
        _fontTitle.Dispose();
        _fontBrandSub.Dispose();
        _fontCardTitle.Dispose();
        _fontRecord.Dispose();
    }

    private sealed class TrayMenuColors : ProfessionalColorTable
    {
        public override Color MenuBorder => Theme.CardBorder;
        public override Color MenuItemBorder => Theme.HoverFill;
        public override Color MenuItemSelected => Theme.HoverFill;
        public override Color MenuItemSelectedGradientBegin => Theme.HoverFill;
        public override Color MenuItemSelectedGradientEnd => Theme.HoverFill;
        public override Color ToolStripDropDownBackground => Color.White;
        public override Color ImageMarginGradientBegin => Color.White;
        public override Color ImageMarginGradientMiddle => Color.White;
        public override Color ImageMarginGradientEnd => Color.White;
    }
}
