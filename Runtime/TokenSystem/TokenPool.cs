namespace Addons.Tactopus.TokenSystem;

using Godot;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

using Utility;

/// <summary>Accounts for reservations of one token category against one target.</summary>
/// <typeparam name="T">The project-defined token category enum.</typeparam>
public sealed class TokenPool<T> where T : Enum
{
    private readonly Dictionary<uint, TokenClaim<T>> _activeClaims = new();
    private readonly Queue<ushort> _availableIds = new();
    private readonly Dictionary<ushort, byte> _versions = new();
    private bool _isInvalidated;
    private float _aggressionMultiplier;
    private float _cooldownDuration;
    private ushort _nextId = 1;

    /// <summary>The unmodified capacity assigned to this token category.</summary>
    public ushort BaseCapacity { get; set; } = 4;

    /// <summary>The token category managed by this pool.</summary>
    public T TokenTypesEnum { get; }

    /// <summary>The target whose capacity is managed by this pool.</summary>
    public Node Target { get; }

    /// <summary>The currently occupied capacity.</summary>
    public ushort UsedCapacity { get; private set; }

    /// <summary>The number of active reservations.</summary>
    public int ActiveClaimCount => _activeClaims.Count;

    /// <summary>Whether this pool has been invalidated by its owner.</summary>
    public bool IsInvalidated => _isInvalidated;

    /// <summary>The rounded capacity after applying the aggression multiplier.</summary>
    public ushort EffectiveCapacity
    {
        get
        {
            int effectiveCapacity = Mathf.RoundToInt(BaseCapacity * AggressionMultiplier);
            return (ushort)Math.Clamp(effectiveCapacity, 0, ushort.MaxValue);
        }
    }

    /// <summary>
    /// Gets or sets the default cooldown in seconds for newly acquired claims.
    /// Existing claims retain the cooldown duration captured when they were acquired.
    /// A value of zero disables cooldown timers.
    /// </summary>
    public float CooldownDuration
    {
        get => _cooldownDuration;
        set
        {
            _validateCooldown(value, nameof(value));
            _cooldownDuration = value;
        }
    }

    /// <summary>Gets or sets the multiplier applied to <see cref="BaseCapacity"/>.</summary>
    public float AggressionMultiplier
    {
        get => _aggressionMultiplier;
        internal set
        {
            if (!float.IsFinite(value) || value < 0f || value > 5f)
                throw new ArgumentOutOfRangeException(
                    nameof(value), value, "Aggression multiplier must be in [0.0, 5.0].");

            _aggressionMultiplier = value;
            // Existing reservations remain valid if the effective capacity decreases.
        }
    }

    internal TokenPool(
        T tokenTypes,
        Node target,
        ushort baseCapacity,
        float aggressionMultiplier)
        : this(tokenTypes, target, baseCapacity, aggressionMultiplier, 0f)
    {
    }

    internal TokenPool(
        T tokenTypes,
        Node target,
        ushort baseCapacity,
        float aggressionMultiplier,
        float cooldownDuration)
    {
        TokenTypesEnum = tokenTypes;
        Target = target ?? throw new ArgumentNullException(nameof(target));
        BaseCapacity = baseCapacity;
        AggressionMultiplier = aggressionMultiplier;
        CooldownDuration = cooldownDuration;
    }

    /// <summary>Attempts to reserve capacity synchronously.</summary>
    /// <param name="request">The request data.</param>
    /// <param name="claim">The reservation on success, otherwise null.</param>
    public bool TryAcquire(
        TokenRequest<T> request,
        [NotNullWhen(true)] out TokenClaim<T>? claim)
    {
        claim = null;
        float resolvedCooldown = request.CooldownDuration ?? CooldownDuration;
        if (_isInvalidated || request.Attacker == null || !GodotObject.IsInstanceValid(request.Attacker) ||
            Target == null || !GodotObject.IsInstanceValid(Target) || request.Cost == 0 ||
            !float.IsFinite(request.Lifespan) || request.Lifespan > TimeSpan.FromMilliseconds(uint.MaxValue - 1d).TotalSeconds ||
            !_isValidCooldown(resolvedCooldown))
            return false;

        // No await, yield, or user callback occurs between checking and reserving capacity.
        if (UsedCapacity + request.Cost > EffectiveCapacity)
            return false;

        if (!_tryGenerateClaimHandle(out GenerationalId handle))
            return false;

        TokenClaim<T> newClaim = new(
            this, request.Attacker, Target, TokenTypesEnum, request.Cost, handle, request.Lifespan, resolvedCooldown);
        _activeClaims.Add(handle.Value, newClaim);
        UsedCapacity += request.Cost;
        claim = newClaim;
        return true;
    }

    /// <summary>Checks whether this attacker still occupies a slot, including during cooldown.</summary>
    /// <param name="attacker">Agent that requested the reservation.</param>
    /// <returns>True until the attacker's final claim in this pool is released or expires.</returns>
    public bool HasClaim(Node attacker)
    {
        foreach (TokenClaim<T> claim in _activeClaims.Values)
        {
            if (claim.Attacker == attacker)
                return true;
        }
        return false;
    }

    internal bool Release(TokenClaim<T> claim) => Release(claim.Handle);

    /// <summary>Releases a reservation using its generation-safe handle.</summary>
    public bool Release(GenerationalId handle)
    {
        if (!handle.IsValid || !_activeClaims.TryGetValue(handle.Value, out TokenClaim<T>? claim))
            return false;

        if (!_activeClaims.Remove(handle.Value))
            return false;

        UsedCapacity -= claim.Cost;
        _returnClaimId(handle);
        claim.MarkReleased();
        return true;
    }

    /// <summary>Mark a claimed token as used, using its generation-safe handle.</summary>
    public bool MarkTokenAsUsed(GenerationalId handle)
    {
        if (!handle.IsValid || !_activeClaims.TryGetValue(handle.Value, out TokenClaim<T>? claim))
            return false;

        return claim.MarkUsed();
    }

    /// <summary>Invalidates this pool and releases all outstanding reservations.</summary>
    internal void Invalidate()
    {
        if (_isInvalidated)
            return;

        _isInvalidated = true;

        // Releasing a claim raises user callbacks, which may release other claims.
        // Iterate over a snapshot so callbacks cannot invalidate this enumeration.
        TokenClaim<T>[] claims = new List<TokenClaim<T>>(_activeClaims.Values).ToArray();
        foreach (TokenClaim<T> claim in claims)
            Release(claim.Handle);

        _activeClaims.Clear();
        UsedCapacity = 0;
    }

    /// <summary>Checks accounting consistency for diagnostics and tests.</summary>
    /// <param name="error">Receives a description when accounting is inconsistent.</param>
    public bool ValidateAccounting([NotNullWhen(false)] out string? error)
    {
        int sum = 0;
        foreach (TokenClaim<T> claim in _activeClaims.Values)
        {
            if (!claim.IsActive)
            {
                error = "An inactive claim remains in the active-claim set.";
                return false;
            }

            sum += claim.Cost;
        }

        if (sum != UsedCapacity)
        {
            error = $"UsedCapacity ({UsedCapacity}) differs from active claim total ({sum}).";
            return false;
        }

        error = null;
        return true;
    }

    private static bool _isValidCooldown(float duration)
    {
        return float.IsFinite(duration) && duration >= 0f &&
            duration <= TimeSpan.FromMilliseconds(uint.MaxValue - 1d).TotalSeconds;
    }

    private static void _validateCooldown(float duration, string parameterName)
    {
        if (!_isValidCooldown(duration))
            throw new ArgumentOutOfRangeException(
                parameterName, duration,
                "Cooldown duration must be finite, non-negative, and within the supported timer range.");
    }

    private void _returnClaimId(GenerationalId handle) => _availableIds.Enqueue(handle.Id);

    private bool _tryGenerateClaimHandle(out GenerationalId handle)
    {
        handle = default;

        while (_availableIds.TryDequeue(out ushort id))
        {
            byte version = _versions[id];
            if (version == byte.MaxValue)
                continue;

            version++;
            _versions[id] = version;
            handle = new GenerationalId(id, version);
            return true;
        }

        if (_nextId == 0)
            return false;

        ushort newId = _nextId;
        _nextId = _nextId == ushort.MaxValue ? (ushort)0 : (ushort)(_nextId + 1);
        _versions.Add(newId, 1);
        handle = new GenerationalId(newId, 1);
        return true;
    }
}
