using System.Windows.Forms;

namespace DesktopCountdown;

/// <summary>隐藏窗口，用于接收全局热键。热键注册在本窗口所在的 UI 线程上。</summary>
public sealed class HotkeyHost : Form
{
    public event EventHandler? OpenConfigRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler<int>? ScaleStepRequested;
    public event EventHandler? MoveRequested;
    public event EventHandler? EscapeRequested;

    private const int IdConfig = 1;
    private const int IdExit = 2;
    private const int IdScaleUp = 3;
    private const int IdScaleDown = 4;
    private const int IdMove = 5;

    public HotkeyHost()
    {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(1, 1);
        Location = new Point(-200, -200);
        Opacity = 0;

        CreateHandle();

        uint modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT;
        NativeMethods.RegisterHotKey(Handle, IdConfig, modifiers, NativeMethods.VK_D);
        NativeMethods.RegisterHotKey(Handle, IdExit, modifiers, NativeMethods.VK_Q);
        NativeMethods.RegisterHotKey(Handle, IdScaleUp, modifiers, NativeMethods.VK_UP);
        NativeMethods.RegisterHotKey(Handle, IdScaleDown, modifiers, NativeMethods.VK_DOWN);
        NativeMethods.RegisterHotKey(Handle, IdMove, modifiers, NativeMethods.VK_M);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case IdConfig: OpenConfigRequested?.Invoke(this, EventArgs.Empty); return;
                case IdExit: ExitRequested?.Invoke(this, EventArgs.Empty); return;
                case IdScaleUp: ScaleStepRequested?.Invoke(this, 1); return;
                case IdScaleDown: ScaleStepRequested?.Invoke(this, -1); return;
                case IdMove: MoveRequested?.Invoke(this, EventArgs.Empty); return;
            }
        }
        else if (m.Msg == NativeMethods.WM_KEYDOWN && m.WParam.ToInt32() == NativeMethods.VK_ESCAPE)
        {
            // 拖动模式下按 Esc 立即结束（卡片不抢焦点，但拖动时它是唯一带鼠标捕获的窗口）
            EscapeRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        base.WndProc(ref m);
    }

    /// <summary>处理拖动模式下的 Esc：卡片拿到键盘焦点或鼠标在卡片上时都能退出拖动。</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            EscapeRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && IsHandleCreated)
        {
            NativeMethods.UnregisterHotKey(Handle, IdConfig);
            NativeMethods.UnregisterHotKey(Handle, IdExit);
            NativeMethods.UnregisterHotKey(Handle, IdScaleUp);
            NativeMethods.UnregisterHotKey(Handle, IdScaleDown);
            NativeMethods.UnregisterHotKey(Handle, IdMove);
        }
        base.Dispose(disposing);
    }
}
