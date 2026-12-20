## Context

`ImageLevelImporter.BuildFromReadable` currently maps the source image 1:1 — `layout[x,y] = map.MatchState(readable.GetPixel(x,y), tolerance)` — and rejects anything where `width > MaxSize || height > MaxSize`. `MaxSize` is 50. Matching is per source pixel via `BoardColorMap.MatchState`, which already skips pixels with `alpha < 0.5` (→ `None`) and finds the nearest entry within tolerance.

The importer decodes original file bytes into a `Texture2D` with `FilterMode.Point` specifically to avoid Unity's bilinear filtering muddying colors, so any downscaling must be done explicitly in our code, not by GPU/import filtering. This change adds an explicit block-average downscale step before matching, only on the oversize path.

## Goals / Non-Goals

**Goals:**
- Accept images of any size by downscaling into a board grid capped at `MaxSize × MaxSize`.
- Average a block of source pixels per cell, then match the aggregate color once (matching after averaging).
- Preserve aspect ratio; cap only the larger dimension at `MaxSize`.
- Keep existing 1:1 behavior and color fidelity for images already within `MaxSize`.
- Keep transparency semantics: transparent pixels excluded from the average; an all-transparent block → `None`.

**Non-Goals:**
- No change to `BoardColorMap.MatchState`, `LevelData`, or serialization.
- No gamma-correct / perceptual averaging — simple linear RGB average of opaque pixels is sufficient for this art style.
- No UI controls for choosing target size or filter mode (uses the existing `MaxSize`).
- No upscaling of small images.

## Decisions

### Compute target dimensions by aspect-preserving fit
Given source `w×h`, if `w <= MaxSize && h <= MaxSize` keep `w×h` (existing path). Otherwise compute `scale = MaxSize / max(w, h)` and `outW = max(1, round(w*scale))`, `outH = max(1, round(h*scale))`. This caps the larger side at `MaxSize` and keeps proportions. Alternative considered: always force `MaxSize × MaxSize` (square) — rejected because it distorts non-square art.

### Map each output cell to a source block and average opaque pixels
For output cell `(ox, oy)`, the source block spans `x ∈ [floor(ox*w/outW), floor((ox+1)*w/outW))` and `y` likewise. Accumulate `r,g,b` over pixels with `alpha >= 0.5`, divide by the opaque count to get the cell color (alpha set to 1 when any opaque pixel exists). If the opaque count is 0, the cell is `None` directly (skip matching). Otherwise call the existing `map.MatchState(avgColor, tolerance)`.

This guarantees matching is performed once per cell on the aggregate, satisfying the spec, and reuses the transparency rule already in `MatchState` while also handling the "mostly transparent block" case explicitly. Alternative considered: nearest-pixel (pick the block's center pixel) — rejected because it discards information and reintroduces aliasing that averaging removes.

### Single readable texture, batch `GetPixels`
Read the whole texture once via `readable.GetPixels()` into a `Color[]` and index into it, rather than calling `GetPixel(x,y)` per source pixel (which is far slower for large blocks across a 1000×1000 image). The 1:1 path can keep `GetPixels` indexing too for uniformity.

### Keep `MaxSize` as the cap, drop the oversize error
`MaxSize` changes meaning from "hard limit (reject above)" to "target grid cap". The `Image WxH exceeds MaxSizexMaxSize` error is removed; decode failure and missing-map errors remain.

## Risks / Trade-offs

- [Very large source (e.g. 4000×4000) decodes into a large `Texture2D` and `Color[]` before downscale, costing memory/time at import] → Acceptable for an editor-only, designer-triggered action; averaging is O(pixels) single pass. Can add an upper safety bound later if needed.
- [Block averaging blends distinct adjacent colors at boundaries, producing a midpoint color that may match a third `ColorState` or fall outside tolerance → `None`] → Inherent to downscaling; designers tune `tolerance` and source art. Documented behavior, not a defect.
- [Rounding of `outW/outH` can yield e.g. 50×38 for a 1000×760 image] → Intended (aspect preserved); spec only requires neither dimension exceed `MaxSize`.

## Migration Plan

Pure editor-tooling code change in `ImageLevelImporter`; no assets or saved levels affected. Rollback is reverting the file. No data migration.
