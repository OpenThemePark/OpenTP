using Godot;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// Presentation only. wIntro owns this sequence. Park visits have different scripts.
public partial class CameraIntro : Node
{
    private Camera3D _camera = null!;
    private CinematicView? _view;
    private ProcessModeEnum _previous;
    private float _previousFov;
    private Camera3D.KeepAspectEnum _previousAspect;
    private LevelLoader _loader = null!;
    private GodotRideVM _vm = null!;
    private Node _animation = null!;
    private Transform3D[] _keys = System.Array.Empty<Transform3D>();
    private Vector3 _orbitPivot;
    private readonly List<CanvasLayer> _layers = new();
    private readonly AudioStreamWav?[] _voices = new AudioStreamWav?[3];
    private AudioStreamPlayer _speaker = null!;
    private int _nextVoice;
    private double _elapsed, _voiceEnd;
    private bool _running, _tableStarted;
    private IntroEffects? _effects;
    private double _silenceUntil;
    // Preview preference, not an inferred native duration.
    [Export] public double SpeechGapSeconds { get; set; } = 1.5;
    // Visual continuation requested for the preview. The authored track ends at 800.
    [Export] public double OrbitPeriodSeconds { get; set; } = 20;
    private bool Audible => AudioServer.GetDriverName() != "Dummy";

    [Export] public float OrbitRadius { get; set; } = 30f;

    private System.Action<float>? _moveParticles;

    private void ReadKeys(OpenTP.BaseFileSystem fs)
    {
        const string folder = "levels/wIntro/obstacles/Camera.wad/";
        var room = new OpenTP.ModelFile(new MemoryStream(fs.ReadAllBytes(folder + "camera.MD2")));
        var b = fs.ReadAllBytes(folder + "cameram.MD2");
        var clip = new OpenTP.ModelFile(new MemoryStream(b)).CompactAnimation
            ?? throw new InvalidDataException("Missing intro tracks");
        int I(int p) => BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p, 4));
        int U(int p) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p, 2));
        float F(int p) => System.BitConverter.Int32BitsToSingle(I(p));

        // The camera is the helper with a dense cubic path and one orientation per tick.
        var path = clip.PositionTracks.Single(t => t.Cubic && t.NodeIndex < room.HierarchyNodes.Count
            && !room.HierarchyNodes[t.NodeIndex].IsRenderable && t.Times[0] == 0
            && t.Times[^1] == t.Times.Length - 1);
        var track = Enumerable.Range(0,clip.SegmentCount).Select(i => clip.SecondaryBlockOffset + i*64)
            .Single(p => U(p+20) == path.NodeIndex && U(p+16) == path.Times.Length && I(p+28) != 0);
        int rotation = I(track+28);
        _keys = new Transform3D[path.Times.Length];
        for (int k = 0; k < _keys.Length; k++)
        {
            int q = rotation + 20*k;
            if (U(q) != k) throw new InvalidDataException("Nonuniform camera rotation keys");
            var point = path.Points[3*k];
            var position = new Vector3(point.X,point.Y,-point.Z);
            var orientation = new Quaternion(-F(q+4), -F(q+8), F(q+12), F(q+16));
            if (!orientation.IsFinite() || Mathf.Abs(orientation.LengthSquared()-1) > .01f)
                throw new InvalidDataException("Invalid camera orientation");
            _keys[k] = new Transform3D(new Basis(orientation.Normalized()), position);
        }
        if (_vm.IntroParticles is { PivotIndex: >= 0 } fx)
        {
            var pivot = clip.PositionTracks.FirstOrDefault(t => t.NodeIndex == fx.PivotIndex && !t.Cubic);
            int segment = Enumerable.Range(0,clip.SegmentCount).Select(i => clip.SecondaryBlockOffset + i*64)
                .FirstOrDefault(p => U(p+20)==fx.PivotIndex && U(p+16)>0 && I(p+28)>0);
            if (pivot != null && segment != 0 && pivot.Times.Length > 0)
            {
                var rotations = Enumerable.Range(0,U(segment+16)).Select(i => {
                    int q = I(segment+28)+20*i;
                    return (Time: U(q), Value: new Quaternion(-F(q+4),-F(q+8),F(q+12),F(q+16)).Normalized());
                }).ToArray();
                Vector3 Point(int i)
                {
                    var v = pivot.Points[i];
                    return new Vector3(v.X,v.Y,-v.Z);
                }
                static float Weight(float t, int a, int b) => b<=a ? 0 : Mathf.Clamp((t-a)/(b-a),0,1);
                _moveParticles = tick => {
                    int i=0, j=0;
                    while (i+1<rotations.Length && rotations[i+1].Time<=tick) i++;
                    while (j+1<pivot.Times.Length && pivot.Times[j+1]<=tick) j++;
                    var a=rotations[i];
                    var bKey=rotations[System.Math.Min(i+1,rotations.Length-1)];
                    var orientation=a.Value.Slerp(bKey.Value,Weight(tick,a.Time,bKey.Time));
                    int next=System.Math.Min(j+1,pivot.Times.Length-1);
                    var pos=Point(j).Lerp(Point(next),Weight(tick,pivot.Times[j],pivot.Times[next]));
                    fx.UpdatePivot(new Transform3D(new Basis(orientation),pos));
                };
            }
        }
        var forward = -_keys[^1].Basis.Z;
        forward.Y = 0;
        _orbitPivot = _keys[^1].Origin + forward.Normalized() * OrbitRadius;
        GD.Print($"[CameraIntro] {_keys.Length} poses, first={_keys[0].Origin}, last={_keys[^1].Origin}");
    }

    internal event System.Action<AudioStreamWav?>? Completed;
    private AudioStreamWav? _fileSpeech;
    private CanvasLayer? _portrait;
    private IncMd2Button? _skip;

    // Game.exe 0052d5a0 binds slot 1b19b. Its UI record at 009ba278
    // overlays !frame on mugshot at (1636,49)-(1999,411) on a 2048x1536 canvas.
    private void BuildPortrait()
    {
        _portrait = new CanvasLayer { Name = "Maybury", Layer = 80, Visible = false };
        AddChild(_portrait);
        var holder = new Control { Name = "Portrait", MouseFilter = Control.MouseFilterEnum.Ignore };
        _portrait.AddChild(holder);
        holder.Size = new Vector2(414, 414);
        var models = new PersonnelModels(_loader, holder);
        models.Portrait(0, 0, 0, 414, 25, 26, 363, 362);
        // Game.exe 009ba2a8, control 1b19c: b_skip, (1826,1315)-(2031,1519).
        // Keep it independent of the speaking portrait during pauses.
        var controls = new CanvasLayer { Name = "IntroControls", Layer = 81 };
        AddChild(controls);
        _skip = IncMd2Button.Create(_loader, "skip", new Vector2(205, 204));
        _skip.Name = "SkipIntro";
        _skip.Pressed += Finish;
        controls.AddChild(_skip);
        void Layout()
        {
            var size = GetViewport().GetVisibleRect().Size;
            float scale = Mathf.Min(size.X / 2048f, size.Y / 1536f);
            _skip.Scale = Vector2.One * scale;
            _skip.Position = size - new Vector2(222, 221) * scale;
            holder.Scale = Vector2.One * scale;
            holder.Position = new Vector2(size.X - 437 * scale, 23 * scale);
        }
        Layout();
        GetViewport().SizeChanged += Layout;
        holder.TreeExiting += () => GetViewport().SizeChanged -= Layout;
    }

    public void Play(Camera3D camera)
    {
        try
        {
            _loader = GetParent().GetNode<LevelLoader>("LevelLoader");
            _vm = _loader.GetNode<GodotRideVM>("obstacles/Camera/Camera_rse");
            _animation = _vm.CompactAnimationNodes.Single(n => n.HasMeta("dbg_anim_file") &&
                n.GetMeta("dbg_anim_file").AsString().Equals("cameram.MD2", System.StringComparison.OrdinalIgnoreCase));
            var fs = (OpenTP.BaseFileSystem)OpenTP.Common.GlobalNamespace.FileSystem;
            ReadKeys(fs);
            _speaker = new AudioStreamPlayer();
            AddChild(_speaker);
            try
            {
                using var bank = new OpenTP.SdtArchive(new MemoryStream(fs.ReadAllBytes("global/Speech/speechHD.SDT")));
                AudioStreamWav? Voice(int id)
                {
                    string stem = $"SP_{id:D4}";
                    var clip = bank.soundFiles.FirstOrDefault(x => Path.GetFileNameWithoutExtension(x.Name)
                        .Equals(stem, System.StringComparison.OrdinalIgnoreCase));
                    var voice = clip == null ? null : Decode(clip.SoundData);
                    if (voice != null) voice.ResourceName = stem;
                    GD.Print($"[CameraIntro] {stem} length={voice?.GetLength()}");
                    return voice;
                }
                for (int i = 0; i < _voices.Length; i++) _voices[i] = Voice(1018 + i);
                _fileSpeech = Voice(1108);
            }
            catch (System.Exception ex) { GD.PushWarning($"Intro speech unavailable: {ex.Message}"); }
            try
            {
                _effects = new IntroEffects(this,fs);
                _vm.ScriptEvent += _effects.Play;
            }
            catch (System.Exception ex) { GD.PushWarning($"Intro effects unavailable: {ex.Message}"); }
            BuildPortrait();
            _camera = camera;
            _previous = camera.ProcessMode;
            _previousFov = camera.Fov;
            _previousAspect = camera.KeepAspect;
            _loader.SetExternalPoseClock(_animation, true);
            _running = true;
            camera.ProcessMode = ProcessModeEnum.Disabled;
            _view = CinematicView.Apply(camera, GetParent(), fogEnabled: false);
            // Keep the 4:3 horizontal field of view across window sizes. Godot
            // interprets Fov horizontally in KeepWidth mode. No viewport masks.
            camera.KeepAspect = Camera3D.KeepAspectEnum.Width;
            if (_previousAspect == Camera3D.KeepAspectEnum.Height)
                camera.Fov = Mathf.RadToDeg(2f * Mathf.Atan((4f / 3f) * Mathf.Tan(Mathf.DegToRad(_previousFov / 2f))));
            if (GetParent().GetNodeOrNull<Node>("GameUiRoot") is {} ui)
                foreach (var child in ui.FindChildren("*", "CanvasLayer", true, false))
                    if (child is CanvasLayer { Visible: true } layer) { _layers.Add(layer); layer.Hide(); }
            camera.GlobalTransform = _keys[0];
            _vm.SetVar("VAR_OBSTACLEFLAG", 0);
            _vm.SetVar("VAR_OBSTACLETRIG", 1);
        }
        catch (System.Exception ex) { GD.PushError($"Intro unavailable: {ex}"); Finish(); }
    }

    // Same ffmpeg dependency as MusicPlayer. No decoded asset is written to disk.
    internal static AudioStreamWav? Decode(byte[] mp2)
    {
        var data = DecodePcm(mp2);
        return data == null ? null : new AudioStreamWav { Format=AudioStreamWav.FormatEnum.Format16Bits, MixRate=22050, Data=data };
    }

    internal static byte[]? DecodePcm(byte[] mp2)
    {
        using var proc = new System.Diagnostics.Process();
        proc.StartInfo = new System.Diagnostics.ProcessStartInfo("ffmpeg",
            "-nostdin -loglevel fatal -i pipe:0 -ac 1 -ar 22050 -f s16le pipe:1")
            { UseShellExecute=false, RedirectStandardInput=true, RedirectStandardOutput=true };
        proc.Start();
        using var pcm = new MemoryStream();
        var read = proc.StandardOutput.BaseStream.CopyToAsync(pcm);
        proc.StandardInput.BaseStream.Write(mp2);
        proc.StandardInput.Close();
        read.GetAwaiter().GetResult();
        proc.WaitForExit();
        if (proc.ExitCode != 0 || pcm.Length == 0) return null;
        return pcm.ToArray();
    }

    public override void _Input(InputEvent input)
    {
        if (!_running || HasMeta("intro_finished") || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    public override void _Process(double delta)
    {
        if (!_running) return;
        if (!IsInstanceValid(_vm) || _loader.CurrentLevel != "wIntro") { QueueFree(); return; }
        if (!HasMeta("intro_finished") && Input.IsActionJustPressed("ui_accept")) { Finish(); return; }
        _elapsed += delta;
        // Presentation timing uses the loader tick. Speech is queued, never cut short.
        int last = _keys.Length - 1;
        float tick = Mathf.Min(last, (float)(_elapsed * 1000 / _loader.AnimationTickMs));
        _moveParticles?.Invoke(tick);
        int k = (int)tick;
        _camera.GlobalTransform = _keys[k].InterpolateWith(_keys[System.Math.Min(k+1, last)], tick-k);
        if (k == last)
        {
            double seconds = _elapsed - last * _loader.AnimationTickMs / 1000.0;
            double ramp = seconds < 1 ? seconds * seconds / 2 : seconds - 0.5;
            var turn = new Basis(Vector3.Up, (float)(Mathf.Tau * ramp / System.Math.Max(1,OrbitPeriodSeconds)));
            _camera.GlobalTransform = new Transform3D(turn * _keys[last].Basis,
                _orbitPivot + turn * (_keys[last].Origin - _orbitPivot));
        }
        // Use the same fractional sample as the camera, including the final key.
        if (!_tableStarted)
        {
            _loader.SeekAnimation(_animation, tick / last);
            if (k == last)
            {
                // In cameram.MD2 the cars, rings and boats return to the same
                // positions at 560 and 800. Helper 155 lifts the whole diorama.
                _loader.LoopTabletop(_animation, 560, 155);
                _tableStarted = true;
            }
        }
        int status = _vm.GetVar("VAR_SPEECHSTATUS", 0);
        bool talking = _elapsed < _voiceEnd || (Audible && _speaker.Playing);
        if (!talking && _voiceEnd > 0)
        {
            _silenceUntil = _elapsed + SpeechGapSeconds;
            _voiceEnd = 0;
        }
        if (_nextVoice < 3 && status > _nextVoice && !talking && _elapsed >= _silenceUntil)
        {
            if (_voices[_nextVoice] is {} voice)
            {
                _speaker.Stream = voice;
                if (Audible) _speaker.Play();
                SetMeta("intro_voice",1018+_nextVoice);
                _voiceEnd = _elapsed + voice.GetLength();
                GD.Print($"[CameraIntro] speech {1018+_nextVoice} at {_elapsed:F2}s");
            }
            _nextVoice++;
        }
        if (_portrait != null)
            _portrait.Visible = _elapsed < _voiceEnd || (Audible && _speaker.Playing);
        if (k == last && _nextVoice == 3 && !talking && _elapsed >= _voiceEnd &&
            (_vm.GetVar("VAR_OBSTACLEFLAG", 0) != 0 || _elapsed > 50))
        {
            if (!HasMeta("intro_finished"))
            {
                SetMeta("intro_finished",true);
                if (HasMeta("keep_orbiting")) NotifyCompletion();
                else Finish();
            }
        }
    }

    private void NotifyCompletion()
    {
        _skip?.Hide();
        Completed?.Invoke(_fileSpeech);
        Completed = null;
    }

    private void Finish()
    {
        if (_running && !_tableStarted && _keys.Length > 0)
        {
            _camera.GlobalTransform = _keys[^1];
            _loader.SeekAnimation(_animation, 1f);
            _loader.LoopTabletop(_animation, 560, 155);
            _tableStarted = true;
        }
        Restore();
        NotifyCompletion();
        QueueFree();
    }

    private void Restore()
    {
        if (_effects != null && IsInstanceValid(_vm)) _vm.ScriptEvent -= _effects.Play;
        if (IsInstanceValid(_vm)) _vm.EndIntroParticles();
        _effects = null;
        if (!_running) return;
        _running = false;
        if (IsInstanceValid(_loader) && IsInstanceValid(_animation))
            _loader.SetExternalPoseClock(_animation, false);
        if (IsInstanceValid(_speaker)) _speaker.Stop();
        if (IsInstanceValid(_camera))
        {
            _view?.Restore();
            _camera.KeepAspect = _previousAspect;
            _camera.Fov = _previousFov;
            _camera.ProcessMode = _previous;
        }
        foreach (var layer in _layers) if (IsInstanceValid(layer)) layer.Show();
    }
    public override void _ExitTree() => Restore();
}
