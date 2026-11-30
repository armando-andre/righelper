using System.Diagnostics;
using RigHelper.Core;
using RigHelper.Devices.Protocols;

namespace RigHelper.Devices.Lighting;

/// <summary>
/// Applies one <see cref="LightingState"/> to the keyboard, mouse and motherboard on a background thread.
/// Animated effects stream ~30 fps to the KM10s; static colors are re-sent every 2 s as a keep-alive.
/// The motherboard uses the chip's own effects (set once per change).
/// </summary>
public sealed class LightingEngine : IDisposable
{
    private const int AnimatedFrameMs = 33;
    private const int KeepAliveMs = 2000;
    private const int RediscoverMs = 5000;

    private readonly ChimeraDevice _keyboard = new(ChimeraKind.Keyboard);
    private readonly ChimeraDevice _mouse = new(ChimeraKind.Mouse);
    private readonly Fusion2Device _board = new();
    private readonly double[] _keyboardPositions;
    private readonly double[] _mousePositions = [0.0, 0.33, 0.66];
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private volatile LightingState _state;
    private volatile bool _paused, _stopping;
    private LightingState? _appliedBoard;
    private bool _keyboardPresent, _mousePresent, _boardPresent;
    private long _lastDiscover = -RediscoverMs;

    public LightingEngine(LightingState initial)
    {
        _state = initial;
        // Rainbow travels around the keyboard's edge ring.
        _keyboardPositions = Enumerable.Range(0, ChimeraProtocol.KeyboardZones.Length).Select(i => i / (double)ChimeraProtocol.KeyboardZones.Length).ToArray();
        _thread = new Thread(Run) { IsBackground = true, Name = "RigHelper lighting" };
        _thread.Start();
    }

    /// <summary>Which devices are plugged in (refreshed every few seconds).</summary>
    public (bool Keyboard, bool Mouse, bool Board) Present => (_keyboardPresent, _mousePresent, _boardPresent);

    public event Action? PresenceChanged;

    public void Apply(LightingState state)
    {
        _state = state;
        _wake.Set();
    }

    /// <summary>Stop all USB writes (before sleep). Devices keep their last colors.</summary>
    public void Pause() => _paused = true;

    public void Resume()
    {
        _paused = false;
        _appliedBoard = null; // re-send after wake
        _wake.Set();
    }

    private void Run()
    {
        while (!_stopping)
        {
            var s = _state;
            var wait = KeepAliveMs;
            if (!_paused)
            {
                try
                {
                    Discover();
                    Tick(s);
                    if (EffectMath.IsAnimated(s.Effect) && (s.Keyboard || s.Mouse)) wait = AnimatedFrameMs;
                }
                catch (Exception ex)
                {
                    Log.Error("Lighting tick failed", ex);
                }
            }
            _wake.WaitOne(wait);
        }
    }

    private void Discover()
    {
        if (_clock.ElapsedMilliseconds - _lastDiscover < RediscoverMs) return;
        _lastDiscover = _clock.ElapsedMilliseconds;
        var now = (_keyboard.IsPresent(), _mouse.IsPresent(), _board.IsPresent());
        if (now == (_keyboardPresent, _mousePresent, _boardPresent)) return;
        (_keyboardPresent, _mousePresent, _boardPresent) = now;
        Log.Info($"Lighting devices: keyboard {_keyboardPresent}, mouse {_mousePresent}, board {_boardPresent}");
        _appliedBoard = null;
        PresenceChanged?.Invoke();
    }

    private void Tick(LightingState s)
    {
        var t = _clock.Elapsed.TotalSeconds;
        Stream(_keyboard, _keyboardPresent && s.Keyboard, s, t, _keyboardPositions);
        Stream(_mouse, _mousePresent && s.Mouse, s, t, _mousePositions);

        if (_boardPresent && s.Board && s.Effect != LightEffect.Default && s != _appliedBoard)
        {
            var (effect, color) = s.Effect switch
            {
                LightEffect.Static => (FusionEffect.Static, s.Color),
                LightEffect.Breathing => (FusionEffect.Pulse, s.Color),
                LightEffect.Rainbow => (FusionEffect.ColorCycle, s.Color),
                _ => (FusionEffect.Off, Rgb.Black),
            };
            if (_board.SetEffect(effect, color, s.Brightness)) { _appliedBoard = s; Log.Info($"Motherboard lighting: {effect} {color.ToHex()} {s.Brightness}%"); }
        }
    }

    private static void Stream(ChimeraDevice device, bool include, LightingState s, double t, IReadOnlyList<double> positions)
    {
        if (!include || s.Effect == LightEffect.Default) { device.Release(); return; }
        device.Write(EffectMath.Frame(s, t, positions));
    }

    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _stopping = true;
        _wake.Set();
        _thread.Join(2000);
        // Hand the KM10s back to their own effect; the board keeps the last chip effect.
        _keyboard.Dispose();
        _mouse.Dispose();
        _board.Dispose();
        _wake.Dispose();
    }
}
