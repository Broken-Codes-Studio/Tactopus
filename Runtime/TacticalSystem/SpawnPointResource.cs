namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Resource describing a spawn location addressable by a project-defined spawn point ID.</summary>
[Tool, GlobalClass, Icon("uid://bek0d3ib2ybux")]
public partial class SpawnPointResource : MarkerPointResource
{
    private StringName _spawnPointId = string.Empty;

    /// <summary>Project-defined identifier used by spawn queries and wave systems.</summary>
    [Export]
    public StringName SpawnPointId
    {
        get => _spawnPointId;
        set
        {
            if (_spawnPointId == value)
                return;

            _spawnPointId = value;
            EmitChanged();
        }
    }
}
