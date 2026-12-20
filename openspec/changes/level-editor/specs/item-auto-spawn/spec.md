## ADDED Requirements

### Requirement: Auto-spawn items matching board color counts
The system SHALL provide a one-click action that fills the level with items so that, for every color, the number of items equals the number of board cells that accept that color. Auto-spawned items MUST follow the existing distribution rule (an item's color avoids matching the accepted color of the cell it sits on) and the result MUST remain hand-editable afterward.

#### Scenario: Counts match per color
- **WHEN** the user clicks Auto-Spawn Items on a board
- **THEN** for each color the total item count equals the count of board cells accepting that color

#### Scenario: Distribution avoids trivial matches
- **WHEN** items are auto-spawned
- **THEN** each item's color differs from the accepted color of the cell it is placed on, when a valid distribution exists

#### Scenario: Result stays editable
- **WHEN** the user edits items after auto-spawn
- **THEN** manual changes are applied without re-running the auto distribution

#### Scenario: No valid distribution
- **WHEN** no distribution can satisfy the per-color counts and the avoid-match rule
- **THEN** the system reports this and leaves a best-effort or unchanged item layer rather than producing an inconsistent board silently

### Requirement: Item/board count mismatch warning
The system SHALL validate the level and warn the GD whenever, for any color, the number of items does not equal the number of board cells accepting that color. The warning MUST identify which colors are mismatched and by how much.

#### Scenario: Mismatch surfaces a warning
- **WHEN** the item count for a color differs from that color's board cell count
- **THEN** a warning is shown listing the affected color and the difference

#### Scenario: Balanced level reports no warning
- **WHEN** every color's item count equals its board cell count
- **THEN** no mismatch warning is shown
