# New plugin template

A compiling, format-clean, warnings-as-errors clean Dalamud plugin that already conforms to
`CONTRIBUTING.md`. Copy it, rename it, delete what you do not need.

Verified 2026-10-28: builds with `0 Warning(s)` under `TreatWarningsAsErrors`, passes
`dotnet format --verify-no-changes`, its 6 unit tests pass, and its UI golden image compares clean.
Renaming it to a different plugin and changing one button label made the gate fail
(`previews: mismatch`), which is the point of the golden.

## Instantiate

One command, from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\new-plugin.ps1 -Name FooBar
```

It copies the three projects (siblings under `src/`, never nested — the SDK would compile test
sources into the plugin), renames every token, re-renders the golden and runs the gate before it
returns. The success line is
`{"plugin":"FooBar","golden":"rendered","gate":"passed","ok":true}`.

Arguments worth knowing: `-DisplayName "Foo Bar"` (defaults to the name split into words),
`-Punchline`, `-Description`, `-Tags`, `-Version 0.1.0.0`, `-SkipGate`, `-Force`. It refuses a name
that is not a C# identifier or is a keyword, because the name becomes the InternalName.

What it deliberately does not do: touch `build.ps1` (being in `src/` is not publishing), create
`icons/<Name>.png` (a publishing step), or commit anything.

### What it renames

Every occurrence, and nothing else:

| From | To |
| --- | --- |
| `*.csproj` file names | `FooBar.csproj`, `FooBar.Tests.csproj`, `FooBar.Previews.csproj` |
| `namespace PluginName`, `.Windows`, `.Services`, `.Views`, `.Tests`, `.Previews` | same with `FooBar` |
| `<Compile Include="..\PluginName\Services\**\*.cs" …>` in the tests csproj | `..\FooBar\Services\**\*.cs` |
| `<ProjectReference Include="..\PluginName\PluginName.csproj" />` in the previews csproj | `..\FooBar\FooBar.csproj` |
| `<InternalsVisibleTo Include="PluginName.Previews" />` in the plugin csproj | `FooBar.Previews` |
| `new WindowSystem("PluginName")` | `new WindowSystem("FooBar")` |
| `"/newplugin"` (`CommandName`) | `"/foobar"` |
| `###PluginNameMain`, `###PluginNameConfig` | `###FooBarMain`, `###FooBarConfig` |
| `public static string DisplayName => "Plugin Name"` | `"Foo Bar"` |
| `"Plugin Name###...` window titles | `"Foo Bar###...` |
| csproj `<Name>`, `<Punchline>`, `<Description>`, `<Tags>`, `<Version>` | real values |

`FooBar` becomes the **InternalName** (from `AssemblyName`) and therefore the config folder, log
tag and plugin identity. It cannot change after release.

### Look at the golden it rendered

The committed `goldens/main.png` is a render of the template's placeholder text, and both the
heading and the sample config path contain the name — so the command re-renders it rather than
leaving the gate to fail on the first run. Look at the PNG, then commit it. From then on the golden
is yours and the gate checks it.

Do **not** add the new plugin to the `$plugins` list in `build.ps1` until it is ready to publish;
until then it is simply unlisted.

## Layout, and why the UI is split into a view

```
src/FooBar/
├── Plugin.cs            entry point, services, command, host lifecycle
├── Configuration.cs     IPluginConfiguration + Migrate
├── Views/               draws from a state object, no service, no wall clock
│   ├── MainView.cs
│   └── MainViewState.cs
├── UI/                  The widget kit: Kit.*, KitTheme, KitWindow (no package behind it)
│   ├── Kit.cs
│   ├── KitEnums.cs
│   ├── KitTheme.cs
│   └── KitWindow.cs
├── Windows/             ImGui window shell: flags, rounding, gathers state, applies results
│   └── MainWindow.cs
└── Services/            Dalamud-free logic the tests compile by path
```

`MainWindow` reads the game and the config into `MainViewState`, calls `MainView`, then applies what
came back. The view touches nothing from Dalamud. That split is not decoration: it is what lets
`FooBar.Previews` draw the *same* view with fixed sample data, which is how a UI regression is caught
without launching the game.

## The UI is a small kit in `UI/`, and there is no package to install

The template draws with Dalamud's own ImGui binding, through four files that are copied into the
plugin and belong to it: `KitTheme` (the palette), `Kit` (the widgets), `KitEnums` (text roles,
button styles, table flags) and `KitWindow` (the window shell). There is no UI dependency in the
csproj, so a plugin's zip is its own assembly and the icon — nothing else ships.

- Colour lives in `KitTheme` only. A window or a view never passes a literal `Vector4` to a widget
  (N9); changing `KitTheme` restyles the whole plugin.
- `Kit.Toggle/Slider/Button/Segmented/Toast/BeginSection/BeginRow/BeginCard/BeginTable` keep ImGui's
  cursor flow and return values, so a control can be swapped for a plain ImGui call at any time.
- The second `Kit.BeginSection` argument is a **tooltip**, shown when the caption is hovered. The
  section's title is the first argument.
- A window derives from `KitWindow` and implements `DrawBody()`: the base class pushes the theme's
  colours and rounding in `PreDraw`, pops the same counts in `PostDraw`, paints the pane with
  `PaintPane()`, and owns the one override of `Window.Draw` — including the exception guard (N4,
  N11). It is created background-free because the kit paints it.
- `Kit.Scale` is the UI scale to multiply pixel sizes by; `Kit.Committed` is a read-and-clear flag a
  window uses to decide when to save the config once an edit finishes.

The kit is a starter, not a framework: when a plugin needs a control it does not have, add the
helper to `Kit.cs` (colours from `KitTheme`, nothing else) rather than painting inside a window.

## The golden image

`FooBar.Previews` implements `Preview.Contract.IPreviewScreen`, and `tools/preview/PreviewHost`
renders it into a PNG and compares it with `goldens/main.png`. The renderer drives Dalamud's own
ImGui binding off-screen and rasterises the draw data in software, so a golden needs no GPU, no
driver and no game: the same sample data draws the same pixels on every machine. `scripts/check.ps1`
runs it as step 4, so a UI change nobody meant fails the gate in CI and the render is uploaded from
`artifacts/previews/`.

What the golden covers: layout, spacing, typography and control states — the card panel included,
because the view draws a real `Kit.BeginCard()`. What it does not cover: anything that only happens
in the client, such as how the pane composites over the game. The golden catches "the button moved
and now overlaps the label", not "the window does not open".

To re-render deliberately, use `scripts/render-goldens.ps1 -Name FooBar` (it passes `--update`),
**look at the PNGs**, and commit them with the change (T6).

## What to delete

- `Services/Throttle.cs` and `ThrottleTests.cs` — a worked example of a pure, testable helper.
- `ProbeItemSheet()` in `MainWindow.cs` — demonstrates Lumina/`IDataManager` access.
- Any `[PluginService]` you do not use. An unused one is not free: it forces the service to
  resolve at load, and fails the plugin load if that service is unavailable.

## Why the tests project compiles the plugin's source instead of referencing it

The tests csproj lists `..\FooBar\Services\**\*.cs` as `Compile` items and deliberately does **not**
have a `ProjectReference`. Two consequences, both wanted:

- a Dalamud type used anywhere under `Services/` fails the **test** build with `CS0246`, so
  `CONTRIBUTING.md` T1 is enforced by the compiler rather than by a reviewer's opinion;
- a new file dropped into `Services/` is covered automatically, with no csproj edit.

That is also why `[PluginService]` usage, `Configuration` and anything touching ImGui must stay
outside `Services/` — they cannot be compiled into the test assembly.

## What not to delete

- `<StrictConventions>true</StrictConventions>` in the plugin csproj.
- The `try`/`catch` in every `Draw()` and around every game read.
- `Configuration.CurrentVersion` / `Migrate()`.
- The `###` stable id in window titles.
- `Dispose()` unhooking every handler it subscribed, before the window system is cleared.
- The `KitWindow` base class: it is what keeps the style push and pop balanced.
- `UI/` itself — a plugin that paints its own colours drifts away from the rest (N9).
- The view/state split, or the previews project stops being able to draw the window.
- `goldens/main.png`, unless you are replacing it with a deliberate re-render.
