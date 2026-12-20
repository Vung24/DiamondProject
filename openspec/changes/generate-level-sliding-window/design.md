## Context

After `image-import-downscale`, `ImageLevelImporter.BuildFromReadable` downscales oversized images by **block-averaging** opaque pixels per cell, then calling `BoardColorMap.MatchState` once. The editor's `GenerateLevel` → `ImportImage` → `AutoSpawnItems` flow uses this path. This change adds a second aggregation strategy — **dominant `ColorState`** (mode/majority) per window — exposed as a separate "Generate (Sliding Window)" button, while leaving the average path untouched so designers can compare.

The "sliding window" for a 200×200 → 50×50 reduction uses a 4×4 window with stride 4 (non-overlapping), i.e. the same block partition the average path already computes via `TargetSize`/block bounds. The novelty is the per-window aggregation: majority vote of matched colors instead of mean color.

## Goals / Non-Goals

**Goals:**
- Add a dominant-color downscale that, per window, matches each opaque pixel to a `ColorState` (current tolerance) and picks the most frequent one.
- Reuse existing `TargetSize` and block-bounds math so both modes produce the same grid dimensions and window placement.
- Surface it as an additive Level Editor button; keep `GenerateLevel`/`ImportImage` (average) byte-for-byte unchanged in behavior.
- Deterministic results (including tie-breaks) for reproducible levels.

**Non-Goals:**
- No overlapping windows / stride ≠ window size. "Sliding" here means stepping window-by-window across the image (50 steps), not a 1-px sliding convolution.
- No new UI inputs (reuse Source Image, Color Map, Tolerance).
- No change to average mode, `BoardColorMap`, `LevelData`, or 1:1 small-image behavior.
- No raw-color quantization/histogram of continuous colors — frequency is counted over matched `ColorState`s, which is what the palette cares about and what "most frequent color" means for the board.

## Decisions

### Aggregation = majority vote over matched ColorStates
For each window, run `MatchState(pixel, tolerance)` per opaque pixel and tally counts per resulting `ColorState`, ignoring `None`. The cell becomes the `ColorState` with the highest count; if all pixels are transparent or matched `None`, the cell is `None`.

Rationale: This is robust and directly means "the color that appears most" in board terms, and it uses the current tolerance exactly as the rest of the importer does. Alternative considered — find the modal *raw* RGB then `MatchState` once: rejected because continuous photo colors rarely repeat, requiring arbitrary quantization bins; pixel-art benefits are identical with the simpler ColorState-vote.

Trade-off vs average: majority preserves the dominant crisp color at block boundaries (no blended midpoint), but loses sub-block detail when a window is evenly split — which is exactly why both modes are offered.

### Add a `DownscaleMode { Average, DominantColor }` parameter
Thread an optional mode through the public `TryBuildLayoutFromFile` / `TryBuildLayout` (default `Average`) into `BuildFromReadable`, which branches per cell to either the existing `BlockAverage`→`MatchState` or a new `BlockDominant`. Default `Average` keeps every current caller unchanged.

Alternative considered: a wholly separate `TryBuildMajorityLayout` method duplicating the loop — rejected to avoid copy-pasting the dimension/branch logic; a mode enum keeps one downscale loop.

### Deterministic tie-break
Tally into a structure iterated in a fixed order (e.g. by ascending `ColorState` enum value). On equal highest count, the lowest enum value wins. This makes the same image always yield the same level.

### Editor: new button mirrors GenerateLevel
Add `GenerateLevelSlidingWindow()` that calls `ImportImage(DownscaleMode.DominantColor)` then `AutoSpawnItems()`, and a toolbar button "Generate (Window)". `ImportImage` gains a mode argument (default Average) so the existing button keeps calling it with no change.

## Risks / Trade-offs

- [Per-pixel `MatchState` over a full window is O(window pixels × palette size); for 1000×1000 that's 1e6 matches × ~12 colors] → Editor-only, one-shot designer action; acceptable. Average mode does the same per-pixel scan to sum, so cost is comparable.
- [Evenly-split windows pick one color and drop the other, looking blockier than average] → Intended; that is the comparison the designer wants. Both buttons remain.
- [Tie-break by enum order biases toward lower-valued colors on exact ties] → Rare on real images; documented and deterministic, which is the requirement.

## Migration Plan

Additive editor-tooling change in `ImageLevelImporter` and `LevelEditorWindow`. No assets, saved levels, or existing call sites change (mode defaults to Average). Rollback = revert both files.
