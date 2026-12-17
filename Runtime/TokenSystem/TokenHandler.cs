namespace Addons.Tactopus.TokenSystem;

using Godot;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Utility;

/// <summary>Owns the attack-token pools for one target. Pools are created from the supplied capacity definition.</summary>
/// <typeparam name="T">The project-defined token category enum.</typeparam>
public sealed class TokenHandler<T> : IDisposable where T : Enum
{
    private readonly Dictionary<T, TokenPool<T>> _pools = new();
    private float _aggressionMultiplier = 1.0f;
    private float _cooldownDuration;
    private bool _isDisposed;

    /// <summary>The target whose attack capacity is managed by this handler.</summary>
    public Node Target { get; }

    /// <summary>Gets the token pools managed by this handler.</summary>
    public IReadOnlyDictionary<T, TokenPool<T>> Pools => _pools;

    /// <summary>Gets whether this handler has been disposed.</summary>
    public bool IsDisposed => _isDisposed;

    /// <summary>
    /// Gets or sets the default cooldown assigned to newly acquired claims.
    /// Changes update the defaults on all currently managed pools; existing claims retain their captured values.
    /// A value of zero disables cooldown timers.
    /// </summary>
    public float CooldownDuration
    {
        get => _cooldownDuration;
        set
        {
            _throwIfDisposed();
            _validateCooldown(value, nameof(value));
            _cooldownDuration = value;

            foreach (TokenPool<T> pool in _pools.Values)
                pool.CooldownDuration = value;
        }
    }

    /// <summary>Gets or sets the multiplier applied to each pool's base capacity.</summary>
    public float AggressionMultiplier
    {
        get => _aggressionMultiplier;
        set
        {
            _throwIfDisposed();
            _validateMultiplier(value, nameof(value));
            _aggressionMultiplier = value;

            foreach (TokenPool<T> pool in _pools.Values)
                pool.AggressionMultiplier = value;
        }
    }

    /// <summary>
    /// Creates a handler for one target and initializes its token pools.
    /// </summary>
    /// <param name="target">The target whose token capacity is managed.</param>
    /// <param name="definition">A mapping of token categories to their base capacities.</param>
    /// <param name="cooldownDuration">Optional cooldown in seconds, started when a claim is marked used. Zero disables the feature.</param>
    public TokenHandler(Node target, Dictionary<T, ushort> definition, float cooldownDuration = 0f)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        ArgumentNullException.ThrowIfNull(definition);
        _validateCooldown(cooldownDuration, nameof(cooldownDuration));
        _cooldownDuration = cooldownDuration;

        foreach (KeyValuePair<T, ushort> capacityDefinition in definition)
            _createPool(capacityDefinition.Key, capacityDefinition.Value);
    }

    /// <summary>Attempts a synchronous reservation in the pool for the specified token category.</summary>
    /// <param name="attacker">The agent requesting capacity.</param>
    /// <param name="tokenTypes">The token category to reserve.</param>
    /// <param name="cost">The amount of capacity to reserve.</param>
    /// <param name="claim">The resulting claim when acquisition succeeds.</param>
    /// <param name="lifespan">The initial claim lifespan in seconds. Values less than or equal to zero disable automatic lifespan expiration until renewed.</param>
    /// <param name="cooldownDuration">An optional per-claim cooldown in seconds. When omitted, the selected pool's current default is captured.</param>
    public bool TryAcquire(
        Node attacker,
        T tokenTypes,
        ushort cost,
        [NotNullWhen(true)] out TokenClaim<T>? claim,
        float lifespan = 3.0f,
        float? cooldownDuration = null)
    {
        claim = null;

        if (_isDisposed || attacker == null || !GodotObject.IsInstanceValid(attacker) ||
            Target == null || !GodotObject.IsInstanceValid(Target) || cost == 0)
            return false;

        if (_tryGetPool(tokenTypes, out TokenPool<T>? pool))
            return pool.TryAcquire(attacker, cost, out claim, lifespan, cooldownDuration);

        return false;
    }

    /// <summary>Releases a reservation using its token category and generation-safe handle.</summary>
    public bool ReleaseToken(T attackType, GenerationalId handle) => _pools.TryGetValue(attackType, out TokenPool<T>? pool) && pool.Release(handle);
    
    /// <summary>Mark a claimed token as used, using its token category and generation-safe handle.</summary>
    public bool MarkTokenAsUsed(T attackType, GenerationalId handle) => _pools.TryGetValue(attackType, out TokenPool<T>? pool) && pool.MarkTokenAsUsed(handle);

    private bool _tryGetPool(T tokenTypes, [NotNullWhen(true)] out TokenPool<T>? pool) => _pools.TryGetValue(tokenTypes, out pool);

    private void _createPool(T tokenTypes, ushort capacity)
    {
        if (_pools.ContainsKey(tokenTypes))
            return;

        _pools[tokenTypes] = new(tokenTypes, Target, capacity, _aggressionMultiplier, _cooldownDuration);
    }

    /// <summary>Invalidates all outstanding claims and prevents future acquisitions.</summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        foreach (TokenPool<T> pool in _pools.Values)
            pool.Invalidate();
        _pools.Clear();
    }

    private void _throwIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(TokenHandler<T>));
    }

    private static void _validateMultiplier(float value, string parameterName)
    {
        if (!float.IsFinite(value) || value < 0f || value > 5f)
            throw new ArgumentOutOfRangeException(
                parameterName, value, "Aggression multiplier must be in [0.0, 5.0].");
    }

    private static void _validateCooldown(float value, string parameterName)
    {
        if (!float.IsFinite(value) || value < 0f || value > TimeSpan.FromMilliseconds(uint.MaxValue - 1d).TotalSeconds)
            throw new ArgumentOutOfRangeException(
                parameterName, value,
                "Cooldown duration must be finite, non-negative, and within the supported timer range.");
    }
}
