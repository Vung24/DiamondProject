## Context

Board layout flows `LevelData → LevelLoader.Start → LevelBoardBuilder.Build` and builds the **entire** board at once: `BuildCells` creates one `BoardCell` per non-`None` cell, `SpawnItems` places gems (auto-locking when a gem's color matches its cell), `Board.SetBoardCells` + `RebuildCache` populate the `Dictionary<Vector2Int,BoardCell>` used by 8-directional BFS (`BoardBFS`).

Solvability is enforced by `ItemColorDistributor`:
- `TryDistribute(...)` — backtracking; assigns each item a color the cell does **not** accept, succeeds only if a full valid assignment exists (this is the "solvable" guarantee).
- `DistributeBestEffort(...)` — always succeeds, minimizes same-color placements; currently used by `AutoSpawnItems`.

There is **no explicit win-condition** today: `LevelManager.CompleteLevel()` exists but has no caller; completion is implicit (all gems locked / tray resolved). This feature must introduce explicit per-step completion detection.

Constraints: Unity 2D, `JsonUtility` serialization (no polymorphism, enums as int, missing keys keep field initializers), editor authoring via `LevelEditorWindow` partials.

## Goals / Non-Goals

**Goals:**
- Let a GD split one level into N sequential square sub-regions, persisted in JSON.
- Auto-partition the board into roughly-equal squares.
- Guarantee each step is solvable **within its own cells** (per-step `TryDistribute`).
- Play steps in order: build only the active step, advance on completion, finish the level after the last step.
- Full backward compatibility: a level with no/1 step behaves exactly as today.

**Non-Goals:**
- Per-step timer: the timer runs **continuously across the whole level** (single `GameUIManager` countdown spanning all steps); no per-step time budget.
- Non-square or arbitrary hand-drawn step regions (only auto square partition in v1).
- Carrying gems between steps via the tray — by design a step's gems are fully resolvable inside its own region, so the tray is **always empty when a step completes**; nothing is carried forward.
- New win/lose UI screens.

## Decisions

### D1 — Steps as regions over the existing single board array (not N separate boards)

Add `List<LevelStepData> steps` to `LevelData`, where each `LevelStepData` holds region bounds `{x, y, width, height}` and the play order is list order. The board `int[]` and `items` stay as the single source of truth; a step is a **view/filter** over them by region.

- **Why:** keeps the JSON and editor grid unchanged for the common case, avoids duplicating cell/item data, and makes "no steps" a trivial degenerate case (one implicit step covering the whole board).
- **Alternative considered:** each step carries its own `board[]`+`items[]` copy. Rejected — duplicates data, complicates editing a cell that "belongs" to a step, and risks region/board drift.

`LevelStepData` is `[Serializable]` with plain int fields so `JsonUtility` handles it. Absent `steps` ⇒ empty list ⇒ treated as single full-board step.

### D2 — Auto-partition into roughly-equal squares

Editor computes a grid of `rows × cols` sub-regions chosen so each is as square as possible and counts are balanced (sizes differ by ≤1 along each axis when not evenly divisible). For step count N the editor picks `cols = ceil(sqrt(N))`, `rows = ceil(N/cols)` then distributes leftover cells. GD picks N (or "auto" = derive N from board size, e.g. one step per ~`k×k` block).

- **Why:** matches the GD's stated mental model ("1 step = an n×n square", "phân cho đều"). Deterministic and previewable.
- **Alternative:** flood-fill/aesthetic partition. Rejected for v1 — non-deterministic and harder to validate.

### D3 — Per-step solvable color distribution

When splitting is enabled, generation runs the distributor **once per step region** over only that region's cells, using backtracking `TryDistribute`. If any step fails, generation reports which step failed instead of silently producing an unsolvable step.

- **Why:** a step must be cleared before the next loads, so global solvability is insufficient — solvability must hold per region. Reusing `TryDistribute` keeps one solvability definition.
- **Trade-off:** smaller regions have fewer cells, so the per-step constraint (items-per-color must equal accepting-cells-per-color within the region) is tighter and can fail where a whole-board distribution would succeed. The editor surfaces this as a validation warning (spec: "warns on an unsolvable step").
- **Consequence (tray):** because each step is fully solvable using only its own cells, no gem is ever stranded — the tray is guaranteed empty at step completion. There is therefore no cross-step tray carry to design; the tray is rebuilt fresh per step.

### D4 — Runtime builds one step at a time

`LevelBoardBuilder.Build` is refactored to build from a **region filter**: a new `BuildStep(LevelData, stepIndex)` constructs only cells/items inside that step's region (reusing existing `BuildCells`/`SpawnItems` with a region predicate), then `Board.SetBoardCells` + `RebuildCache` as today. A `LevelStepController` (new, or folded into `LevelLoader`) tracks the active step, subscribes to completion, and calls `BuildStep(next)` on advance; after the last step it invokes the existing completion path (`LevelManager.CompleteLevel`).

- **Why:** minimal change to the proven build path; each step is just a smaller board build. Destroying/rebuilding GameObjects between steps is acceptable (already done on level load via `ClearChildren`).
- **Alternative:** build all steps hidden and toggle visibility/active region. Rejected for v1 — more state, BFS would need region masking to avoid cross-step selection.

### D5 — Explicit per-step completion detection

Introduce a completion check scoped to the active step: the step is complete when every gem belonging to it is locked and no unlocked, placeable gem of that step remains (board or tray). The check fires after each successful placement/lock. This is the first explicit completion logic in the codebase; the whole-level (single-step) case reuses the same check.

- **Why:** the spec requires step-scoped completion; centralizing it also finally wires `CompleteLevel`.
- **Where:** `Board` already knows lock state (`Item.IsLockedInBoard`, `FindCompletableGem`). Add a lightweight "is current step cleared?" query and an event the step controller listens to.

## Risks / Trade-offs

- **[Tight per-step solvability]** Small regions may be unsolvable where the whole board was solvable. → Editor validation warns and identifies the failing step; GD can lower step count or repaint colors. Auto mode should prefer region sizes large enough to distribute the palette.
- **[Region vs. empty cells]** A square region may contain `None` cells (holes), making a step's effective cell count irregular. → Distribution and completion operate on **non-None cells within the region**, not raw region area.
- **[Tray semantics across steps]** Per-step solvability guarantees the tray is empty at step completion, so rebuilding the tray fresh per step discards nothing. If a step were authored unsolvable, a gem could be stranded in the tray and the step never completes → caught by editor per-step validation (D3 / spec "warns on an unsolvable step").
- **[Backward compatibility]** Old JSON lacks `steps`. → `JsonUtility` keeps the field initializer (empty list); loader treats empty as single full-board step. Verified path: no behavior change for existing levels.
- **[CompleteLevel had no caller]** Wiring it now may surface assumptions elsewhere. → Keep `CompleteLevel` behavior unchanged; only add the call site.

## Migration Plan

1. Add `LevelStepData` + `steps` to `LevelData` (additive, defaulted empty).
2. Editor: add toggle + step count + auto-partition + grid overlay + per-step validation.
3. Make generation/auto-spawn step-aware (per-region `TryDistribute`).
4. Refactor builder to `BuildStep`; add step controller + per-step completion + advance; wire `CompleteLevel` for the last step.
5. Existing levels (no `steps`) require no migration — they load as a single step.

Rollback: feature is gated by `steps` being empty; reverting the editor/runtime code leaves old non-split levels fully playable.

## Resolved Questions

- **Timer:** runs continuously across the whole level — one `GameUIManager` countdown spanning all steps, not reset or paused on advance. (Confirmed by GD.)
- **Tray carry:** none — per-step solvability guarantees the tray is empty when a step completes, so the tray is rebuilt fresh per step and nothing is carried forward. (Confirmed by GD.)

## Open Questions

- "Auto" step count heuristic: derive N from board dimensions (target block size `k`) — what default `k`?
- Visual/animation for transitioning between steps (instant rebuild vs. transition effect)?
