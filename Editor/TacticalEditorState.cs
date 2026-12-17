#if TOOLS
namespace Addons.Tactopus.Editor;

using System;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// The tool and the selected marker, shared by every editing front end (toolbar, 3D gizmo, 2D canvas tool).
/// Keeping this in one place means a selection made in the viewport is what the highlight and the Inspector show.
/// </summary>
public sealed class TacticalEditorState
{
    private TacticalEditTool _tool;
    private MarkerPointResource? _selected;

    /// <summary>Raised when <see cref="Tool"/> changes.</summary>
    public event Action? ToolChanged;

    /// <summary>Raised when <see cref="Selected"/> changes.</summary>
    public event Action? SelectionChanged;

    /// <summary>The active tool.</summary>
    public TacticalEditTool Tool
    {
        get => _tool;
        set
        {
            if (_tool == value)
                return;

            _tool = value;
            ToolChanged?.Invoke();
        }
    }

    /// <summary>The selected marker, or null.</summary>
    public MarkerPointResource? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(_selected, value))
                return;

            _selected = value;
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>
    /// Selects a marker and shows it in the Inspector, so its properties and role assignments can be edited there.
    /// The Inspector is told to inspect only, so the region stays the edited object and its gizmo and toolbar stay visible.
    /// </summary>
    public void Select(MarkerPointResource? marker)
    {
        Selected = marker;

        if (marker != null && GodotObject.IsInstanceValid(marker))
            EditorInterface.Singleton.InspectObject(marker, string.Empty, true);
    }
}
#endif
