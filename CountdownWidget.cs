using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DesktopCountdown;

/// <summary>
/// 桌面层倒计时窗口：无边框、不抢焦点、半透明，平时鼠标穿透，始终位于应用窗口之下。
/// 拖动模式下临时取消穿透，让用户按住卡片把它挪到桌面任意位置；拖动瞬间窗口改挂到普通桌面顶层
/// （配合鼠标捕获最稳），松手后再挂回 WorkerW 继续“贴着壁纸”。
/// </summary>
public sealed class CountdownWidget : Form
{
    private const int BaseWidth = 340;
    private const int BaseHeight = 220;

    private AppConfig _config;
    private CountdownResult _result;
    private readonly System.Windows.Forms.Timer _timer;
    private bool _exiting;

    private bool _dragging;
    private bool _dragged;
    private Point _dragOrigin;
    private Point _windowOrigin;
    private Rectangle _dragStartRect;
    private readonly System.Windows.Forms.Timer _dragEndTimer;

    /// <summary>拖动结束、位置已写入 CurrentConfig，调用方负责保存。</summary>
    public event Action? Moved;

    public AppConfig CurrentConfig => _config;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsDragMode { get; private set; }

    public CountdownWidget(AppConfig config)
    {
        _config = config;
        _result = CountdownCalculator.Calculate(config.TargetName, config.TargetDate, config.IncludeTargetDay);

        Text = "DesktopCountdownWidget";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = false;
        BackColor = Color.FromArgb(14, 19, 28);
        DoubleBuffered = true;
        Cursor = Cursors.SizeAll;
        SetStyle(ControlStyles.ResizeRedraw, true);

        _timer = new System.Windows.Forms.Timer { Interval = 30_000 };
        _timer.Tick += (_, _) => RefreshDisplay();
        _timer.Start();

        // 鼠标离开卡片后延时退出拖动模式，给用户“再挪一点”的余地，同时保证不会一直挡住桌面
        _dragEndTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _dragEndTimer.Tick += (_, _) =>
        {
            if (IsDragMode && !_dragging) EndDragMode();
        };
    }

    /// <summary>再次双击程序图标时，由第二个实例发消息触发，直接打开配置页。</summary>
    public event EventHandler? ShowConfigRequested;

    protected override void WndProc(ref Message m)
    {
        uint wake = NativeMethods.WakeMessage;
        if (wake != 0 && (uint)m.Msg == wake)
        {
            ShowConfigRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        // 免疫 Win+D（显示桌面）：系统对所有顶层窗口发 SC_MINIMIZE，这里吞掉最小化请求，
        // 卡片永远留在桌面。挂到壁纸层（父窗口非 0）时本就不会收到该消息，这里是顶层模式兜底。
        if (m.Msg == NativeMethods.WM_SYSCOMMAND &&
            (m.WParam.ToInt32() & 0xFFF0) == NativeMethods.SC_MINIMIZE)
            return;

        base.WndProc(ref m);
    }

    private byte Alpha => (byte)Math.Round(255.0 * _config.OpacityPercent / 100.0);

    /// <summary>窗口已按 DPI 自动缩放，BaseWidth × Scale 即实际像素。</summary>
    /// <remarks>基类构造时会读 CreateParams，那时 _config 还没赋值，因此用空安全写法。</remarks>
    private float ScaleFactor => (float)(_config?.Scale ?? 1f);

    /// <summary>在窗口创建时就带上桌面层样式，避免运行时改样式被系统拒绝。</summary>
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE
                        | NativeMethods.WS_EX_LAYERED
                        | NativeMethods.WS_EX_TOOLWINDOW;
            if (IsDragMode) cp.ExStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
            else cp.ExStyle |= NativeMethods.WS_EX_TRANSPARENT;

            // 这里刻意不设 cp.Parent：把窗口创建成别的进程（explorer 壁纸层）的子窗口，
            // 会让拖动时的"脱开-移动-挂回"完全依赖 SetParent，而跨 DPI 感知模式的
            // SetParent 会被系统拒绝，拖一次之后就再也挂不回去。
            // 改为纯顶层窗口 + HWND_BOTTOM 沉底，并在 WndProc 里吞掉 Win+D 发来的
            // SC_MINIMIZE，效果同样是"窗口都最小化后卡片还在桌面上"。
            return cp;
        }
    }

    public void ApplyConfig(AppConfig config)
    {
        _config = config;
        ApplyVisualConfig();
        RefreshDisplay();
    }

    public void RefreshDisplay()
    {
        _result = CountdownCalculator.Calculate(_config.TargetName, _config.TargetDate, _config.IncludeTargetDay);
        if (IsHandleCreated && !_exiting)
        {
            // 每 30 秒把卡片压回所有窗口之下，防止被别的程序（如壁纸引擎）抬起来
            if (!_dragging)
                NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            Invalidate();
        }
    }

    /// <summary>进入拖动模式：取消鼠标穿透并把卡片提到桌面层最上方，亮出虚线提示框。</summary>
    public void BeginDragMode()
    {
        if (_exiting || !IsHandleCreated) return;
        Program.Log($"BeginDragMode: isDragMode={IsDragMode} parent={NativeMethods.GetParent(Handle)}");

        if (!IsDragMode)
        {
            IsDragMode = true;
            NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE,
                NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE) & ~NativeMethods.WS_EX_TRANSPARENT);
            Invalidate();
        }

        _dragEndTimer.Stop();
        _dragEndTimer.Start();
    }

    public void EndDragMode()
    {
        if (!IsDragMode) return;
        Program.Log($"EndDragMode: dragging={_dragging}");
        if (_dragging) EndDrag();
        IsDragMode = false;
        _dragEndTimer.Stop();

        if (IsHandleCreated && !_exiting)
        {
            NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE,
                NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE) | NativeMethods.WS_EX_TRANSPARENT);
            NativeMethods.AttachToDesktop(Handle);
            Invalidate();
        }
    }

    /// <summary>把卡片重新挂回桌面层最上方（配置页关闭后调用）。</summary>
    public void ReattachToDesktop()
    {
        if (_exiting || !IsHandleCreated) return;
        NativeMethods.AttachToDesktop(Handle);
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    /// <summary>当前位置转成配置坐标（相对主屏工作区左上角）。
    /// 一定要用 WinForms 的 Location：MoveToConfiguredPosition 写的就是它，
    /// 两者处在同一坐标系（都会按当前 DPI 换算），否则 150% 缩放下存进去的
    /// 位置再取出来会漂移甚至跑到屏幕外。GetWindowRect 返回的是物理像素，
    /// 与 Location 混用正是之前卡片跑到 (0,0) 的原因。</summary>
    public (int X, int Y) CapturePosition()
    {
        Rectangle area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        if (!IsHandleCreated) return (Location.X - area.Left, Location.Y - area.Top);

        int x = Location.X - area.Left;
        int y = Location.Y - area.Top;
        // (0,0) 在配置里被当作"还没拖动过"的哨兵值，这里挪开一格避免被误判
        if (x == 0 && y == 0)
        {
            x = MarginPixels;
            y = MarginPixels;
        }
        return (x, y);
    }

    /// <summary>退出前清掉分层窗口留下的像素，并强制桌面重绘。</summary>
    public void ClearFromDesktop()
    {
        if (_exiting) return;
        _exiting = true;
        _timer.Stop();
        _dragEndTimer.Stop();

        NativeMethods.Rect area = default;
        bool hasArea = IsHandleCreated && NativeMethods.GetWindowRect(Handle, out area);

        try
        {
            if (IsHandleCreated)
            {
                // 先把分层窗口透明化并隐藏，确保屏幕上不再保留它的内容
                NativeMethods.SetLayeredWindowAttributes(Handle, 0, 0, NativeMethods.LWA_ALPHA);
                Visible = false;
                Application.DoEvents();
            }

            if (hasArea) NativeMethods.RefreshDesktop(area);
            else NativeMethods.RefreshDesktop();
        }
        catch
        {
            // 退出过程不应因为重绘失败而卡住
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        base.OnHandleDestroyed(e);
        if (!_exiting) NativeMethods.RefreshDesktop();
    }

    private void ApplyVisualConfig()
    {
        if (!IsHandleCreated || _exiting) return;

        // 逻辑尺寸交给 WinForms 按当前 DPI 换算成物理像素（修复高 DPI 下卡片偏小）
        Size logical = new(
            Math.Max(180, (int)Math.Round(BaseWidth * ScaleFactor)),
            Math.Max(130, (int)Math.Round(BaseHeight * ScaleFactor)));
        if (ClientSize != logical) ClientSize = logical;   // 触发 OnClientSizeChanged → 更新圆角

        NativeMethods.SetLayeredWindowAttributes(Handle, 0, Alpha, NativeMethods.LWA_ALPHA);
        if (!_dragging) MoveToConfiguredPosition();
        Invalidate();
    }

    /// <summary>圆角裁剪跟随窗口实际大小，避免缩放后露出直角边。</summary>
    private void UpdateRegion()
    {
        Rectangle r = ClientRectangle;
        if (r.Width <= 0 || r.Height <= 0) return;
        using GraphicsPath path = RoundedPath(0, 0, r.Width, r.Height, 20 * ScaleFactor * (DeviceDpi / 96f));
        Region = new Region(path);
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        if (IsHandleCreated && !_exiting) UpdateRegion();
    }

    /// <summary>窗口句柄创建后尝试挂到壁纸 WorkerW（桌面层的一部分，Win+D 也不会把它收起）。
    /// 在低完整性级别（沙箱）下跨进程 SetParent 会被 UIPI 拒绝，此时静默保持顶层模式兜底，
    /// 卡片照常显示，只是会跟随 Win+D 一起最小化。</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!_exiting) NativeMethods.AttachToDesktop(Handle);
    }

    /// <summary>按配置（九宫格预设或用户拖动后的坐标）摆放卡片，保证完整落在屏幕工作区内。</summary>
    private void MoveToConfiguredPosition()
    {
        Screen screen = Screen.PrimaryScreen ?? Screen.AllScreens.First();
        Rectangle area = screen.WorkingArea;
        Size size = Size;

        int x, y;
        // (0,0) 是旧版本把物理坐标和逻辑坐标混用后写进配置的脏数据，
        // 会把卡片丢到屏幕左上角被窗口盖住，这里视为"没有自定义位置"处理。
        bool hasCustom = _config.UseCustomPosition && (_config.CustomX != 0 || _config.CustomY != 0);
        if (hasCustom)
        {
            (x, y) = (area.Left + _config.CustomX, area.Top + _config.CustomY);
        }
        else
        {
            Point offset = ComputePresetOffset(_config.Position, size, area, MarginPixels);
            (x, y) = (area.Left + offset.X, area.Top + offset.Y);
        }

        Location = AppConfig.ClampToWorkArea(x, y, size.Width, size.Height, screen);

        // 始终位于桌面层最上方、所有应用窗口之下
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    private int MarginPixels => Math.Max(8, (int)Math.Round(28 * ScaleFactor * (DeviceDpi / 96f)));

    /// <summary>纯计算版本，方便自测：返回相对工作区左上角的偏移。</summary>
    public static Point ComputePresetOffset(string position, Size cardSize, Rectangle workArea, int margin)
    {
        int x = position is "TopLeft" or "MiddleLeft" or "BottomLeft" ? margin
            : position is "TopCenter" or "Center" or "BottomCenter" ? (workArea.Width - cardSize.Width) / 2
            : workArea.Width - cardSize.Width - margin;
        int y = position is "TopLeft" or "TopCenter" or "TopRight" ? margin
            : position is "MiddleLeft" or "Center" or "MiddleRight" ? (workArea.Height - cardSize.Height) / 2
            : workArea.Height - cardSize.Height - margin;
        return new Point(x, y);
    }

    private static GraphicsPath RoundedPath(float x, float y, float w, float h, float radius)
    {
        float d = Math.Max(1f, Math.Min(radius * 2, Math.Min(w, h)));
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !IsDragMode) return;

        Program.Log($"OnMouseDown: cursor={Cursor.Position} location={Location} parent={NativeMethods.GetParent(Handle)}");
        _dragging = true;
        _dragged = false;
        _dragEndTimer.Stop();
        _dragOrigin = Cursor.Position;
        _windowOrigin = Location;
        _dragStartRect = RectangleToScreen(ClientRectangle);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;

        Point cursor = Cursor.Position;
        int dx = cursor.X - _dragOrigin.X;
        int dy = cursor.Y - _dragOrigin.Y;
        if (!_dragged) Program.Log($"OnMouseMove: first cursor={cursor} dx={dx} dy={dy} parent={NativeMethods.GetParent(Handle)}");

        NativeMethods.DetachFromDesktop(Handle);

        Screen screen = Screen.FromPoint(cursor);
        Rectangle area = screen.WorkingArea;
        Size size = Size;
        int x = Math.Clamp(_windowOrigin.X + dx, area.Left, Math.Max(area.Left, area.Right - size.Width));
        int y = Math.Clamp(_windowOrigin.Y + dy, area.Top, Math.Max(area.Top, area.Bottom - size.Height));
        Location = new Point(x, y);

        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

        if (dx != 0 || dy != 0) _dragged = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging) EndDrag();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (IsDragMode) _dragEndTimer.Stop();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (IsDragMode && !_dragging) _dragEndTimer.Stop();
    }

    private void EndDrag()
    {
        _dragging = false;
        Program.Log($"EndDrag: dragged={_dragged}");

        if (_dragged)
        {
            (int x, int y) = CapturePosition();
            Program.Log($"EndDrag: captured=({x},{y})");
            _config.UseCustomPosition = true;
            _config.CustomX = x;
            _config.CustomY = y;

            Rectangle old = _dragStartRect;
            if (Screen.PrimaryScreen != null) old.Intersect(Screen.PrimaryScreen.Bounds);
            NativeMethods.RefreshDesktop(new NativeMethods.Rect
            {
                Left = old.Left,
                Top = old.Top,
                Right = old.Right,
                Bottom = old.Bottom,
            });
            Moved?.Invoke();
            Program.Log("EndDrag: Moved invoked");
        }

        NativeMethods.AttachToDesktop(Handle);
        Program.Log($"EndDrag: attached parent={NativeMethods.GetParent(Handle)}");
        NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

        if (IsDragMode) _dragEndTimer.Start();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RenderCard(e.Graphics, ClientSize.Width, ClientSize.Height, ScaleFactor * (DeviceDpi / 96f), IsDragMode);
    }

    /// <summary>把卡片画到任意 Graphics 上：窗口绘制与预览图共用同一套逻辑，保证两者一致。</summary>
    public void RenderCard(Graphics g, float w, float h, float s, bool dragMode)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var full = new RectangleF(0, 0, w, h);
        float radius = 20f * s;
        Color accentColor = dragMode ? Color.FromArgb(56, 189, 248) : AccentColor;

        // ── 卡片底板：深靛蓝对角渐变 + 顶部柔光 + 底部压暗 + 一圈细亮边 ──
        using (GraphicsPath card = RoundedPath(0.5f, 0.5f, w - 1, h - 1, radius))
        {
            using var bg = new LinearGradientBrush(full, Color.FromArgb(44, 57, 84), Color.FromArgb(16, 22, 34), 55f);
            g.FillPath(bg, card);
            g.SetClip(card, CombineMode.Intersect);

            // 柔光铺满整张卡片再淡出，避免出现明显的横向分界线
            using (var sheen = new LinearGradientBrush(full,
                       Color.FromArgb(30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            {
                var blend = new ColorBlend
                {
                    Colors = [Color.FromArgb(30, 255, 255, 255), Color.FromArgb(10, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)],
                    Positions = [0f, 0.45f, 1f],
                };
                sheen.InterpolationColors = blend;
                g.FillRectangle(sheen, full);
            }

            // 左下角一层淡淡的强调色光晕，让卡片不那么“死板”
            using (var glow = new GraphicsPath())
            {
                glow.AddEllipse(-w * 0.35f, h * 0.45f, w * 1.1f, h * 1.1f);
                using var path = new PathGradientBrush(glow)
                {
                    CenterColor = Color.FromArgb(26, accentColor),
                    SurroundColors = [Color.FromArgb(0, accentColor)],
                };
                g.FillPath(path, glow);
            }

            g.ResetClip();
            using var edge = new Pen(Color.FromArgb(56, 255, 255, 255), Math.Max(1f, s));
            g.DrawPath(edge, card);
        }

        // ── 左侧竖向强调条，颜色随状态变化 ──
        using (GraphicsPath bar = RoundedPath(1.5f * s, 34 * s, 4f * s, 52 * s, 2f * s))
        {
            using var barBrush = new SolidBrush(accentColor);
            g.FillPath(barBrush, bar);
        }

        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var centerNear = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
        };

        // ── 顶部小标签 ──
        using (var tagFont = new Font("Microsoft YaHei UI", 9f * s, FontStyle.Regular, GraphicsUnit.Point))
        using (var tagBrush = new SolidBrush(Color.FromArgb(146, 162, 188)))
        {
            g.DrawString($"{_config.TargetName} · 目标日倒计时", tagFont, tagBrush,
                new RectangleF(28 * s, 18 * s, w - 56 * s, 22 * s), centerNear);
        }

        // ── 主数字 + 单位 ──
        string numberText = _result.RemainingDays.ToString();
        using (var numberFont = new Font("Segoe UI", 60f * s, FontStyle.Bold, GraphicsUnit.Point))
        using (var unitFont = new Font("Microsoft YaHei UI", 17f * s, FontStyle.Bold, GraphicsUnit.Point))
        using (var numberBrush = new SolidBrush(_result.IsPast ? Color.FromArgb(138, 152, 174) : Color.FromArgb(245, 249, 255)))
        using (var unitBrush = new SolidBrush(accentColor))
        {
            SizeF numberSize = g.MeasureString(numberText, numberFont, PointF.Empty, StringFormat.GenericTypographic);
            SizeF unitSize = g.MeasureString("天", unitFont, PointF.Empty, StringFormat.GenericTypographic);
            float gap = 7f * s;
            float blockWidth = numberSize.Width + gap + unitSize.Width;
            float startX = (w - blockWidth) / 2f;
            float baselineTop = (h - numberSize.Height) / 2f + 4 * s;

            g.DrawString(numberText, numberFont, numberBrush, new PointF(startX, baselineTop));

            // “天”贴着数字基线垂直居中，字号小一号，避免和数字挤在一起
            float unitCenterY = baselineTop + numberSize.Height - numberSize.Height * 0.18f;
            g.DrawString("天", unitFont, unitBrush,
                new PointF(startX + numberSize.Width + gap, unitCenterY - unitSize.Height / 2f));
        }

        // ── 目标日期 ──
        using (var dateFont = new Font("Microsoft YaHei UI", 10.5f * s))
        using (var subBrush = new SolidBrush(Color.FromArgb(136, 152, 178)))
        {
            g.DrawString(_config.TargetDate.ToString("yyyy 年 M 月 d 日"), dateFont, subBrush,
                new RectangleF(0, h - 62 * s, w, 20 * s), center);
        }

        // ── 状态胶囊 / 拖动提示 ──
        string pillText;
        Color pillBg, pillFg;
        if (dragMode)
        {
            pillText = _dragging ? "松手即可放下" : "拖动模式：按住卡片移动";
            pillBg = accentColor;
            pillFg = Color.FromArgb(12, 20, 32);
        }
        else if (!string.IsNullOrEmpty(_result.StatusText))
        {
            pillText = _result.StatusText;
            pillBg = _result.IsPast ? Color.FromArgb(71, 85, 105) : Color.FromArgb(250, 204, 92);
            pillFg = _result.IsPast ? Color.FromArgb(226, 232, 240) : Color.FromArgb(36, 28, 6);
        }
        else
        {
            pillText = "";
            pillBg = pillFg = Color.Transparent;
        }

        if (pillText.Length > 0)
        {
            using var pillFont = new Font("Microsoft YaHei UI", 9.5f * s, FontStyle.Bold, GraphicsUnit.Point);
            SizeF textSize = g.MeasureString(pillText, pillFont);
            float pillWidth = Math.Min(w - 40 * s, textSize.Width + 26 * s);
            float pillHeight = 26 * s;
            float pillX = (w - pillWidth) / 2f;
            float pillY = h - 30 * s - pillHeight / 2f;

            using GraphicsPath pillPath = RoundedPath(pillX, pillY, pillWidth, pillHeight, pillHeight / 2);
            using var pillBrush = new SolidBrush(pillBg);
            g.FillPath(pillBrush, pillPath);
            using var pillTextBrush = new SolidBrush(pillFg);
            g.DrawString(pillText, pillFont, pillTextBrush, new RectangleF(pillX, pillY, pillWidth, pillHeight), center);
        }

        // 拖动模式：一圈虚线框，明确“现在可以拖这里”
        if (dragMode)
        {
            using GraphicsPath outline = RoundedPath(5 * s, 5 * s, w - 10 * s, h - 10 * s, radius - 4 * s);
            using var focus = new Pen(Color.FromArgb(190, accentColor), Math.Max(1.4f, 1.4f * s)) { DashStyle = DashStyle.Dash };
            g.DrawPath(focus, outline);
        }
    }

    private Color AccentColor
    {
        get
        {
            if (IsDragMode) return Color.FromArgb(56, 189, 248);
            if (_result.IsPast) return Color.FromArgb(100, 116, 139);
            if (!string.IsNullOrEmpty(_result.StatusText)) return Color.FromArgb(250, 204, 92);
            return Color.FromArgb(56, 189, 248);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _dragEndTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
