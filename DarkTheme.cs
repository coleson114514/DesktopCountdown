using System.Drawing;
using System.Windows.Forms;

namespace DesktopCountdown;

/// <summary>托盘右键菜单的深色配色，和卡片、配置页保持一致。</summary>
internal sealed class DarkMenuColors : ProfessionalColorTable
{
    private static readonly Color Back = Color.FromArgb(26, 34, 49);
    private static readonly Color Hover = Color.FromArgb(46, 62, 86);
    private static readonly Color Border = Color.FromArgb(52, 66, 90);

    public override Color ToolStripDropDownBackground => Back;
    public override Color ImageMarginGradientBegin => Back;
    public override Color ImageMarginGradientMiddle => Back;
    public override Color ImageMarginGradientEnd => Back;
    public override Color MenuBorder => Border;
    public override Color MenuItemBorder => Hover;
    public override Color MenuItemSelected => Hover;
    public override Color MenuItemSelectedGradientBegin => Hover;
    public override Color MenuItemSelectedGradientEnd => Hover;
    public override Color SeparatorDark => Border;
    public override Color SeparatorLight => Border;
}

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkMenuColors()) { }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Selected ? Color.White : Color.FromArgb(214, 224, 238);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Color.FromArgb(160, 176, 198);
        base.OnRenderArrow(e);
    }
}
