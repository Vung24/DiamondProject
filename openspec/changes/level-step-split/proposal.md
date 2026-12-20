## Why

Some boards are too large to play in one sitting and become tedious or visually cramped on screen. Game Designers want to break a large level into several smaller, sequential "steps" — each a self-contained square sub-region the player clears before the next appears. The hard constraint: because a step must be fully cleared before the next loads, **each step has to be solvable on its own**; the existing color randomizer guarantees solvability for a whole board but knows nothing about step boundaries, so naive splitting can produce an unsolvable step.

## What Changes

- Add a **Steps** option to the Level Editor: GD enables splitting and chooses how many steps a level is divided into (or "auto"). The editor auto-partitions the board into roughly equal square sub-regions.
- Persist step partitioning in the level JSON so a saved level replays the same way.
- Make color randomization **step-aware**: when a level is split, each step's items are distributed/solvable **within that step's cells only** (per-step backtracking), not globally.
- At runtime, play steps **sequentially**: build only the current step's board+items; when the player clears it (all that step's gems locked / tray of that step resolved), advance to the next step until the level is complete.
- Editor preview/validation: show step boundaries on the grid and warn if any step is not solvable.

## Capabilities

### New Capabilities
- `level-steps`: Splitting a level into sequential, individually-solvable square sub-regions — the data model for steps, the editor authoring/validation UX, step-aware solvable color distribution, and sequential runtime play with per-step completion and advance.

### Modified Capabilities
<!-- No existing openspec specs to modify; level editor/builder behavior is captured under the new capability. -->

## Impact

- **Data model**: `LevelData` gains an optional steps descriptor (count + per-step region/items, or a partition rule). New `LevelStepData` type. Backward compatible — a level with no steps plays exactly as today.
- **Editor**: `LevelEditorWindow` (settings UI, grid overlay, validation) and its `Actions`/`Data` partials; the auto-partition + per-step solvability check reuse `ItemColorDistributor`.
- **Runtime**: `LevelBoardBuilder` (build a single step instead of whole board), `Board`/`LevelLoader` (track current step, detect step completion, advance), `GameUIManager` interaction for per-step timer is out of scope here but noted.
- **Solvability**: `ItemColorDistributor.TryDistribute` invoked per step region rather than once for the board.
- **Files**: `LevelData.cs`, `LevelBoardBuilder.cs`, `LevelLoader.cs`, `Board.cs`, `LevelEditorWindow*.cs`. No third-party deps.
