# PreviewHost

The golden-image gate. It loads a plugin's `<Name>.Previews.dll`, draws every screen it offers through
Dalamud's ImGui binding in a context with no platform backend, rasterises the draw data in software and
writes PNGs. No GPU, no game, no package install.

```
dotnet run --project tools/preview/PreviewHost -c Release -- \
    --assembly src/Foo.Previews/bin/Release/Foo.Previews.dll \
    --compare src/Foo.Previews/goldens \
    --out artifacts/previews/Foo
```

`scripts/check.ps1` calls it this way; `scripts/render-goldens.ps1` calls it with `--update` and no
`--out`, which writes the renders over the goldens. Exit codes: 0 every screen matched or was written,
1 a mismatch, 2 bad arguments or a load failure. `--warp` is accepted and ignored so old invocations
keep working.

`--self-test --out <dir>` renders the built-in screen and prints size, distinct colours, ink share and a
40-column ASCII thumbnail — the fastest way to tell "this machine cannot render" from "this golden is
stale".

## What a golden covers

The image is `IPreviewScreen.WindowSize` plus a 24 px margin on every side, with the window pinned at
(24, 24) and opened with no title bar, resize, scrollbar or saved settings, so its rectangle covers
exactly `WindowSize`. The margin matches the previous renderer, so a re-baselined golden keeps its
canvas size and the diff shows only what the UI did. The window carries the kit's style push (a
preview calls `Kit.PushTheme` around its view), so controls draw in the plugin's palette; the pane
behind them is painted by `KitWindow` in the client, not by a view, so in a golden the window's own
background fill shows. Untouched pixels are always the same colour.

Frames are drawn until `TotalVtxCount` stops changing (3 minimum, 10 maximum) and the last one is
rasterised. The default font is added with no TTF from disk, which is what makes a golden portable.

## Details of this ImGui fork a maintainer will need

These are the shapes that are not in vanilla Dear ImGui and cost an afternoon to rediscover.

- **The font atlas has no single pixel pointer.** `ImFontAtlas.Textures` is an
  `ImVector<ImFontAtlasTexture>`; each entry carries `TexID`, `TexPixelsAlpha8` and `TexPixelsRGBA32`.
  Pixels come out per texture index through the extension method
  `fonts.GetTexDataAsRGBA32(index, ref byte* pixels, ref int width, ref int height)` — the parameters are
  `ref`, not `out`, so the locals must be initialised.
- **`TextureId` is an opaque 64-bit handle** (`ImTextureID.Handle`), not a pointer. A backend maps an
  atlas texture to a handle with `fonts.SetTexID(index, id)`; this host uses `index + 1`, so 0 keeps its
  ImGui meaning of "no texture" and a draw command's `TextureId` is matched straight back to an
  `AtlasTexture`. Nothing else needs a device.
- **`ImDrawList` arrives as a raw pointer** from `ImDrawData.CmdLists[i]`, so its buffers are reached
  with `list->CmdBuffer` / `list->VtxBuffer` / `list->IdxBuffer`, not the `ImDrawListPtr` properties.
- **Vertex colour is packed `ABGR`**, red in the lowest byte, alpha in the highest.
- **Indices are relative to the command's `VtxOffset`.** `ImGuiBackendFlags.RendererHasVtxOffset` is
  advertised, so ImGui never splits a list at 64k vertices and `VtxOffset` stays 0; the rasteriser adds
  it anyway so a large future screen stays correct.
- **Callbacks are the one thing not implemented.** A command with `UserCallback` is skipped; no preview
  screen registers one.

## Determinism

Everything that could move a pixel is pinned: 1/60 fixed delta, no ini file, no cursor, no clock
read by the harness, the default font, and a PNG encoder whose filter is always "none" and whose
compressor is the runtime's zlib. Comparison is byte equality, so upgrading .NET can move every golden
without a pixel changing — re-render with `--update`, look at the image, commit it.
