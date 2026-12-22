namespace Addons.Tactopus.TacticalSystem;

using Godot;

using System;
using System.Collections.Generic;

/// <summary>Shared runtime controller used by the 2D and 3D region nodes.</summary>
internal sealed class TacticalRegionBase
{
    private readonly Func<Vector3, Vector3> _toWorldPosition;
    private readonly Func<Node, Vector3> _getNodeWorldPosition;
    private readonly Func<Node?, bool> _isValidSpatialNode;
    private readonly Queue<Action> _queuedQueries = new();
    private readonly List<Action> _resultsForNextFrame = new();
    private readonly Dictionary<ulong, int> _pointOccupancies = new();
    private readonly Dictionary<ulong, Dictionary<ulong, TacticalPointResource>> _agentClaims = new();
    private readonly Dictionary<ulong, (Node Agent, Action Callback)> _agentExitCallbacks = new();
    private readonly List<MarkerPointResource> _subscribedPointResources = new();
    /// <summary>Changes whenever a reserved slot becomes available.</summary>
    internal ulong ReleaseVersion { get; private set; }

    private bool _batchScheduled;
    private int _batchGeneration;

    /// <summary>The resource containing this region's tactical and spawn points.</summary>
    public TacticalAreaResource? Area { get; private set; }

    public TacticalRegionBase(
        Func<Vector3, Vector3> toWorldPosition,
        Func<Node, Vector3> getNodeWorldPosition,
        Func<Node?, bool> isValidSpatialNode)
    {
        _toWorldPosition = toWorldPosition;
        _getNodeWorldPosition = getNodeWorldPosition;
        _isValidSpatialNode = isValidSpatialNode;
    }

    /// <summary>Assigns the region's data resource and reconciles existing claims against it.</summary>
    public void SetArea(TacticalAreaResource? area)
    {
        if (ReferenceEquals(Area, area))
            return;

        _unbindArea();
        Area = area;
        _bindArea();
        _pruneInvalidClaims();
    }

    /// <summary>Queues a tactical position request. Its callback is invoked on the following process frame.</summary>
    public void ClaimPosition(TacticalPositionQuery query, Action<TacticalPositionResult> callback)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(callback);

        _queuedQueries.Enqueue(() =>
        {
            TryClaimPosition(query, out TacticalPositionResult result);
            _resultsForNextFrame.Add(() => callback(result));
        });

        _scheduleBatch();
    }

    /// <summary>Immediately evaluates and claims the best position that satisfies a query.</summary>
    /// <param name="query">The agent, role, target and selection constraints.</param>
    /// <param name="result">The assigned position, or an unsuccessful result if no point qualifies.</param>
    /// <param name="minimumImprovement">The score margin required to change a valid claim, or null to reuse it without reevaluation.</param>
    /// <returns>Whether the query produced an assignment.</returns>
    public bool TryClaimPosition(TacticalPositionQuery query, out TacticalPositionResult result, float? minimumImprovement = null)
    {
        result = new TacticalPositionResult(null, Vector3.Zero);
        if (query == null || Area == null || !GodotObject.IsInstanceValid(Area) ||
            !_isValidSpatialNode(query.Agent) || !_isValidSpatialNode(query.Target) ||
            !query.HasValidDistanceConstraints())
            return false;

        _pruneInvalidClaims();

        ulong agentId = query.Agent.GetInstanceId();
        TacticalPointResource? current = null;
        if (_agentClaims.TryGetValue(agentId, out Dictionary<ulong, TacticalPointResource>? existingClaims))
        {
            // One assignment per role per agent makes repeated requests idempotent.
            foreach (TacticalPointResource existingPoint in existingClaims.Values)
            {
                if (!existingPoint.SupportsRole(query.Role))
                    continue;

                current = existingPoint;
                break;
            }
        }

        TacticalPointResource? point = current != null && !minimumImprovement.HasValue
            ? current
            : Area.FindBestTacticalPoint(query, _pointOccupancies, _toWorldPosition, _getNodeWorldPosition,
                current, minimumImprovement.GetValueOrDefault());

        // Rank first, with the old slot still reserved. Only a real transfer changes occupancy.
        if (current != null)
        {
            if (point == current)
            {
                result = new TacticalPositionResult(current, _toWorldPosition(current.Position));
                return true;
            }

            ReleasePosition(query.Agent, current);
        }

        if (point == null)
            return false;

        ulong pointId = point.GetInstanceId();
        if (!_agentClaims.TryGetValue(agentId, out existingClaims))
        {
            existingClaims = new Dictionary<ulong, TacticalPointResource>();
            _agentClaims.Add(agentId, existingClaims);
            _subscribeToAgentExit(query.Agent);
        }

        existingClaims.Add(pointId, point);
        _pointOccupancies[pointId] = _pointOccupancies.TryGetValue(pointId, out int occupied)
            ? occupied + 1
            : 1;

        result = new TacticalPositionResult(point, _toWorldPosition(point.Position));
        return true;
    }

    /// <summary>Releases a position claim held by the specified agent.</summary>
    public bool ReleasePosition(Node agent, TacticalPointResource position)
    {
        if (agent == null || position == null ||
            !GodotObject.IsInstanceValid(agent) || !GodotObject.IsInstanceValid(position))
            return false;

        ulong agentId = agent.GetInstanceId();
        ulong pointId = position.GetInstanceId();
        if (!_agentClaims.TryGetValue(agentId, out Dictionary<ulong, TacticalPointResource>? claims) ||
            !claims.Remove(pointId))
            return false;

        _decrementOccupancy(pointId);
        if (claims.Count == 0)
        {
            _agentClaims.Remove(agentId);
            _unsubscribeFromAgentExit(agentId);
        }

        return true;
    }

    /// <summary>Releases every tactical position currently held by the specified agent.</summary>
    public void ReleaseAllPositions(Node agent)
    {
        if (agent == null || !GodotObject.IsInstanceValid(agent))
            return;

        ulong agentId = agent.GetInstanceId();
        if (!_agentClaims.Remove(agentId, out Dictionary<ulong, TacticalPointResource>? claims))
            return;

        foreach (ulong pointId in claims.Keys)
            _decrementOccupancy(pointId);

        _unsubscribeFromAgentExit(agentId);
    }

    /// <summary>Returns whether the agent currently holds a point that supports the requested role.</summary>
    public bool HasPosition(Node agent, StringName role)
    {
        _pruneInvalidClaims();
        if (agent == null || !GodotObject.IsInstanceValid(agent) ||
            !_agentClaims.TryGetValue(agent.GetInstanceId(), out Dictionary<ulong, TacticalPointResource>? claims))
            return false;

        foreach (TacticalPointResource point in claims.Values)
        {
            if (point.SupportsRole(role))
                return true;
        }

        return false;
    }

    /// <summary>Queues a spawn point lookup. Its callback is invoked on the following process frame.</summary>
    public void GetSpawnPosition(SpawnPositionQuery query, Action<SpawnPositionResult> callback)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(callback);

        _queuedQueries.Enqueue(() =>
        {
            TryGetSpawnPosition(query, out SpawnPositionResult result);
            _resultsForNextFrame.Add(() => callback(result));
        });

        _scheduleBatch();
    }

    /// <summary>Immediately looks up a spawn point matching the requested ID and role.</summary>
    public bool TryGetSpawnPosition(SpawnPositionQuery query, out SpawnPositionResult result)
    {
        result = new SpawnPositionResult(null, Vector3.Zero);
        if (query == null || Area == null || !GodotObject.IsInstanceValid(Area))
            return false;

        SpawnPointResource? point = Area.FindSpawnPoint(query);
        if (point == null)
            return false;

        result = new SpawnPositionResult(point, _toWorldPosition(point.Position));
        return true;
    }

    /// <summary>Delivers requests processed by the previous deferred batch.</summary>
    public void ProcessFrame()
    {
        if (_resultsForNextFrame.Count == 0)
            return;

        Action[] deliveries = _resultsForNextFrame.ToArray();
        _resultsForNextFrame.Clear();
        foreach (Action delivery in deliveries)
        {
            try
            {
                delivery.Invoke();
            }
            catch (Exception exception)
            {
                GD.PushError($"Tactical region callback failed: {exception}");
            }
        }
    }

    /// <summary>Clears transient requests and claims when the region leaves the scene tree.</summary>
    public void Clear()
    {
        _unbindArea();
        Area = null;
        _queuedQueries.Clear();
        _resultsForNextFrame.Clear();
        _batchGeneration++;
        _batchScheduled = false;

        foreach ((Node agent, Action callback) in _agentExitCallbacks.Values)
        {
            if (GodotObject.IsInstanceValid(agent))
                agent.TreeExiting -= callback;
        }

        _agentExitCallbacks.Clear();
        _agentClaims.Clear();
        _pointOccupancies.Clear();
    }

    private void _scheduleBatch()
    {
        if (_batchScheduled)
            return;

        _batchScheduled = true;
        int generation = ++_batchGeneration;
        Callable.From(() => _processQueuedQueries(generation)).CallDeferred();
    }

    private void _processQueuedQueries(int generation)
    {
        if (generation != _batchGeneration)
            return;

        _batchScheduled = false;
        while (_queuedQueries.TryDequeue(out Action? query))
        {
            try
            {
                query.Invoke();
            }
            catch (Exception exception)
            {
                GD.PushError($"Tactical region query failed: {exception}");
            }
        }
    }

    private void _bindArea()
    {
        if (Area == null || !GodotObject.IsInstanceValid(Area))
            return;

        Area.Changed += _onAreaChanged;
        _bindPointResources();
    }

    private void _unbindArea()
    {
        if (Area != null && GodotObject.IsInstanceValid(Area))
            Area.Changed -= _onAreaChanged;

        _unbindPointResources();
    }

    private void _onAreaChanged()
    {
        _unbindPointResources();
        _bindPointResources();
        _pruneInvalidClaims();
    }

    private void _bindPointResources()
    {
        if (Area == null || !GodotObject.IsInstanceValid(Area))
            return;

        foreach (MarkerPointResource? point in Area.MarkerPoints)
        {
            if (point == null || !GodotObject.IsInstanceValid(point) || _subscribedPointResources.Contains(point))
                continue;

            point.Changed += _onPointChanged;
            _subscribedPointResources.Add(point);
        }
    }

    private void _unbindPointResources()
    {
        foreach (MarkerPointResource point in _subscribedPointResources)
        {
            if (GodotObject.IsInstanceValid(point))
                point.Changed -= _onPointChanged;
        }

        _subscribedPointResources.Clear();
    }

    private void _onPointChanged() => _pruneInvalidClaims();

    private void _pruneInvalidClaims()
    {
        List<KeyValuePair<ulong, Dictionary<ulong, TacticalPointResource>>> agents =
            new(_agentClaims);

        foreach ((ulong agentId, Dictionary<ulong, TacticalPointResource> claims) in agents)
        {
            bool validAgent = _agentExitCallbacks.TryGetValue(agentId, out var owner) && _isValidSpatialNode(owner.Agent);
            List<KeyValuePair<ulong, TacticalPointResource>> pointClaims = new(claims);
            foreach ((ulong pointId, TacticalPointResource point) in pointClaims)
            {
                bool pointIsValid = validAgent && GodotObject.IsInstanceValid(point) &&
                    point.Enabled && Area != null && Area.MarkerPoints.Contains(point);
                if (pointIsValid)
                    continue;

                claims.Remove(pointId);
                _decrementOccupancy(pointId);
            }

            if (claims.Count != 0)
                continue;

            _agentClaims.Remove(agentId);
            _unsubscribeFromAgentExit(agentId);
        }
    }

    private void _subscribeToAgentExit(Node agent)
    {
        ulong agentId = agent.GetInstanceId();
        if (_agentExitCallbacks.ContainsKey(agentId))
            return;

        Action callback = () => ReleaseAllPositions(agent);
        _agentExitCallbacks.Add(agentId, (agent, callback));
        agent.TreeExiting += callback;
    }

    private void _unsubscribeFromAgentExit(ulong agentId)
    {
        if (!_agentExitCallbacks.Remove(agentId, out (Node Agent, Action Callback) subscription))
            return;

        if (GodotObject.IsInstanceValid(subscription.Agent))
            subscription.Agent.TreeExiting -= subscription.Callback;
    }

    private void _decrementOccupancy(ulong pointId)
    {
        if (!_pointOccupancies.TryGetValue(pointId, out int occupied))
            return;

        ReleaseVersion++;
        if (occupied <= 1)
            _pointOccupancies.Remove(pointId);
        else
            _pointOccupancies[pointId] = occupied - 1;
    }
}
