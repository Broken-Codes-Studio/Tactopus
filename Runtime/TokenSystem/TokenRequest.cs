namespace Addons.Tactopus.TokenSystem;

using System;

using Godot;

public record class TokenRequest<T> where T : Enum
{
    /// <summary>Agent requesting the attack.</summary>
    public required Node Attacker { get; init; }
    /// <summary>Target sharing the encounter pools.</summary>
    public required Node Target { get; init; }

    /// <summary>Pool to reserve.</summary>
    public required T TokenType { get; init; }
    /// <summary>Amount of capacity consumed.</summary>
    public required ushort Cost { get; init; }

    /// <summary>Seconds before an unused claim expires, or zero for manual handling.</summary>
    public float Lifespan { get; init; } = 3.0f;
    /// <summary>Optional per-claim override in seconds.</summary>
    public float? CooldownDuration { get; init; }
}