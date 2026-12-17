#if TOOLS
namespace Addons.Tactopus.Editor;

using Godot;

using Addons.Tactopus.TacticalSystem;

/// <summary>
/// The look of markers in the editor, shared by the 2D and 3D front ends so a tactical point and a spawn point
/// are told apart the same way in both: tactical points are green, spawn points orange, disabled markers faded,
/// the selected marker highlighted.
/// </summary>
public static class TacticalMarkerStyle
{

    /// <summary>Opacity multiplier applied to disabled markers.</summary>
    public const float DISABLED_ALPHA = 0.35f;

    /// <summary>Color of tactical points.</summary>
    public static readonly Color Tactical = new(0.18f, 0.78f, 0.35f);

    /// <summary>Color of spawn points.</summary>
    public static readonly Color Spawn = new(0.95f, 0.62f, 0.16f);

    /// <summary>Color of the selection highlight.</summary>
    public static readonly Color Selected = new(1f, 0.95f, 0.35f);

    /// <summary>The color of <paramref name="marker"/>, faded when the marker is disabled.</summary>
    public static Color GetColor(MarkerPointResource marker)
    {
        Color color = marker is SpawnPointResource ? Spawn : Tactical;
        return marker.Enabled ? color : new Color(color, DISABLED_ALPHA);
    }
}
#endif
