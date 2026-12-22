namespace Addons.Tactopus.TacticalSystem;

using Godot;

using System;

/// <summary>Describes an agent's request for a tactical position.</summary>
public sealed class TacticalPositionQuery
{
    /// <summary>The agent requesting a position.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Node Agent;

    /// <summary>The project-defined tactical role requested by the agent.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly StringName Role;

    /// <summary>The target used for distance and visibility evaluation.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Node Target;

    /// <summary>Whether the target is currently visible to the agent. Used as the visibility fallback when no point-specific test is supplied.</summary>
    public bool TargetVisible { get; set; }

    /// <summary>Whether candidates must satisfy the query's line-of-sight requirement.</summary>
    public bool RequireLineOfSight { get; set; }

    /// <summary>Optional candidate-to-target visibility test. Arguments are the candidate world position and target world position.</summary>
    public Func<Vector3, Vector3, bool>? LineOfSightTest { get; set; }

    /// <summary>Minimum candidate-to-target distance. Zero disables the lower bound.</summary>
    public float MinimumTargetDistance { get; set; }

    /// <summary>Maximum candidate-to-target distance. Zero disables the upper bound.</summary>
    public float MaximumTargetDistance { get; set; }

    /// <summary>Minimum candidate-to-agent distance. Zero disables the lower bound.</summary>
    public float MinimumAgentDistance { get; set; }

    /// <summary>Maximum candidate-to-agent distance. Zero disables the upper bound.</summary>
    public float MaximumAgentDistance { get; set; }

    /// <summary>Preferred candidate-to-target distance. Zero favors closer points.</summary>
    public float PreferredDistanceToTarget { get; set; }

    /// <summary>Creates a tactical position query.</summary>
    public TacticalPositionQuery(Node agent, StringName role, Node target)
    {
        Agent = agent ?? throw new ArgumentNullException(nameof(agent));
        Role = role;
        Target = target ?? throw new ArgumentNullException(nameof(target));
    }

    internal bool HasValidDistanceConstraints()
    {
        return _isValidDistance(MinimumTargetDistance, MaximumTargetDistance) &&
            _isValidDistance(MinimumAgentDistance, MaximumAgentDistance) &&
            float.IsFinite(PreferredDistanceToTarget) && PreferredDistanceToTarget >= 0f;
    }

    private static bool _isValidDistance(float minimum, float maximum)
    {
        return float.IsFinite(minimum) && minimum >= 0f &&
            float.IsFinite(maximum) && maximum >= 0f &&
            (maximum == 0f || maximum >= minimum);
    }
}
