using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DesktopCountdown;

/// <summary>
/// 离屏预览：把卡片和配置页直接画成 PNG，便于检查视觉而不必让窗口真的贴到桌面上。
/// 只在命令行带 --preview 时使用，正常运行没有任何额外开销。
/// </summary>
internal static class Preview
{
    public static void Render(string dir)
    {
        Directory.CreateDirectory(dir);

        AppConfig config = AppConfig.Load();
        config.Scale = 1.33f;
        config.OpacityPercent = 92;

        using (var widget = new CountdownWidget(config))
        {
            DrawCard(widget, Path.Combine(dir, "preview-card.png"), 1.33f, false, Color.FromArgb(28, 34, 46));
            DrawCard(widget, Path.Combine(dir, "preview-card-drag.png"), 1.33f, true, Color.FromArgb(28, 34, 46));
        }

        using var form = new ConfigForm(config);
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-4000, -4000);
        form.Show();
        Application.DoEvents();
        using (var bmp = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(Path.Combine(dir, "preview-config.png"), ImageFormat.Png);
        }
        form.Close();
    }

    private static void DrawCard(CountdownWidget widget, string path, float scale, bool dragMode, Color backdrop)
    {
        int w = (int)Math.Round(340 * scale);
        int h = (int)Math.Round(220 * scale);
        int pad = 24;
        using var bmp = new Bitmap(w + pad * 2, h + pad * 2);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(backdrop);
            g.TranslateTransform(pad, pad);
            widget.RenderCard(g, w, h, scale, dragMode);
        }
        bmp.Save(path, ImageFormat.Png);
    }
}
