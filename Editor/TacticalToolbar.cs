#if TOOLS
namespace Addons.Tactopus.Editor;

using System;

using Godot;

/// <summary>
/// The Tactopus tool buttons (Select, Add Tactical, Add Spawn, Delete). One instance is created per editor
/// (3D and 2D, which each have their own toolbar area); all instances stay in sync through the shared <see cref="TacticalEditorState"/>.
/// </summary>
public sealed class TacticalToolbar : IDisposable
{
    private readonly TacticalEditorState _state;
    private readonly Button[] _buttons;

    /// <summary>The container to add to an editor toolbar. Hidden until a region is being edited.</summary>
    public HBoxContainer Root { get; }

    /// <param name="state">The state whose <see cref="TacticalEditorState.Tool"/> the buttons control.</param>
    public TacticalToolbar(TacticalEditorState state)
    {
        _state = state;

        Root = new HBoxContainer { Visible = false };

        var group = new ButtonGroup();
        _buttons = new[]
        {
            _addButton(group, "Select", "Select markers and drag them to move them.", TacticalEditTool.Select),
            _addButton(group, "Add Tactical", "Click to add a tactical point.", TacticalEditTool.AddTactical),
            _addButton(group, "Add Spawn", "Click to add a spawn point.", TacticalEditTool.AddSpawn),
            _addButton(group, "Delete", "Click a marker to remove it.", TacticalEditTool.Delete),
        };

        _state.ToolChanged += _syncButtons;
        _syncButtons();
    }

    /// <summary>Stops listening to the state and frees the buttons. Remove <see cref="Root"/> from its container first.</summary>
    public void Dispose()
    {
        _state.ToolChanged -= _syncButtons;
        Root.QueueFree();
    }

    private Button _addButton(ButtonGroup group, string text, string tooltip, TacticalEditTool tool)
    {
        var button = new Button
        {
            Text = text,
            TooltipText = tooltip,
            ToggleMode = true,
            ButtonGroup = group,
        };

        button.Toggled += isOn =>
        {
            if (isOn)
                _state.Tool = tool;
        };

        Root.AddChild(button);
        return button;
    }

    // The tool can change from outside (for example reset when the region is deselected), so show the current one.
    private void _syncButtons()
    {
        for (int i = 0; i < _buttons.Length; i++)
            _buttons[i].SetPressedNoSignal(i == (int)_state.Tool);
    }
}
#endif
