namespace Addons.Tactopus.TacticalSystem;

using Godot;

using System;

/// <summary>Resource describing a tactical position and the conditions under which agents may claim it.</summary>
[Tool, GlobalClass, Icon("uid://cn4vtriabo2sg")]
public partial class TacticalPointResource : MarkerPointResource
{
    private int _maxAgentCapacity = 1;
    private bool _requireLineOfSight;
    private float _minimumTargetDistance;
    private float _maximumTargetDistance;
    private float _minimumAgentDistance;
    private float _maximumAgentDistance;
    private float _suitability = 1f;

    /// <summary>Maximum number of agents that may occupy this point simultaneously. Zero disables the point.</summary>
    [Export(PropertyHint.Range, "0,65535,1")]
    public int MaxAgentCapacity
    {
        get => _maxAgentCapacity;
        set => _setValue(ref _maxAgentCapacity, value);
    }

    /// <summary>Whether candidates must satisfy the query's line-of-sight condition.</summary>
    [Export]
    public bool RequireLineOfSight
    {
        get => _requireLineOfSight;
        set => _setValue(ref _requireLineOfSight, value);
    }

    /// <summary>Minimum distance from this point to the target. Zero disables the lower bound.</summary>
    [Export(PropertyHint.Range, "0,1000,0.1,or_greater")]
    public float MinimumTargetDistance
    {
        get => _minimumTargetDistance;
        set => _setValue(ref _minimumTargetDistance, value);
    }

    /// <summary>Maximum distance from this point to the target. Zero disables the upper bound.</summary>
    [Export(PropertyHint.Range, "0,1000,0.1,or_greater")]
    public float MaximumTargetDistance
    {
        get => _maximumTargetDistance;
        set => _setValue(ref _maximumTargetDistance, value);
    }

    /// <summary>Minimum distance from this point to the requesting agent. Zero disables the lower bound.</summary>
    [Export(PropertyHint.Range, "0,1000,0.1,or_greater")]
    public float MinimumAgentDistance
    {
        get => _minimumAgentDistance;
        set => _setValue(ref _minimumAgentDistance, value);
    }

    /// <summary>Maximum distance from this point to the requesting agent. Zero disables the upper bound.</summary>
    [Export(PropertyHint.Range, "0,1000,0.1,or_greater")]
    public float MaximumAgentDistance
    {
        get => _maximumAgentDistance;
        set => _setValue(ref _maximumAgentDistance, value);
    }

    /// <summary>Relative tactical suitability used by the area's scoring function. Higher values are preferred.</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public float Suitability
    {
        get => _suitability;
        set => _setValue(ref _suitability, value);
    }

    private void _setValue<T>(ref T field, T value) where T : IEquatable<T>
    {
        if (field.Equals(value))
            return;

        field = value;
        EmitChanged();
    }
}
