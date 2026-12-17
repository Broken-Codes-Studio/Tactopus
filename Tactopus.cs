#if TOOLS
namespace Addons.Tactopus;
using Godot;

using Editor;
using Addons.Tactopus.TacticalSystem;
using Addons.Tactopus.TokenSystem;

/// <summary>
/// Editor entry point for the Tactopus add-on. It only wires the editor support together and forwards the editor's
/// callbacks; the work is done by <see cref="TacticalRegionGizmoPlugin"/> and <see cref="TacticalViewport3DTool"/> (3D),
/// <see cref="TacticalViewport2DTool"/> (2D) and the pieces both share (<see cref="TacticalEditorState"/>,
/// <see cref="TacticalAreaEditor"/>, <see cref="TacticalToolbar"/>).
/// </summary>
[Tool]
public partial class Tactopus : EditorPlugin
{
    private TacticalEditorState? _state;
    private TacticalAreaEditor? _areaEditor;
    private TacticalRegionGizmoPlugin? _gizmoPlugin;
    private TacticalViewport3DTool? _tool3D;
    private TacticalViewport2DTool? _tool2D;
    private TacticalToolbar? _toolbar3D;
    private TacticalToolbar? _toolbar2D;

    // The region being edited (a TacticalRegion3D or TacticalRegion2D).
    private Node? _region;

    /// <inheritdoc/>
    public override void _EnterTree()
    {
        _state = new TacticalEditorState();
        _areaEditor = new TacticalAreaEditor(GetUndoRedo());

        _gizmoPlugin = new TacticalRegionGizmoPlugin { State = _state, AreaEditor = _areaEditor };
        AddNode3DGizmoPlugin(_gizmoPlugin);

        _tool3D = new TacticalViewport3DTool(_state, _areaEditor);
        _tool2D = new TacticalViewport2DTool(_state, _areaEditor) { RedrawRequested = () => UpdateOverlays() };

        // 3D and 2D each have their own toolbar area; both toolbars drive the same state.
        _toolbar3D = new TacticalToolbar(_state);
        _toolbar2D = new TacticalToolbar(_state);
        AddControlToContainer(CustomControlContainer.SpatialEditorMenu, _toolbar3D.Root);
        AddControlToContainer(CustomControlContainer.CanvasEditorMenu, _toolbar2D.Root);

        _state.SelectionChanged += _onSelectionChanged;
    }

    /// <inheritdoc/>
    public override void _ExitTree()
    {
        if (_state != null)
            _state.SelectionChanged -= _onSelectionChanged;

        if (_gizmoPlugin != null)
            RemoveNode3DGizmoPlugin(_gizmoPlugin);

        if (_toolbar3D != null)
        {
            RemoveControlFromContainer(CustomControlContainer.SpatialEditorMenu, _toolbar3D.Root);
            _toolbar3D.Dispose();
        }

        if (_toolbar2D != null)
        {
            RemoveControlFromContainer(CustomControlContainer.CanvasEditorMenu, _toolbar2D.Root);
            _toolbar2D.Dispose();
        }

        _gizmoPlugin = null;
        _toolbar3D = null;
        _toolbar2D = null;
        _tool3D = null;
        _tool2D = null;
        _areaEditor = null;
        _state = null;
        _region = null;
    }

    /// <inheritdoc/>
    public override bool _Handles(GodotObject @object) => @object is TacticalRegion3D or TacticalRegion2D;

    /// <inheritdoc/>
    public override void _Edit(GodotObject @object)
    {
        Node? region = @object as Node; // null when nothing is edited any more
        if (ReferenceEquals(region, _region))
            return;

        _region = region;

        // A selection belongs to one region; do not carry it over to another one.
        if (_state != null)
            _state.Selected = null;
    }

    /// <inheritdoc/>
    public override void _MakeVisible(bool visible)
    {
        _toolbar3D?.Root.Visible = visible && _region is TacticalRegion3D;

        _toolbar2D?.Root.Visible = visible && _region is TacticalRegion2D;

        // Leaving the region must not leave an Add or Delete tool armed for the next one.
        if (!visible && _state != null)
        {
            _state.Tool = TacticalEditTool.Select;
            _state.Selected = null;
        }
    }

    /// <inheritdoc/>
    public override int _Forward3DGuiInput(Camera3D viewportCamera, InputEvent @event)
    {
        bool handled = _region is TacticalRegion3D region && _tool3D != null &&
            _tool3D.HandleInput(region, viewportCamera, @event);

        return (int)(handled ? AfterGuiInput.Stop : AfterGuiInput.Pass);
    }

    /// <inheritdoc/>
    public override bool _ForwardCanvasGuiInput(InputEvent @event)
        => _region is TacticalRegion2D region && _tool2D != null && _tool2D.HandleInput(region, @event);

    /// <inheritdoc/>
    public override void _ForwardCanvasDrawOverViewport(Control viewportControl)
    {
        if (_region is TacticalRegion2D region)
            _tool2D?.Draw(region, viewportControl);
    }

    // Redraw the 3D gizmo and the 2D overlay so the highlight follows the selection.
    private void _onSelectionChanged()
    {
        if (_region is Node3D region3D)
            region3D.UpdateGizmos();

        UpdateOverlays();
    }
}
#endif
