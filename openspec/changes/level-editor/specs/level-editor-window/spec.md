## ADDED Requirements

### Requirement: Editor window with configurable grid
The system SHALL provide a Unity `EditorWindow` that displays an editable grid of configurable `width` and `height` (each up to 25). Changing the dimensions MUST reshape the working grid while preserving existing cells that still fall within bounds.

#### Scenario: Open window and set size
- **WHEN** the user opens the Level Editor window and sets width and height
- **THEN** an interactive grid of that size is drawn

#### Scenario: Resize preserves in-bounds cells
- **WHEN** the user reduces or enlarges the grid dimensions
- **THEN** cells whose coordinates remain within the new bounds keep their board/item assignments and out-of-bounds cells are dropped

### Requirement: Manual cell and item painting
The system SHALL let the user click grid cells to assign a board color (or clear it), place or remove an item of a chosen color, and toggle the item's locked flag. Each grid cell MUST visually show its board color and any item on it.

#### Scenario: Paint a board cell
- **WHEN** the user selects a board color and clicks an empty grid cell
- **THEN** that cell is assigned the selected `ColorState` and rendered in that color

#### Scenario: Place an item
- **WHEN** the user selects an item color and places it on a cell
- **THEN** the cell records an item of that color and shows an item marker

#### Scenario: Toggle locked flag
- **WHEN** the user toggles the locked state of a placed item
- **THEN** the item's `locked` flag in the level data is updated and reflected visually

### Requirement: New, Save, Load, Play controls
The system SHALL provide New, Save, Load, and Play controls. New MUST reset the working grid to an empty level. Save MUST persist the current grid to JSON under `Assets/06Level`. Load MUST read a selected level JSON into the grid. Play MUST start Play mode using the current in-progress level even if it has not been saved.

#### Scenario: New clears the level
- **WHEN** the user clicks New
- **THEN** the working grid is reset to an empty level of the configured size

#### Scenario: Save persists current grid
- **WHEN** the user clicks Save and provides a name
- **THEN** the current grid is written as `Assets/06Level/<name>.json`

#### Scenario: Load replaces working grid
- **WHEN** the user clicks Load and selects a level file
- **THEN** the working grid is replaced by the loaded level's contents

#### Scenario: Play uses unsaved in-progress level
- **WHEN** the user clicks Play while editing, without having saved
- **THEN** Play mode starts and the board is built from the exact current in-progress level
