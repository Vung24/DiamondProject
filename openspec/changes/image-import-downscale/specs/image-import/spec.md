## ADDED Requirements

### Requirement: Image-to-board conversion

The system SHALL convert a source image into a board layout (`ColorState[,]`) by matching each board cell's color against the `BoardColorMap` within the configured tolerance.

#### Scenario: Decodable image within max size

- **WHEN** a source image with both dimensions less than or equal to `MaxSize` is imported with a valid `BoardColorMap`
- **THEN** the system produces a layout whose width and height equal the image's pixel dimensions
- **AND** each cell's color is the matched `ColorState` for the corresponding source pixel

#### Scenario: Image cannot be decoded

- **WHEN** the source file bytes cannot be decoded as an image
- **THEN** the system returns failure with a decode error and produces no layout

#### Scenario: Missing color map

- **WHEN** an import is attempted with no `BoardColorMap` assigned
- **THEN** the system returns failure with a "no color map" error and produces no layout

### Requirement: Oversized images are downscaled to the board grid

When a source image exceeds `MaxSize` in either dimension, the system SHALL downscale it into a board grid of at most `MaxSize × MaxSize` cells rather than rejecting it. Each output cell's color SHALL be computed from the block of source pixels mapped to that cell, and color matching against `BoardColorMap` SHALL be performed on the per-cell aggregate color, not on individual source pixels.

#### Scenario: Square image larger than max

- **WHEN** a 200×200 image is imported and `MaxSize` is 50
- **THEN** the resulting layout is 50×50
- **AND** each cell aggregates the 4×4 block of source pixels that maps to it before color matching

#### Scenario: Aspect ratio is preserved

- **WHEN** a non-square image larger than `MaxSize` is imported
- **THEN** the larger dimension is capped at `MaxSize` and the smaller dimension is scaled proportionally
- **AND** neither output dimension exceeds `MaxSize`

#### Scenario: Very large image

- **WHEN** a 1000×1000 image is imported and `MaxSize` is 50
- **THEN** the resulting layout is 50×50 with each cell aggregating its 20×20 source block

### Requirement: Per-cell color aggregation excludes transparency

When aggregating a block of source pixels into a single cell color, the system SHALL ignore fully/mostly transparent pixels in the average. A cell whose mapped block has no sufficiently opaque pixels SHALL resolve to `ColorState.None` (empty cell).

#### Scenario: Block with mixed opacity

- **WHEN** a cell's source block contains both opaque and transparent pixels
- **THEN** the aggregate color is the average of only the opaque pixels
- **AND** the result is matched against `BoardColorMap` tolerance

#### Scenario: Fully transparent block

- **WHEN** a cell's source block is entirely transparent
- **THEN** the cell resolves to `ColorState.None`

### Requirement: Small images keep 1:1 fidelity

For images already within `MaxSize`, the system SHALL preserve the existing one-pixel-per-cell behavior with no block averaging.

#### Scenario: Image at or below max size is unchanged

- **WHEN** an image whose dimensions are within `MaxSize` is imported
- **THEN** each cell maps to exactly one source pixel with no averaging applied
