## ADDED Requirements

### Requirement: Serializable level data model
The system SHALL provide a serializable `LevelData` model that captures a full level: grid `width` and `height`, a board layout as a flat array of integers (each integer is a `ColorState` value, where `0` = no cell), an item layer (each entry: `x`, `y`, `ColorState`, `locked`), and the number of tray slots.

#### Scenario: Round-trip preserves level
- **WHEN** a `LevelData` instance is serialized to JSON and deserialized back
- **THEN** grid size, every board cell color, every item (position, color, locked flag), and tray slot count are identical to the original

#### Scenario: Empty cell encoding
- **WHEN** a board layout integer equals `0` (`ColorState.None`)
- **THEN** that grid position is treated as having no board cell and produces no `BoardCell`

### Requirement: JSON persistence to project level folder
The system SHALL read and write level JSON files under `Assets/06Level`. Saving a level MUST write a `.json` file whose name matches the level name; loading MUST parse a selected `.json` back into a `LevelData`.

#### Scenario: Save writes JSON file
- **WHEN** the user saves a level named `level_01`
- **THEN** a file `Assets/06Level/level_01.json` is created (or overwritten) containing the serialized `LevelData`

#### Scenario: Load parses existing file
- **WHEN** the user loads `Assets/06Level/level_01.json`
- **THEN** the system produces a `LevelData` equal to what was saved

#### Scenario: Invalid or missing file
- **WHEN** the user attempts to load a file that is missing or not valid level JSON
- **THEN** the system reports an error and does not corrupt the current in-memory level

### Requirement: Runtime board build from level data
The system SHALL build a playable board (BoardCells + Items + tray) from a `LevelData` at runtime, as an alternative to the Tilemap generation path, and register the cells with `Board`.

#### Scenario: Build board from data
- **WHEN** a `LevelData` is handed to the runtime loader during Play mode
- **THEN** one `BoardCell` is created for each non-zero layout entry at the correct grid position with the matching accepted `ColorState`, each item entry spawns an `Item` of its color (locked when its flag is set), and the tray is created with the specified slot count

#### Scenario: Cell world placement matches grid
- **WHEN** the board is built from data
- **THEN** each `BoardCell` `(BoardX, BoardY)` maps to a deterministic world position consistent with the cell size used by the existing board
