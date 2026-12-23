using System; using Godot;
namespace HeliSim;

public enum View { Pilot, Chase, Close, Fpv }
/// <summary>The pilot's eyes: stands still, follows the model and zooms gently as it gets small.</summary>
public partial class PilotCamera : Camera3D
{
    public View Mode; public Vector3 Stand; public bool AutoZoom = true; Vector3 aim, chase; float fov = 55; bool fresh = true; float orbit;
    public void Snap() => fresh = true;
    /// <summary>For making films (--film=orbit or --film=ground): circle the model, or follow it from a low spot in the field.</summary>
    public string Film = ""; float filmT;
    void Shoot(Node3D heli, float size, float dt)
    {
        var p = heli.GlobalPosition; filmT += dt; aim = fresh ? p : aim.Lerp(p, 1 - MathF.Exp(-dt * 35)); fresh = false; Near = 0.02f;
        if (Film == "ground") { GlobalPosition = new Vector3(2, 5.2f, 3); LookAt(aim, Vector3.Up); Fov = Math.Clamp(Mathf.RadToDeg(2 * MathF.Atan(size * 1.15f / GlobalPosition.DistanceTo(aim))), 9, 60); return; }
        float a = 2.2f + filmT * 0.32f; GlobalPosition = aim + new Vector3(MathF.Sin(a), 0.10f + 0.10f * MathF.Sin(filmT * 0.4f), MathF.Cos(a)) * size * 1.6f; LookAt(aim + Vector3.Up * size * 0.06f, Vector3.Up); Fov = 40;
    }
    /// <summary>Bolted to the drone. The lens sets the angle of view.</summary>
    public void Ride(Node3D eye) { GlobalTransform = eye.GlobalTransform.Orthonormalized(); Near = 0.012f; Far = 4000; fresh = true; }
    public void Follow(Node3D heli, float size, float dt, Func<float, float, float> ground, bool menu)
    {
        var p = heli.GlobalPosition + Vector3.Up * size * 0.14f; float k = fresh ? 1 : 1 - MathF.Exp(-dt * 14); Near = 0.05f; Far = 4000;
        if (Film.Trim() != "") { Shoot(heli, size, dt); return; }
        if (menu)
        {
            orbit += dt * 0.12f; var o = p + new Vector3(MathF.Sin(orbit + 2.5f), 0.20f, MathF.Cos(orbit + 2.5f)) * size * 1.75f; o.Y = Math.Max(o.Y, ground(o.X, o.Z) + 0.25f);
            GlobalPosition = o; var side = (p - o).Normalized().Cross(Vector3.Up) * size * 0.62f; LookAt(p - side, Vector3.Up); Fov = 42; fresh = true; return;
        }
        if (Mode == View.Pilot)
        {
            GlobalPosition = Stand; aim = fresh ? p : aim.Lerp(p, k); float dist = Math.Max(1, Stand.DistanceTo(p));
            float want = AutoZoom ? Mathf.RadToDeg(2 * MathF.Atan(size * 2.0f / MathF.Pow(dist, 0.86f))) : 55; want = Math.Clamp(want, 12, 36);
            fov = fresh ? want : Mathf.Lerp(fov, want, 1 - MathF.Exp(-dt * 2.5f)); Fov = fov; var look = aim; float low = Mathf.DegToRad(fov) * 0.14f * dist; look.Y -= low * 0.6f; // keep some ground in view
            LookAt(look, Vector3.Up);
        }
        else
        {
            float d = Mode == View.Chase ? size * 2.5f : size * 1.7f; var back = heli.GlobalBasis.Z; back.Y = 0; if (back.LengthSquared() < 0.05f) back = chase; back = back.Normalized();
            chase = fresh ? back : chase.Lerp(back, 1 - MathF.Exp(-dt * 3)).Normalized(); var o = p + chase * d + Vector3.Up * d * 0.17f; o.Y = Math.Max(o.Y, ground(o.X, o.Z) + 0.3f); GlobalPosition = o; LookAt(p + Vector3.Up * d * 0.10f, Vector3.Up); Fov = 50;
        }
        fresh = false;
    }
}
