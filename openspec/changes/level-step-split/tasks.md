## 1. Data model

- [x] 1.1 Add `[Serializable] LevelStepData { int x, y, width, height; }` to `LevelData.cs`
- [x] 1.2 Add `public List<LevelStepData> steps = new List<LevelStepData>();` to `LevelData`
- [x] 1.3 Add `LevelData` helpers: `bool IsSplit` (steps.Count > 1), `IEnumerable<Vector2Int> CellsInStep(int i)` returning non-None cells inside a step region, and `IEnumerable<ItemEntry> ItemsInStep(int i)`
- [x] 1.4 Verify backward compat: a JSON without `steps` deserializes to an empty list (JsonUtility keeps the field initializer)

## 2. Auto-partition helper

- [x] 2.1 Add a partition utility (e.g. `LevelStepPartitioner`) that, given board width/height and step count N, returns N balanced square-ish regions (cols=ceil(sqrt(N)), rows=ceil(N/cols), leftover distributed so sizes differ by ≤1 per axis)
- [x] 2.2 Add an "auto N" heuristic deriving step count from board size (target block size k); expose k as a constant for now
- [x] 2.3 Unit-sanity: regions cover the board with no overlap and no gaps

## 3. Editor authoring

- [x] 3.1 Add editor state: `bool splitEnabled`, `int stepCount`, `bool autoStepCount` in `LevelEditorWindow.cs`
- [x] 3.2 Add UI controls (toggle + step count int/"auto") in `DrawSettings`, near Difficulty
- [x] 3.3 On change, recompute step regions via the partitioner and store them
- [x] 3.4 Draw step boundaries + play-order labels as a grid overlay in `LevelEditorWindow.Grid.cs`
- [x] 3.5 Reset split state in `NewLevel` (disabled, count default)

## 4. Persistence

- [x] 4.1 `ToLevelData`: write `steps` (computed regions) when split is enabled; empty list otherwise
- [x] 4.2 `FromLevelData`: restore `splitEnabled`/`stepCount` and regions from `data.steps`

## 5. Per-step solvable generation

- [x] 5.1 Refactor `AutoSpawnItems` (and generation paths) to run color distribution **per step region** when splitting is enabled, using `ItemColorDistributor.TryDistribute` over only that region's cells
- [x] 5.2 Fall back to whole-board distribution when not split (unchanged behavior)
- [x] 5.3 Return/collect per-step success so the caller knows which step failed

## 6. Editor validation

- [x] 6.1 In `LevelEditorWindow.Validation.cs`, add a per-step solvability check (each step's items vs. its accepting cells)
- [x] 6.2 Surface a warning identifying any unsolvable step; block "valid save" state for that case

## 7. Runtime: build one step

- [x] 7.1 Refactor `LevelBoardBuilder` so `BuildCells`/`SpawnItems` accept a region predicate; add `BuildStep(LevelData data, int stepIndex)`
- [x] 7.2 Make `Build(LevelData)` delegate to `BuildStep(data, 0)` (single full-board step when not split)
- [x] 7.3 Ensure `Board.SetBoardCells` + `RebuildCache` run per step build; clear previous step's cells/items first

## 8. Runtime: sequential play & completion

- [x] 8.1 Add per-step completion query in `Board` (all step gems locked AND no unlocked placeable gem of the step remains), scoped to the active step
- [x] 8.2 Emit a completion event/callback when the active step clears
- [x] 8.3 Add a step controller (new component or in `LevelLoader`) tracking the active step index, listening for completion, and calling `BuildStep(next)`
- [x] 8.4 After the last step completes, invoke the existing completion path (`LevelManager.CompleteLevel`)
- [x] 8.5 Non-split levels: the single step completing triggers the same completion path

## 9. Verification (manual — requires Unity Editor open)

- [ ] 9.1 Author a split level in the editor, confirm regions/overlay and that save→load restores steps
- [ ] 9.2 Confirm each step is generated solvable; force an unsolvable case and confirm the warning
- [ ] 9.3 Play a split level: step 1 builds, clears, advances to step 2, … last step completes the level
- [ ] 9.4 Regression: an existing non-split level loads and plays unchanged
