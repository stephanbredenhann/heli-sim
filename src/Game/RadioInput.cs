using System.Linq;
using System; using System.Collections.Generic; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>A joystick as raw numbers. EdgeTX radios show up as 8 axes and 24 buttons.</summary>
public abstract class JoySource
{
    public const int Axes = 10, Buttons = 32;
    public abstract string Name { get; } public abstract float Axis(int i); public abstract bool Button(int i); public virtual bool IsGamepad => false;
    /// <summary>Fetch pending input; call once a frame.</summary>
    public virtual void Pump() { }
    public virtual string ProfileKey => Name;
    public virtual void Advance(long untilUs) { }
    public virtual bool Alive => true; public virtual void Close() { }
    /// <summary>False while the driver has not told us where this axis is.</summary>
    public virtual bool Reported(int axis) => true;
}
// evdev timestamps are Unix time by default. Godot events only have a delivery time.
// Keep even a press and release delivered together visible for at least one sim step.
public abstract class TimedJoy : JoySource
{
    internal static long NowUs => (DateTime.UtcNow.Ticks - DateTime.UnixEpoch.Ticks) / 10;
    readonly Queue<(long us, int index, float value)> pending = new();
    protected readonly float[] axis = new float[Axes];
    protected readonly bool[] button = new bool[Buttons], seen = new bool[Axes];
    public override float Axis(int i) => (uint)i < Axes ? axis[i] : 0;
    public override bool Button(int i) => (uint)i < Buttons && button[i];
    public override bool Reported(int i) => (uint)i < Axes && seen[i];
    protected void ClearPending() => pending.Clear();
    protected void Enqueue(long us, int index, float value) => pending.Enqueue((us, index, value));
    public override void Advance(long untilUs)
    {
        ulong changed = 0;
        while (pending.TryPeek(out var e) && e.us <= untilUs)
        {
            ulong bit = 1UL << e.index;
            if (untilUs != long.MaxValue && (changed & bit) != 0) break;
            pending.Dequeue();
            if (e.index < Axes)
            {
                // Preserve switch edges on axes without rate limiting ordinary stick samples.
                if (Math.Abs(axis[e.index] - e.value) >= 0.4f) changed |= bit;
                axis[e.index] = e.value; seen[e.index] = true;
            }
            else { button[e.index - Axes] = e.value != 0; changed |= bit; }
        }
    }
}

public sealed class GodotJoy : TimedJoy
{
    public readonly int Id;
    public override string Name { get; }
    public override string ProfileKey { get; }
    public override bool IsGamepad { get; }
    public bool IsRadio { get; }
    public GodotJoy(int id)
    {
        Id = id; Name = Input.GetJoyName(id); IsRadio = EdgeTx(id) || LooksLikeRadio(Name);
        bool mapped = Input.IsJoyKnown(id); IsGamepad = !IsRadio && mapped;
        var info = Input.GetJoyInfo(id);
        string serial = info.TryGetValue("serial_number", out var number) ? number.AsString() : "";
        ProfileKey = $"godot:{Input.GetJoyGuid(id)}:{Name}:{serial}:{mapped}:{Axes}:{Buttons}";
        for (int i = 0; i < Axes; i++) { axis[i] = Input.GetJoyAxis(id, (JoyAxis)i); seen[i] = axis[i] != 0; }
        for (int i = 0; i < Buttons; i++) button[i] = Input.IsJoyButtonPressed(id, (JoyButton)i);
    }
    public void InputEvent(InputEvent e)
    {
        if (e.Device != Id) return;
        if (e is InputEventJoypadMotion a && (uint)a.Axis < Axes) Enqueue(NowUs, (int)a.Axis, a.AxisValue);
        if (e is InputEventJoypadButton b && (uint)b.ButtonIndex < Buttons) Enqueue(NowUs, Axes + (int)b.ButtonIndex, b.Pressed ? 1 : 0);
    }
    public override bool Alive => Input.GetConnectedJoypads().Contains(Id);
    static bool EdgeTx(int id) { var d = Input.GetJoyInfo(id); return d.TryGetValue("vendor_id", out var v) && d.TryGetValue("product_id", out var p) && v.AsString() == "4617" && p.AsString() == "20308"; } // 1209:4F54
    public static bool LooksLikeRadio(string n) { n = n.ToLowerInvariant(); foreach (var k in new[] { "radiomaster", "edgetx", "opentx", "frsky", "jumper", "tx16", "boxer", "zorro", "pocket", "tx12", "mt12", "gx12", "taranis", "flysky", "horus" }) if (n.Contains(k)) return true; return false; }
}

/// <summary>Turns radio, gamepad or keyboard into helicopter controls.</summary>
public sealed class RadioInput
{
    readonly Settings s; JoySource? joy;
    public JoySource? Joy
    {
        get => joy;
        set
        {
            if (ReferenceEquals(joy, value)) return;
            joy?.Close(); joy = value; OnReset(); Level = s.SelfLevel; Mode = Drone ? 0 : 1;
            lastReset = false; Array.Clear(lastBtn); Notice = "";
        }
    }
    bool holdSeen;
    public event Action? PreferenceChanged;
    void ToggleLevel() { s.SelfLevel = Level = !Level; PreferenceChanged?.Invoke(); }
    public Controls Now;
    public bool Hold = true, Level; public int Mode = 1; public event Action? ResetPressed;
    /// <summary>--noradio: tests bring their own, a real one plugged in must not join.</summary>
    static readonly bool NoHardware = OS.GetCmdlineUserArgs().Contains("--noradio");
    public static void KeepOut(InputEvent e, Viewport v) { if (NoHardware && e is (InputEventJoypadButton or InputEventJoypadMotion)) v.SetInputAsHandled(); }
    float kCol = -0.6f, kAil, kEle, kRud; bool lastReset; readonly bool[] lastBtn = new bool[4]; ulong nextScan;
    /// <summary>Shown to the user when something about the radio needs their attention.</summary>
    public string Notice = ""; public event Action? RadioLost;

    public RadioInput(Settings settings) { s = settings; Level = s.SelfLevel; }
    public RadioProfile? Profile => Joy != null && s.Radios.TryGetValue(Joy.ProfileKey, out var p) ? p : null;
    public bool Calibrated => Profile != null; public bool Bound(Fn f) => Profile?.Map.ContainsKey(f) == true;

    void Lost()
    {
        Joy = null; nextScan = Time.GetTicksMsec() + 500;
        RadioLost?.Invoke();
    }
    public void ConnectionChanged(long id, bool connected)
    {
        if (!connected && Joy is GodotJoy j && j.Id == id) Lost();
    }
    public void BeginFrame(bool active)
    {
        if (Joy != null)
        {
            Joy.Pump();
            if (!Joy.Alive) Lost();
            else if (Joy is EvdevJoy ev && ev.ConsumeOverrun()) { OnReset(); RadioLost?.Invoke(); }
            return; // pin this device, even when another scores higher
        }
        ulong now = Time.GetTicksMsec();
        if (active || now < nextScan || NoHardware) return; // never switch away from keyboard mid-flight
        nextScan = now + 500;
        Joy = EvdevJoy.Find(out var blocked);
        if (Joy == null)
        {
            GodotJoy? best = null; int score = -1;
            foreach (int id in Input.GetConnectedJoypads())
            {
                var j = new GodotJoy(id);
                int sc = (s.Radios.ContainsKey(j.ProfileKey) ? 2 : 0) + (j.IsRadio ? 1 : 0);
                if (sc > score) { score = sc; best = j; }
            }
            Joy = best;
        }
        if (Joy != null) GD.Print($"input device: {Joy.Name} via {Joy.GetType().Name} calibrated={Calibrated} gamepad={Joy.IsGamepad}");
        else Notice = blocked != null ? $"{blocked} is plugged in, but this user may not read it. See the README about udev." : "";
    }

    public static float Read(JoySource j, Binding b)
    {
        if (b.Button >= 0) return j.Button(b.Button) != b.Invert ? 1 : -1;
        if (b.Axis < 0 || !j.Reported(b.Axis)) return 0;
        float v = j.Axis(b.Axis); v = v >= b.Mid ? (v - b.Mid) / Math.Max(0.05f, b.Max - b.Mid) : (v - b.Mid) / Math.Max(0.05f, b.Mid - b.Min);
        v = Math.Clamp(v, -1, 1); return b.Invert ? -v : v;
    }

    public Controls Poll(float dt, bool active)
    {
        BeginFrame(active);
        return Sample(dt, active, long.MaxValue);
    }

    readonly Queue<(long us, Key key, bool down)> keys = new();
    readonly HashSet<Key> pressed = new();
    public void QueueKey(Key key, bool down)
    {
        if (key is Key.W or Key.S or Key.Left or Key.Right or Key.Up or Key.Down or Key.A or Key.D or Key.Space or Key.R or Key.H or Key.L or Key.Key1 or Key.Key2 or Key.Key3)
            keys.Enqueue((TimedJoy.NowUs, key, down));
    }
    public Controls Sample(float dt, bool active, long untilUs)
    {
        Joy?.Advance(untilUs);
        bool rescuePress = false;
        while (active && keys.TryPeek(out var e) && e.us <= untilUs)
        {
            keys.Dequeue();
            if (e.down) { pressed.Add(e.key); rescuePress |= e.key == Key.Space; HandleKey(e.key); }
            else pressed.Remove(e.key);
        }
        var u = new Controls(); var p = Profile;
        if (Joy != null && p != null)
        {
            float G(Fn f) => p.Map.TryGetValue(f, out var b) ? Read(Joy, b) : 0;
            bool Known(Fn f) => !p.Map.TryGetValue(f, out var b) || b.Axis < 0 || Joy.Reported(b.Axis);
            u.Aileron = G(Fn.Aileron); u.Elevator = G(Fn.Elevator); u.Rudder = G(Fn.Rudder); u.Collective = G(Fn.Collective);
            // never start the motor on a switch or stick whose position is still unknown
            bool holdKnown = Known(Fn.Hold);
            bool Stick(Fn fn) => p.Map.TryGetValue(fn, out var b) && b.Axis >= 0 && Joy.Reported(b.Axis);
            bool sticksKnown = Stick(Fn.Collective) && Stick(Fn.Rudder) && Stick(Fn.Aileron) && Stick(Fn.Elevator);
            Notice = "";
            if (!holdKnown || !sticksKnown)
            {
                Hold = true; holdSeen = false;
                Notice = !holdKnown ? "Move the throttle hold switch so the sim can see it" : "Move both sticks through all four directions";
            }
            else if (Bound(Fn.Hold))
            {
                if (G(Fn.Hold) > 0.3f) Hold = holdSeen = true;
                else if (!active && Hold) holdSeen = false;
                else if (holdSeen) Hold = false;
                if (!holdSeen) Notice = "Switch throttle hold on, then release it in flight";
            }
            if (Bound(Fn.Level) && Known(Fn.Level)) Level = G(Fn.Level) > 0.3f;
            if (Bound(Fn.Mode) && Known(Fn.Mode)) { float m = G(Fn.Mode); Mode = m < -0.33f ? 0 : m > 0.33f ? 2 : 1; }
            if (Bound(Fn.Rescue) && Known(Fn.Rescue)) u.Rescue = G(Fn.Rescue) > 0.3f;
            if (Bound(Fn.Reset) && Known(Fn.Reset)) { bool r = G(Fn.Reset) > 0.3f; if (r && !lastReset && active) ResetPressed?.Invoke(); lastReset = r; }
        }
        else if (Joy != null && Joy.IsGamepad)
        {   // ordinary gamepad, mode 2
            float D(int a) { float v = Joy.Axis(a); return Math.Abs(v) < 0.08f ? 0 : (v - Math.Sign(v) * 0.08f) / 0.92f; }
            u.Rudder = D(0); u.Collective = -D(1) * 0.8; u.Aileron = D(2); u.Elevator = -D(3);
            bool Edge(int k, int b) { bool d = Joy.Button(b), e = d && !lastBtn[k]; lastBtn[k] = d; return e && active; }
            if (Edge(0, (int)JoyButton.A)) Hold = !Hold; if (Edge(1, (int)JoyButton.B)) ResetPressed?.Invoke(); if (Edge(2, (int)JoyButton.Y)) Mode = (Mode + 1) % 3; if (Edge(3, (int)JoyButton.X)) ToggleLevel();
        }
        if (active)
        {   // the keyboard always works, on top of whatever else is plugged in
            float K(Key a, Key b) => (pressed.Contains(a) ? 1 : 0) - (pressed.Contains(b) ? 1 : 0);
            float k = 1 - MathF.Exp(-dt * 9);
            kAil += (K(Key.Right, Key.Left) * 0.6f - kAil) * k; kEle += (K(Key.Up, Key.Down) * 0.6f - kEle) * k; kRud += (K(Key.D, Key.A) * 0.45f - kRud) * k;
            u.Rescue |= rescuePress || pressed.Contains(Godot.Key.Space);
            if (Spring) { float to = K(Key.W, Key.S) * 0.6f; kCol += (to - kCol) * k; } else kCol = Math.Clamp(kCol + K(Key.W, Key.S) * dt * 0.9f, -1, 1);
            u.Aileron += kAil; u.Elevator += kEle; u.Rudder += kRud; if (Joy == null || (p == null && !Joy.IsGamepad)) u.Collective = kCol;
        }
        u.ThrottleHold = Hold; u.SelfLevel = Level; u.FlightMode = Mode; return Now = u;
    }

    public void ClearKeys() { keys.Clear(); pressed.Clear(); kAil = kEle = kRud = 0; }
    /// <summary>A drone is out: the throttle starts at the bottom, and returns to centre by itself while the drone holds its height.</summary>
    public bool Drone, Spring; public void KeyCollective(float v) => kCol = v;
    public void OnReset() { kCol = Drone ? -1 : -0.6f; Spring = false; ClearKeys(); holdSeen = false; Hold = true; Now = new Controls { ThrottleHold = true }; }

    public void HandleKey(Key k)
    {
        if (k == Key.H && !Bound(Fn.Hold)) Hold = !Hold; if (k == Key.L && !Bound(Fn.Level)) ToggleLevel();
        if (!Bound(Fn.Mode)) { if (k == Key.Key1) Mode = 0; if (k == Key.Key2) Mode = 1; if (k == Key.Key3) Mode = 2; }
        if (k == Key.R) ResetPressed?.Invoke();
    }
}

/// <summary>Learns which axis is which by watching the sticks, so it works with any channel order, radio or OS.</summary>
public sealed class Calibrator
{
    public enum Kind { Exercise, Center, Stick, Range, HoldOff, Switch, Done }
    public readonly record struct StepInfo(Kind Kind, Fn Fn, string Title, string Hint);
    public static readonly StepInfo[] Steps =
    {
        new(Kind.Exercise, default, "Wake up all four stick axes", "Move both sticks through all four corners. Leave the switches alone. Press Next."),
        new(Kind.Center, default, "Centre every stick", "Put the collective (throttle) stick at half travel too, and set flight mode to normal. Then press Next."),
        new(Kind.Stick, Fn.Collective, "Push the collective stick all the way up", "Hold it there."),
        new(Kind.Stick, Fn.Rudder, "Push the rudder stick all the way right", "Hold it there."),
        new(Kind.Stick, Fn.Elevator, "Push the elevator stick all the way forward", "Hold it there."),
        new(Kind.Stick, Fn.Aileron, "Push the aileron stick all the way right", "Hold it there."),
        new(Kind.Range, default, "Move both sticks around their full travel", "Go into every corner a few times. Then centre the sticks and press Next."),
        new(Kind.HoldOff, Fn.Hold, "Set throttle hold OFF", "The sim is paused. Put the switch in its motor running position, then press Next. Skip to use H instead."),
        new(Kind.Switch, Fn.Hold, "Set throttle hold ON", "Move that switch to motor cut and leave it there through Finish."),
        new(Kind.Switch, Fn.Mode, "Move your flight mode switch to idle-up 2", "Three-position switches give normal, idle-up 1 and idle-up 2. Skip to use keys 1, 2 and 3."),
        new(Kind.Switch, Fn.Level, "Flick a switch for self-level on", "Skip to use the L key."),
        new(Kind.Switch, Fn.Rescue, "Press or flick your rescue switch", "Rescue rolls the helicopter upright and climbs. Skip to use the space bar."),
        new(Kind.Switch, Fn.Reset, "Press or flick what you want for reset", "Skip to use the R key."),
        new(Kind.Done, default, "Radio ready", "Check that the sticks on screen follow yours, then press Finish."),
    };
    public readonly JoySource Joy; public int Index; public readonly RadioProfile Result = new();
    readonly float[] center = new float[JoySource.Axes], min = new float[JoySource.Axes], max = new float[JoySource.Axes], baseline = new float[JoySource.Axes]; readonly bool[] baseBtn = new bool[JoySource.Buttons], baseKnown = new bool[JoySource.Axes];
    float held, settle, last; int candidate = -1; bool waitRelease;
    public string Problem = ""; public float Progress => Math.Clamp(held / 0.45f, 0, 1); public bool WaitingForRelease => waitRelease;
    public StepInfo Step => Steps[Index]; public bool CanSkip => Step.Kind is Kind.Switch or Kind.HoldOff;
    public bool NeedsNext => Step.Kind is Kind.Exercise or Kind.Center or Kind.Range or Kind.HoldOff or Kind.Done;
    public bool CanFinish => Joy.Alive && (!Result.Map.TryGetValue(Fn.Hold, out var h) || RadioInput.Read(Joy, h) > 0.3f);
    readonly bool[] exercised = new bool[JoySource.Axes];
    public Calibrator(JoySource j) { Joy = j; BeginExercise(); }
    void BeginExercise() { Array.Fill(min, float.PositiveInfinity); Array.Fill(max, float.NegativeInfinity); }

    bool Used(int axis) { foreach (var b in Result.Map.Values) if (b.Axis == axis) return true; return false; }
    void Baseline() { for (int i = 0; i < JoySource.Axes; i++) { baseline[i] = Joy.Axis(i); baseKnown[i] = Joy.Reported(i); } for (int i = 0; i < JoySource.Buttons; i++) baseBtn[i] = Joy.Button(i); }
    void Advance() { Index++; held = 0; settle = 0; candidate = -1; waitRelease = false; Problem = ""; Baseline(); if (Step.Kind == Kind.Range) for (int i = 0; i < JoySource.Axes; i++) { min[i] = max[i] = center[i]; } }

    public void Next()
    {
        if (Step.Kind == Kind.Exercise)
        {
            int n = 0;
            for (int i = 0; i < JoySource.Axes; i++) { exercised[i] = max[i] - min[i] >= 0.8f; if (exercised[i]) n++; }
            if (n < 4) { Problem = $"Only {n} of 4 axes seen. Move both sticks all the way in each direction."; return; }
            Advance();
        }
        else if (Step.Kind == Kind.Center)
        {
            for (int i = 0; i < JoySource.Axes; i++) if (exercised[i])
            {
                if (!Joy.Reported(i)) { Problem = "Move both sticks again and centre them."; return; }
                center[i] = Joy.Axis(i);
            }
            Advance();
        }
        else if (Step.Kind == Kind.HoldOff) Advance();
        else if (Step.Kind == Kind.Range)
        {
            foreach (var (fn, b) in Result.Map)
            {
                if (max[b.Axis] - min[b.Axis] < 0.8f || max[b.Axis] - center[b.Axis] < 0.25f || center[b.Axis] - min[b.Axis] < 0.25f) { Problem = $"The {fn.ToString().ToLowerInvariant()} stick has not reached both ends yet."; return; }
            }
            foreach (var b in Result.Map.Values) { float pad = (max[b.Axis] - min[b.Axis]) * 0.005f; b.Min = min[b.Axis] + pad; b.Max = max[b.Axis] - pad; float now = Joy.Axis(b.Axis); b.Mid = Math.Abs(now - center[b.Axis]) < 0.12f ? now : center[b.Axis]; } // the sticks were just centred again: that is the better zero
            Advance();
        }
    }
    public void Skip() { if (Step.Kind == Kind.HoldOff) Advance(); if (CanSkip) Advance(); }
    public bool CanBack => Index > 0;
    /// <summary>Redo the previous step, forgetting what it learned.</summary>
    public void Back() { if (Index == 0) return; Index--; if (Step.Kind == Kind.Exercise) BeginExercise(); if (Step.Kind == Kind.Switch && Step.Fn == Fn.Hold) Index--; if (Step.Kind is Kind.HoldOff or Kind.Stick or Kind.Switch) Result.Map.Remove(Step.Fn); held = settle = 0; candidate = -1; waitRelease = false; Problem = ""; Baseline(); if (Step.Kind == Kind.Range) for (int i = 0; i < JoySource.Axes; i++) min[i] = max[i] = center[i]; }

    public void Update(float dt)
    {
        Joy.Pump(); Joy.Advance(long.MaxValue); var st = Step;
        if (st.Kind == Kind.Done)
        {
            Problem = !CanFinish ? "Hold is OFF or unknown. Switch it ON to finish." :
                Result.Map.ContainsKey(Fn.Hold) ? "Hold ON · motor cut" : "Motor cut · use H in flight";
            return;
        }
        if (st.Kind is Kind.Exercise or Kind.Range) { for (int i = 0; i < JoySource.Axes; i++) { if (!Joy.Reported(i)) continue; float v = Joy.Axis(i); min[i] = Math.Min(min[i], v); max[i] = Math.Max(max[i], v); } return; }
        if (st.Kind == Kind.Stick)
        {
            if (waitRelease) { if (Math.Abs(Joy.Axis(candidate) - center[candidate]) < 0.15f) { settle += dt; if (settle > 0.2f) Advance(); } else settle = 0; return; }
            int best = -1; float bd = 0.36f; /* a 0..1 axis only moves 0.5 from its centre */ for (int i = 0; i < JoySource.Axes; i++) { if (!exercised[i] || !Joy.Reported(i)) continue; float d = Math.Abs(Joy.Axis(i) - center[i]); if (d > bd) { bd = d; best = i; } }
            if (best >= 0 && Used(best)) { Problem = "That stick direction is already assigned. Centre it and move the one asked for."; held = 0; candidate = -1; return; }
            if (best < 0 || best != candidate) { candidate = best; held = 0; if (best >= 0) Problem = ""; return; }
            held += dt; if (held < 0.45f) return;
            Result.Map[st.Fn] = new Binding { Axis = best, Mid = center[best], Invert = Joy.Axis(best) < center[best] }; waitRelease = true; settle = 0;
        }
        else if (st.Kind == Kind.Switch)
        {
            for (int i = 0; i < JoySource.Buttons; i++) if (Joy.Button(i) != baseBtn[i])
            {   // a momentary button may already be up again next frame, so take it immediately
                bool taken = false; foreach (var b in Result.Map.Values) taken |= b.Button == i; if (taken) continue;
                Result.Map[st.Fn] = new Binding { Button = i, Invert = !Joy.Button(i) }; Advance(); return;
            }
            for (int i = 0; i < JoySource.Axes; i++)
            {
                float v = Joy.Axis(i); if (Used(i) || Math.Abs(v - baseline[i]) < 0.4f) continue;
                if (candidate != i || Math.Abs(v - last) > 0.05f) { candidate = i; held = 0; last = v; }
                held += dt; if (held < 0.35f) return; if (!baseKnown[i]) { baseline[i] = -v; baseKnown[i] = true; } // it was hidden at 0: a switch starts from its other end
                if (st.Fn == Fn.Mode && Math.Abs(baseline[i]) > 0.7f && Math.Abs(v) < 0.3f) { Problem = "That is the middle position. Move it all the way."; return; }
                bool up = v > baseline[i]; float a = Math.Min(v, baseline[i]), b = Math.Max(v, baseline[i]); // the switch's own two ends, whatever range it uses
                Result.Map[st.Fn] = new Binding { Axis = i, Min = a, Mid = (a + b) / 2, Max = b, Invert = !up }; Advance(); return;
            }
        }
    }
}
