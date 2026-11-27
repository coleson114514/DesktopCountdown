using System.Drawing;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DesktopCountdown;

/// <summary>持久化配置。密码只保存加盐 PBKDF2 哈希，不保存明文。</summary>
public sealed class AppConfig
{
    public string TargetName { get; set; } = "目标日";
    public DateTime TargetDate { get; set; } = DateTime.Today.AddDays(30);
    public bool IncludeTargetDay { get; set; } = true;

    public bool RequirePasswordForConfig { get; set; } = false;
    public string PasswordSalt { get; set; } = "";
    public string PasswordHash { get; set; } = "";

    public double Scale { get; set; } = 1.0;
    public int OpacityPercent { get; set; } = 92;

    /// <summary>九宫格预设位置；UseCustomPosition 为 true 时以 CustomX / CustomY 为准。</summary>
    public string Position { get; set; } = "BottomRight";
    public bool UseCustomPosition { get; set; } = false;
    public int CustomX { get; set; } = 0;
    public int CustomY { get; set; } = 0;

    /// <summary>是否随 Windows 登录自动启动（实际状态以注册表启动项为准）。</summary>
    public bool LaunchAtStartup { get; set; } = false;

    public bool HasPassword => !string.IsNullOrEmpty(PasswordSalt) && !string.IsNullOrEmpty(PasswordHash);

    public static string ConfigDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopCountdown");

    public static string ConfigPath => Path.Combine(ConfigDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new AppConfig();
            var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath)) ?? new AppConfig();
            cfg.Normalize();
            return cfg;
        }
        catch
        {
            return new AppConfig();
        }
    }

    /// <summary>把外部（文件 / 界面）传入的值收敛到合法范围。</summary>
    public void Normalize()
    {
        TargetDate = TargetDate.Date;
        if (TargetDate == default) TargetDate = DateTime.Today.AddDays(30);
        Scale = Math.Clamp(Scale, 0.5, 2.5);
        OpacityPercent = Math.Clamp(OpacityPercent, 40, 100);
        if (string.IsNullOrWhiteSpace(TargetName)) TargetName = "目标日";

        // 旧版本把物理像素和逻辑坐标混用，拖完会把 (0,0) 写进配置，
        // 下次启动卡片就跑到屏幕左上角。这里把这种脏数据收敛回九宫格预设。
        if (UseCustomPosition && CustomX == 0 && CustomY == 0)
        {
            UseCustomPosition = false;
        }
    }

    /// <summary>保存到用户配置目录。写失败（只读目录/受限上下文）时静默降级：内存中的配置仍然生效。</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            Normalize();
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, options), new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            // 拖动结束会调用 Save。这里一旦把异常抛回 UI 线程，WinForms 会弹崩溃对话框并退出
            // （用户看到的就是「一拖动就报错闪退」）。配置文件写不了不影响当前会话使用。
            Program.Log("保存配置失败: " + ex.Message);
        }
    }

    public void SetPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            PasswordSalt = "";
            PasswordHash = "";
            return;
        }

        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        PasswordSalt = Convert.ToBase64String(salt);
        PasswordHash = Convert.ToBase64String(hash);
    }

    public bool VerifyPassword(string password)
    {
        if (!HasPassword) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(PasswordSalt);
            byte[] expected = Convert.FromBase64String(PasswordHash);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>密码规则：至少 6 位，且同时包含字母和数字。</summary>
    public static bool IsValidPasswordFormat(string password) =>
        password.Length >= 6 && password.Any(char.IsLetter) && password.Any(char.IsDigit);

    public static readonly string[] PositionKeys = { "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "Center", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight" };

    public static string PositionLabel(string key) => key switch
    {
        "TopLeft" => "左上角",
        "TopCenter" => "顶部居中",
        "TopRight" => "右上角",
        "MiddleLeft" => "左侧居中",
        "Center" => "屏幕居中",
        "MiddleRight" => "右侧居中",
        "BottomLeft" => "左下角",
        "BottomCenter" => "底部居中",
        "BottomRight" => "右下角",
        _ => "自定义",
    };

    public static Point ClampToWorkArea(int x, int y, int cardWidth, int cardHeight, Screen screen)
    {
        Rectangle area = screen.WorkingArea;
        int minX = area.Left;
        int maxX = Math.Max(area.Left, area.Right - cardWidth);
        int minY = area.Top;
        int maxY = Math.Max(area.Top, area.Bottom - cardHeight);
        return new Point(Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));
    }
}
