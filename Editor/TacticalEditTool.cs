#if TOOLS
namespace Addons.Tactopus.Editor;

/// <summary>The tool selected in the Tactopus toolbar. It decides what a click in the 2D or 3D viewport does.</summary>
public enum TacticalEditTool
{
    /// <summary>Select markers and drag them to move them. Clicking empty space keeps the editor's normal behaviour.</summary>
    Select,

    /// <summary>A click adds a tactical point.</summary>
    AddTactical,

    /// <summary>A click adds a spawn point.</summary>
    AddSpawn,

    /// <summary>A click removes the marker under the cursor.</summary>
    Delete,
}
#endif
