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
    private int _nextVoice, _lastTick = -1;
    private double _elapsed, _voiceEnd;
    private bool _running;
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
                for (int i = 0; i < 3; i++)
                {
                    string stem = $"SP_{1018+i}";
                    var clip = bank.soundFiles.FirstOrDefault(x => x.Name.StartsWith(stem, System.StringComparison.OrdinalIgnoreCase));
                    if (clip != null) _voices[i] = Decode(clip.SoundData);
                    GD.Print($"[CameraIntro] {stem} length={_voices[i]?.GetLength()}");
                }
            }
            catch (System.Exception ex) { GD.PushWarning($"Intro speech unavailable: {ex.Message}"); }
            try
            {
                _effects = new IntroEffects(this,fs);
                _vm.ScriptEvent += _effects.Play;
            }
            catch (System.Exception ex) { GD.PushWarning($"Intro effects unavailable: {ex.Message}"); }
            _camera = camera;
            _previous = camera.ProcessMode;
            _previousFov = camera.Fov;
            _previousAspect = camera.KeepAspect;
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
        if (!_running || input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    public override void _Process(double delta)
    {
        if (!_running) return;
        if (Input.IsActionJustPressed("ui_accept")) { Finish(); return; }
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
        if (k != _lastTick)
        {
            _loader.SeekAnimation(_animation, (float)k / last);
            _lastTick = k;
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
        if (k == last && _nextVoice == 3 && !talking && _elapsed >= _voiceEnd &&
            (_vm.GetVar("VAR_OBSTACLEFLAG", 0) != 0 || _elapsed > 50))
        {
            if (!HasMeta("intro_finished")) SetMeta("intro_finished",true);
            if (!HasMeta("keep_orbiting")) Finish();
        }
    }

    private void Finish()
    {
        Restore();
        QueueFree();
    }

    private void Restore()
    {
        if (_effects != null && IsInstanceValid(_vm)) _vm.ScriptEvent -= _effects.Play;
        if (IsInstanceValid(_vm)) _vm.EndIntroParticles();
        _effects = null;
        if (!_running) return;
        _running = false;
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
