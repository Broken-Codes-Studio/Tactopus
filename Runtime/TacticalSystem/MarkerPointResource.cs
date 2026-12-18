namespace Addons.Tactopus.TacticalSystem;

using Godot;

/// <summary>Base data resource for a marker stored inside a tactical area.</summary>
[Tool, GlobalClass, Icon("uid://cxr50skjypmp8")]
public abstract partial class MarkerPointResource : Resource
{
    private Vector3 _position = Vector3.Zero;
    private Godot.Collections.Array<StringName> _supportedRoles = new();
    private bool _enabled = true;

    /// <summary>Point position in the local coordinate space of its tactical region.</summary>
    [Export]
    public Vector3 Position
    {
        get => _position;
        set
        {
            if (_position == value)
                return;

            _position = value;
            EmitChanged();
        }
    }

    /// <summary>Roles allowed to use this point. An empty list accepts every role.</summary>
    [Export]
    public Godot.Collections.Array<StringName> SupportedRoles
    {
        get => _supportedRoles;
        set
        {
            if (ReferenceEquals(_supportedRoles, value))
                return;

            _supportedRoles = value ?? new Godot.Collections.Array<StringName>();
            EmitChanged();
        }
    }

    /// <summary>Whether this point participates in queries.</summary>
    [Export]
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;

            _enabled = value;
            EmitChanged();
        }
    }

    /// <summary>Returns whether this point supports the requested role.</summary>
    public bool SupportsRole(StringName role)
    {
        if (SupportedRoles.Count == 0)
            return true;

        foreach (StringName supportedRole in SupportedRoles)
        {
            if (supportedRole == role)
                return true;
        }

        return false;
    }
}
