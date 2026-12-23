using System; using System.IO; using System.Runtime.InteropServices; using System.Text;
namespace HeliSim;

/// <summary>Linux only: reads an EdgeTX/OpenTX radio straight from its evdev node.
/// Needed because the radio calls itself a HID "Game Pad", so SDL invents a gamepad mapping for it that drops CH7 and
/// CH8, squeezes CH3 and CH6 into 0..1 triggers, and hides every axis until it moves. Here axis n is CH(n+1), button n
/// is CH(n+9), and positions are right from the first read.</summary>
public sealed class EvdevJoy : TimedJoy
{
    const int EvKey = 1, EvAbs = 3, SynDropped = 3, KeyMax = 0x2ff, AbsHat0X = 0x10;
    [DllImport("libc", EntryPoint = "open", SetLastError = true)] static extern int COpen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
    [DllImport("libc", EntryPoint = "close")] static extern int CClose(int fd);
    [DllImport("libc", EntryPoint = "read", SetLastError = true)] static extern nint CRead(int fd, byte[] buf, nint n);
    [DllImport("libc", EntryPoint = "ioctl", SetLastError = true)] static extern int CIoctl(int fd, nuint req, byte[] buf);
    public static uint Ior(int nr, int size) => 2u << 30 | (uint)size << 16 | (uint)'E' << 8 | (uint)nr;
    public static uint Iow(int nr, int size) => 1u << 30 | (uint)size << 16 | (uint)'E' << 8 | (uint)nr;

    int fd = -1; readonly string name; readonly byte[] buf = new byte[24 * 64], info = new byte[24], keyState = new byte[KeyMax / 8 + 1];
    readonly int[] absCode = new int[Axes], absMin = new int[Axes], absMax = new int[Axes], keyCode = new int[Buttons]; int nAbs, nKeys;
    bool dropping, resync, overrun;
    public bool ConsumeOverrun() { bool result = overrun; overrun = false; return result; }
    public override string Name => name;
    string key = "";
    public override string ProfileKey => key;
    public bool Recovering => dropping || resync;
    public override bool Reported(int i) => !Recovering && i >= 0 && i < nAbs;
    public override bool Alive => fd >= 0;

    EvdevJoy(int fd, string name) { this.fd = fd; this.name = name; }

    static string Sys(string ev, string f) { try { return File.ReadAllText($"/sys/class/input/{ev}/device/{f}").Trim(); } catch { return ""; } }

    /// <summary>First connected radio, or null. <paramref name="blocked"/> names one that is plugged in but not readable (udev permissions).</summary>
    public static EvdevJoy? Find(out string? blocked)
    {
        blocked = null; if (!OperatingSystem.IsLinux()) return null;
        string[] nodes; try { nodes = Directory.GetDirectories("/sys/class/input", "event*"); } catch { return null; }
        foreach (var dir in nodes)
        {
            string ev = Path.GetFileName(dir); bool edge = Sys(ev, "id/vendor") == "1209" && Sys(ev, "id/product") == "4f54"; string n = Sys(ev, "name");
            if (!edge && !(n.EndsWith("Joystick") && GodotJoy.LooksLikeRadio(n))) continue;
            int fd = COpen($"/dev/input/{ev}", 0x800 | 0x80000); // O_RDONLY | O_NONBLOCK | O_CLOEXEC
            if (fd < 0) { if (Marshal.GetLastPInvokeError() == 13) blocked = n; continue; }
            var j = new EvdevJoy(fd, n); if (j.Setup())
            {
                string id = Sys(ev, "uniq"); if (id == "") id = Sys(ev, "phys");
                j.key = $"evdev:{Sys(ev, "id/vendor")}:{Sys(ev, "id/product")}:{n}:{id}:{string.Join(',', j.absCode[..j.nAbs])}:{string.Join(',', j.keyCode[..j.nKeys])}";
                blocked = null; return j;
            } j.Close();
        }
        return null;
    }

    bool Setup()
    {
        var bits = new byte[KeyMax / 8 + 1];
        if (CIoctl(fd, Ior(0x20 + EvAbs, 8), bits) < 0) return false;
        for (int c = 0; c < AbsHat0X && nAbs < Axes; c++)
        {
            if ((bits[c >> 3] >> (c & 7) & 1) == 0 || CIoctl(fd, Ior(0x40 + c, 24), info) < 0) continue;
            int lo = BitConverter.ToInt32(info, 4), hi = BitConverter.ToInt32(info, 8); if (hi <= lo) continue;
            absCode[nAbs] = c; absMin[nAbs] = lo; absMax[nAbs] = hi; nAbs++;
            // the kernel smooths away changes under 1/256 of the travel on "game pads"; a radio has no such noise
            Array.Clear(info, 12, 8); CIoctl(fd, Iow(0xc0 + c, 24), info);
        }
        Array.Clear(bits); if (CIoctl(fd, Ior(0x20 + EvKey, bits.Length), bits) >= 0)
            for (int c = 0x100; c <= KeyMax && nKeys < Buttons; c++) if ((bits[c >> 3] >> (c & 7) & 1) != 0) keyCode[nKeys++] = c;
        return nAbs >= 4 && ReadState();
    }
    bool ReadState()
    {
        for (int i = 0; i < nAbs; i++)
        {
            if (CIoctl(fd, Ior(0x40 + absCode[i], 24), info) < 0) return false;
            axis[i] = Scale(i, BitConverter.ToInt32(info, 0));
        }
        if (nKeys > 0 && CIoctl(fd, Ior(0x18, keyState.Length), keyState) < 0) return false;
        for (int i = 0; i < nKeys; i++) button[i] = (keyState[keyCode[i] >> 3] >> (keyCode[i] & 7) & 1) != 0;
        return true;
    }
    float Scale(int i, int v) => Math.Clamp(2f * (v - absMin[i]) / (absMax[i] - absMin[i]) - 1, -1, 1);

    public override void Pump()
    {
        while (fd >= 0)
        {
            nint n = CRead(fd, buf, buf.Length);
            if (n < 0) { int e = Marshal.GetLastPInvokeError(); if (e == 4) continue; if (e != 11) { Close(); return; } break; } // EINTR, EAGAIN, else unplugged
            if (n == 0) { Close(); return; }
            Feed(buf, (int)n);
        }
        // Take one snapshot after draining the stale queue, never halfway through a read.
        if (resync && !dropping)
        {
            if (!ReadState()) Close();
            resync = false;
        }
    }
    /// <summary>struct input_event on 64-bit: 16 bytes of time, u16 type, u16 code, s32 value.</summary>
    void Feed(byte[] b, int n)
    {
        for (int o = 0; o + 24 <= n; o += 24)
        {
            int type = BitConverter.ToUInt16(b, o + 16), code = BitConverter.ToUInt16(b, o + 18), v = BitConverter.ToInt32(b, o + 20);
            if (type == 0 && code == SynDropped) { ClearPending(); dropping = overrun = true; }
            if (dropping && type == 0 && code == 0) { dropping = false; resync = true; }
            if (Recovering) continue;
            long us = BitConverter.ToInt64(b, o) * 1_000_000 + BitConverter.ToInt64(b, o + 8);
            if (type == EvAbs) { for (int i = 0; i < nAbs; i++) if (absCode[i] == code) { Enqueue(us, i, Scale(i, v)); break; } }
            else if (type == EvKey) { for (int i = 0; i < nKeys; i++) if (keyCode[i] == code) { Enqueue(us, Axes + i, v != 0 ? 1 : 0); break; } }

        }
    }
    public override void Close() { if (fd >= 0) CClose(fd); fd = -1; ClearPending(); Array.Clear(axis); Array.Clear(button); }

    /// <summary>Test hook: a device with EdgeTX Classic's layout fed from bytes, no hardware.</summary>
    internal static EvdevJoy Fake()
    {
        var j = new EvdevJoy(-1, "OpenTX RadioMaster Test Joystick") { nAbs = 8, nKeys = 24 };
        for (int i = 0; i < 8; i++) { j.absCode[i] = i; j.absMax[i] = 2047; } for (int i = 0; i < 24; i++) j.keyCode[i] = i < 16 ? 0x130 + i : 0x2c0 + i - 16; return j;
    }
    internal void FeedForTest(byte[] b, long untilUs = long.MaxValue) { Feed(b, b.Length); Advance(untilUs); }
}
