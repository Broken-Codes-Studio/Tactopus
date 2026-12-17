#if TOOLS
namespace Addons.Tactopus.Editor;

using System.Collections.Generic;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// Draws the markers of a <see cref="TacticalRegion3D"/> in the 3D viewport and lets them be moved with gizmo handles.
/// <para>
/// A tactical point is a ring with one tick per agent it can hold (plus a star on the post when line of sight is required);
/// a spawn point is a diamond with a cross and a flag. Disabled markers are faded, the selected one gets an extra ring.
/// Every marker has one handle; dragging it moves the marker over the ground plane and is recorded for undo.
/// </para>
/// The region refreshes the gizmo itself whenever its area or one of the points changes.
/// </summary>
[Tool]
public partial class TacticalRegionGizmoPlugin : EditorNode3DGizmoPlugin
{
    private const string TACTICAL_MATERIAL = "tactical";
    private const string TACTICAL_DISABLED_MATERIAL = "tactical_disabled";
    private const string SPAWN_MATERIAL = "spawn";
    private const string SPAWN_DISABLED_MATERIAL = "spawn_disabled";
    private const string SELECTED_MATERIAL = "selected";
    private const string HANDLE_MATERIAL = "handles";

    private const float MARKER_RADIUS = 0.5f;
    private const float POST_HEIGHT = 1.0f;
    private const int RING_SEGMENTS = 24;
    private const int MAX_CAPACITY_TICKS = 8;

    /// <summary>Tool and selection shared with the rest of the editor support. Set by the plugin entry point.</summary>
    public TacticalEditorState? State { get; set; }

    /// <summary>Records moves for undo/redo. Set by the plugin entry point.</summary>
    public TacticalAreaEditor? AreaEditor { get; set; }

    /// <summary>Creates the gizmo materials.</summary>
    public TacticalRegionGizmoPlugin()
    {
        CreateMaterial(TACTICAL_MATERIAL, TacticalMarkerStyle.Tactical);
        CreateMaterial(TACTICAL_DISABLED_MATERIAL, new Color(TacticalMarkerStyle.Tactical, TacticalMarkerStyle.DISABLED_ALPHA));
        CreateMaterial(SPAWN_MATERIAL, TacticalMarkerStyle.Spawn);
        CreateMaterial(SPAWN_DISABLED_MATERIAL, new Color(TacticalMarkerStyle.Spawn, TacticalMarkerStyle.DISABLED_ALPHA));
        CreateMaterial(SELECTED_MATERIAL, TacticalMarkerStyle.Selected);
        CreateHandleMaterial(HANDLE_MATERIAL);
    }

    /// <inheritdoc/>
    public override string _GetGizmoName() => "TacticalRegion3D";

    /// <inheritdoc/>
    public override bool _HasGizmo(Node3D forNode3D) => forNode3D is TacticalRegion3D;

    /// <inheritdoc/>
    public override void _Redraw(EditorNode3DGizmo gizmo)
    {
        gizmo.Clear();

        if (gizmo.GetNode3D() is not TacticalRegion3D region || region.Area == null)
            return;

        var tactical = new List<Vector3>();
        var tacticalDisabled = new List<Vector3>();
        var spawn = new List<Vector3>();
        var spawnDisabled = new List<Vector3>();
        var selected = new List<Vector3>();
        var handlePositions = new List<Vector3>();
        var handleIds = new List<int>();

        Godot.Collections.Array<MarkerPointResource> markers = region.Area.MarkerPoints;
        for (int i = 0; i < markers.Count; i++)
        {
            MarkerPointResource? marker = markers[i];
            if (marker == null)
                continue;

            handlePositions.Add(marker.Position);
            handleIds.Add(i);

            if (marker is TacticalPointResource tacticalPoint)
                _appendTactical(marker.Enabled ? tactical : tacticalDisabled, tacticalPoint);
            else
                _appendSpawn(marker.Enabled ? spawn : spawnDisabled, marker.Position);

            if (ReferenceEquals(marker, State?.Selected))
                _appendRing(selected, marker.Position, MARKER_RADIUS * 1.5f);
        }

        _addLines(gizmo, tactical, TACTICAL_MATERIAL);
        _addLines(gizmo, tacticalDisabled, TACTICAL_DISABLED_MATERIAL);
        _addLines(gizmo, spawn, SPAWN_MATERIAL);
        _addLines(gizmo, spawnDisabled, SPAWN_DISABLED_MATERIAL);
        _addLines(gizmo, selected, SELECTED_MATERIAL);

        if (handlePositions.Count > 0)
            gizmo.AddHandles(handlePositions.ToArray(), GetMaterial(HANDLE_MATERIAL, gizmo), handleIds.ToArray());
    }

    /// <inheritdoc/>
    public override string _GetHandleName(EditorNode3DGizmo gizmo, int handleId, bool secondary)
    {
        MarkerPointResource? marker = _getMarker(gizmo, handleId);

        return marker is SpawnPointResource spawn
            ? $"Spawn Point {handleId} ({spawn.SpawnPointId})"
            : $"Tactical Point {handleId}";
    }

    /// <inheritdoc/>
    public override Variant _GetHandleValue(EditorNode3DGizmo gizmo, int handleId, bool secondary)
        => _getMarker(gizmo, handleId)?.Position ?? Vector3.Zero;

    /// <inheritdoc/>
    public override void _SetHandle(EditorNode3DGizmo gizmo, int handleId, bool secondary, Camera3D camera, Vector2 screenPos)
    {
        if (gizmo.GetNode3D() is not TacticalRegion3D region)
            return;

        MarkerPointResource? marker = _getMarker(gizmo, handleId);
        if (marker == null)
            return;

        Transform3D toWorld = region.GlobalTransform;
        Vector3 rayOrigin = camera.ProjectRayOrigin(screenPos);
        Vector3 rayDirection = camera.ProjectRayNormal(screenPos);

        // Slide the marker over the horizontal plane through its current height. Height is edited in the Inspector.
        var plane = new Plane(Vector3.Up, (toWorld * marker.Position).Y);
        Vector3? hit = plane.IntersectsRay(rayOrigin, rayDirection);
        if (hit == null)
            return; // the ray runs parallel to the plane

        marker.Position = toWorld.AffineInverse() * hit.Value;
    }

    /// <inheritdoc/>
    public override void _CommitHandle(EditorNode3DGizmo gizmo, int handleId, bool secondary, Variant restore, bool cancel)
    {
        MarkerPointResource? marker = _getMarker(gizmo, handleId);
        if (marker == null)
            return;

        Vector3 before = restore.AsVector3();

        if (cancel)
        {
            marker.Position = before;
            return;
        }

        if (gizmo.GetNode3D() is TacticalRegion3D region)
            AreaEditor?.CommitMove(region, marker, before, marker.Position);

        // Clicking or dragging a handle selects the marker, which shows it in the Inspector.
        State?.Select(marker);
    }

    private static MarkerPointResource? _getMarker(EditorNode3DGizmo gizmo, int index)
    {
        if (gizmo.GetNode3D() is not TacticalRegion3D region || region.Area == null)
            return null;

        Godot.Collections.Array<MarkerPointResource> markers = region.Area.MarkerPoints;
        return index >= 0 && index < markers.Count ? markers[index] : null;
    }

    private void _addLines(EditorNode3DGizmo gizmo, List<Vector3> lines, string material)
    {
        if (lines.Count > 0)
            gizmo.AddLines(lines.ToArray(), GetMaterial(material, gizmo));
    }

    // Lines are appended as pairs of end points.
    private static void _appendTactical(List<Vector3> lines, TacticalPointResource point)
    {
        Vector3 center = point.Position;
        Vector3 top = center + Vector3.Up * POST_HEIGHT;

        _appendRing(lines, center, MARKER_RADIUS);
        lines.Add(center);
        lines.Add(top);

        // One tick per agent the point can hold, so capacity can be read at a glance.
        int ticks = Mathf.Min(point.MaxAgentCapacity, MAX_CAPACITY_TICKS);
        for (int i = 0; i < ticks; i++)
        {
            float angle = Mathf.Tau * i / ticks;
            Vector3 foot = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (MARKER_RADIUS * 0.55f);
            lines.Add(foot);
            lines.Add(foot + Vector3.Up * 0.25f);
        }

        // A small star on top of the post marks points that need line of sight to the target.
        if (point.RequireLineOfSight)
        {
            const float arm = 0.15f;
            foreach (Vector3 axis in new[] { Vector3.Right, Vector3.Up, Vector3.Back })
            {
                lines.Add(top - axis * arm);
                lines.Add(top + axis * arm);
            }
        }
    }

    private static void _appendSpawn(List<Vector3> lines, Vector3 center)
    {
        const float flagPoleHeight = 1.5f;

        // Diamond outline, a cross inside it, and a flag on a pole: nothing like the tactical ring.
        Vector3 east = Vector3.Right * MARKER_RADIUS;
        Vector3 south = Vector3.Back * MARKER_RADIUS;

        lines.Add(center + east); lines.Add(center + south);
        lines.Add(center + south); lines.Add(center - east);
        lines.Add(center - east); lines.Add(center - south);
        lines.Add(center - south); lines.Add(center + east);

        lines.Add(center + east * 0.6f); lines.Add(center - east * 0.6f);
        lines.Add(center + south * 0.6f); lines.Add(center - south * 0.6f);

        Vector3 top = center + Vector3.Up * flagPoleHeight;
        Vector3 flagTip = top + Vector3.Right * 0.5f + Vector3.Down * 0.2f;
        lines.Add(center); lines.Add(top);
        lines.Add(top); lines.Add(flagTip);
        lines.Add(flagTip); lines.Add(top + Vector3.Down * 0.4f);
    }

    private static void _appendRing(List<Vector3> lines, Vector3 center, float radius)
    {
        for (int i = 0; i < RING_SEGMENTS; i++)
        {
            float from = Mathf.Tau * i / RING_SEGMENTS;
            float to = Mathf.Tau * (i + 1) / RING_SEGMENTS;

            lines.Add(center + new Vector3(Mathf.Cos(from), 0f, Mathf.Sin(from)) * radius);
            lines.Add(center + new Vector3(Mathf.Cos(to), 0f, Mathf.Sin(to)) * radius);
        }
    }
}
#endif
