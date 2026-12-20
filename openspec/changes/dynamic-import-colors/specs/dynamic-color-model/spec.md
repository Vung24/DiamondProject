## ADDED Requirements

### Requirement: Dynamic color identity distinct from defined colors
The system SHALL represent each dynamic color with a stable identity that does not collide with the defined `ColorState` values, so board cells, items, counting, matching, and item distribution treat a dynamic color as its own type.

#### Scenario: Distinct counting
- **WHEN** a board has cells of dynamic color A and cells of dynamic color B
- **THEN** counts, validation, and Auto-Spawn treat A and B as separate types (not as `White` and not as each other)

#### Scenario: No collision with defined colors
- **WHEN** a level uses both defined colors and dynamic colors
- **THEN** a dynamic color is never confused with any `ColorState` enum value

### Requirement: Persist dynamic colors per level
`LevelData` SHALL store the level's dynamic color palette (each dynamic id with its RGBA color) so a saved level round-trips. Loading a level SHALL replace the active dynamic palette with that level's; loading another level or starting a New level SHALL reset dynamic colors.

#### Scenario: Save/load round-trip
- **WHEN** a level with dynamic colors is saved and reloaded
- **THEN** the same dynamic colors (identity and color value) and the cells/items using them are restored

#### Scenario: Loading another level resets
- **WHEN** the user loads a different level
- **THEN** the previous level's dynamic colors are cleared and replaced by the loaded level's dynamic colors

#### Scenario: New clears dynamic colors
- **WHEN** the user starts a New level
- **THEN** the dynamic color palette is empty

### Requirement: Render dynamic cells as tinted White
At runtime and in the editor, a board cell or item of a dynamic color SHALL be drawn using the `White` board tile / `White` item sprite tinted to that dynamic color. The `White` board tile MUST allow tinting (color not locked).

#### Scenario: Dynamic board cell tinted
- **WHEN** the board is built with a cell of a dynamic color
- **THEN** the cell shows the White tile sprite tinted to that dynamic color

#### Scenario: Dynamic item tinted
- **WHEN** an item of a dynamic color is spawned
- **THEN** it shows the White gem sprite tinted to that dynamic color

#### Scenario: Missing White asset
- **WHEN** no `White` tile/gem asset is available to tint
- **THEN** the system falls back to a visible placeholder and reports the missing asset rather than rendering nothing
