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
    private readonly HashSet<T> _configuredCooldowns = new();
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
    /// Default cooldown for pools without an explicit duration. Changing it leaves configured
    /// pools and existing claims intact. Zero disables cooldown timers for inheriting pools.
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
            {
                if (!_configuredCooldowns.Contains(pool.TokenTypesEnum))
                    pool.CooldownDuration = value;
            }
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
        : this(target, definition, cooldownDuration, null)
    {
    }

    /// <summary>Initializes each pool with its own cooldown or the shared fallback.</summary>
    /// <param name="target">The target whose token capacity is managed.</param>
    /// <param name="definition">Base capacity by token category.</param>
    /// <param name="cooldownDuration">Fallback duration in seconds for unlisted categories.</param>
    /// <param name="poolCooldowns">Optional per-category seconds, including zero for immediate reuse.</param>
    /// <exception cref="ArgumentOutOfRangeException">A configured duration is outside the timer range.</exception>
    public TokenHandler(Node target, Dictionary<T, ushort> definition, float cooldownDuration,
        IReadOnlyDictionary<T, float>? poolCooldowns)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        ArgumentNullException.ThrowIfNull(definition);
        _validateCooldown(cooldownDuration, nameof(cooldownDuration));
        _cooldownDuration = cooldownDuration;

        foreach (var (type, capacity) in definition)
        {
            float duration = cooldownDuration;
            if (poolCooldowns != null && poolCooldowns.TryGetValue(type, out float configured))
            {
                _configuredCooldowns.Add(type);
                duration = configured;
            }

            _pools.Add(type, new TokenPool<T>(type, Target, capacity, _aggressionMultiplier, duration));
        }
    }

    /// <summary>Attempts a synchronous reservation in the pool for the specified token category.</summary>
    /// <param name="request">The request data.</param>
    /// <param name="claim">The reservation on success, otherwise null.</param>
    public bool TryAcquire(
        TokenRequest<T> request,
        [NotNullWhen(true)] out TokenClaim<T>? claim)
    {
        claim = null;

        if (_isDisposed || request.Attacker == null || !GodotObject.IsInstanceValid(request.Attacker) ||
            Target == null || !GodotObject.IsInstanceValid(Target) || request.Cost == 0)
            return false;

        if (_tryGetPool(request.TokenType, out TokenPool<T>? pool))
            return pool.TryAcquire(request, out claim);

        return false;
    }

    /// <summary>Releases a reservation using its token category and generation-safe handle.</summary>
    public bool ReleaseToken(T attackType, GenerationalId handle) => _pools.TryGetValue(attackType, out TokenPool<T>? pool) && pool.Release(handle);

    /// <summary>Mark a claimed token as used, using its token category and generation-safe handle.</summary>
    public bool MarkTokenAsUsed(T attackType, GenerationalId handle) => _pools.TryGetValue(attackType, out TokenPool<T>? pool) && pool.MarkTokenAsUsed(handle);

    private bool _tryGetPool(T tokenTypes, [NotNullWhen(true)] out TokenPool<T>? pool) => _pools.TryGetValue(tokenTypes, out pool);

    /// <summary>Invalidates every outstanding claim and stops all pool timers.</summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        foreach (TokenPool<T> pool in _pools.Values)
            pool.Invalidate();
        _pools.Clear();
    }

    private void _throwIfDisposed() => ObjectDisposedException.ThrowIf(_isDisposed, this);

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
