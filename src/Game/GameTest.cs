using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
namespace HeliSim;

// Run in a fresh user directory with --fixed-fps 60 res://src/Game/game_test.tscn -- --tier=1
public partial class GameTest : Node
{
    sealed class Stick : JoySource
    {
        public bool Dead, Cut;
        public override string Name => "Test radio";
        public override bool Alive => !Dead;
        public override bool Button(int i) => i == 0 && Cut;
        public override float Axis(int i) => 0;
    }

    int failures;
    void Check(string what, bool pass)
    {
        GD.Print($"  {(pass ? "ok  " : "FAIL")} {what}");
        if (!pass) failures++;
    }
    async Task Frames(int n) { while (n-- > 0) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    public override async void _Ready()
    {
        GetWindow().Size = new Vector2I(1280, 720);
        var g = new Game();
        try
        {
            AddChild(g); await Frames(25);
            CheckEvents();
            await CheckGame(g);
        }
        catch (Exception e) { GD.PrintErr(e); failures++; }
        GD.Print(failures == 0 ? "GAME ALL PASS" : $"GAME {failures} FAILED");
        g.GetNode<HeliAudio>("Audio").StopAll(); g.SetProcess(false);
        await Frames(2); OS.DelayMsec(75);
        GetTree().Quit(failures);
    }

    void CheckEvents()
    {
        byte[] Events(params (long us, ushort type, ushort code, int value)[] events)
        {
            byte[] data = new byte[24 * events.Length]; int i = 0;
            foreach (var (us, type, code, value) in events)
            {
                BitConverter.GetBytes(us).CopyTo(data, i + 8);
                BitConverter.GetBytes(type).CopyTo(data, i + 16);
                BitConverter.GetBytes(code).CopyTo(data, i + 18);
                BitConverter.GetBytes(value).CopyTo(data, i + 20); i += 24;
            }
            return data;
        }
        var j = EvdevJoy.Fake();
        j.FeedForTest(Events((1000, 3, 7, 2047), (5000, 1, 0x130, 1), (5000, 1, 0x130, 0), (28000, 3, 7, 0)), 4000);
        Check("no retrospective reversal", j.Axis(7) == 1 && !j.Button(0));
        j.Advance(5000); Check("short switch press survives", j.Button(0));
        j.Advance(6000); Check("release follows", !j.Button(0));
        j.Advance(28000); Check("reversal reaches its step", j.Axis(7) == -1);
        j.FeedForTest(Events((30000, 0, 3, 0), (30000, 3, 7, 2047)));
        Check("overrun invalidates input", j.ConsumeOverrun() && !j.Reported(7));
        j.FeedForTest(Events((31000, 3, 7, 2047), (31000, 0, 0, 0), (32000, 3, 7, 2047)));
        Check("discard stale data across reads", j.Recovering && j.Axis(7) == -1);

        var stick = new Stick { Cut = true };
        var wizard = new Calibrator(stick) { Index = Array.FindIndex(Calibrator.Steps, s => s.Kind == Calibrator.Kind.HoldOff) };
        stick.Cut = false; wizard.Update(.1f); wizard.Next(); stick.Cut = true; wizard.Update(.1f);
        Check("button first turned off learns cut on", wizard.CanFinish && wizard.Result.Map[Fn.Hold].Button == 0);
        stick.Cut = false; Check("button off blocks finish", !wizard.CanFinish);
    }

    async Task CheckGame(Game g)
    {
        var ui = g.GetNode<Ui>("Ui");
        Button Button(string text) => ui.FindChildren("*", "Button", true, false).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == text);
        Check("own mixes by default", !g.Edge.Enabled);
        Button("Transmitter model").GrabFocus(); await Frames(3);
        Button("Open the transmitter").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        g.Edge.Hardware.Ail = .75; g.Edge.Hardware.SB = g.Edge.Hardware.SF = g.Edge.Hardware.SH = 1;
        g.EdgeChanged(); await Frames(40);
        Check("own mixes leave preview live", ui.TransmitterOpen && g.Edge.Channels[0] > .4 && g.Radio.Now.Aileron == 0);
        Check("edit keeps switches", g.Edge.Hardware is { SF: 1, SB: 1, SH: 1 });
        Button("Mix inside the sim").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        Check("drawn SF cannot bypass hold", g.Edge.Enabled && g.Radio.Now.ThrottleHold && g.Radio.Now.Throttle == 0);
        Button("Close").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3);
        void Tap(Key key)
        {
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        }
        g.Fly(); await Frames(3); Tap(Key.H); await Frames(5);
        Check("keyboard releases hold through mixer", !g.Radio.Now.ThrottleHold && g.Sim.HeadRpm > 0);
        Tap(Key.R); await Frames(3);
        Check("keyboard reset reengages hold", g.Radio.Now.ThrottleHold && g.Sim.HeadRpm == 0);
        g.OpenMenu(); await Frames(3);
        var j = new Stick();
        var profile = new RadioProfile();
        foreach (var f in new[] { Fn.Aileron, Fn.Elevator, Fn.Rudder, Fn.Collective }) profile.Map[f] = new Binding { Axis = (int)f };
        profile.Map[Fn.Hold] = new Binding { Button = 0 };
        g.Settings.Radios[j.ProfileKey] = profile; g.Radio.Joy = j; g.Fly(); await Frames(4);
        Check("starts held with real switch in run", g.Radio.Now.ThrottleHold);
        j.Cut = true; await Frames(2); j.Cut = false; await Frames(10);
        Check("deliberate release", !g.Radio.Now.ThrottleHold && g.Sim.HeadRpm > 0);
        g.SelectHeli("trex450"); await Frames(4);
        Check("heli change inhibits throttle", g.Radio.Now.ThrottleHold && g.Sim.HeadRpm == 0);
        j.Cut = true; await Frames(2); j.Cut = false; await Frames(4);
        double before = g.Sim.Time; j.Dead = true; await Frames(2);
        Check("loss pauses before the next step", g.Radio.Joy == null && g.Radio.Hold && g.State == GameState.Menu && g.Sim.Time == before);
        g.Radio.Joy = new Stick(); g.Fly(); await Frames(3);
        Check("same-name replacement must rearm", g.Radio.Now.ThrottleHold);
        g.Notification((int)NotificationApplicationFocusOut); await Frames(2);
        Check("focus loss pauses", g.State == GameState.Menu);
        g.Fly(); before = g.Sim.Time; g._Process(.5);
        Check("long stall pauses without integrating", g.State == GameState.Menu && g.Sim.Time == before);
        // time of day, changed while the game runs. With a real display, OUT=folder saves a picture of each.
        var field = g.GetChildren().OfType<FlyingField>().Single(); string? pics = System.Environment.GetEnvironmentVariable("OUT");
        string first = g.Settings.Sky; int nodes = 0; bool grew = false, right = true;
        foreach (string id in HeliSim.Field.SkyInfo.All.Select(k => k.Id).Concat(HeliSim.Field.SkyInfo.All.Select(k => k.Id)).Append(first))
        {
            g.Settings.Sky = id; g.ApplySettings(); await Frames(6); int now = GetTree().GetNodeCount(); right &= field.Night == (id == "night") && Settings.Load().Sky == id;
            if (id == "midday") { if (nodes == 0) nodes = now; else grew |= now > nodes; }
            if (!string.IsNullOrEmpty(pics)) { await Frames(30); GetViewport().GetTexture().GetImage().SavePng($"{pics}/sky_{id}.png"); }
        }
        Check("time of day changes live", right); Check("changing it leaves nothing behind", !grew && nodes > 0);
        bool level = g.Settings.SelfLevel; g.Radio.HandleKey(Key.L);
        Check("unbound toggle persists immediately", Settings.Load().SelfLevel != level);
    }
}
