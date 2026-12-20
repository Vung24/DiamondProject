## ADDED Requirements

### Requirement: Temporary dynamic swatches in editor palettes
The Level Editor SHALL add the active dynamic colors as extra swatches in both the Paint Board and Paint Item palettes, alongside the defined colors, so the designer can hand-paint cells/items with any dynamic color while editing. Each dynamic swatch SHALL display its tinted appearance.

#### Scenario: Dynamic swatch appears after import
- **WHEN** an image import produces dynamic colors
- **THEN** each dynamic color appears as a selectable swatch in the Paint Board and Paint Item palettes

#### Scenario: Hand-paint with a dynamic color
- **WHEN** the designer selects a dynamic swatch and clicks a grid cell
- **THEN** that cell is painted with the dynamic color (board or item per current mode)

### Requirement: Dynamic palette resets with the level
The dynamic swatches SHALL reflect the active level only: they are populated when a level with dynamic colors is loaded or imported, and cleared on New. Loading another level replaces them with the loaded level's dynamic colors.

#### Scenario: New clears swatches
- **WHEN** the designer clicks New
- **THEN** no dynamic swatches remain in the palettes

#### Scenario: Load replaces swatches
- **WHEN** the designer loads a different level
- **THEN** the palette shows that level's dynamic colors and not the previous level's

### Requirement: Validation and Auto-Spawn include dynamic colors
The editor's count validation and Auto-Spawn SHALL treat each dynamic color as its own type, consistent with defined colors.

#### Scenario: Mismatch warning covers dynamic colors
- **WHEN** the item count for a dynamic color differs from its board cell count
- **THEN** the mismatch warning lists that dynamic color

#### Scenario: Auto-Spawn distributes dynamic colors
- **WHEN** Auto-Spawn runs on a board containing dynamic colors
- **THEN** item counts per dynamic color match that color's board cell count, same rule as defined colors
