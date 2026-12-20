## ADDED Requirements

### Requirement: Level step data model

A `LevelData` SHALL be able to declare an ordered list of steps. Each step SHALL define a rectangular region of the board (origin `x,y` plus `width,height`) and SHALL own the subset of cells and items that fall inside that region. A level with zero or one step SHALL behave identically to a non-split level (full backward compatibility).

#### Scenario: Level without steps

- **WHEN** a level JSON has no steps declared (or `stepCount <= 1`)
- **THEN** the level loads and plays as a single board exactly as before the feature existed

#### Scenario: Steps partition the board without overlap

- **WHEN** a level declares N steps
- **THEN** every non-empty board cell belongs to exactly one step and no two step regions overlap

#### Scenario: Steps persist across save/load

- **WHEN** a GD saves a split level and later loads it
- **THEN** the same step count, regions, and per-step item assignments are restored

### Requirement: Editor step authoring

The Level Editor SHALL provide a toggle to enable splitting and a control to choose the number of steps (or an "auto" mode). When enabled, the editor SHALL auto-partition the board into roughly equal square sub-regions and SHALL keep partitioning balanced (step regions differ in size by at most one cell row/column where the board does not divide evenly).

#### Scenario: GD enables splitting and picks step count

- **WHEN** a GD enables the Steps toggle and sets the step count to N
- **THEN** the editor partitions the board into N roughly-equal square regions and assigns each cell/item to its containing step

#### Scenario: Step boundaries are visible

- **WHEN** splitting is enabled in the editor
- **THEN** the grid overlay visually distinguishes the step regions and their play order

### Requirement: Per-step solvability

When a level is split, color randomization SHALL guarantee solvability **within each step independently**: the item colors assigned to a step's cells SHALL be solvable using only that step's cells (per-step backtracking distribution), because a step must be fully cleared before the next loads. As a direct consequence, no gem SHALL be left in the tray when a step completes — every gem of a step resolves into that step's cells.

#### Scenario: Tray is empty when a step completes

- **WHEN** the player completes a step
- **THEN** the tray holds no gems (all of the step's gems are locked into that step's cells) and nothing is carried into the next step

#### Scenario: Generated split level is per-step solvable

- **WHEN** the editor generates/auto-spawns items for a split level
- **THEN** for every step, the item-to-cell color distribution is solvable using only that step's cells

#### Scenario: Editor warns on an unsolvable step

- **WHEN** any step cannot be made solvable within its own region
- **THEN** the editor surfaces a validation warning identifying the offending step and the level cannot be silently saved as valid

### Requirement: Sequential runtime play

At runtime a split level SHALL build and present only the current step's board, cells, and items. The player SHALL clear the current step before any later step becomes playable; steps SHALL advance in declared order.

#### Scenario: First step loads on level start

- **WHEN** a split level starts
- **THEN** only step 1's region (cells + items) is built and playable

#### Scenario: Advancing to the next step

- **WHEN** the player completes the current step
- **THEN** the next step's board is built and presented, and the previous step's region is no longer active

#### Scenario: Level completes after the last step

- **WHEN** the player completes the final step
- **THEN** the level is marked complete (the same completion path as a non-split level)

### Requirement: Per-step completion detection

A step SHALL be considered complete when all of that step's gems are locked into accepting cells and no unlocked gem belonging to the step remains placeable. Completion detection SHALL be scoped to the active step only.

#### Scenario: Step counted complete only when its gems are all resolved

- **WHEN** every gem belonging to the active step is locked and none remain unlocked in board or tray for that step
- **THEN** the step is reported complete and triggers advance

#### Scenario: Partial progress does not advance

- **WHEN** at least one gem of the active step is still unlocked/placeable
- **THEN** the step is not complete and no advance occurs
