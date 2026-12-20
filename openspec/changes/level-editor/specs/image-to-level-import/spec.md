## ADDED Requirements

### Requirement: Board color map asset
The system SHALL provide a `BoardColorMap` ScriptableObject that maps each `ColorState` to a single reference color (hex). This map MUST be the shared source of truth for both image import and the editor's cell color rendering.

#### Scenario: Lookup color by state
- **WHEN** a `ColorState` is looked up in the map
- **THEN** its configured reference color is returned

#### Scenario: Match a pixel color to nearest state
- **WHEN** a pixel color is matched against the map
- **THEN** the `ColorState` whose reference color is closest (within a configurable tolerance) is returned, or `None` when no entry is within tolerance

### Requirement: Import level layout from image
The system SHALL import an `n×n` source image (up to 25×25 pixels) and produce a board layout by reading each pixel's color and resolving it to a `ColorState` via the `BoardColorMap`. The resulting layout MUST set the grid size to the image dimensions.

#### Scenario: Pixel maps to board cell
- **WHEN** a pixel resolves to a non-`None` `ColorState`
- **THEN** the corresponding grid cell is assigned that board color

#### Scenario: Background pixel yields empty cell
- **WHEN** a pixel is transparent or matches no map entry within tolerance
- **THEN** the corresponding grid cell has no board (`ColorState.None`)

#### Scenario: Oversized image rejected
- **WHEN** the selected image exceeds 25×25 pixels
- **THEN** the import is rejected with a message and the working grid is unchanged

#### Scenario: Image orientation aligns with grid
- **WHEN** an image is imported
- **THEN** pixel rows/columns map to grid coordinates consistently so the on-screen result matches the picture's orientation
