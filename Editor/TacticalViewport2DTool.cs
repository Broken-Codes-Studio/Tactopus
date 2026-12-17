#if TOOLS
namespace Addons.Tactopus.Editor;

using System;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// Handles the 2D viewport for a <see cref="TacticalRegion2D"/>: adding, deleting, selecting and dragging markers,
/// plus the selection highlight. The markers themselves are drawn by the region node.
/// <para>
/// Mouse positions arrive in viewport coordinates, so they are converted with the region's transform including the
/// editor's pan and zoom (<c>GetGlobalTransformWithCanvas</c>). Marker positions use X and Y; Z is kept untouched.
/// </para>
/// </summary>
public sealed class TacticalViewport2DTool
{
    private const float PICK_RADIUS = 14f;
    private const float SELECTION_RADIUS = 15f;

    private readonly TacticalEditorState _state;
    private readonly TacticalAreaEditor _areaEditor;

    private MarkerPointResource? _dragged;
    private Vector3 _dragStart;
    private bool _dragMoved;

    // True while the left button is held after a press that this tool used.
    private bool _pressConsumed;

    /// <summary>Called when the overlay needs to be redrawn (for example while a marker is being dragged).</summary>
    public Action? RedrawRequested { get; set; }

    /// <param name="state">The shared tool and selection.</param>
    /// <param name="areaEditor">Applies the undoable edits.</param>
    public TacticalViewport2DTool(TacticalEditorState state, TacticalAreaEditor areaEditor)
    {
        _state = state;
        _areaEditor = areaEditor;
    }

    /// <summary>Handles a canvas input event for the edited region.</summary>
    /// <returns>True when the event was used and must not reach the editor's own selection and navigation.</returns>
    public bool HandleInput(TacticalRegion2D region, InputEvent @event)
    {
        Transform2D toScreen = region.GetGlobalTransformWithCanvas();

        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed)
            {
                _pressConsumed = _onPress(region, toScreen, button.Position);
                return _pressConsumed;
            }

            return _onRelease(region);
        }

        if (@event is InputEventMouseMotion motion && _dragged != null)
        {
            Vector2 local = toScreen.AffineInverse() * motion.Position;
            _dragged.Position = new Vector3(local.X, local.Y, _dragged.Position.Z);
            _dragMoved = true;

            RedrawRequested?.Invoke();
            return true;
        }

        return false;
    }

    /// <summary>Draws the selection highlight over the viewport. <paramref name="overlay"/> is in screen coordinates.</summary>
    public void Draw(TacticalRegion2D region, Control overlay)
    {
        MarkerPointResource? selected = _state.Selected;
        if (selected == null || region.Area == null || !region.Area.MarkerPoints.Contains(selected))
            return;

        Vector2 center = region.GetGlobalTransformWithCanvas() * new Vector2(selected.Position.X, selected.Position.Y);
        overlay.DrawArc(center, SELECTION_RADIUS, 0f, Mathf.Tau, 32, TacticalMarkerStyle.Selected, 2f, true);
    }

    private bool _onPress(TacticalRegion2D region, Transform2D toScreen, Vector2 screenPosition)
    {
        switch (_state.Tool)
        {
            case TacticalEditTool.Select:
            {
                MarkerPointResource? hit = _findMarker(region, toScreen, screenPosition);
                if (hit == null)
                    return false;

                _state.Select(hit);
                _dragged = hit;
                _dragStart = hit.Position;
                _dragMoved = false;
                return true;
            }

            case TacticalEditTool.AddTactical:
            case TacticalEditTool.AddSpawn:
            {
                Vector2 local = toScreen.AffineInverse() * screenPosition;
                bool spawn = _state.Tool == TacticalEditTool.AddSpawn;

                _state.Select(_areaEditor.AddMarker(region, spawn, new Vector3(local.X, local.Y, 0f)));
                return true;
            }

            case TacticalEditTool.Delete:
            {
                MarkerPointResource? hit = _findMarker(region, toScreen, screenPosition);
                if (hit == null)
                    return false;

                if (ReferenceEquals(_state.Selected, hit))
                    _state.Selected = null;

                return _areaEditor.RemoveMarker(region, hit);
            }

            default:
                return false;
        }
    }

    private bool _onRelease(TacticalRegion2D region)
    {
        // The marker was moved live while dragging; now that the drag is over, record one undo step for it.
        if (_dragged != null && _dragMoved)
            _areaEditor.CommitMove(region, _dragged, _dragStart, _dragged.Position);

        _dragged = null;

        bool consumed = _pressConsumed;
        _pressConsumed = false;
        return consumed;
    }

    private static MarkerPointResource? _findMarker(TacticalRegion2D region, Transform2D toScreen, Vector2 screenPosition)
    {
        if (region.Area == null)
            return null;

        MarkerPointResource? nearest = null;
        float nearestDistance = PICK_RADIUS;

        foreach (MarkerPointResource? marker in region.Area.MarkerPoints)
        {
            if (marker == null)
                continue;

            float distance = (toScreen * new Vector2(marker.Position.X, marker.Position.Y)).DistanceTo(screenPosition);
            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearest = marker;
            }
        }

        return nearest;
    }
}
#endif
