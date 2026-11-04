# Third-party notices

The plugin code in this repository is MIT licensed — see [`LICENSE`](LICENSE). That licence covers
our own code; this file covers the third-party components that get bundled *inside* a plugin.

Every plugin published here ships inside its zip the assemblies listed under **Redistributed**. MIT
and similar licences require their copyright notice and permission text to accompany every copy of
the software, so `build.ps1` embeds this file **and** `LICENSE` in each package (next to the plugin's
own DLLs) and refuses to package without them.

**Add an entry here before shipping anything new inside a plugin.** A dependency referenced but not
copied is not redistributed and does not belong here — see the last section.

## Redistributed

**Nothing.** A plugin built from this repository ships its own assembly, its icon and the two licence
files — no third-party assemblies are copied into the zip. That is deliberate: the UI is drawn with
Dalamud's own ImGui binding through a small in-repo widget kit (`UI/`), so there is no UI package to
bundle, and the only native code involved is Dalamud's, which is never redistributed.

If a plugin ever bundles a third-party assembly, its notice and licence text belong here **before**
the change ships: `build.ps1` embeds this file in every package.

## Referenced, not redistributed

These are resolved at run time from the Dalamud installation on the player's machine, and the build
keeps them out of the package on purpose (Dalamud.NET.Sdk references them with `Private="false"`).
Shipping them again would be both a licensing problem and a version conflict with whichever Dalamud
the player runs.

- **Dalamud** and **Dalamud.Bindings.ImGui** — © goatcorp and the Dalamud contributors.
- **Dalamud's ImGui bindings, generated runtime and the native `cimgui`** — copyleft, and not this
  repository's to redistribute.
- **Lumina** and **Lumina.Excel** — © goatcorp. Game data is read through `IDataManager` from the
  player's own client.

`tools/preview/PreviewHost` (the golden renderer used by the gate) is build-time code in this
repository. It loads the same `Dalamud.Bindings.ImGui` and `cimgui` the developer's Dalamud install
provides; neither is copied into a plugin or into the tool's output.
