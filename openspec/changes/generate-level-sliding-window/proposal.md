## Why

The current oversize-image import (from `image-import-downscale`) downscales by **averaging** each block of source pixels into one color. Averaging blends distinct adjacent colors into an in-between color that can match a third `ColorState` or fall outside tolerance — bad for crisp pixel-art where a block should take the color that dominates it, not the blend. Designers want a second generation method that picks the **most frequent** color per block, and want both methods available side by side to compare results on the same image.

## What Changes

- Add a new Level Editor toolbar button **"Generate (Sliding Window)"** alongside the existing **"Generate Level"**. The existing average-based generation is unchanged.
- The new button generates a level by scanning an oversized source image with a non-overlapping sliding window (window size = source size / `MaxSize`, stride = window size; e.g. 200×200 → 4×4 window, 50 steps per axis → 50×50 grid). For each window it selects the **dominant `ColorState`** — the color that appears most often after matching window pixels against `BoardColorMap` at the current tolerance — and assigns it to the cell.
- Ties resolve deterministically; windows with no opaque/match-able pixels resolve to `None` (empty cell).
- Images already within `MaxSize` keep 1:1 behavior (one pixel per cell) for both methods.
- Both methods share the same UI inputs (Source Image, Color Map, Image Tolerance) so the designer can re-run each and compare the resulting grid.

## Capabilities

### New Capabilities
- `image-import`: Adds a majority/dominant-color downscale mode (sliding window) as an alternative to the existing average-color downscale, selectable from the Level Editor.

### Modified Capabilities
<!-- None: extends the image-import capability additively; no existing requirement behavior changes. -->

## Impact

- Code: [`ImageLevelImporter`](Assets/01Scripts/Level/ImageLevelImporter.cs) — add a dominant-color (mode) aggregation path next to the existing average path, selected via a downscale-mode parameter; existing average entry points keep their signatures/behavior.
- Code: [`LevelEditorWindow`](Assets/Editor/LevelEditorWindow.cs) — add the new toolbar button that runs import in sliding-window mode then auto-spawns items, mirroring the existing `GenerateLevel` flow.
- No data-model, serialization, or `BoardColorMap` changes; `MatchState` and `LevelData` are unchanged.
