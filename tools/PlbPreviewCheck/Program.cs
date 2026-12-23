using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenTP.FileTools;

byte[] original = File.ReadAllBytes(args[0]);
var app = AppBuilder.Configure<App>().UsePlatformDetect();
app.AfterSetup(_ => Dispatcher.UIThread.Post(async () =>
{
    var desktop = (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
    try
    {
        var win = (MainWindow)desktop.MainWindow!;
        var area = win.FindControl<ContentControl>("PreviewArea")!;
        var preview = typeof(MainWindow).GetMethod("ShowPlbPreview", BindingFlags.NonPublic | BindingFlags.Instance)!;
        async Task Open(byte[] data)
        {
            preview.Invoke(win, new object[] { data, "Tp2.plb" });
            await Task.Delay(250);
        }
        void Require(string value)
        {
            var texts = area.GetVisualDescendants().OfType<TextBlock>().Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 0);
            if (!texts.Any(b => b.Text?.Contains(value) == true))
                throw new Exception($"Missing {value}; preview: {string.Join(" / ", texts.Take(8).Select(b => b.Text))}");
            Console.WriteLine(value);
        }
        await Open(original);
        Require("0 changed bytes");
        var changed = original.ToArray();
        changed[8] = 0xfe;
        changed[9] = 0xca;
        changed[170] = changed[171] = 0;
        changed[33616] = 0xff;
        changed[33616 + 19 * 104] = 0x7b;
        await Open(changed);
        Require("6 changed bytes");
        Require("FE CA → 00 00");
        Require("0x00AE0FA8");
        Require("00 00 → E8 03");
        var lists = area.GetVisualDescendants().OfType<ListBox>().ToArray();
        lists.Single(l => l.Items.Count == 20).SelectedIndex = 0;
        await Task.Delay(150);
        Require("FF 00 00 00 → 00 00 00 00");
        Require("0x00AE92E8");
        lists.Single(l => l.Items.Count == 20).SelectedIndex = 19;
        await Task.Delay(150);
        Require("7B 00 00 00 → 00 00 00 00");
        Require("0x00AE9AA0");
        lists.Single(l => l.Items.Count == 105).SelectedIndex = 63;
        await Task.Delay(150);
        Require("LaserRing");
        Require("E8 03 → E8 03");
        Require("0x00AE5F0A");
        await Open(original[..33608]);
        Require("Raw only");
        Require("Primary Particles");
        Console.WriteLine("PLB_PREVIEW_PASS");
        desktop.Shutdown(0);
    }
    catch (Exception ex) { Console.Error.WriteLine(ex); desktop.Shutdown(1); }
}));
return app.StartWithClassicDesktopLifetime(Array.Empty<string>());
