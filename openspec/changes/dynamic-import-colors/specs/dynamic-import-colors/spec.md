## ADDED Requirements

### Requirement: Capture out-of-tolerance pixels as dynamic colors
When importing an image, the system SHALL collect pixels whose color does not match any defined board color within tolerance (currently dropped as empty) and turn them into dynamic colors instead of discarding them. Transparent pixels (alpha below threshold) MUST still be treated as empty.

#### Scenario: Unmatched pixel becomes a dynamic color
- **WHEN** an opaque pixel's color is beyond tolerance of every `BoardColorMap` entry
- **THEN** that pixel's cell is assigned a dynamic color (not left empty)

#### Scenario: Defined colors are unaffected
- **WHEN** a pixel matches a defined board color within tolerance
- **THEN** it maps to that defined `ColorState` as before (no dynamic color created)

#### Scenario: Transparent stays empty
- **WHEN** a pixel is transparent (alpha below threshold)
- **THEN** its cell is empty and no dynamic color is created

### Requirement: Cluster nearby unmatched colors into distinct types
The system SHALL group unmatched pixel colors that are near each other (within a clustering threshold) into a single dynamic color, and SHALL keep clusters that are far apart as separate dynamic colors. Each dynamic color is a distinct type, never merged with `White` or with another dynamic color.

#### Scenario: Near colors share one dynamic type
- **WHEN** several unmatched pixels have colors within the clustering threshold of each other
- **THEN** they all map to the same single dynamic color

#### Scenario: Distant colors form separate types
- **WHEN** unmatched pixels fall into two color groups far apart
- **THEN** two distinct dynamic colors are produced

### Requirement: Cap the number of dynamic colors
The system SHALL limit dynamic colors to a maximum (approximately 16). When more distinct clusters would be produced, additional unmatched pixels MUST be merged into the nearest existing dynamic color and the user MUST be warned.

#### Scenario: Within cap
- **WHEN** the number of distinct clusters is at or below the cap
- **THEN** each cluster becomes its own dynamic color

#### Scenario: Over cap merges and warns
- **WHEN** clusters would exceed the cap
- **THEN** further pixels are merged into the nearest existing dynamic color and a warning reports that the cap was reached
