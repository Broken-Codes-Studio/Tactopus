namespace Addons.Tactopus.TacticalSystem;

using Godot;

using System;
using System.Collections.Generic;

/// <summary>Central tactical and spawn point region for 3D scenes.</summary>
[Tool]
public partial class TacticalRegion3D : Node3D
{
    private TacticalRegionBase? _controller;
    private TacticalAreaResource? _area;
#if TOOLS
    private readonly List<MarkerPointResource> _subscribedPoints = new();
#endif

    /// <summary>The resource containing this region's tactical and spawn points.</summary>
    [Export]
    public TacticalAreaResource? Area
    {
        get => _area;
        set
        {
#if TOOLS
            _unbindArea();
#endif
            _area = value;
            _controller?.SetArea(value);
#if TOOLS
            if (IsInsideTree())
                _bindArea();
            UpdateGizmos();
#endif
        }
    }

    /// <summary>Queues a tactical position request for batch evaluation. The region must be inside the scene tree.</summary>
    public void ClaimPosition(TacticalPositionQuery query, Action<TacticalPositionResult> callback)
    {
        if (!IsInsideTree())
            throw new InvalidOperationException("Queued tactical queries require the region to be inside the scene tree.");

        _getController().ClaimPosition(query, callback);
    }

    /// <summary>Immediately claims the best position satisfying the request.</summary>
    public bool TryClaimPosition(TacticalPositionQuery query, out TacticalPositionResult result)
        => _getController().TryClaimPosition(query, out result);

    /// <summary>Claims a point or replaces the agent's existing role assignment if invalid or significantly outscored.</summary>
    /// <param name="query">The agent, role, target and selection constraints.</param>
    /// <param name="minimumImprovement">Score margin required to switch a valid claim. Positive infinity keeps it until invalid.</param>
    /// <param name="result">The retained or newly claimed point and its world position.</param>
    /// <returns>Whether the agent holds a suitable point after evaluation.</returns>
    public bool TryUpdatePosition(TacticalPositionQuery query, float minimumImprovement, out TacticalPositionResult result)
        => _getController().TryClaimPosition(query, out result, MathF.Max(0f, minimumImprovement));

    /// <summary>Revision of released slots, allowing waiting agents to retry without polling all points.</summary>
    public ulong ReleaseVersion => _getController().ReleaseVersion;

    /// <summary>Releases a position claim held by an agent.</summary>
    public bool ReleasePosition(Node agent, TacticalPointResource position)
        => _getController().ReleasePosition(agent, position);

    /// <summary>Releases every position claim held by an agent.</summary>
    public void ReleaseAllPositions(Node agent)
        => _getController().ReleaseAllPositions(agent);

    /// <summary>Checks whether an agent holds a position supporting the specified role.</summary>
    public bool HasPosition(Node agent, StringName role)
        => _getController().HasPosition(agent, role);

    /// <summary>Queues a spawn point lookup for batch evaluation. The region must be inside the scene tree.</summary>
    public void GetSpawnPosition(SpawnPositionQuery query, Action<SpawnPositionResult> callback)
    {
        if (!IsInsideTree())
            throw new InvalidOperationException("Queued spawn queries require the region to be inside the scene tree.");

        _getController().GetSpawnPosition(query, callback);
    }

    /// <summary>Immediately looks up a spawn point by ID and role.</summary>
    public bool TryGetSpawnPosition(SpawnPositionQuery query, out SpawnPositionResult result)
        => _getController().TryGetSpawnPosition(query, out result);

    /// <inheritdoc/>
    public override void _EnterTree()
    {
#if TOOLS
        _bindArea();
#endif
    }

    /// <inheritdoc/>
    public override void _Process(double delta) => _controller?.ProcessFrame();

    /// <inheritdoc/>
    public override void _ExitTree()
    {
        _controller?.Clear();
#if TOOLS
        _unbindArea();
#endif
    }

    private TacticalRegionBase _getController()
    {
        _controller ??= new TacticalRegionBase(
            _toWorldPosition,
            _getNodeWorldPosition,
            _isValidSpatialNode);
        _controller.SetArea(_area);
        return _controller;
    }

    private Vector3 _toWorldPosition(Vector3 localPosition) => GlobalTransform * localPosition;

    private static Vector3 _getNodeWorldPosition(Node node) => ((Node3D)node).GlobalPosition;

    private static bool _isValidSpatialNode(Node? node)
    {
        return node is Node3D spatialNode &&
            GodotObject.IsInstanceValid(spatialNode) &&
            spatialNode.IsInsideTree() &&
            !spatialNode.IsQueuedForDeletion();
    }

#if TOOLS
    private void _bindArea()
    {
        if (_area == null)
            return;

        _area.Changed += _onAreaChanged;
        _bindPointResources();
    }

    private void _unbindArea()
    {
        _area?.Changed -= _onAreaChanged;

        _unbindPointResources();
    }

    private void _onAreaChanged()
    {
        _unbindPointResources();
        _bindPointResources();
        UpdateGizmos();
    }

    private void _bindPointResources()
    {
        if (_area == null)
            return;

        foreach (MarkerPointResource? point in _area.MarkerPoints)
        {
            if (point == null || _subscribedPoints.Contains(point))
                continue;

            point.Changed += _onPointChanged;
            _subscribedPoints.Add(point);
        }
    }

    private void _unbindPointResources()
    {
        foreach (MarkerPointResource point in _subscribedPoints)
            point.Changed -= _onPointChanged;

        _subscribedPoints.Clear();
    }

    private void _onPointChanged() => UpdateGizmos();
#endif
}
