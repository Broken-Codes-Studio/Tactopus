namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Describes a request for a spawn point by project-defined ID and role.</summary>
public sealed class SpawnPositionQuery
{
    /// <summary>The role required at the spawn point.</summary>
    public readonly StringName Role;

    /// <summary>The spawn point identifier to look up.</summary>
    public readonly StringName SpawnPointId;

    /// <summary>Creates a spawn position query.</summary>
    public SpawnPositionQuery(StringName role, StringName spawnPointId)
    {
        Role = role;
        SpawnPointId = spawnPointId;
    }
}
