# DesktopCountdown · 桌面倒数日

一个贴在 Windows 桌面上的倒数日卡片：随时能看到还剩几天，不点开任何窗口。

纯 WinForms 自绘，**零第三方依赖**，发布为单个免安装的 exe。

![版本](https://img.shields.io/badge/version-1.0.1-4f8cff) ![平台](https://img.shields.io/badge/Windows-10%20%2F%2011-0078d4) ![运行时](https://img.shields.io/badge/.NET-9.0-512bd4) ![协议](https://img.shields.io/badge/license-MIT-green)

## 直接下载（推荐）

**[⬇ 下载绿色版 DesktopCountdown.exe](https://github.com/coleson114514/DesktopCountdown/releases/latest/download/DesktopCountdown.exe)** · 约 53 MB

单个 exe，已内置 .NET 9 运行时，**不需要安装任何东西**，双击即用，可放 U 盘随身带。

下载后可直接双击运行；如果 Windows 提示"未知发布者"，点 **更多信息 → 仍要运行**（程序没有代码签名证书）。

其他版本与更新记录见 [Releases](https://github.com/coleson114514/DesktopCountdown/releases)。

---

## 功能

- **桌面卡片**：深靛蓝渐变的圆角卡片，大号数字显示剩余天数，附带日期与状态标签（今天 / 明天 / 已过去 N 天）
- **随手拖动**：输入密码后进入拖动模式，直接按住卡片拖到任意位置，松手即保存
- **开机自启**：配置页一个开关，写入注册表 `HKCU\...\Run`，不需要管理员权限
- **密码保护**：给配置页加一道锁，防止误改或被人改掉目标日
- **Win+D 不消失**：按下"显示桌面"后卡片仍在，窗口最小化也不会把它带走
- **九宫格定位**：左上 / 居中 / 右下……或自由拖动摆放
- **透明度与缩放**：40%–100% 透明度，50%–250% 大小
- **深色配置页**：卡片式布局，自绘开关、滑块与日期选择器，不跟随系统主题发白

## 快捷键

| 快捷键 | 作用 |
|---|---|
| `Ctrl + Alt + D` | 打开配置页（需要密码时先验证） |
| `Ctrl + Alt + M` | 直接进入拖动模式 |
| `Ctrl + Alt + ↑` / `↓` | 放大 / 缩小卡片 |
| `Ctrl + Alt + Q` | 退出程序（需要密码） |

托盘图标双击等同于 `Ctrl + Alt + D`。拖动模式下按 `Esc` 取消。

## 使用

1. 双击 `DesktopCountdown.exe`，卡片出现在屏幕上，托盘出现图标。
2. 按 `Ctrl + Alt + D` 打开配置页，设置目标日名称、日期、是否包含目标日。
3. 想换位置：输密码后进入拖动模式，按住卡片拖到想要的地方即可。
4. 勾选"开机自动启动"后，登录 Windows 就会自动出现。

配置保存在 `%APPDATA%\DesktopCountdown\config.json`，删除该文件即可恢复默认。

## 编译

需要 [.NET 9 SDK](https://dotnet.microsoft.com/download)。

```bash
git clone https://github.com/coleson114514/DesktopCountdown.git
cd DesktopCountdown
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

产物为 `publish\DesktopCountdown.exe`，自包含运行时，目标机器无需安装 .NET。

也可以直接双击 `build.bat`。重新打包前请先在托盘退出正在运行的实例，否则文件被占用会报 `MSB3027`。

### 调试参数

| 参数 | 说明 |
|---|---|
| `--selftest` | 运行 20 项内置自测（位置计算、密码校验、开机自启命令等） |
| `--config` | 直接打开配置页 |
| `--inspect` | 输出卡片窗口句柄与属性到 `widget-info.txt` |
| `--preview [目录]` | 离屏渲染卡片与配置页为 PNG |
| `--diag` | 打印配置页各控件布局与 DPI 信息 |
| `--quit-after-ms N` | N 毫秒后自动退出，便于冒烟测试 |

调试日志写在 `publish\debug.log`（配置目录不可写时回落到程序目录）。

## 项目结构

| 文件 | 职责 |
|---|---|
| `Program.cs` | 入口、单实例、托盘菜单、热键分发、拖动模式状态机 |
| `CountdownWidget.cs` | 桌面卡片窗口：绘制、定位、拖动、Win+D 拦截 |
| `ConfigForm.cs` | 深色配置页及全部自绘控件 |
| `AppConfig.cs` | 配置读写（JSON）、密码 PBKDF2 散列、坐标收敛 |
| `StartupManager.cs` | 开机自启的注册表读写与启动时自愈 |
| `CountdownCalculator.cs` | 剩余天数计算（含"包含目标日"语义） |
| `NativeMethods.cs` | Win32 互操作：分层窗口、桌面层、重绘、消息广播 |
| `HotkeyHost.cs` | 全局热键注册与 `Esc` 处理 |
| `DarkTheme.cs` | 托盘菜单深色渲染 |
| `PasswordDialog.cs` | 密码输入框 |

## 实现要点

- **不用 SetParent 挂桌面层**。跨 DPI 感知模式的 `SetParent` 会被系统拒绝，拖一次之后就再也挂不回去。改为顶层窗口 + `HWND_BOTTOM` 沉底，并在 `WndProc` 里吞掉系统发来的 `SC_MINIMIZE`，效果相同且稳定。
- **坐标只存逻辑像素**。早期版本把 `GetWindowRect`（物理像素）和 `Screen.WorkingArea`（逻辑像素）混用，150% 缩放下拖完会把 `(0, 0)` 写进配置，下次启动卡片跑到屏幕左上角。现在拖动与定位统一走 WinForms 的 `Location`，并对历史脏数据做了收敛。
- **保存失败不得中断交互**。拖动松手会触发保存，异常若抛回 UI 线程会弹崩溃框直接退出程序，因此 `AppConfig.Save()` 内部消化异常并记日志。

## 已知限制

- 仅支持 Windows 10 / 11（依赖桌面层与分层窗口行为）。
- 高 DPI（150%）下配置页的初始窗口尺寸偏紧，内容会滚动，不影响使用。
- Win11 的壁纸层结构与 Win10 不同，因此没有使用 `WorkerW` 方案。

## 协议

[MIT](LICENSE)
