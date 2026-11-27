using Microsoft.Win32;

namespace DesktopCountdown;

/// <summary>开机自启：写入当前用户的 Run 启动项，不需要管理员权限，也不引入额外依赖。</summary>
public static class StartupManager
{
    public const string ValueName = "DesktopCountdown";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string ExecutablePath =>
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "DesktopCountdown.exe");

    /// <summary>启动命令：带 --autostart，让程序知道这次是登录时被系统拉起的。</summary>
    public static string BuildCommand(string exePath) => $"\"{exePath}\" --autostart";

    public static string? ReadCommand()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
        return key?.GetValue(ValueName) as string;
    }

    /// <summary>启动项存在且指向当前程序才算已开启（换个目录就视为失效）。</summary>
    public static bool IsEnabled()
    {
        string? command = ReadCommand();
        if (string.IsNullOrWhiteSpace(command)) return false;
        return command.Contains(ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>返回 null 表示成功，否则返回给用户看的错误说明。</summary>
    public static string? SetEnabled(bool enabled)
    {
        try
        {
            using (RegistryKey? key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true))
            {
                if (key == null) return "无法打开启动项注册表位置，请检查权限。";
                if (enabled) key.SetValue(ValueName, BuildCommand(ExecutablePath), RegistryValueKind.String);
                else key.DeleteValue(ValueName, false);
            }

            // 写完后读回校验一次，避免“开关打开了但实际没生效”
            return IsEnabled() == enabled ? null : "启动项写入后校验失败，可能被安全软件拦截。";
        }
        catch (UnauthorizedAccessException)
        {
            return "没有权限修改启动项，可能被安全软件拦截。";
        }
        catch (Exception ex)
        {
            return $"修改启动项失败：{ex.Message}";
        }
    }

    /// <summary>
    /// 启动时的自动修复：配置要求自启就补写启动项；配置不要求但注册表还留着（例如换了目录）就清掉。
    /// </summary>
    public static void Reconcile(bool expectedEnabled)
    {
        string? current = ReadCommand();
        if (expectedEnabled)
        {
            if (!IsEnabled()) SetEnabled(true);
        }
        else if (!string.IsNullOrWhiteSpace(current))
        {
            SetEnabled(false);
        }
    }
}
