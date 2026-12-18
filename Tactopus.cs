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

    #region Structs

    private record class ObjectRegistry
    {
        public required Script ScriptObj { get; init; }
        public required string Type { get; init; }
        public required string Base { get; init; }
        public Texture2D? Icon { get; init; } = null;
    }

    #endregion

    #region Statics

    private static readonly ObjectRegistry _tacticalRegion2D = new()
    {
        ScriptObj = ResourceLoader.Load<Script>("uid://dumheiu0lrakj"),
        Type = "TacticalRegion2D",
        Base = "Node2D",
        Icon = ResourceLoader.Load<Texture2D>("uid://mt8eqyytns4x")
    };
    private static readonly ObjectRegistry _tacticalRegion3D = new()
    {
        ScriptObj = ResourceLoader.Load<Script>("uid://by2i6hy5q4i8"),
        Type = "TacticalRegion3D",
        Base = "Node3D",
        Icon = ResourceLoader.Load<Texture2D>("uid://bqejpym6gxyng")
    };
    // private static readonly ObjectRegistry _tacticalArea = new()
    // {
    //     ScriptObj = ResourceLoader.Load<Script>("uid://c48vub4l5nsv5"),
    //     Type = "TacticalAreaResource",
    //     Base = "Resource"
    // };
    // private static readonly ObjectRegistry _markerPoint = new()
    // {
    //     ScriptObj = ResourceLoader.Load<Script>("uid://0xwqtkpwa3mg"),
    //     Type = "MarkerPointResource",
    //     Base = "Resource"
    // };
    // private static readonly ObjectRegistry _tacticalPoint = new()
    // {
    //     ScriptObj = ResourceLoader.Load<Script>("uid://bm0tkb55naw1"),
    //     Type = "TacticalPointResource",
    //     Base = "MarkerPointResource"
    // };
    // private static readonly ObjectRegistry _spawnPoint = new()
    // {
    //     ScriptObj = ResourceLoader.Load<Script>("uid://ciq0c5nefdx06"),
    //     Type = "SpawnPointResource",
    //     Base = "MarkerPointResource"
    // };

    #endregion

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
        _registerObjects();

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
        _unregisterObjects();

        _state?.SelectionChanged -= _onSelectionChanged;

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

    private void _registerObjects()
    {
        AddCustomType(_tacticalRegion2D.Type, _tacticalRegion2D.Base, _tacticalRegion2D.ScriptObj, _tacticalRegion2D.Icon);
        AddCustomType(_tacticalRegion3D.Type, _tacticalRegion3D.Base, _tacticalRegion3D.ScriptObj, _tacticalRegion3D.Icon);
        // AddCustomType(_tacticalArea.Type, _tacticalArea.Base, _tacticalArea.ScriptObj, _tacticalArea.Icon);
        // AddCustomType(_markerPoint.Type, _markerPoint.Base, _markerPoint.ScriptObj, _markerPoint.Icon);
        // AddCustomType(_tacticalPoint.Type, _tacticalPoint.Base, _tacticalPoint.ScriptObj, _tacticalPoint.Icon);
        // AddCustomType(_spawnPoint.Type, _spawnPoint.Base, _spawnPoint.ScriptObj, _spawnPoint.Icon);
    }

    private void _unregisterObjects()
    {
        RemoveCustomType(_tacticalRegion2D.Type);
        RemoveCustomType(_tacticalRegion3D.Type);
        // RemoveCustomType(_tacticalArea.Type);
        // RemoveCustomType(_markerPoint.Type);
        // RemoveCustomType(_tacticalPoint.Type);
        // RemoveCustomType(_spawnPoint.Type);
    }
}
#endif
