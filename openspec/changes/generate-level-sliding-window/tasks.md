## 1. Importer: dominant-color mode

- [x] 1.1 Add a `DownscaleMode { Average, DominantColor }` enum in `ImageLevelImporter`.
- [x] 1.2 Add a `BlockDominant` helper: given source `Color[]`, `w×h`, cell `(ox,oy,outW,outH)`, `map`, and `tolerance`, match each opaque pixel to a `ColorState`, tally counts (ignore `None`), and return the highest-count `ColorState` (or `None` if no matches). Tie-break deterministically by lowest enum value.
- [x] 1.3 Thread an optional `DownscaleMode mode = DownscaleMode.Average` param through `TryBuildLayoutFromFile`, `TryBuildLayout`, and `BuildFromReadable`.
- [x] 1.4 In `BuildFromReadable`'s oversize loop, branch per cell: `Average` → existing `BlockAverage`→`MatchState`; `DominantColor` → `BlockDominant`. Keep the within-`MaxSize` 1:1 path identical for both modes.

## 2. Editor: second generate button

- [x] 2.1 Add a `DownscaleMode mode = Average` parameter to `LevelEditorWindow.ImportImage` and pass it to the importer; existing `GenerateLevel`/`ImportImage` callers keep using `Average`.
- [x] 2.2 Add `GenerateLevelSlidingWindow()` that runs `ImportImage(DownscaleMode.DominantColor)` then `AutoSpawnItems()`.
- [x] 2.3 Add a toolbar button "Generate (Window)" next to "Generate Level", wired to `GenerateLevelSlidingWindow()`.

## 3. Verify

- [x] 3.1 Compile clean (no console errors); existing "Generate Level" still imports via average (regression).
- [x] 3.2 200×200 image (majority test): a window that is mostly color A with a few color B pixels → cell = A (whereas average could blend toward a third color).
- [x] 3.3 200×200 → grid is 50×50; 300×150 → 50×25 (aspect preserved) in window mode.
- [x] 3.4 Window with only transparent / unmatched pixels → cell = `None`.
- [x] 3.5 Determinism: generating the same image twice yields identical layouts (including a tie case).
- [x] 3.6 Image ≤ 50×50 in window mode → 1:1 result identical to average mode.
