## Why

The current image→level importer averages block colors in sRGB space and matches with RGB Euclidean distance, which produces muddy "fake" colors at anti-aliased edges, perceptually wrong color matches, and order-dependent (non-deterministic) greedy clustering. A perceptually-correct pipeline (classify-then-vote in OKLab with k-means++) gives sharp edges, stable output, and truer colors. We want to add this as a new, separate generation path so designers can A/B it against the two existing methods before we retire them.

## What Changes

- Add a new OKLab-based import pipeline: classify every full-res pixel to a label, then reduce each output cell by voting on labels (never averaging colors before matching). All color math runs in OKLab.
- Replace RGB-greedy clustering with deterministic, seeded **k-means++** over unmatched colors (palette match still done first against `BoardColorMap`).
- Use **coverage-based transparency** (a cell is `None` only if opaque pixel coverage < threshold) instead of average-alpha thresholding.
- Add a new Level Editor toolbar button **`GenerateLevelFinal`** that runs this new pipeline and auto-spawns items.
- Keep the existing two generation methods (`GenerateLevel` / average, `GenerateLevelSlidingWindow` / dominant-color) and their buttons **unchanged** — do not remove them yet.
- Preserve the public `ImageLevelImporter.Result { layout, dynamicColors, capReached }` contract so `ImportImage()` / `AutoSpawnItems()` need no behavioral change.

## Capabilities

### New Capabilities
- `image-import-oklab`: Perceptual (OKLab) image-to-board generation — full-res classify, seeded k-means++ for dynamic colors, vote-on-label reduction, coverage-based transparency, and a dedicated `GenerateLevelFinal` editor action exposed alongside the existing generators.

### Modified Capabilities
<!-- None. The two existing generation methods and their behavior are intentionally left unchanged. -->

## Impact

- `Assets/01Scripts/Level/ImageLevelImporter.cs` — new OKLab pipeline (new public method/mode) added; existing Average/DominantColor paths untouched.
- `Assets/Editor/LevelEditorWindow.cs` — new `GenerateLevelFinal` toolbar button; existing buttons unchanged.
- `Assets/Editor/LevelEditorWindow.Actions.cs` — new `GenerateLevelFinal()` action + import wiring; existing actions unchanged.
- Reuses `BoardColorMap`, `ColorIds` (Cap/DynamicBase), `DynamicColorEntry`, `MaxSize`, and existing editor params (tolerance, color map, source image). May add a few new exposed params (coverage threshold, alpha epsilon, k-means seed).
- No change to runtime `LevelLoader` / board generation; output remains `ColorState[,]` + dynamic colors.
