## ADDED Requirements

### Requirement: Configurable import target grid size

The image importer SHALL accept a caller-supplied maximum target grid dimension that caps the output board size, replacing the fixed `MaxSize = 50` constant. The cap SHALL apply identically to both the Average/DominantColor pipeline and the OKLab (`GenerateLevelFinal`) pipeline. When no target is supplied, the importer SHALL default to 50 so existing callers and output are unchanged.

#### Scenario: Caller requests a smaller target than the default

- **WHEN** a 200×200 source image is imported with a target cap of 20
- **THEN** the resulting layout is at most 20×20 (the larger dimension capped at 20)
- **AND** aspect ratio is preserved

#### Scenario: No target supplied falls back to the default

- **WHEN** an image is imported without specifying a target size
- **THEN** the importer uses 50 as the cap, producing the same output as before this change

### Requirement: Aspect-ratio-preserving downscale to the target

When a source image is larger than the requested target cap in either dimension, the importer SHALL fit it to the cap on its larger dimension and scale the other dimension proportionally, with each output cell aggregating the block of source pixels mapped to it (block-average for the Average path, label-vote for the OKLab path). Both output dimensions SHALL be at least 1.

#### Scenario: Non-square image keeps proportions

- **WHEN** a 400×200 source image is imported with a target cap of 40
- **THEN** the layout is 40×20 (larger dimension capped, other scaled proportionally)

#### Scenario: Source already within the cap is not resampled

- **WHEN** a 16×16 source image is imported with a target cap of 50
- **THEN** the layout is 16×16 mapped 1:1 with no block aggregation or quality change

#### Scenario: Extreme downscale never collapses a dimension to zero

- **WHEN** a 1000×10 source image is imported with a target cap of 50
- **THEN** the layout is 50×1 (the small dimension clamped to a minimum of 1)

### Requirement: Target size exposed in the Level Editor

The Level Editor import UI SHALL expose the target grid size so a designer can change it before generating, and SHALL pass the chosen value into both the Image Import and Final (OKLab) Import actions.

#### Scenario: Designer changes the target before generating

- **WHEN** a designer sets the target size field to 25 and runs Generate (Image Import or Final OKLab)
- **THEN** the generated board is capped at 25 in its larger dimension
