## ADDED Requirements

### Requirement: Perceptual classify-then-vote generation

The system SHALL provide a generation pipeline that converts a source image into a board layout by (1) classifying every opaque source pixel to a label at full resolution, then (2) reducing each output cell by majority vote over those labels. The pipeline SHALL NEVER average pixel colors before matching. All color comparisons SHALL run in OKLab using squared Euclidean distance `dE2 = dL*dL + dA*dA + dB*dB`. This pipeline SHALL be available in addition to the existing average-color and dominant-color modes, leaving both of their behaviors unchanged.

#### Scenario: Cell takes the most-voted label

- **WHEN** a cell's source window has more opaque pixels classified to label A than to any other label and coverage is above threshold
- **THEN** the output cell is label A

#### Scenario: Sharp edges, no muddy intermediate colors

- **WHEN** two pure adjacent color regions meet along an anti-aliased edge
- **THEN** every cell resolves to one of the two regions' labels and no dynamic intermediate (blended) color is produced for the boundary

#### Scenario: Existing modes unchanged

- **WHEN** the average or dominant-color generation is triggered
- **THEN** it produces the same result as before this change, independent of the new pipeline

### Requirement: OKLab color conversion

The system SHALL convert pixels from sRGB to linear RGB (per channel, R/G/B only — alpha excluded) and then to OKLab using the standard OKLab matrices, and SHALL convert OKLab centroids back to sRGB for display colors. Negative cube-root inputs SHALL be guarded against (clamped to ≥ 0).

#### Scenario: Palette OKLab precomputed

- **WHEN** the pipeline runs
- **THEN** the OKLab values for every `BoardColorMap` entry are computed once per import and reused for all pixel comparisons

#### Scenario: Dynamic color display value round-trips

- **WHEN** a dynamic color centroid is created in OKLab
- **THEN** its stored display color is the OKLab→linear→sRGB conversion of that centroid

### Requirement: Fixed-palette match before clustering

For each opaque pixel the system SHALL first find the nearest `BoardColorMap` entry in OKLab. If `dE2 ≤ tolerance²` the pixel is assigned that fixed `ColorState` and excluded from clustering; otherwise the pixel's OKLab value (with its alpha as weight) is added to the unmatched set for k-means.

#### Scenario: Pixel within tolerance maps to defined color

- **WHEN** a pixel is within `tolerance` (OKLab) of a defined `BoardColorMap` color
- **THEN** it is assigned that `ColorState` and is not treated as a dynamic color

#### Scenario: Pixel outside tolerance becomes a clustering candidate

- **WHEN** a pixel is farther than `tolerance` from every defined color
- **THEN** it is added to the unmatched set used for k-means++

### Requirement: Deterministic k-means++ dynamic colors

The system SHALL cluster the unmatched OKLab colors using weighted k-means++ (weights = pixel alpha) seeded by a fixed seed, with `k ≤ ColorIds.Cap`, Lloyd iterations bounded by a max-iteration count, and convergence when total centroid movement falls below a small epsilon. Randomness SHALL use a seeded `System.Random` (never `UnityEngine.Random`). When the unmatched set exceeds a configured maximum, the system SHALL subsample it deterministically (fixed seed) before clustering. Results SHALL be reproducible across runs for the same input and parameters.

#### Scenario: Identical output across repeated runs

- **WHEN** the same image is generated five times with the same parameters
- **THEN** the resulting `layout` and `dynamicColors` are identical every time

#### Scenario: No unmatched pixels

- **WHEN** every opaque pixel matches a defined palette color within tolerance
- **THEN** no dynamic colors are produced

#### Scenario: Large unmatched set subsampled

- **WHEN** the unmatched pixel count exceeds the configured subsample maximum
- **THEN** clustering runs on a deterministic seeded sample and still yields reproducible centroids

### Requirement: Cluster post-processing and cap

The system SHALL drop clusters whose total weight is below a minimum-weight threshold (noise). If the number of effective clusters exceeds `ColorIds.Cap`, the system SHALL repeatedly merge the nearest centroid pair (OKLab) until the count equals `Cap` and SHALL set `capReached = true`. Remaining centroids SHALL be emitted as `DynamicColorEntry` values with ids `ColorIds.FromIndex(i)`, ordered deterministically (e.g. by ascending OKLab L).

#### Scenario: Cap enforced

- **WHEN** the image yields more distinct unmatched colors than `ColorIds.Cap`
- **THEN** the number of dynamic colors is at most `Cap` and `capReached` is true

#### Scenario: Noise cluster discarded

- **WHEN** a cluster's total weight is below the minimum-weight threshold
- **THEN** no dynamic color is created for it and its pixels snap to the nearest remaining label

### Requirement: Full-resolution label snapping

The label set SHALL be the used fixed-palette `ColorState` values plus the dynamic color ids, each with one OKLab representative point. Every opaque pixel (alpha ≥ `alphaEpsilon`) SHALL be assigned the nearest representative label in OKLab, so anti-aliased edge pixels snap fully to one side.

#### Scenario: Edge pixel snaps to nearest label

- **WHEN** an anti-aliased pixel lies between two labels
- **THEN** it is assigned whichever label is nearest in OKLab, not a blended value

### Requirement: Coverage-based transparency

For each output cell the system SHALL compute coverage as the sum of opaque-pixel alpha weights divided by the cell window's total pixel area. A cell SHALL be `ColorState.None` when coverage is below `coverageThreshold`; otherwise it SHALL be the argmax of the label votes. Pixels with alpha below `alphaEpsilon` SHALL be ignored for both votes and coverage weight. Vote ties SHALL break deterministically (default: smaller `ColorState` enum value wins).

#### Scenario: Mostly-empty cell becomes None

- **WHEN** a cell window's opaque coverage is below `coverageThreshold`
- **THEN** the output cell is `ColorState.None`

#### Scenario: Thin semi-transparent region preserved

- **WHEN** a cell has opaque coverage at or above `coverageThreshold`
- **THEN** the cell is set to the winning label rather than being eroded to `None`

#### Scenario: Deterministic vote tie

- **WHEN** two labels tie for the most votes in a cell
- **THEN** the same label (smaller enum value by default) is chosen every run

### Requirement: Output grid sizing preserved

The pipeline SHALL size the output grid identically to the existing importer: if the larger source dimension is within `MaxSize` the grid is 1:1 with the source; otherwise the larger dimension is capped at `MaxSize`, the smaller scales proportionally, and cell windows are non-overlapping (stride equals window size).

#### Scenario: Oversized image capped at MaxSize

- **WHEN** a 500×500 image is generated with `MaxSize` 50
- **THEN** the layout is 50×50 with non-overlapping 10×10 source windows per cell

#### Scenario: Small image is 1:1

- **WHEN** the source image fits within `MaxSize`
- **THEN** each output cell maps to exactly one source pixel

### Requirement: GenerateLevelFinal editor action

The Level Editor SHALL expose a toolbar button named `GenerateLevelFinal` that runs the OKLab pipeline and auto-spawns items, using the existing Source Image and Color Map inputs. This action SHALL be added alongside the existing "Generate Level" and "Generate (Window)" buttons without removing or altering them. New OKLab-specific parameters (e.g. coverage threshold, alpha epsilon, k-means seed) MAY be exposed in the editor settings.

#### Scenario: Final generation runs and auto-spawns

- **WHEN** the designer clicks `GenerateLevelFinal` with a valid source image and color map
- **THEN** the grid is populated using the OKLab pipeline and items are auto-spawned

#### Scenario: Existing generate buttons preserved

- **WHEN** the editor toolbar is shown
- **THEN** "Generate Level" and "Generate (Window)" remain present and behave exactly as before

#### Scenario: Output contract unchanged

- **WHEN** the OKLab pipeline finishes
- **THEN** it returns the existing `Result { layout, dynamicColors, capReached }` shape and `ImportImage()` / `AutoSpawnItems()` consume it without modification
