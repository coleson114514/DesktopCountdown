using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopCountdown;

/// <summary>配置页：深色卡片式布局，白色内容面板 + 分组标题 + 自定义开关控件。</summary>
public sealed class ConfigForm : Form
{
    private static readonly Color PageBack = Color.FromArgb(16, 22, 33);
    private static readonly Color CardBack = Color.FromArgb(24, 32, 46);
    private static readonly Color FieldBack = Color.FromArgb(39, 51, 71);
    private static readonly Color TextMain = Color.FromArgb(226, 233, 243);
    private static readonly Color TextSub = Color.FromArgb(138, 152, 174);
    private static readonly Color Accent = Color.FromArgb(56, 189, 248);
    private static readonly Color Warn = Color.FromArgb(245, 181, 68);
    private static readonly Color Info = Color.FromArgb(74, 222, 160);

    private readonly AppConfig _current;
    private readonly FieldBox _nameBox;
    private readonly DarkDatePicker _date;
    private readonly DarkCheckBox _include;
    private readonly FieldBox _passwordBox;
    private readonly Button _togglePassword;
    private readonly DarkCheckBox _clearPassword;
    private readonly DarkCheckBox _requirePassword;
    private readonly DarkSlider _scale;
    private readonly Label _scaleLabel;
    private readonly DarkSlider _opacity;
    private readonly Label _opacityLabel;
    private readonly ComboBox _position;
    private readonly Panel _positionHint;
    private readonly ToggleSwitch _autostart;
    private readonly Label _autostartHint;
    private readonly Label _status;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AppConfig? Result { get; private set; }

    public event Action? ExitRequested;

    public ConfigForm(AppConfig config)
    {
        _current = config;

        Text = "桌面倒计时 · 配置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        BackColor = PageBack;
        ClientSize = new Size(624, 690);
        Font = new Font("Microsoft YaHei UI", 9f);
        DoubleBuffered = true;

        // ── 顶部标题栏 ──
        // 注意：Dock 停靠顺序与 Controls 添加顺序相反，Fill 必须先加，Top 后加才会「让位」，
        // 否则滚动区会盖住标题栏（之前就踩过这个坑）。
        var titleBar = new TitleBar("桌面倒计时", "配置修改后点击“保存并应用”立即生效") { Dock = DockStyle.Top, Height = 112 };

        const int pad = 22;
        int contentWidth = ClientSize.Width - pad * 2;

        var scroll = new ScrollablePanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = PageBack,
            Padding = new Padding(0, 8, 0, 8)
        };
        Controls.Add(scroll);
        Controls.Add(titleBar);

        const int cardX = 14;
        int cardW = contentWidth - cardX * 2;
        int cardInner = cardW - 40;
        int y = 2;

        // ══ 基本内容 ══
        var card1 = NewCard(cardX, y, cardW, 190);
        scroll.Controls.Add(card1);
        card1.Controls.Add(SectionHeader("基本内容", 20, card1));
        card1.Controls.Add(FieldLabel("目标日名称", 20, 58, 110));
        _nameBox = new FieldBox(NewTextBox(new Rectangle(0, 0, cardInner - 150, 34), config.TargetName)) { Location = new Point(150, 52) };
        card1.Controls.Add(_nameBox);

        card1.Controls.Add(FieldLabel("目标日期", 20, 108, 110));
        _date = new DarkDatePicker
        {
            Location = new Point(150, 103),
            Size = new Size(220, 32),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd",
            Value = config.TargetDate
        };
        card1.Controls.Add(_date);

        _include = new DarkCheckBox
        {
            Location = new Point(20, 152),
            Size = new Size(cardInner - 20, 24),
            Text = "包含目标日（当天显示“今天是…目标日”）",
            Checked = config.IncludeTargetDay,
        };
        card1.Controls.Add(_include);
        y += card1.Height + 12;

        // ══ 显示外观 ══
        var card2 = NewCard(cardX, y, cardW, 206);
        scroll.Controls.Add(card2);
        card2.Controls.Add(SectionHeader("显示外观", 20, card2));

        int initialScale = (int)Math.Round(config.Scale * 100);
        _scaleLabel = SliderLabel($"卡片大小  {initialScale}%", 46);
        card2.Controls.Add(_scaleLabel);
        _scale = NewSlider(new Rectangle(20, 66, cardInner - 20, 30), 50, 200, 5, initialScale);
        _scale.ValueChanged += (_, _) => _scaleLabel.Text = $"卡片大小  {_scale.Value}%";
        card2.Controls.Add(_scale);

        _opacityLabel = SliderLabel($"不透明度  {config.OpacityPercent}%", 110);
        card2.Controls.Add(_opacityLabel);
        _opacity = NewSlider(new Rectangle(20, 130, cardInner - 20, 30), 40, 100, 5, config.OpacityPercent);
        _opacity.ValueChanged += (_, _) => _opacityLabel.Text = $"不透明度  {_opacity.Value}%";
        card2.Controls.Add(_opacity);

        _positionHint = new Panel { Location = new Point(20, 172), Size = new Size(cardInner - 20, 22), BackColor = Color.Transparent };
        _positionHint.Controls.Add(Hint("拖动卡片可自由摆放；选择位置会覆盖拖放结果。", 0, 2, cardInner - 20, Info));
        card2.Controls.Add(_positionHint);
        y += card2.Height + 12;

        // ══ 位置与启动 ══
        var card3 = NewCard(cardX, y, cardW, 150);
        scroll.Controls.Add(card3);
        card3.Controls.Add(SectionHeader("位置与启动", 20, card3));

        card3.Controls.Add(FieldLabel("卡片位置", 20, 56, 110));
        _position = new ComboBox
        {
            Location = new Point(150, 51),
            Size = new Size(180, 30),
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = FieldBack,
            ForeColor = TextMain
        };
        _position.Items.Add(CustomPositionItem);
        foreach (string key in AppConfig.PositionKeys) _position.Items.Add(AppConfig.PositionLabel(key));
        _position.SelectedIndex = config.UseCustomPosition
            ? 0
            : Math.Max(1, Array.IndexOf(AppConfig.PositionKeys, config.Position) + 1);
        card3.Controls.Add(_position);

        _autostart = new ToggleSwitch { Location = new Point(20, 104), Size = new Size(48, 25), Checked = config.LaunchAtStartup };
        _autostart.CheckedChanged += (_, _) => OnAutostartToggled();
        card3.Controls.Add(_autostart);
        card3.Controls.Add(new Label
        {
            Text = "开机自动启动",
            Location = new Point(78, 100),
            Size = new Size(110, 30),
            ForeColor = TextMain,
            TextAlign = ContentAlignment.MiddleLeft
        });
        _autostartHint = Hint("", 182, 100, cardInner - 182, TextSub);
        card3.Controls.Add(_autostartHint);
        RefreshAutostartHint();
        y += card3.Height + 12;

        // ══ 访问密码 ══
        var card4 = NewCard(cardX, y, cardW, 196);
        scroll.Controls.Add(card4);
        card4.Controls.Add(SectionHeader("访问密码", 20, card4));

        card4.Controls.Add(FieldLabel("新密码", 20, 56, 110));
        _passwordBox = new FieldBox(NewTextBox(new Rectangle(0, 0, 230, 34), "")) { Location = new Point(150, 50) };
        _passwordBox.Inner.PasswordChar = '●';
        _passwordBox.Inner.PlaceholderText = "留空表示不修改";
        card4.Controls.Add(_passwordBox);
        _togglePassword = NewButton("显示", new Rectangle(390, 51, 66, 32), false);
        _togglePassword.Click += (_, _) =>
        {
            bool visible = _passwordBox.Inner.PasswordChar == '\0';
            _passwordBox.Inner.PasswordChar = visible ? '●' : '\0';
            _togglePassword.Text = visible ? "显示" : "隐藏";
        };
        card4.Controls.Add(_togglePassword);
        card4.Controls.Add(Hint("至少 6 位，且必须同时包含字母和数字。", 150, 84, cardInner - 150, TextSub));

        _clearPassword = new DarkCheckBox
        {
            Location = new Point(20, 116),
            Size = new Size(cardInner - 20, 24),
            Text = "清除当前密码（打开配置和退出程序将不再验证）",
            Enabled = config.HasPassword
        };
        card4.Controls.Add(_clearPassword);

        _requirePassword = new DarkCheckBox
        {
            Location = new Point(20, 146),
            Size = new Size(cardInner - 20, 24),
            Text = "打开配置页需要验证密码",
            Checked = config.RequirePasswordForConfig
        };
        card4.Controls.Add(_requirePassword);
        y += card4.Height + 14;

        // ── 底部操作栏 ──
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Color.FromArgb(19, 26, 38) };
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(38, 50, 68));
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };
        // 停靠顺序：Fill 先加、Bottom 后加（同理，Bottom 才能插在 Fill 下面）
        Controls.Add(footer);

        _status = new Label
        {
            Location = new Point(pad, 20),
            Size = new Size(240, 24),
            ForeColor = TextSub,
            Text = "",
            AutoEllipsis = true
        };
        footer.Controls.Add(_status);

        var save = NewButton("保存并应用", new Rectangle(0, 15, 120, 34), true);
        save.Location = new Point(footer.Width - pad - 120 - 12 - 88 - 12 - 88, 15);
        save.Click += (_, _) => Save();
        var cancel = NewButton("取消", new Rectangle(0, 15, 88, 34), false);
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Location = new Point(save.Right + 12, 15);
        var exit = NewButton("退出程序", new Rectangle(0, 15, 88, 34), false);
        exit.Location = new Point(cancel.Right + 12, 15);
        exit.Click += (_, _) => ExitRequested?.Invoke();
        AcceptButton = save;
        CancelButton = cancel;
        footer.Controls.AddRange(new Control[] { save, cancel, exit });

        // 配置记录的是拖动后的坐标时，位置下拉显示“自定义”
        StatusHintRefresh();
    }

    private void StatusHintRefresh()
    {
        _status.Text = _current.UseCustomPosition
            ? $"当前位置：卡片已拖动到 x={_current.CustomX}, y={_current.CustomY}"
            : "";
    }

    private const string CustomPositionItem = "自定义（拖动摆放）";

    private Panel NewCard(int x, int y, int width, int height)
    {
        var card = new Panel
        {
            Location = new Point(x, y),
            Size = new Size(width, height),
            BackColor = CardBack
        };
        card.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(44, 57, 78));
            using GraphicsPath path = RoundRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), 10);
            e.Graphics.DrawPath(pen, path);
        };
        return card;
    }

    private static Label SectionHeader(string text, int x, Control card) => new()
    {
        Text = text,
        Location = new Point(x, 18),
        Size = new Size(card.Width - x * 2, 24),
        ForeColor = Accent,
        Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold)
    };

    private static Label FieldLabel(string text, int x, int y, int width) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, 30),
        ForeColor = TextSub,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private Label SliderLabel(string text, int y) => new()
    {
        Text = text,
        Location = new Point(20, y),
        Size = new Size(400, 22),
        ForeColor = TextMain
    };

    private static TextBox NewTextBox(Rectangle bounds, string text) => new()
    {
        Location = bounds.Location,
        Size = bounds.Size,
        Text = text,
        BorderStyle = BorderStyle.None,
        BackColor = FieldBack,
        ForeColor = TextMain,
        Font = new Font("Microsoft YaHei UI", 9.5f),
    };

    private static DarkSlider NewSlider(Rectangle bounds, int min, int max, int step, int value)
    {
        var slider = new DarkSlider
        {
            Location = bounds.Location,
            Size = bounds.Size,
            Minimum = min,
            Maximum = max,
            SmallChange = step,
        };
        slider.Value = Math.Clamp(value, min, max);
        return slider;
    }

    private static Label Hint(string text, int x, int y, int width, Color color) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, 20),
        ForeColor = color,
        Font = new Font("Microsoft YaHei UI", 8.25f),
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static Button NewButton(string text, Rectangle bounds, bool primary)
    {
        var button = new Button
        {
            Text = text,
            Location = bounds.Location,
            Size = bounds.Size,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            BackColor = primary ? Accent : FieldBack,
            ForeColor = primary ? Color.FromArgb(12, 20, 32) : TextMain,
            Font = new Font("Microsoft YaHei UI", 9f, primary ? FontStyle.Bold : FontStyle.Regular)
        };
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        button.FlatAppearance.BorderColor = Color.FromArgb(58, 72, 96);
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(96, 205, 250) : Color.FromArgb(51, 66, 90);
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(40, 170, 220) : Color.FromArgb(44, 57, 78);
        return button;
    }

    private static GraphicsPath RoundRect(Rectangle r, int radius) =>
        RoundRect(new RectangleF(r.X, r.Y, r.Width, r.Height), radius);

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = Math.Max(1f, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    // ── 开机自启 ──

    private void OnAutostartToggled()
    {
        string? error = StartupManager.SetEnabled(_autostart.Checked);
        if (error != null)
        {
            _autostart.SetCheckedSilently(!_autostart.Checked);
            MessageBox.Show(error, "开机自启动", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        RefreshAutostartHint();
    }

    private void RefreshAutostartHint()
    {
        _autostartHint.Text = _autostart.Checked
            ? "登录 Windows 后自动显示倒计时（当前用户）"
            : "登录 Windows 后不会自动显示";
        _autostartHint.ForeColor = _autostart.Checked ? Info : TextSub;
    }

    // ── 保存 ──

    private void Save()
    {
        string name = _nameBox.Inner.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            WarnUser("请填写目标日名称。", "基本内容");
            return;
        }

        string password = _passwordBox.Inner.Text;
        if (!_clearPassword.Checked && password.Length > 0 && !AppConfig.IsValidPasswordFormat(password))
        {
            WarnUser("密码至少 6 位，且必须同时包含字母和数字。", "密码格式不正确");
            return;
        }

        var cfg = new AppConfig
        {
            TargetName = name,
            TargetDate = _date.Value.Date,
            IncludeTargetDay = _include.Checked,
            RequirePasswordForConfig = _requirePassword.Checked,
            Scale = _scale.Value / 100.0,
            OpacityPercent = _opacity.Value,
            Position = ResolvePositionKey(out bool custom),
            UseCustomPosition = custom,
            CustomX = _current.CustomX,
            CustomY = _current.CustomY,
            LaunchAtStartup = _autostart.Checked
        };

        if (_clearPassword.Checked)
        {
            cfg.RequirePasswordForConfig = false;
        }
        else if (password.Length > 0)
        {
            cfg.SetPassword(password);
        }
        else
        {
            cfg.PasswordSalt = _current.PasswordSalt;
            cfg.PasswordHash = _current.PasswordHash;
        }

        if (cfg.RequirePasswordForConfig && !cfg.HasPassword)
        {
            WarnUser("启用“打开配置页需要验证密码”时，必须先设置密码。", "访问密码");
            return;
        }

        // 保存时再同步一次启动项，确保注册表状态与选择一致
        string? startupError = StartupManager.SetEnabled(cfg.LaunchAtStartup);
        if (startupError != null)
            MessageBox.Show(startupError + "\n其他设置已保存。", "开机自启动", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        Result = cfg;
        DialogResult = DialogResult.OK;
        Close();
    }

    private string ResolvePositionKey(out bool custom)
    {
        int index = _position.SelectedIndex;
        custom = index == 0;
        if (custom) return string.IsNullOrEmpty(_current.Position) ? "BottomRight" : _current.Position;
        int keyIndex = index - 1;
        return keyIndex >= 0 && keyIndex < AppConfig.PositionKeys.Length ? AppConfig.PositionKeys[keyIndex] : "BottomRight";
    }

    private void WarnUser(string message, string title)
    {
        _status.ForeColor = Warn;
        _status.Text = message;
        MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    /// <summary>
    /// 自绘深色滚动条的内容面板：WinForms 自带滚动条会画成系统浅色方块，和深色页面格格不入。
    /// 只在超出可视高度时才画一条细滚动条，其余时候完全不占位。
    /// </summary>
    private sealed class ScrollablePanel : Panel
    {
        private const int BarWidth = 8;

        public ScrollablePanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            int contentHeight = GetContentHeight();
            int viewHeight = ClientSize.Height;
            if (contentHeight <= viewHeight || viewHeight <= 0) return;

            float ratio = viewHeight / (float)contentHeight;
            int thumbHeight = Math.Max(36, (int)(viewHeight * ratio));
            int maxScroll = contentHeight - viewHeight;
            int thumbTop = maxScroll <= 0 ? 0 : (int)((viewHeight - thumbHeight) * (VerticalScroll.Value / (float)maxScroll));

            var thumb = new Rectangle(Width - BarWidth - 4, thumbTop + 2, BarWidth, thumbHeight - 4);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = RoundRect(new RectangleF(thumb.X, thumb.Y, thumb.Width, thumb.Height), BarWidth / 2f);
            using var brush = new SolidBrush(Color.FromArgb(74, 92, 118));
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        private int GetContentHeight()
        {
            int bottom = 0;
            foreach (Control child in Controls)
                if (child.Visible) bottom = Math.Max(bottom, child.Bottom);
            return bottom + Padding.Bottom;
        }
    }

    /// <summary>深色渐变标题栏 + 品牌色圆角图标，替代系统默认的白色标题区。</summary>
    private sealed class TitleBar : Control
    {
        private readonly string _subtitle;
        private readonly string _badge;

        public TitleBar(string title, string subtitle)
        {
            Text = title;
            _subtitle = subtitle;
            _badge = subtitle;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float s = DeviceDpi / 96f;

            // 背景：从顶部一抹靛蓝渐变到页面底色，右下角带一点强调色光晕
            var rect = new RectangleF(0, 0, Width, Height);
            using (var bg = new LinearGradientBrush(new RectangleF(0, -Height * 0.2f, Width, Height * 1.8f),
                       Color.FromArgb(34, 48, 72), PageBack, 90f))
            {
                g.FillRectangle(bg, rect);
            }
            g.SetClip(rect);
            using (var glow = new GraphicsPath())
            {
                glow.AddEllipse(Width * 0.55f, -Height * 0.9f, Width * 0.9f, Height * 1.6f);
                using var path = new PathGradientBrush(glow)
                {
                    CenterColor = Color.FromArgb(30, Accent),
                    SurroundColors = [Color.FromArgb(0, Accent)],
                };
                g.FillPath(path, glow);
            }
            g.ResetClip();

            // 图标：蓝紫渐变圆角方块，中间一个沙漏
            var iconRect = new Rectangle(24, (Height - 48) / 2 + 4, 48, 48);
            using (GraphicsPath icon = RoundRect(iconRect, 14f * s))
            {
                using var iconBg = new LinearGradientBrush(iconRect, Color.FromArgb(56, 189, 248), Color.FromArgb(129, 140, 248), 45f);
                g.FillPath(iconBg, icon);
                using var iconEdge = new Pen(Color.FromArgb(70, 255, 255, 255), 1f);
                g.DrawPath(iconEdge, icon);
            }
            using (var sand = new SolidBrush(Color.FromArgb(250, 252, 255)))
            {
                int cx = iconRect.X + iconRect.Width / 2;
                int top = iconRect.Y + 13, bottom = iconRect.Y + iconRect.Height - 13;
                var taper = new PointF[]
                {
                    new(cx - 9, top), new(cx + 9, top), new(cx, (top + bottom) / 2f),
                };
                var taper2 = new PointF[]
                {
                    new(cx - 9, bottom), new(cx + 9, bottom), new(cx, (top + bottom) / 2f),
                };
                g.FillPolygon(sand, taper);
                g.FillPolygon(sand, taper2);
            }

            using var titleFont = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold);
            using var titleBrush = new SolidBrush(TextMain);
            g.DrawString(Text, titleFont, titleBrush, new PointF(86, Height - 72));

            using var subFont = new Font("Microsoft YaHei UI", 8.75f);
            using var subBrush = new SolidBrush(TextSub);
            g.DrawString(_subtitle, subFont, subBrush, new PointF(87, Height - 44));

            using var line = new Pen(Color.FromArgb(34, 45, 62));
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>深色输入框外壳：圆角描边 + 内嵌无边框 TextBox，替代系统白底描边。</summary>
    private sealed class FieldBox : Control
    {
        private const int InsetX = 11;
        private const int InsetY = 9;

        public TextBox Inner { get; }

        public FieldBox(TextBox inner)
        {
            Inner = inner;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            inner.BackColor = FieldBack;
            inner.ForeColor = TextMain;
            inner.BorderStyle = BorderStyle.None;
            inner.GotFocus += (_, _) => Invalidate();
            inner.LostFocus += (_, _) => Invalidate();
            Size = inner.Size;
            Controls.Add(inner);
            LayoutInner();
            inner.TextChanged += (_, _) => { };
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            int h = Math.Max(14, Height - InsetY * 2);
            Inner.SetBounds(InsetX, InsetY, Math.Max(10, Width - InsetX * 2), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using GraphicsPath path = RoundRect(rect, 8f);
            using (var fill = new SolidBrush(FieldBack)) e.Graphics.FillPath(fill, path);
            using var edge = new Pen(Inner.Focused ? Accent : Color.FromArgb(52, 68, 92), 1f);
            e.Graphics.DrawPath(edge, path);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Inner.Focus();
        }
    }
    /// <summary>深色滑块：自绘轨道与圆点，避免系统白色控件风格。</summary>
    private sealed class DarkSlider : Control
    {
        private int _value;
        private bool _dragging;

        public event EventHandler? ValueChanged;

        public DarkSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = CardBack;
            Height = 30;
            Cursor = Cursors.Hand;
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Minimum { get; set; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Maximum { get; set; } = 100;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SmallChange { get; set; } = 1;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, Minimum, Maximum);
                if (_value == clamped) return;
                _value = clamped;
                ValueChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int cy = Height / 2;
            int x0 = 9, x1 = Width - 9;
            float t = Maximum > Minimum ? (_value - Minimum) / (float)(Maximum - Minimum) : 0f;
            int knobX = x0 + (int)Math.Round((x1 - x0) * t);

            using (var track = new Pen(Color.FromArgb(44, 57, 76), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(track, x0, cy, x1, cy);
            using (var fill = new Pen(Accent, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(fill, x0, cy, knobX, cy);

            if (_dragging)
            {
                using var halo = new SolidBrush(Color.FromArgb(46, Accent));
                g.FillEllipse(halo, knobX - 13, cy - 13, 26, 26);
            }
            using var knob = new SolidBrush(Color.FromArgb(248, 251, 255));
            g.FillEllipse(knob, knobX - 8, cy - 8, 16, 16);
            using var ring = new Pen(Accent, 2f);
            g.DrawEllipse(ring, knobX - 8, cy - 8, 16, 16);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _dragging = true;
            Capture = true;
            Focus();
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Value -= SmallChange;
            else if (e.KeyCode == Keys.Right) Value += SmallChange;
            else return;
            e.Handled = true;
        }

        private void SetFromX(int x)
        {
            int x0 = 9, x1 = Width - 9;
            float t = x1 > x0 ? Math.Clamp((x - x0) / (float)(x1 - x0), 0f, 1f) : 0f;
            Value = (int)Math.Round(Minimum + (Maximum - Minimum) * t);
        }
    }

    /// <summary>深色复选框：自绘方框 + 对勾，不跟随系统浅色主题。</summary>
    private sealed class DarkCheckBox : CheckBox
    {
        public DarkCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = TextMain;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var box = new Rectangle(0, (Height - 17) / 2, 17, 17);
            using (GraphicsPath path = RoundRect(box, 5f))
            {
                using var fill = new SolidBrush(Checked ? Accent : Color.FromArgb(41, 53, 73));
                g.FillPath(fill, path);
                using var edge = new Pen(Checked ? Accent : Color.FromArgb(78, 94, 118), 1f);
                g.DrawPath(edge, path);
            }

            if (Checked)
            {
                using var tick = new Pen(Color.FromArgb(12, 20, 32), 2f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                g.DrawLines(tick, new[]
                {
                    new PointF(box.X + 4.5f, box.Y + 8.5f),
                    new PointF(box.X + 7.4f, box.Y + 11.6f),
                    new PointF(box.X + 12.6f, box.Y + 5.4f),
                });
            }

            Color textColor = Enabled ? TextMain : Color.FromArgb(104, 118, 140);
            using var font = new Font(Font.FontFamily, 9f);
            using var brush = new SolidBrush(textColor);
            g.DrawString(Text, font, brush, new PointF(box.Right + 9, (Height - font.Height) / 2f));
        }
    }

    /// <summary>深色日期选择框：沿用 DateTimePicker 的日历逻辑，只把外观换成深色。</summary>
    private sealed class DarkDatePicker : DateTimePicker
    {
        public DarkDatePicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer, true);
            Font = new Font("Microsoft YaHei UI", 9.5f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath path = RoundRect(rect, 8f))
            {
                using var fill = new SolidBrush(FieldBack);
                g.FillPath(fill, path);
                using var edge = new Pen(Focused ? Accent : Color.FromArgb(52, 68, 92), 1f);
                g.DrawPath(edge, path);
            }

            using (var font = new Font("Microsoft YaHei UI", 9.5f))
            using (var brush = new SolidBrush(TextMain))
                g.DrawString(Value.ToString(CustomFormat), font, brush, new PointF(12, (Height - font.Height) / 2f));

            // 右侧日历图标
            float bx = Width - 30, by = (Height - 14) / 2f;
            using var iconPen = new Pen(Color.FromArgb(150, 168, 194), 1.4f);
            g.DrawRectangle(iconPen, bx, by + 2, 14, 12);
            g.DrawLine(iconPen, bx, by + 6, bx + 14, by + 6);
            g.DrawLine(iconPen, bx + 3.5f, by, bx + 3.5f, by + 4);
            g.DrawLine(iconPen, bx + 10.5f, by, bx + 10.5f, by + 4);
        }

        protected override void OnValueChanged(EventArgs eventargs)
        {
            base.OnValueChanged(eventargs);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }
    }

    /// <summary>轻量开关控件：纯 WinForms 自绘，不引入第三方库。</summary>
    private sealed class ToggleSwitch : Control
    {
        private bool _checked;

        public event EventHandler? CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                CheckedChanged?.Invoke(this, EventArgs.Empty);
                Invalidate();
            }
        }

        public void SetCheckedSilently(bool value)
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var track = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath path = RoundRect(track, Height / 2);

            if (_checked)
            {
                using var fill = new LinearGradientBrush(track, Color.FromArgb(96, 214, 255), Color.FromArgb(56, 189, 248), 25f);
                g.FillPath(fill, path);
                using var glow = new Pen(Color.FromArgb(70, Accent), 2f);
                g.DrawPath(glow, path);
            }
            else
            {
                using var fill = new SolidBrush(Color.FromArgb(46, 59, 80));
                g.FillPath(fill, path);
                using var edge = new Pen(Color.FromArgb(68, 84, 108), 1f);
                g.DrawPath(edge, path);
            }

            int diameter = Height - 6;
            int x = _checked ? Width - diameter - 3 : 3;
            using var knob = new SolidBrush(Color.FromArgb(252, 254, 255));
            g.FillEllipse(knob, x, 3, diameter, diameter);
            using var knobEdge = new Pen(Color.FromArgb(40, 0, 0, 0), 1f);
            g.DrawEllipse(knobEdge, x, 3, diameter, diameter);
        }
    }
}