using System;
using System.IO;

namespace PreviewHost;

/// <summary>
/// Finds the folder XIVLauncher installs Dalamud's assemblies into.
/// </summary>
/// <remarks>
/// The same folder the project file takes its reference assembly from. It is probed at run time as
/// well because a previews assembly references <c>Dalamud.dll</c> and the binding by simple name, and
/// both resolve to that folder — the plugin's own <c>bin/Release</c> holds only what it produced.
///
/// <c>PREVIEW_DALAMUD_DIR</c> overrides it, which is what a CI image or a second XIVLauncher install
/// needs; the project file has the matching <c>DalamudHooksDir</c> property.
/// </remarks>
internal static class DalamudHooks
{
    /// <summary>Environment variable that overrides the probed location.</summary>
    private const string OverrideVariable = "PREVIEW_DALAMUD_DIR";

    /// <summary>The folder, or an empty string when it does not exist on this machine.</summary>
    internal static string Directory { get; } = Locate();

    private static string Locate()
    {
        var configured = Environment.GetEnvironmentVariable(OverrideVariable);

        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured);
        }

        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var path = Path.Combine(roaming, "XIVLauncher", "addon", "Hooks", "dev");

        return System.IO.Directory.Exists(path) ? path : string.Empty;
    }
}
