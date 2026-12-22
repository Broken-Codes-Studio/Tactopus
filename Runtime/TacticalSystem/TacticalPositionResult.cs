namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Result of a tactical position query. A successful result also represents a reserved position.</summary>
public sealed class TacticalPositionResult
{
    /// <summary>The selected point, or <see langword="null"/> when no suitable point was available.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly TacticalPointResource? Point;

    /// <summary>Selected world position. In 2D regions, X and Y contain the world coordinates and Z is zero.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Vector3 Position;

    /// <summary>Whether a point was successfully selected and claimed.</summary>
    public bool Success => Point != null;

    internal TacticalPositionResult(TacticalPointResource? point, Vector3 position)
    {
        Point = point;
        Position = position;
    }
}
