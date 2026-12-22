namespace Addons.Tactopus.TacticalSystem;

using Godot;

using System;
using System.Collections.Generic;

/// <summary>Stores marker resources and evaluates tactical and spawn position requests for a region.</summary>
[Tool, GlobalClass, Icon("uid://bi6s5uip8v1mw")]
public partial class TacticalAreaResource : Resource
{

    private Godot.Collections.Array<MarkerPointResource> _markerPoints = new();
    private float _agentProximityWeight = 1f;
    private float _targetDistanceWeight = 1f;
    private float _availableCapacityWeight = 1f;
    private float _tacticalSuitabilityWeight = 1f;

    /// <summary>All tactical and spawn marker resources belonging to this area.</summary>
    [Export]
    public Godot.Collections.Array<MarkerPointResource> MarkerPoints
    {
        get => _markerPoints;
        set
        {
            _markerPoints = value ?? new Godot.Collections.Array<MarkerPointResource>();
            EmitChanged();
        }
    }

    /// <summary>Weight applied to candidate proximity to the requesting agent.</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public float AgentProximityWeight
    {
        get => _agentProximityWeight;
        set => _setValue(ref _agentProximityWeight, value);
    }

    /// <summary>Weight applied to candidate distance from the target.</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public float TargetDistanceWeight
    {
        get => _targetDistanceWeight;
        set => _setValue(ref _targetDistanceWeight, value);
    }

    /// <summary>Weight applied to the candidate's remaining capacity ratio.</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public float AvailableCapacityWeight
    {
        get => _availableCapacityWeight;
        set => _setValue(ref _availableCapacityWeight, value);
    }

    /// <summary>Weight applied to the candidate's configured tactical suitability.</summary>
    [Export(PropertyHint.Range, "0,10,0.1")]
    public float TacticalSuitabilityWeight
    {
        get => _tacticalSuitabilityWeight;
        set => _setValue(ref _tacticalSuitabilityWeight, value);
    }

    /// <summary>Adds a marker point to this area and emits a resource change notification.</summary>
    /// <param name="point">The marker resource to add.</param>
    public void AddPoint(MarkerPointResource point)
    {
        ArgumentNullException.ThrowIfNull(point);
        MarkerPoints.Add(point);
        EmitChanged();
    }

    /// <summary>Removes a marker point from this area and emits a resource change notification.</summary>
    /// <param name="point">The marker resource to remove.</param>
    /// <returns><see langword="true"/> when the point was found and removed.</returns>
    public bool RemovePoint(MarkerPointResource point)
    {
        ArgumentNullException.ThrowIfNull(point);
        bool removed = MarkerPoints.Remove(point);
        if (removed)
            EmitChanged();
        return removed;
    }

    /// <summary>
    /// Evaluates all tactical points and returns the highest-scoring point that satisfies the query.
    /// Occupancy is supplied by the owning region so the resource remains free of runtime agent state.
    /// </summary>
    /// <param name="query">The agent's tactical request.</param>
    /// <param name="occupancies">Current occupancy counts keyed by Godot resource instance ID.</param>
    /// <param name="toWorldPosition">Converts a region-local point position to world coordinates.</param>
    /// <param name="getNodeWorldPosition">Gets a supported agent or target node's world position.</param>
    /// <returns>The most suitable available point, or <see langword="null"/> when no candidate passes filtering.</returns>
    public TacticalPointResource? FindBestTacticalPoint(
        TacticalPositionQuery query,
        IReadOnlyDictionary<ulong, int> occupancies,
        Func<Vector3, Vector3> toWorldPosition,
        Func<Node, Vector3> getNodeWorldPosition)
        => FindBestTacticalPoint(query, occupancies, toWorldPosition, getNodeWorldPosition, null, 0f);

    /// <summary>Scores a replacement with the owner's slot available and a margin favoring its current point.</summary>
    internal TacticalPointResource? FindBestTacticalPoint(
        TacticalPositionQuery query,
        IReadOnlyDictionary<ulong, int> occupancies,
        Func<Vector3, Vector3> toWorldPosition,
        Func<Node, Vector3> getNodeWorldPosition,
        TacticalPointResource? current,
        float minimumImprovement)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(occupancies);
        ArgumentNullException.ThrowIfNull(toWorldPosition);
        ArgumentNullException.ThrowIfNull(getNodeWorldPosition);

        if (!query.HasValidDistanceConstraints())
            return null;

        Vector3 agentPosition = getNodeWorldPosition(query.Agent);
        Vector3 targetPosition = getNodeWorldPosition(query.Target);

        TacticalPointResource? bestPoint = null;
        float bestScore = float.NegativeInfinity;

        // Validate the held slot first so a committed agent can skip every other visibility and path test.
        if (current != null && scorePoint(current) is float currentScore)
        {
            if (float.IsPositiveInfinity(minimumImprovement))
                return current;

            bestPoint = current;
            bestScore = currentScore + minimumImprovement;
        }

        foreach (MarkerPointResource? marker in MarkerPoints)
        {
            if (marker is TacticalPointResource point && point != current &&
                scorePoint(point) is float score && score > bestScore)
            {
                bestScore = score;
                bestPoint = point;
            }
        }

        return bestPoint;

        float? scorePoint(TacticalPointResource point)
        {
            if (!GodotObject.IsInstanceValid(point) || !point.Enabled ||
                !point.SupportsRole(query.Role) || point.MaxAgentCapacity <= 0)
                return null;

            int usedCapacity = occupancies.TryGetValue(point.GetInstanceId(), out int occupied)
                ? occupied
                : 0;
            if (point == current)
                usedCapacity--;
            if (usedCapacity >= point.MaxAgentCapacity)
                return null;

            Vector3 candidatePosition = toWorldPosition(point.Position);
            float distanceToAgent = candidatePosition.DistanceTo(agentPosition);
            float distanceToTarget = candidatePosition.DistanceTo(targetPosition);

            if (!_passesDistanceConstraints(point, query, distanceToAgent, distanceToTarget))
                return null;

            if (point.RequireLineOfSight || query.RequireLineOfSight)
            {
                bool targetVisible = query.TargetVisible;
                if (query.LineOfSightTest != null)
                {
                    try
                    {
                        targetVisible = query.LineOfSightTest(candidatePosition, targetPosition);
                    }
                    catch (Exception exception)
                    {
                        GD.PushError($"Tactical line-of-sight test failed: {exception}");
                        return null;
                    }
                }

                if (!targetVisible)
                    return null;
            }

            float proximityScore = 1f / (1f + distanceToAgent);
            float targetDistanceScore = query.PreferredDistanceToTarget > 0f
                ? 1f / (1f + MathF.Abs(distanceToTarget - query.PreferredDistanceToTarget))
                : 1f / (1f + distanceToTarget);
            float capacityScore = (point.MaxAgentCapacity - usedCapacity) / (float)point.MaxAgentCapacity;
            float suitabilityScore = MathF.Max(0f, point.Suitability);

            return
                proximityScore * _safeWeight(AgentProximityWeight) +
                targetDistanceScore * _safeWeight(TargetDistanceWeight) +
                capacityScore * _safeWeight(AvailableCapacityWeight) +
                suitabilityScore * _safeWeight(TacticalSuitabilityWeight);
        }
    }

    /// <summary>Finds the first enabled spawn point matching the requested ID and role.</summary>
    public SpawnPointResource? FindSpawnPoint(SpawnPositionQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        foreach (MarkerPointResource? marker in MarkerPoints)
        {
            if (marker is SpawnPointResource point && GodotObject.IsInstanceValid(point) &&
                point.Enabled && point.SpawnPointId == query.SpawnPointId && point.SupportsRole(query.Role))
                return point;
        }

        return null;
    }

    private static bool _passesDistanceConstraints(
        TacticalPointResource point,
        TacticalPositionQuery query,
        float distanceToAgent,
        float distanceToTarget)
    {
        float minimumTargetDistance = MathF.Max(point.MinimumTargetDistance, query.MinimumTargetDistance);
        float maximumTargetDistance = _smallestPositive(point.MaximumTargetDistance, query.MaximumTargetDistance);
        float minimumAgentDistance = MathF.Max(point.MinimumAgentDistance, query.MinimumAgentDistance);
        float maximumAgentDistance = _smallestPositive(point.MaximumAgentDistance, query.MaximumAgentDistance);

        return distanceToTarget >= minimumTargetDistance &&
            (maximumTargetDistance == 0f || distanceToTarget <= maximumTargetDistance) &&
            distanceToAgent >= minimumAgentDistance &&
            (maximumAgentDistance == 0f || distanceToAgent <= maximumAgentDistance);
    }

    private static float _smallestPositive(float first, float second)
    {
        if (first <= 0f)
            return second;
        if (second <= 0f)
            return first;
        return MathF.Min(first, second);
    }

    private static float _safeWeight(float weight) => float.IsFinite(weight) ? MathF.Max(0f, weight) : 0f;

    private void _setValue<T>(ref T field, T value) where T : IEquatable<T>
    {
        if (field.Equals(value))
            return;

        field = value;
        EmitChanged();
    }
}
