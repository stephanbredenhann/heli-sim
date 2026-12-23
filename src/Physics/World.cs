namespace HeliSim.Physics;

/// <summary>What the flight model needs to know about the world. World axes are Godot's:
/// +X right, +Y up, -Z forward. No Godot types here, so physics can be tested headless.</summary>
public interface IWorld
{
    /// <summary>Terrain height in metres at a world position. Called up to 20k times a second: keep it cheap.</summary>
    double Height(double x, double z);
    /// <summary>Solid upright obstacles (tree trunks, posts, buildings as circles).</summary>
    Obstacle[] Obstacles { get; }
}

public readonly record struct Obstacle(double X, double Z, double Radius, double Top);

public sealed class FlatWorld : IWorld
{
    public double Height(double x, double z) => 0;
    public Obstacle[] Obstacles { get; } = System.Array.Empty<Obstacle>();
}
