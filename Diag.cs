using System;
using System.Windows.Forms;

namespace DesktopCountdown;

internal static class Diag
{
    public static void RunConfig()
    {
        var config = AppConfig.Load();
        var form = new ConfigForm(config);
        form.Show();
        Application.DoEvents();
        Console.WriteLine($"ClientSize={form.ClientSize}");
        Console.WriteLine($"Size={form.Size}");
        Console.WriteLine($"MinimumSize={form.MinimumSize}");
        Console.WriteLine($"AutoScaleMode={form.AutoScaleMode}");
        Console.WriteLine($"DeviceDpi={form.DeviceDpi}");
        Console.WriteLine($"Font.Height={form.Font.Height} Font.Size={form.Font.Size}");
        foreach (Control c in form.Controls)
            Console.WriteLine($"  child {c.GetType().Name} bounds={c.Bounds} dock={c.Dock} autoscale={(c as ContainerControl)?.AutoScaleMode}");
        Console.WriteLine($"scroll children:");
        Console.WriteLine($"after-show ClientSize={form.ClientSize} Size={form.Size} DeviceDpi={form.DeviceDpi}");
        form.Close();
    }
}
