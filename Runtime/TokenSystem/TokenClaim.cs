namespace Addons.Tactopus.TokenSystem;

using Godot;

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

using Utility;

/// <summary>Represents a capacity reservation owned by a <see cref="TokenPool{T}"/>.</summary>
/// <typeparam name="T">The project-defined token category enum.</typeparam>
public sealed class TokenClaim<T> where T : Enum
{
    /// <summary>Raised after this claim expires through either its lifespan or cooldown timer.</summary>
    public Action? OnClaimExpired { get; set; }

    /// <summary>Raised when this claim is released for any reason.</summary>
    public Action? OnClaimReleased { get; set; }

    /// <summary>The agent that owns this reservation.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Node Attacker;

    /// <summary>The target whose token pool issued this reservation.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly Node Target;

    /// <summary>The token category reserved by this claim.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly T TokenTypesEnum;

    /// <summary>The amount of capacity occupied by this claim.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly ushort Cost;

    /// <summary>The generation-safe identifier of this claim.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051", Justification = "Preserve the public readonly field contract.")]
    public readonly GenerationalId Handle;

    /// <summary>The currently configured lifespan interval, in seconds.</summary>
    public float Lifetime { get; private set; }

    /// <summary>The cooldown duration captured from the pool or acquisition request, in seconds.</summary>
    public float CooldownDuration { get; }

    /// <summary>Whether this claim has been used. A used claim cannot be marked used again.</summary>
    public bool IsUsed { get; private set; }

    /// <summary>Whether this claim still occupies capacity in its owning pool.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>Gets the packed identifier value.</summary>
    public uint FullID => Handle.Value;

    /// <summary>Gets the identifier portion of the handle.</summary>
    public uint ID => Handle.Id;

    /// <summary>Gets the generation portion of the handle.</summary>
    public uint Version => Handle.Version;

    private enum ExpirationKindEnum : byte
    {
        Lifetime,
        Cooldown
    }

    private readonly record struct ExpirationNotice(ExpirationKindEnum Kind, int Generation);

    private readonly TokenPool<T> _owner;
    private readonly Callable _processExpirationsCallable;
    private readonly ConcurrentQueue<ExpirationNotice> _pendingExpirations = new();
    private CancellationTokenSource? _lifetimeCts;
    private CancellationTokenSource? _cooldownCts;
    private int _lifetimeGeneration;
    private int _cooldownGeneration;

    internal TokenClaim(
        TokenPool<T> owner,
        Node attacker,
        Node target,
        T tokenTypes,
        ushort cost,
        uint handleValue,
        float lifetime = 3.0f,
        float cooldownDuration = 0f)
        : this(owner, attacker, target, tokenTypes, cost, new GenerationalId(handleValue), lifetime, cooldownDuration)
    {
    }

    internal TokenClaim(
        TokenPool<T> owner,
        Node attacker,
        Node target,
        T tokenTypes,
        ushort cost,
        ushort id,
        byte version,
        float lifetime = 3.0f,
        float cooldownDuration = 0f)
        : this(owner, attacker, target, tokenTypes, cost, new GenerationalId(id, version), lifetime, cooldownDuration)
    {
    }

    internal TokenClaim(
        TokenPool<T> owner,
        Node attacker,
        Node target,
        T tokenTypes,
        ushort cost,
        GenerationalId handle,
        float lifetime = 3.0f,
        float cooldownDuration = 0f)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _processExpirationsCallable = Callable.From(_processPendingExpirations);
        Attacker = attacker ?? throw new ArgumentNullException(nameof(attacker));
        Target = target ?? throw new ArgumentNullException(nameof(target));
        TokenTypesEnum = tokenTypes;
        Cost = cost;
        Handle = handle;
        CooldownDuration = cooldownDuration;

        if (lifetime > 0f)
            Renew(lifetime);
    }

    /// <summary>Releases this reservation once. Subsequent calls return <see langword="false"/>.</summary>
    public bool Release()
    {
        if (!IsActive)
            return false;

        return _owner.Release(this);
    }

    /// <summary>
    /// Marks this claim as used and starts its captured cooldown, if one is configured.
    /// With a positive cooldown, the lifespan timer is stopped and a separate cooldown timer takes over.
    /// A zero cooldown releases the claim immediately, even when the lifespan is unlimited.
    /// A claim can only be marked used once.
    /// </summary>
    /// <returns><see langword="true"/> when this active claim was marked used; otherwise <see langword="false"/>.</returns>
    public bool MarkUsed()
    {
        if (!IsActive || IsUsed)
            return false;

        IsUsed = true;

        if (CooldownDuration <= 0f)
        {
            Release();
            return true;
        }

        _stopLifetimeTimer();
        _startTimer(CooldownDuration, ExpirationKindEnum.Cooldown);

        return true;
    }

    /// <summary>Renews the lifespan timer of an unused claim.</summary>
    /// <param name="lifetime">The new lifespan interval in seconds. Values less than or equal to zero are ignored.</param>
    public void Renew(float lifetime)
    {
        if (!IsActive || IsUsed || !_isValidTimerDuration(lifetime) || lifetime <= 0f)
            return;

        Lifetime = lifetime;
        _startTimer(lifetime, ExpirationKindEnum.Lifetime);
    }

    private void _stopLifetimeTimer()
    {
        Interlocked.Increment(ref _lifetimeGeneration);
        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
    }

    private void _startTimer(float duration, ExpirationKindEnum kind)
    {
        CancellationTokenSource? previousSource;
        CancellationTokenSource currentSource = new();
        int generation;

        if (kind == ExpirationKindEnum.Lifetime)
        {
            previousSource = _lifetimeCts;
            _lifetimeCts = currentSource;
            generation = Interlocked.Increment(ref _lifetimeGeneration);
        }
        else
        {
            previousSource = _cooldownCts;
            _cooldownCts = currentSource;
            generation = Interlocked.Increment(ref _cooldownGeneration);
        }

        previousSource?.Cancel();
        previousSource?.Dispose();

        _ = _expireAfter(duration, kind, generation, currentSource.Token);
    }

    private async Task _expireAfter(
        float duration,
        ExpirationKindEnum kind,
        int generation,
        CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(duration), cancellationToken);

            // Task.Delay completes on a worker thread. Only enqueue the notification there;
            // the pre-created callable drains it on Godot's main thread.
            _pendingExpirations.Enqueue(new ExpirationNotice(kind, generation));
            _processExpirationsCallable.CallDeferred();
        }
        catch (OperationCanceledException)
        {
            // The corresponding timer was renewed or the claim was released.
        }
    }

    private void _processPendingExpirations()
    {
        while (_pendingExpirations.TryDequeue(out ExpirationNotice notice))
            _expireIfCurrent(notice);
    }

    private void _expireIfCurrent(ExpirationNotice notice)
    {
        if (!IsActive)
            return;

        int currentGeneration = notice.Kind == ExpirationKindEnum.Lifetime
            ? Volatile.Read(ref _lifetimeGeneration)
            : Volatile.Read(ref _cooldownGeneration);

        if (notice.Generation != currentGeneration)
            return;

        if (notice.Kind == ExpirationKindEnum.Cooldown && !IsUsed)
            return;

        if (_owner.Release(Handle))
            _invokeCallbacks(OnClaimExpired, nameof(OnClaimExpired));
    }

    internal void MarkReleased()
    {
        if (!IsActive)
            return;

        IsActive = false;
        Interlocked.Increment(ref _lifetimeGeneration);
        Interlocked.Increment(ref _cooldownGeneration);

        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;

        _cooldownCts?.Cancel();
        _cooldownCts?.Dispose();
        _cooldownCts = null;

        _invokeCallbacks(OnClaimReleased, nameof(OnClaimReleased));
    }

    private static bool _isValidTimerDuration(float duration)
    {
        return float.IsFinite(duration) &&
            duration <= TimeSpan.FromMilliseconds(uint.MaxValue - 1d).TotalSeconds;
    }

    private static void _invokeCallbacks(Action? callbacks, string callbackName)
    {
        if (callbacks == null)
            return;

        foreach (Delegate callback in callbacks.GetInvocationList())
        {
            try
            {
                ((Action)callback).Invoke();
            }
            catch (Exception exception)
            {
                GD.PushError($"Token claim callback '{callbackName}' failed: {exception}");
            }
        }
    }
}
