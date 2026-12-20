## Why

The level editor's image importer hard-rejects any source image larger than 50×50 with an error (`Image {w}x{h} exceeds 50x50`). This forces designers to manually pre-resize art in an external tool before importing, and prevents using normal-resolution reference images (e.g. a 200×200 or 1000×1000 pixel-art / photo) directly. Downscaling the source into the board grid in-engine removes that manual step and makes any image importable.

## What Changes

- When a source image exceeds the max board size, **downscale it to fit** instead of erroring. The image is divided into a grid of at most `MaxSize × MaxSize` cells; each board cell averages the block of source pixels mapped to it, and the averaged color is matched against the `BoardColorMap` tolerance (matching happens after averaging, not per-pixel).
- Preserve aspect ratio: a 200×200 image maps to 50×50 (4×4 px per cell); a non-square image keeps proportions and only the larger dimension is capped at `MaxSize`.
- Images already within `MaxSize` keep current 1:1 behavior (no averaging, no quality change).
- Transparent pixels are excluded from a cell's average; a cell that is mostly transparent resolves to `None` (empty), matching today's per-pixel transparency rule.
- The "exceeds size" error path is removed for the oversize case; an error is only surfaced if the image cannot be decoded.

## Capabilities

### New Capabilities
- `image-import`: Converting a source image into a board layout (`ColorState[,]`) via `BoardColorMap`, including how oversized images are downscaled (block-averaged) into the board grid before color matching.

### Modified Capabilities
<!-- None: no prior spec exists for image import; this capability is newly captured. -->

## Impact

- Code: [`ImageLevelImporter`](Assets/01Scripts/Level/ImageLevelImporter.cs) — `BuildFromReadable` gains a downscale/block-average path; `MaxSize` becomes the target grid cap rather than a hard reject threshold.
- Behavior: `LevelEditorWindow.ImportImage` no longer shows the "exceeds 50x50" dialog for large images; resulting grid is capped at `MaxSize`.
- No data-model or serialization changes; `BoardColorMap.MatchState` and `LevelData` are unchanged.
