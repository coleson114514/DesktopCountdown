using System.Drawing;
using System.Windows.Forms;

namespace DesktopCountdown;

public sealed class PasswordDialog : Form
{
    private readonly TextBox _input;

    public string Password => _input.Text;

    public PasswordDialog(string prompt)
    {
        Text = "密码验证";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(380, 135);
        Font = new Font("Microsoft YaHei", 9f);

        var label = new Label
        {
            Text = prompt,
            Location = new Point(20, 18),
            Size = new Size(335, 24),
            Font = new Font("Microsoft YaHei", 10f)
        };

        _input = new TextBox
        {
            Location = new Point(20, 50),
            Size = new Size(240, 26),
            PasswordChar = '●',
            Font = new Font("Microsoft YaHei", 10f)
        };

        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(270, 48), Size = new Size(85, 28) };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(270, 82), Size = new Size(85, 28) };

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { label, _input, ok, cancel });
        ActiveControl = _input;
    }
}
