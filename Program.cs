using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DesktopCountdown;

internal static class Program
{
    private static Mutex? _singleInstance;
    private static CountdownWidget? _widget;
    private static HotkeyHost? _hotkeys;
    private static NotifyIcon? _tray;
    private static bool _configOpen;
    private static bool _exiting;
    private static bool _dragModeShown;
    private static System.Windows.Forms.Timer? _configDelay;

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--selftest")
        {
            SelfTest.Run();
            return;
        }

        if (args.Length > 0 && args[0] == "--screenshot")
        {
            string shotPath = args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "screenshot.png");
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
            using var bitmap = new Bitmap(bounds.Width, bounds.Height);
            using (Graphics g = Graphics.FromImage(bitmap))
                g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            bitmap.Save(shotPath, ImageFormat.Png);
            return;
        }

        if (args.Length > 0 && args[0] == "--inspect")
        {
            InspectWidget();
            return;
        }

        if (args.Length > 0 && args[0] == "--preview")
        {
            Preview.Render(args.Length > 1 ? args[1] : AppContext.BaseDirectory);
            return;
        }

        if (args.Length > 0 && args[0] == "--diag")
        {
            ApplicationConfiguration.Initialize();
            Diag.RunConfig();
            return;
        }

        ApplicationConfiguration.Initialize();

        // 全局异常兜底：WinForms 事件回调（拖动等）里的异常默认会弹 .NET 崩溃对话框，
        // 用户看到的就是「弹窗口报错闪退」。这里统一拦截并写日志，程序继续运行。
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Log("线程异常: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("未处理异常: " + e.ExceptionObject);

        if (args.Length > 0 && args[0] == "--config")
        {
            using var preview = new ConfigForm(AppConfig.Load());
            Application.Run(preview);
            return;
        }

        // 调试参数：启动 N 毫秒后自动退出（绕过退出密码），用于自动化验证后释放单实例互斥锁
        int quitAfterMs = 0;
        if (args.Length >= 2 && args[0] == "--quit-after-ms" && int.TryParse(args[1], out int parsed))
            quitAfterMs = parsed;

        try
        {
            Run(quitAfterMs);
        }
        catch (Exception ex)
        {
            // 启动崩溃不能再静默退出（用户双击没反应就是这个问题），弹窗并写日志
            Log("启动失败: " + ex);
            try
            {
                MessageBox.Show("桌面倒计时启动失败：\n" + ex.Message, "桌面倒计时",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
        }
    }

    private static void Run(int quitAfterMs)
    {
        _singleInstance = new Mutex(true, "DesktopCountdown_SingleInstance_v1", out bool createdNew);
        if (!createdNew)
        {
            // 已经有实例在跑：不再弹“已运行”的提示框（用户容易误以为程序坏了），
            // 改为把那个实例的配置页叫出来；找不到就静默退出。
            NativeMethods.BroadcastShowConfig();
            return;
        }

        // 清掉上一次异常退出可能遗留的桌面残影
        NativeMethods.RefreshDesktop();

        AppConfig config = AppConfig.Load();

        // 启动项自检：程序换过目录或者注册表被清理时自动修复
        StartupManager.Reconcile(config.LaunchAtStartup);

        _widget = new CountdownWidget(config);
        _widget.Show();
        _widget.ApplyConfig(config);

        if (quitAfterMs > 0)
        {
            var quitTimer = new System.Windows.Forms.Timer { Interval = quitAfterMs };
            quitTimer.Tick += (_, _) => { quitTimer.Stop(); quitTimer.Dispose(); Application.Exit(); };
            quitTimer.Start();
        }

        LogStartupInfo(config);

        _widget.Moved += () =>
        {
            try
            {
                Log("Moved: saving config");
                _widget.CurrentConfig.Save();
                Log("Moved: saved, pendingConfig=" + (_configDelay != null));
                // 拖完立刻进入配置页，不需要再等计时器
                if (_configDelay != null) OpenConfigNow(_widget.CurrentConfig);
            }
            catch (Exception ex)
            {
                Log("Moved 处理失败: " + ex);
            }
        };
        _widget.ShowConfigRequested += (_, _) => OpenConfig();

        _hotkeys = new HotkeyHost();
        _hotkeys.OpenConfigRequested += (_, _) => OpenConfig();
        _hotkeys.ExitRequested += (_, _) => ExitApp();
        _hotkeys.ScaleStepRequested += (_, step) => ChangeScale(step);
        _hotkeys.MoveRequested += (_, _) => EnterDragMode();
        _hotkeys.EscapeRequested += (_, _) => LeaveDragMode();

        Application.ApplicationExit += (_, _) => Cleanup();

        CreateTray();

        Application.Run();

        // 窗体销毁后再刷新一次，清掉 DWM 中残留的分层窗口像素
        NativeMethods.RefreshDesktop();
    }

    internal static void Log(string message)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.ProcessId}] {message}{Environment.NewLine}";

        // 沙箱/受限环境下 APPDATA 可能不可写，退回程序目录（正常用户环境下走 APPDATA）
        string? appdataPath = null;
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopCountdown");
            Directory.CreateDirectory(dir);
            appdataPath = Path.Combine(dir, "debug.log");
            if (File.Exists(appdataPath) && new FileInfo(appdataPath).Length > 64 * 1024) File.Delete(appdataPath);
            File.AppendAllText(appdataPath, line);
            return;
        }
        catch
        {
        }

        try
        {
            string fallback = Path.Combine(AppContext.BaseDirectory, "debug.log");
            File.AppendAllText(fallback, line);
        }
        catch
        {
        }
    }

    private static void LogStartupInfo(AppConfig config)
    {
        try
        {
            if (_widget == null || !_widget.IsHandleCreated) return;

            // 运行环境诊断：窗口站/桌面名、所有显示器、桌面壳窗口
            IntPtr stationDesktop = NativeMethods.GetThreadDesktop(NativeMethods.GetCurrentThreadId());
            Log($"环境: 桌面={NativeMethods.GetUserObjectName(stationDesktop)} progman={NativeMethods.FindWindow("Progman", null)}");
            foreach (Screen s in Screen.AllScreens)
                Log($"环境: 屏幕 {s.DeviceName} primary={s.Primary} bounds={s.Bounds} work={s.WorkingArea}");

            IntPtr worker = NativeMethods.GetDesktopWorkerW();
            NativeMethods.GetWindowRect(_widget.Handle, out NativeMethods.Rect rect);
            Log($"启动完成: workerW={worker} parent={NativeMethods.GetParent(_widget.Handle)} " +
                $"rect={rect.Left},{rect.Top},{rect.Width}x{rect.Height} alpha={config.OpacityPercent}% " +
                $"dpi={_widget.DeviceDpi} position={config.Position} custom=({config.CustomX},{config.CustomY})");
        }
        catch (Exception ex)
        {
            try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "log-error.txt"), ex.ToString()); } catch { }
        }
    }

    private static void OpenConfig()
    {
        if (_configOpen || _widget == null) return;
        AppConfig config = _widget.CurrentConfig;

        if (config.RequirePasswordForConfig && config.HasPassword)
        {
            using var prompt = new PasswordDialog("请输入配置密码");
            if (prompt.ShowDialog() != DialogResult.OK) return;
            if (!config.VerifyPassword(prompt.Password))
            {
                MessageBox.Show("密码错误，无法打开配置。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 密码验证通过后才开放拖动：此时用户已经“登录”，卡片可以直接按住挪动
            EnterDragMode();

            // 不马上打开配置页：先让用户把卡片拖到想要的位置（拖动结束或 6 秒无操作后自动进入配置页）
            _configDelay?.Stop();
            _configDelay?.Dispose();
            _configDelay = new System.Windows.Forms.Timer { Interval = 6000 };
            _configDelay.Tick += (_, _) => OpenConfigNow(config);
            _configDelay.Start();
            return;
        }

        ShowConfigPage(config);
    }

    private static void OpenConfigNow(AppConfig config)
    {
        if (_configDelay != null)
        {
            _configDelay.Stop();
            _configDelay.Dispose();
            _configDelay = null;
        }
        ShowConfigPage(config);
    }

    private static void ShowConfigPage(AppConfig config)
    {
        if (_configOpen || _widget == null || _exiting) return;
        _configOpen = true;
        try
        {
            Log("ShowConfigPage: creating ConfigForm");
            using var form = new ConfigForm(config);
            form.ExitRequested += () => BeginExit(form);
            Log("ShowConfigPage: showing dialog");
            if (form.ShowDialog() == DialogResult.OK && form.Result is AppConfig updated)
            {
                updated.Save();
                _widget.ApplyConfig(updated);
            }
            Log("ShowConfigPage: dialog closed");
        }
        finally
        {
            _configOpen = false;
            // 配置页关闭后，卡片回到桌面层并退出拖动模式
            _widget.EndDragMode();
            _widget.ReattachToDesktop();
        }
    }

    /// <summary>拖动模式：取消鼠标穿透、托盘变红提示，等用户拖完或按 Esc 结束。</summary>
    private static void EnterDragMode()
    {
        if (_widget == null || _exiting) return;
        if (_widget.IsDragMode)
        {
            // 已经在拖动模式里再按一次：换到配置页
            OpenConfigNow(_widget.CurrentConfig);
            return;
        }

        _widget.BeginDragMode();
        if (_widget.IsDragMode)
        {
            if (_tray != null) _tray.Text = "拖动模式 · 按住卡片移动 · Esc 结束";
            if (!_dragModeShown)
            {
                _dragModeShown = true;
                _tray?.ShowBalloonTip(3000, "卡片可以拖动啦", "按住桌面上的倒计时卡片拖动到想要的位置，按 Esc 结束拖动模式。",
                    ToolTipIcon.Info);
            }
        }
    }

    private static void LeaveDragMode()
    {
        _widget?.EndDragMode();
        if (_tray != null) _tray.Text = "桌面倒计时 · 双击打开配置";
    }

    private static void ExitApp() => BeginExit(null);

    private static void BeginExit(Form? form)
    {
        if (_exiting) return;
        AppConfig config = _widget?.CurrentConfig ?? AppConfig.Load();
        if (config.HasPassword)
        {
            using var prompt = new PasswordDialog("请输入关闭密码");
            if (prompt.ShowDialog() != DialogResult.OK) return;
            if (!config.VerifyPassword(prompt.Password))
            {
                MessageBox.Show("密码错误，无法退出程序。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        _exiting = true;
        Cleanup();
        form?.Close();
        Application.Exit();
    }

    /// <summary>退出前隐藏窗口并强制重绘桌面，避免留下倒计时的像素残影。</summary>
    private static void Cleanup()
    {
        _widget?.ClearFromDesktop();

        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }

        if (_hotkeys != null)
        {
            _hotkeys.Dispose();
            _hotkeys = null;
        }
    }

    private static void ChangeScale(int step)
    {
        if (_widget == null || _exiting) return;
        AppConfig config = _widget.CurrentConfig;
        double next = Math.Clamp(Math.Round((config.Scale + step * 0.1) * 10) / 10, 0.5, 2.5);
        if (Math.Abs(next - config.Scale) < 0.001) return;
        config.Scale = next;
        config.Save();
        _widget.ApplyConfig(config);
    }

    private static void CreateTray()
    {
        var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer() };
        menu.BackColor = Color.FromArgb(26, 34, 49);
        menu.Items.Add("打开配置...", null, (_, _) => OpenConfig());
        menu.Items.Add("拖动卡片 (Ctrl+Alt+M)", null, (_, _) => EnterDragMode());
        menu.Items.Add("放大显示 (Ctrl+Alt+↑)", null, (_, _) => ChangeScale(1));
        menu.Items.Add("缩小显示 (Ctrl+Alt+↓)", null, (_, _) => ChangeScale(-1));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出程序 (Ctrl+Alt+Q)", null, (_, _) => ExitApp());

        _tray = new NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "桌面倒计时 · 双击打开配置",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => OpenConfig();
    }

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            using var plate = new SolidBrush(Color.FromArgb(24, 32, 46));
            g.FillEllipse(plate, 1, 1, 30, 30);
            using var accent = new SolidBrush(Color.FromArgb(56, 189, 248));
            g.FillRectangle(accent, 13, 6, 6, 20);
            g.FillRectangle(accent, 6, 13, 20, 6);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static void InspectWidget()
    {
        string dir = AppContext.BaseDirectory;
        var info = new StringBuilder();
        IntPtr hwnd = IntPtr.Zero;

        bool Matches(IntPtr candidate)
        {
            var title = new StringBuilder(256);
            NativeMethods.GetWindowText(candidate, title, title.Capacity);
            if (title.ToString() != "DesktopCountdownWidget") return false;
            hwnd = candidate;
            return true;
        }

        NativeMethods.EnumWindows((top, _) =>
        {
            if (Matches(top)) return false;
            NativeMethods.EnumChildWindows(top, (child, _) => !Matches(child), IntPtr.Zero);
            return hwnd == IntPtr.Zero;
        }, IntPtr.Zero);

        info.AppendLine($"WidgetFound={hwnd != IntPtr.Zero}");
        if (hwnd != IntPtr.Zero)
        {
            NativeMethods.GetWindowRect(hwnd, out NativeMethods.Rect rect);
            int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            info.AppendLine($"Bounds={rect.Left},{rect.Top},{rect.Width}x{rect.Height}");
            info.AppendLine($"Visible={NativeMethods.IsWindowVisible(hwnd)}");
            info.AppendLine($"ClickThrough={(ex & NativeMethods.WS_EX_TRANSPARENT) != 0}");
            info.AppendLine($"NoActivate={(ex & NativeMethods.WS_EX_NOACTIVATE) != 0}");
            info.AppendLine($"Layered={(ex & NativeMethods.WS_EX_LAYERED) != 0}");
            info.AppendLine($"ToolWindow={(ex & NativeMethods.WS_EX_TOOLWINDOW) != 0}");

            using var capture = new Bitmap(Math.Max(800, rect.Width), Math.Max(520, rect.Height));
            using (Graphics g = Graphics.FromImage(capture))
            {
                IntPtr hdc = g.GetHdc();
                NativeMethods.PrintWindow(hwnd, hdc, 2);
                g.ReleaseHdc(hdc);
            }
            capture.Save(Path.Combine(dir, "widget-capture.png"), ImageFormat.Png);
        }
        File.WriteAllText(Path.Combine(dir, "widget-info.txt"), info.ToString(), Encoding.UTF8);
    }
}

internal static class SelfTest
{
    public static void Run()
    {
        var output = new StringBuilder();
        int passed = 0;
        int failed = 0;

        void Check(string name, bool condition)
        {
            output.AppendLine($"{(condition ? "PASS" : "FAIL")}  {name}");
            if (condition) passed++; else failed++;
        }

        DateTime target = new DateTime(2026, 12, 25);
        DateTime baseDay = new DateTime(2026, 11, 27);

        var includeNow = CountdownCalculator.Calculate("圣诞", target, true, baseDay);
        Check("包含目标日：普通日剩余天数 = 日期差", includeNow.RemainingDays == 28 && includeNow.StatusText == "");

        var includeOnDay = CountdownCalculator.Calculate("圣诞", target, true, target);
        Check("包含目标日：当天剩余 0 且提示“今天是…目标日”",
            includeOnDay.RemainingDays == 0 && includeOnDay.StatusText == "今天是圣诞目标日");

        var excludeNow = CountdownCalculator.Calculate("圣诞", target, false, baseDay);
        Check("不包含目标日：普通日剩余天数 = 日期差 - 1", excludeNow.RemainingDays == 27 && excludeNow.StatusText == "");

        var excludeDayBefore = CountdownCalculator.Calculate("圣诞", target, false, target.AddDays(-1));
        Check("不包含目标日：前一天剩余 0 且提示“明天就是…目标日”",
            excludeDayBefore.RemainingDays == 0 && excludeDayBefore.StatusText == "明天就是圣诞目标日");

        var excludeOnDay = CountdownCalculator.Calculate("圣诞", target, false, target);
        Check("不包含目标日：目标日当天视为已到", excludeOnDay.RemainingDays == 0 && excludeOnDay.StatusText == "圣诞目标日已到");

        var past = CountdownCalculator.Calculate("圣诞", target, true, target.AddDays(3));
        Check("过期后剩余 0 并显示已过天数", past.RemainingDays == 0 && past.IsPast && past.DaysSince == 3);

        Check("密码规则：纯字母不合法", !AppConfig.IsValidPasswordFormat("abcdef"));
        Check("密码规则：纯数字不合法", !AppConfig.IsValidPasswordFormat("123456"));
        Check("密码规则：位数不足不合法", !AppConfig.IsValidPasswordFormat("ab1"));
        Check("密码规则：字母+数字合法", AppConfig.IsValidPasswordFormat("abc123"));

        var cfg = new AppConfig();
        cfg.SetPassword("abc123");
        Check("密码哈希：不保存明文且校验正确",
            cfg.HasPassword &&
            !cfg.PasswordHash.Contains("abc123", StringComparison.Ordinal) &&
            !cfg.PasswordSalt.Contains("abc123", StringComparison.Ordinal) &&
            cfg.VerifyPassword("abc123") &&
            !cfg.VerifyPassword("wrong123"));

        // ── 拖动位置：九宫格预设与边界收敛 ──
        var area = new Rectangle(0, 0, 1920, 1040);
        var card = new Size(340, 220);
        Point br = CountdownWidget.ComputePresetOffset("BottomRight", card, area, 28);
        Check("位置预设：右下角留 28 边距", br == new Point(1920 - 340 - 28, 1040 - 220 - 28));
        Point tl = CountdownWidget.ComputePresetOffset("TopLeft", card, area, 28);
        Check("位置预设：左上角 = (28,28)", tl == new Point(28, 28));
        Point bc = CountdownWidget.ComputePresetOffset("BottomCenter", card, area, 28);
        Check("位置预设：底部居中水平居中", bc.X == (1920 - 340) / 2 && bc.Y == 1040 - 220 - 28);
        Point mr = CountdownWidget.ComputePresetOffset("MiddleRight", card, area, 28);
        Check("位置预设：右侧居中垂直居中", mr.X == 1920 - 340 - 28 && mr.Y == (1040 - 220) / 2);

        Screen primary = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        Point clamped = AppConfig.ClampToWorkArea(-500, 99999, 340, 220, primary);
        Check("拖动越界：收敛到工作区内",
            clamped.X == primary.WorkingArea.Left && clamped.Y == primary.WorkingArea.Bottom - 220);

        // ── 开机自启命令 ──
        Check("自启命令：带引号路径 + --autostart",
            StartupManager.BuildCommand(@"C:\Apps\DesktopCountdown.exe") == @"""C:\Apps\DesktopCountdown.exe"" --autostart");
        Check("自启命令：路径含空格也能正确加引号",
            StartupManager.BuildCommand(@"C:\My Apps\dc.exe").StartsWith("\"C:\\My Apps\\dc.exe\"", StringComparison.Ordinal));
        Check("位置名称：九宫格都有中文名", AppConfig.PositionKeys.All(k => AppConfig.PositionLabel(k) != "自定义"));

        // ── 配置默认值 ──
        var defaults = new AppConfig();
        Check("配置默认：不使用自定义位置、不自启", !defaults.UseCustomPosition && !defaults.LaunchAtStartup);

        output.AppendLine();
        output.AppendLine($"总计：{passed} 通过，{failed} 失败");

        string resultPath = Path.Combine(AppContext.BaseDirectory, "selftest-result.txt");
        File.WriteAllText(resultPath, output.ToString(), Encoding.UTF8);
        Console.Write(output.ToString());
    }
}
