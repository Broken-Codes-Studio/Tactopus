#if TOOLS
namespace Addons.Tactopus.Editor;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// Adds, removes and moves markers on behalf of the editor tools, as undoable actions. It works on any region node
/// (2D or 3D) because every region exposes its data as an <c>Area</c> property, so the dimension-specific tools
/// only have to say where a marker goes.
/// </summary>
public sealed class TacticalAreaEditor
{
    private const string AREA_PROPERTY = nameof(TacticalRegion3D.Area);

    private readonly EditorUndoRedoManager _undoRedo;

    /// <param name="undoRedo">The editor's undo/redo manager (<c>EditorPlugin.GetUndoRedo()</c>).</param>
    public TacticalAreaEditor(EditorUndoRedoManager undoRedo)
    {
        _undoRedo = undoRedo;
    }

    /// <summary>Gets the area of a 2D or 3D region node, or null if it has none.</summary>
    public static TacticalAreaResource? GetArea(GodotObject region)
        => region.Get(AREA_PROPERTY).As<TacticalAreaResource>();

    /// <summary>
    /// Adds a new marker at <paramref name="localPosition"/> (in the region's local space). If the region has no area yet,
    /// one is created and assigned in the same undo step.
    /// </summary>
    /// <param name="region">The region node.</param>
    /// <param name="spawn">True to add a spawn point, false for a tactical point.</param>
    /// <param name="localPosition">Position in the region's local space.</param>
    /// <returns>The new marker.</returns>
    public MarkerPointResource AddMarker(GodotObject region, bool spawn, Vector3 localPosition)
    {
        MarkerPointResource marker = spawn ? new SpawnPointResource() : new TacticalPointResource();
        marker.Position = localPosition;

        TacticalAreaResource? area = GetArea(region);

        _undoRedo.CreateAction(spawn ? "Add Spawn Point" : "Add Tactical Point", UndoRedo.MergeMode.Disable, region);

        if (area == null)
        {
            // The area does not exist yet, so it can be filled before anyone listens to it.
            area = new TacticalAreaResource();
            area.AddPoint(marker);

            _undoRedo.AddDoProperty(region, AREA_PROPERTY, area);
            _undoRedo.AddUndoProperty(region, AREA_PROPERTY, new Variant());
        }
        else
        {
            _undoRedo.AddDoMethod(area, nameof(TacticalAreaResource.AddPoint), marker);
            _undoRedo.AddUndoMethod(area, nameof(TacticalAreaResource.RemovePoint), marker);
        }

        _undoRedo.CommitAction();
        return marker;
    }

    /// <summary>Removes a marker. Undoing puts it back at its original position in the list, so the evaluation order does not change.</summary>
    /// <returns>False when the region has no such marker.</returns>
    public bool RemoveMarker(GodotObject region, MarkerPointResource marker)
    {
        TacticalAreaResource? area = GetArea(region);
        if (area == null || !area.MarkerPoints.Contains(marker))
            return false;

        // Restoring the whole list (instead of re-adding the marker) keeps the original order, which matters because
        // ties between equally good points are resolved by list order.
        var before = new Godot.Collections.Array<MarkerPointResource>(area.MarkerPoints);

        _undoRedo.CreateAction(marker is SpawnPointResource ? "Remove Spawn Point" : "Remove Tactical Point", UndoRedo.MergeMode.Disable, region);
        _undoRedo.AddDoMethod(area, nameof(TacticalAreaResource.RemovePoint), marker);
        _undoRedo.AddUndoProperty(area, nameof(TacticalAreaResource.MarkerPoints), Variant.From(before));
        _undoRedo.CommitAction();
        return true;
    }

    /// <summary>
    /// Records a finished move as an undo step. The marker must already be at <paramref name="after"/>
    /// (tools move it live while dragging); this only creates the history entry.
    /// </summary>
    public void CommitMove(GodotObject region, MarkerPointResource marker, Vector3 before, Vector3 after)
    {
        if (before == after)
            return;

        _undoRedo.CreateAction("Move Marker", UndoRedo.MergeMode.Disable, region);
        _undoRedo.AddDoProperty(marker, nameof(MarkerPointResource.Position), after);
        _undoRedo.AddUndoProperty(marker, nameof(MarkerPointResource.Position), before);
        _undoRedo.CommitAction();
    }
}
#endif
