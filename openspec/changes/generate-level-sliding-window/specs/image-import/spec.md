## ADDED Requirements

### Requirement: Sliding-window dominant-color generation

The system SHALL provide a downscale mode that converts an oversized source image into a board layout by selecting, for each output cell, the **dominant `ColorState`** of the corresponding source window — the `ColorState` that the most source pixels in that window match against `BoardColorMap` at the current tolerance. This mode SHALL be available in addition to the existing average-color mode, without changing the average mode's behavior.

#### Scenario: Window takes the most frequent color

- **WHEN** an oversized image is generated in sliding-window mode and a window's pixels match more often to color A than to any other `ColorState`
- **THEN** the output cell for that window is color A

#### Scenario: Window size derives from MaxSize

- **WHEN** a 200×200 image is generated in sliding-window mode and `MaxSize` is 50
- **THEN** the layout is 50×50 and each cell's window is the 4×4 block of source pixels at the matching position (stride equals window size, non-overlapping)

#### Scenario: Aspect ratio preserved

- **WHEN** a non-square oversized image is generated in sliding-window mode
- **THEN** the larger dimension is capped at `MaxSize`, the smaller scales proportionally, and neither output dimension exceeds `MaxSize`

### Requirement: Dominant-color tie-breaking and empty windows

When selecting the dominant color, the system SHALL ignore pixels that are transparent or match no `ColorState` within tolerance. A window with no matching pixels SHALL resolve to `ColorState.None`. Ties between two or more colors with the same highest count SHALL resolve deterministically (stable for the same input).

#### Scenario: Window with no matchable pixels

- **WHEN** a window contains only transparent pixels or pixels outside tolerance for every color
- **THEN** the output cell is `ColorState.None`

#### Scenario: Deterministic tie

- **WHEN** two colors tie for the most frequent in a window
- **THEN** the same color is chosen every time the same image is generated

### Requirement: Sliding-window mode available from the Level Editor

The Level Editor SHALL expose the sliding-window generation as a separate action from the existing average-based generation, using the same Source Image, Color Map, and tolerance inputs, so a designer can run either and compare the resulting grid.

#### Scenario: Separate generate action

- **WHEN** the designer triggers the sliding-window generate action with a valid source image and color map
- **THEN** the grid is populated using dominant-color downscale and items are auto-spawned, leaving the average-based generate action unchanged and still available

#### Scenario: Small image unchanged

- **WHEN** the source image is within `MaxSize` and sliding-window generate is triggered
- **THEN** each cell maps to exactly one source pixel (1:1), identical to the average mode for that size
