namespace HeliSim.Edge;

/// <summary>Physical controls of the simulated transmitter, already calibrated. Sticks -1..1 (right/forward/up positive),
/// switches -1 up/away, 0 middle, 1 down/toward.</summary>
public struct RadioHardware
{
    public double Rud, Ele, Thr, Ail, S1, S2;
    public int SA, SB, SC, SD, SE, SF, SG, SH;
}

/// <summary>Which receiver channel (1-based) feeds which flight controller function. Values are what the FC sees.</summary>
public sealed class RxMap { public int Ail { get; set; } = 1; public int Ele { get; set; } = 2; public int Thr { get; set; } = 3; public int Rud { get; set; } = 4; public int Gain { get; set; } = 5; public int Col { get; set; } = 6; public int Bank { get; set; } = 7; public int Rescue { get; set; } = 8; }
