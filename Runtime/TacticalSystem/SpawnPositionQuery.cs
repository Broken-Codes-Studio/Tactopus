namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Describes a request for a spawn point by project-defined ID and role.</summary>
public sealed class SpawnPositionQuery
{
    /// <summary>The role required at the spawn point.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly StringName Role;

    /// <summary>The spawn point identifier to look up.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly StringName SpawnPointId;

    /// <summary>Creates a spawn position query.</summary>
    public SpawnPositionQuery(StringName role, StringName spawnPointId)
    {
        Role = role;
        SpawnPointId = spawnPointId;
    }
}
