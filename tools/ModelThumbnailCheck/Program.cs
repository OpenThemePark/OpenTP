using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenTP;
using OpenTP.FileTools;

// Exercise the actual window, async thumbnail loader, real assets and Skia under Xvfb.
string repo = Directory.GetCurrentDirectory();
string scratch = Path.Combine(Environment.GetEnvironmentVariable("TMPDIR") ?? throw new Exception("Set TMPDIR"), "opentp-model-thumbnails-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
foreach (string name in new[] { "balloon", "coffee", "hotdog" })
    File.Copy(Path.Combine(repo, "OGData/Data/levels/science/shops", name + ".wad"), Path.Combine(scratch, name + ".wad"));
File.WriteAllBytes(Path.Combine(scratch, "broken.wad"), new byte[] { 1, 2, 3 });
File.Copy(Path.Combine(repo, "OGData/Data/fonts.wad"), Path.Combine(scratch, "fonts.wad"));
var app = AppBuilder.Configure<App>().UsePlatformDetect();
app.AfterSetup(builder => Dispatcher.UIThread.Post(async () =>
{
    var desktop = (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
    try
    {
        var win = (MainWindow)desktop.MainWindow!;
        using (var cameraWad = new WadArchive(Path.Combine(repo, "OGData/Data/levels/wIntro/obstacles/Camera.wad")))
        {
            var room = new ModelFile(new MemoryStream(cameraWad.GetFile("camera.MD2").GetData()));
            var transforms = ModelTransformComposer.ComposeMeshTransforms(
                ModelTransformComposer.NormalizeLocalTransforms(room.Meshes),
                room.Meshes.Select(m => m.ParentIndex).ToArray(),
                ModelTransformComposer.ComputeParentBasisInheritance(room.Meshes), meshes: room.Meshes);
            // MD2 desk (node 55) composed with its room-space parent (node 147).
            var expected = new System.Numerics.Vector3(500.0222f, 104.77832f, 559.3824f);
            if (System.Numerics.Vector3.Distance(transforms[55].Translation, expected) > 0.001f)
                throw new Exception($"Incorrect wIntro desk position {transforms[55].Translation}");
            var view = new MeshViewControl();
            view.SetModel(room);
            using var thumb = view.RenderThumbnail();
            if (thumb.PixelSize.Width != 192) throw new Exception("Invalid wIntro thumbnail");
            Console.WriteLine("PASS wIntro desk placement and MD2 rendering");
        }
        var panel = win.FindControl<WrapPanel>("ThumbnailPanel")!;
        var breadcrumb = win.FindControl<StackPanel>("ThumbnailBreadcrumb")!;
        var header = breadcrumb.GetVisualAncestors().OfType<DockPanel>().First();
        var back = win.FindControl<Button>("BackButton")!;
        var forward = win.FindControl<Button>("ForwardButton")!;
        if (!back.GetVisualAncestors().Contains(header) || !forward.GetVisualAncestors().Contains(header) || header.Height < 44)
            throw new Exception("Navigation must share the enlarged bottom breadcrumb header");
        Console.WriteLine("PASS back/forward in enlarged bottom title bar");
        var sortMenu = panel.ContextMenu!.Items.OfType<MenuItem>().SingleOrDefault(m => Equals(m.Header, "Trier par"))
            ?? throw new Exception("Missing thumbnail sort menu");
        var names = sortMenu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Nom"));
        var types = sortMenu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "Type"));
        string[] TileNames() => panel.Children.OfType<Button>().Select(b => ((TreeNodeVM)b.Tag!).Name).ToArray();
        var fixtures = new[] { new TreeNodeVM("z.txt", NodeKind.File, "z.txt"), new TreeNodeVM("b.md2", NodeKind.File, "b.md2"),
            new TreeNodeVM("a.wad", NodeKind.WadArchive, "a.wad"), new TreeNodeVM("folder", NodeKind.Folder, "folder") };
        panel.Children.Clear();
        foreach (var node in fixtures) panel.Children.Add(new Button { Tag = node });
        types.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        if (!TileNames().SequenceEqual(new[] { "folder", "b.md2", "z.txt", "a.wad" })) throw new Exception("Incorrect type sort");
        names.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        if (!TileNames().SequenceEqual(new[] { "folder", "a.wad", "b.md2", "z.txt" })) throw new Exception("Incorrect name sort");
        panel.Children.Clear();
        Console.WriteLine("PASS context menu sorts by name/type with directories first");
        MethodInfo Method(string name) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance) ?? throw new Exception("Missing " + name);
        async Task Open(TreeNodeVM node) => await (Task)Method("LoadThumbnailsAsync").Invoke(win, new object[] { node })!;
        Image? ImageFor(string name) => panel.Children.OfType<Button>()
            .FirstOrDefault(b => (b.Tag as TreeNodeVM)?.Name == name)?.GetVisualDescendants().OfType<Image>().FirstOrDefault();
        async Task WaitFor(string name)
        {
            for (int i = 0; i < 200; i++)
            {
                if (ImageFor(name)?.Source is Bitmap) return;
                await Task.Delay(50);
            }
            throw new Exception("No thumbnail for " + name);
        }
        var folder = new TreeNodeVM("shops", NodeKind.Folder, scratch);
        await Open(folder);
        foreach (string name in new[] { "balloon.wad", "coffee.wad", "hotdog.wad" }) await WaitFor(name);
        if (ImageFor("broken.wad") != null || ImageFor("fonts.wad") != null) throw new Exception("Broken archive should retain badge");
        var pngs = Directory.GetFiles(Path.Combine(scratch, ".thumb"), "*.png");
        if (pngs.Length != 3) throw new Exception($"Expected 3 cached WAD PNGs, got {pngs.Length}");
        foreach (var path in pngs)
        {
            using var image = new Bitmap(path);
            if (image.PixelSize != new PixelSize(192, 192)) throw new Exception("Wrong thumbnail size");
            using var raster = SkiaSharp.SKBitmap.Decode(path);
            if (raster.Pixels.Distinct().Count() < 10) throw new Exception("Empty or untextured shop thumbnail");
        }
        Console.WriteLine("PASS WAD tiles: 3 real shops + broken archive fallback; 3 PNG caches");
        var slider = win.FindControl<Slider>("ThumbnailSizeSlider") ?? throw new Exception("Missing bottom icon size slider");
        var tile = panel.Children.OfType<Button>().First();
        var originalImage = ImageFor("balloon.wad")!.Source;
        foreach (double size in new[] { 48d, 192d, 96d })
        {
            slider.Value = size;
            if (tile.Width != size + 12 || ((StackPanel)tile.Content!).Children[0].Width != size)
                throw new Exception("Slider did not resize existing tiles");
            if (!ReferenceEquals(originalImage, ImageFor("balloon.wad")!.Source))
                throw new Exception("Resizing reloaded the image");
        }
        slider.Value = 144;
        Console.WriteLine("PASS icon slider sizes existing tiles without decoding again");
        var mesh = new MeshViewControl();
        var distance = typeof(MeshViewControl).GetField("_dist", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var wheel = typeof(MeshViewControl).GetMethod("OnPointerWheelChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var matrices = typeof(MeshViewControl).GetMethod("BuildCameraMatrices", BindingFlags.NonPublic | BindingFlags.Instance)!;
        System.Numerics.Matrix4x4 Projection()
        {
            object[] values = { 1f, default(System.Numerics.Matrix4x4), default(System.Numerics.Matrix4x4), default(System.Numerics.Matrix4x4) };
            matrices.Invoke(mesh, values);
            return (System.Numerics.Matrix4x4)values[3];
        }
        void Scroll(double delta) => wheel.Invoke(mesh, new object[] {
            new Avalonia.Input.PointerWheelEventArgs(mesh, new Avalonia.Input.Pointer(1, Avalonia.Input.PointerType.Mouse, true),
                mesh, new Point(), 0, new Avalonia.Input.PointerPointProperties(), Avalonia.Input.KeyModifiers.None, new Vector(0, delta)) });
        var initialProjection = Projection();
        float Ratio(float start)
        {
            distance.SetValue(mesh, start); Scroll(1);
            return (float)distance.GetValue(mesh)! / start;
        }
        if (Math.Abs(Ratio(3f) - Ratio(0.5f)) > 0.00001f)
            throw new Exception("Wheel zoom is not proportional to camera distance");
        distance.SetValue(mesh, 3f); Scroll(1); Scroll(-1);
        if (Math.Abs((float)distance.GetValue(mesh)! - 3f) > 0.00001f || Projection() != initialProjection)
            throw new Exception("Wheel changes FOV or is not reversible");
        Scroll(-10000);
        if (!float.IsFinite((float)distance.GetValue(mesh)!) || (float)distance.GetValue(mesh)! > 50f)
            throw new Exception("Zoom out exceeds usable far plane");
        Console.WriteLine("PASS proportional wheel zoom, reverse step, fixed FOV and bounded distance");
        // Read-back proof: return exactly the existing cached pixels without rewriting.
        var times = pngs.ToDictionary(p => p, File.GetLastWriteTimeUtc);
        Method("ClearThumbnailPanelImages").Invoke(win, null);
        Method("ClearThumbnailCaches").Invoke(win, null);
        await Open(folder);
        await WaitFor("balloon.wad"); await WaitFor("coffee.wad"); await WaitFor("hotdog.wad");
        if (times.Any(pair => File.GetLastWriteTimeUtc(pair.Key) != pair.Value)) throw new Exception("Warm cache was rewritten");
        if (panel.Children.OfType<Button>().Any(b => (b.Tag as TreeNodeVM)?.Name == ".thumb")) throw new Exception("Cache directory visible");
        Console.WriteLine("PASS disk cache reuse and hidden .thumb");
        // Decode corruption must regenerate, not silently leave a missing tile.
        foreach (var path in pngs) File.WriteAllBytes(path, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Method("ClearThumbnailPanelImages").Invoke(win, null);
        Method("ClearThumbnailCaches").Invoke(win, null);
        await Open(folder);
        await WaitFor("balloon.wad"); await WaitFor("coffee.wad"); await WaitFor("hotdog.wad");
        if (pngs.Any(path => new FileInfo(path).Length <= 8)) throw new Exception("Corrupt PNG not regenerated");
        string beforeChange = (string)Method("GetModelThumbnailCachePath").Invoke(win,
            new[] { new TreeNodeVM("balloon.wad", NodeKind.WadArchive, Path.Combine(scratch, "balloon.wad")) })!;
        File.SetLastWriteTimeUtc(Path.Combine(scratch, "balloon.wad"), DateTime.UtcNow.AddMinutes(1));
        await Open(folder); await WaitFor("balloon.wad");
        string afterChange = (string)Method("GetModelThumbnailCachePath").Invoke(win,
            new[] { new TreeNodeVM("balloon.wad", NodeKind.WadArchive, Path.Combine(scratch, "balloon.wad")) })!;
        if (beforeChange == afterChange || !File.Exists(afterChange)) throw new Exception("Changed WAD not regenerated");
        Console.WriteLine("PASS corrupt PNG recovery and changed WAD invalidation");

        var archive = new TreeNodeVM("balloon.wad", NodeKind.WadArchive, Path.Combine(scratch, "balloon.wad"), folder);
        using var wad = new WadArchive(archive.FullPath!);
        IEnumerable<(ArchiveFile File, string Path)> Files(ArchiveDirectory directory, string prefix = "") => directory.Children.SelectMany(item =>
            item is ArchiveDirectory dir ? Files(dir, prefix + dir.Name + "/") : item is ArchiveFile file ? new[] { (file, prefix + file.Name!) } : Array.Empty<(ArchiveFile, string)>());
        var md2 = Files(wad.Root).First(f => f.Path.EndsWith(".md2", StringComparison.OrdinalIgnoreCase));
        string? internalDir = Path.GetDirectoryName(md2.Path)?.Replace('\\', '/');
        var parent = string.IsNullOrEmpty(internalDir) ? archive : new TreeNodeVM("models", NodeKind.WadFolder, archive.FullPath!, internalDir, archive);
        await Open(parent);
        await WaitFor(md2.File.Name!);
        Console.WriteLine("PASS MD2 inside WAD: " + md2.Path);
        string diskModel = Path.Combine(scratch, "standalone.md2");
        File.WriteAllBytes(diskModel, md2.File.GetData());
        await Open(folder);
        await WaitFor("standalone.md2");
        Console.WriteLine("PASS standalone MD2");

        // Same internal name in two archives must not collide in memory/tile keys.
        var first = new TreeNodeVM("same.md2", NodeKind.WadFile, "one.wad", "same.md2");
        var second = new TreeNodeVM("same.md2", NodeKind.WadFile, "two.wad", "same.md2");
        if (Equals(Method("GetThumbnailKey").Invoke(win, new[] { first }), Method("GetThumbnailKey").Invoke(win, new[] { second })))
            throw new Exception("Archive thumbnail identity collision");
        for (int i = 0; i < 12; i++) { _ = Open(parent); _ = Open(folder); }
        await Task.Delay(1500);
        await WaitFor("standalone.md2");
        if (panel.Children.OfType<Button>().Any(b => (b.Tag as TreeNodeVM)?.Name == md2.File.Name)) throw new Exception("Stale directory replaced current tiles");
        Console.WriteLine("PASS distinct archive keys and rapid folder switching");
        if (panel.Children.OfType<Button>().Any(b => b.Width != 156 || ((StackPanel)b.Content!).Children[0].Width != 144))
            throw new Exception("New folder or async image ignored chosen icon size");
        using var fontsWad = new WadArchive(Path.Combine(scratch, "fonts.wad"));
        var fontEntries = Files(fontsWad.Root).Where(f => f.Path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (fontEntries.Length == 0) throw new Exception("No real TTF fixtures");
        foreach (var entry in fontEntries)
        {
            var fontNode = new TreeNodeVM(entry.File.Name!, NodeKind.WadFile, Path.Combine(scratch, "fonts.wad"), entry.Path);
            typeof(MainWindow).GetField("_currentSelectionNode", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(win, fontNode);
            int request = (int)typeof(MainWindow).GetField("_previewRequestId", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(win)!;
            await (Task)Method("ShowPreviewAsync").Invoke(win, new object[] { fontNode, request })!;
            await Task.Delay(50);
            var area = win.FindControl<ContentControl>("PreviewArea")!;
            var fontImage = area.GetVisualDescendants().OfType<Image>().FirstOrDefault();
            if (fontImage?.Source is not Bitmap bitmap) throw new Exception("No font preview for " + entry.Path);
            string rendered = Path.Combine(scratch, entry.File.Name + ".png");
            bitmap.Save(rendered);
            using var raster = SkiaSharp.SKBitmap.Decode(rendered);
            if (raster.Pixels.Distinct().Count() < 10) throw new Exception("Empty font preview");
            Console.WriteLine("PASS real WAD font rendered: " + entry.Path);
        }
        Method("ShowFontPreview").Invoke(win, new object[] { new byte[] { 1, 2, 3 }, "broken.ttf" });
        if (!win.FindControl<ContentControl>("PreviewArea")!.GetVisualDescendants().OfType<TextBox>().Any(t => t.Text?.Contains("Font preview error") == true))
            throw new Exception("Malformed font did not show an error");
        Console.WriteLine("PASS malformed font handled");
        using var screenshot = new RenderTargetBitmap(new PixelSize((int)win.Bounds.Width, (int)win.Bounds.Height));
        screenshot.Render(win);
        screenshot.Save(Path.Combine(scratch, "browser.png"));
        Console.WriteLine("ARTIFACTS " + scratch);
        Console.WriteLine("MODEL_THUMBNAIL_PASS");
        desktop.Shutdown(0);
    }
    catch (Exception ex) { Console.Error.WriteLine(ex); desktop.Shutdown(1); }
}));
return app.StartWithClassicDesktopLifetime(Array.Empty<string>());
