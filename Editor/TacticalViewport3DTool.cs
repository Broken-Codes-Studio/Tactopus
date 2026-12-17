#if TOOLS
namespace Addons.Tactopus.Editor;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// Handles clicks in the 3D viewport for the Add and Delete tools. Moving markers is done by the gizmo handles
/// (see <see cref="TacticalRegionGizmoPlugin"/>), so the Select tool needs nothing here.
/// </summary>
public sealed class TacticalViewport3DTool
{
    private const float RAY_LENGTH = 4096f;
    private const float PICK_RADIUS = 20f;

    private readonly TacticalEditorState _state;
    private readonly TacticalAreaEditor _areaEditor;

    // True while the left button is held after a press that this tool used.
    private bool _pressConsumed;

    /// <param name="state">The shared tool and selection.</param>
    /// <param name="areaEditor">Applies the undoable edits.</param>
    public TacticalViewport3DTool(TacticalEditorState state, TacticalAreaEditor areaEditor)
    {
        _state = state;
        _areaEditor = areaEditor;
    }

    /// <summary>Handles a viewport input event for the edited region.</summary>
    /// <returns>True when the event was used and must not reach the editor's own selection and navigation.</returns>
    public bool HandleInput(TacticalRegion3D region, Camera3D camera, InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
            return false;

        // A press that was used must not leak its release to the editor, which would treat it as a click on its own.
        if (!click.Pressed)
        {
            bool consumed = _pressConsumed;
            _pressConsumed = false;
            return consumed;
        }

        _pressConsumed = _state.Tool switch
        {
            TacticalEditTool.AddTactical => _add(region, camera, click.Position, spawn: false),
            TacticalEditTool.AddSpawn => _add(region, camera, click.Position, spawn: true),
            TacticalEditTool.Delete => _delete(region, camera, click.Position),
            _ => false,
        };

        return _pressConsumed;
    }

    private bool _add(TacticalRegion3D region, Camera3D camera, Vector2 screenPosition, bool spawn)
    {
        if (!_tryPickWorldPosition(region, camera, screenPosition, out Vector3 world))
            return false;

        MarkerPointResource marker = _areaEditor.AddMarker(region, spawn, region.ToLocal(world));
        _state.Select(marker);
        return true;
    }

    private bool _delete(TacticalRegion3D region, Camera3D camera, Vector2 screenPosition)
    {
        if (region.Area == null)
            return false;

        // Nearest marker to the cursor on screen, so thin posts and small rings are easy to hit.
        MarkerPointResource? nearest = null;
        float nearestDistance = PICK_RADIUS;

        foreach (MarkerPointResource? marker in region.Area.MarkerPoints)
        {
            if (marker == null)
                continue;

            Vector3 world = region.ToGlobal(marker.Position);
            if (camera.IsPositionBehind(world))
                continue;

            float distance = camera.UnprojectPosition(world).DistanceTo(screenPosition);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = marker;
            }
        }

        if (nearest == null)
            return false;

        if (ReferenceEquals(_state.Selected, nearest))
            _state.Selected = null;

        return _areaEditor.RemoveMarker(region, nearest);
    }

    // First choice is the collision geometry under the cursor; without any, the horizontal plane through the region.
    private static bool _tryPickWorldPosition(TacticalRegion3D region, Camera3D camera, Vector2 screenPosition, out Vector3 world)
    {
        Vector3 origin = camera.ProjectRayOrigin(screenPosition);
        Vector3 direction = camera.ProjectRayNormal(screenPosition);

        PhysicsRayQueryParameters3D ray = PhysicsRayQueryParameters3D.Create(origin, origin + direction * RAY_LENGTH);
        Godot.Collections.Dictionary hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if (hit.Count > 0)
        {
            world = hit["position"].AsVector3();
            return true;
        }

        var plane = new Plane(Vector3.Up, region.GlobalPosition.Y);
        Vector3? onPlane = plane.IntersectsRay(origin, direction);
        if (onPlane.HasValue)
        {
            world = onPlane.Value;
            return true;
        }

        world = default;
        return false;
    }
}
#endif
