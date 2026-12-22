namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Result of a spawn point lookup.</summary>
public sealed class SpawnPositionResult
{
    /// <summary>The matching spawn point, or <see langword="null"/> when no match was found.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly SpawnPointResource? Point;

    /// <summary>Selected world position. In 2D regions, X and Y contain the world coordinates and Z is zero.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Vector3 Position;

    /// <summary>Whether a matching spawn point was found.</summary>
    public bool Success => Point != null;

    internal SpawnPositionResult(SpawnPointResource? point, Vector3 position)
    {
        Point = point;
        Position = position;
    }
}
