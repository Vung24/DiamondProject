## 1. Importer core: make the cap configurable

- [x] 1.1 In `ImageLevelImporter`, add `maxSize` parameter to `TargetSize`: `TargetSize(int w, int h, int maxSize, out int outW, out int outH)`, using `maxSize` in place of the `MaxSize` const; keep the ≥1 clamp on both outputs.
- [x] 1.2 Keep `public const int MaxSize = 50;` as the default value (no longer used directly inside `TargetSize`).

## 2. OKLab pipeline (GenerateLevelFinal)

- [x] 2.1 Add `public int maxSize = MaxSize;` to `OklabOptions`.
- [x] 2.2 In `BuildOklab`, pass `opt.maxSize` into the `TargetSize` call (line ~443). Clamp to ≥1 if `opt.maxSize <= 0` (fall back to `MaxSize`).

## 3. Average / DominantColor pipeline

- [x] 3.1 Add optional `int maxSize = MaxSize` parameter to `Build`, and thread it into its `TargetSize` call (line ~97).
- [x] 3.2 Add the same optional `int maxSize = MaxSize` parameter to `TryBuildLayout` and `TryBuildLayoutFromFile`, forwarding it to `Build`.

## 4. Level Editor UI

- [x] 4.1 Add a `targetSize` int field to `LevelEditorWindow` (default `MaxSize`), alongside the other import settings (which are plain in-window fields, not EditorPrefs-persisted).
- [x] 4.2 Draw a "Target Size" `IntField` (clamped `Mathf.Max(1, ...)`) in the import settings UI so it applies to both Image Import and Final (OKLab) Import.
- [x] 4.3 In `ImportImage`, pass `targetSize` to `TryBuildLayoutFromFile` / `TryBuildLayout`.
- [x] 4.4 In `ImportImageOklab`, set `opt.maxSize = targetSize` when building `OklabOptions`.

## 5. Verify

- [ ] 5.1 Confirm no Unity compile errors (e.g. via `mcp__coplay-mcp__check_compile_errors`). NOTE: Unity Editor not running at the DiamondPuzzle root during apply — static check passed (all call sites updated, changes are non-breaking default params). Needs in-editor confirmation.
- [ ] 5.2 Import a large image with target 50 and confirm output matches pre-change behavior (default unchanged). NOTE: requires running editor + image asset.
- [ ] 5.3 Import the same image with a smaller target (e.g. 20) and confirm the board is capped at that size with preserved aspect ratio, in both pipelines. NOTE: requires running editor + image asset.
