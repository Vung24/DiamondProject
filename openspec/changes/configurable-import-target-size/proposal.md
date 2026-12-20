## Why

The image importer hard-codes the output grid cap at `MaxSize = 50`, so every oversized image is forced to a ~50×50 board and there is no way to ask for a smaller level. Designers want to generate smaller boards (e.g. 20×20, 30×30) directly from the same source art without editing code or pre-resizing the image externally.

## What Changes

- Make the import target grid size **configurable** instead of the fixed `MaxSize = 50` constant. The caller supplies a maximum grid dimension; the importer fits the output to that cap while preserving aspect ratio.
- Apply the configurable cap to **both pipelines**: the legacy Average/DominantColor path and the OKLab `GenerateLevelFinal` path (both currently route through the shared `TargetSize`).
- When the requested cap is **smaller** than the source, downscale to the requested size (block-average / vote over larger pixel blocks per cell — same mechanism as today, just at a smaller target).
- Keep current behavior when no explicit size is provided: default to 50, and images already within the cap stay 1:1 (no resampling, no quality change).
- Surface the target size in the Level Editor window as a control for both the Image Import and Final (OKLab) Import sections.

## Capabilities

### New Capabilities
- `image-import`: Converting a source image into a board layout via `BoardColorMap`, including the **configurable target grid size** that caps and (when smaller) downscales the output board, preserving aspect ratio across both the Average/Dominant and OKLab pipelines.

### Modified Capabilities
<!-- None: no spec is synced under openspec/specs/ yet. -->

## Impact

- Code: [`ImageLevelImporter`](Assets/00Game/01Scripts/01Gameplay/01Level/ImageLevelImporter.cs) — `MaxSize` const becomes a configurable target; `TargetSize` takes the cap as a parameter; both `Build` and `BuildOklab` paths thread it through; `OklabOptions` gains a target-size field.
- Code: [`LevelEditorWindow`](Assets/Editor/LevelEditorWindow.cs) and [`LevelEditorWindow.Actions.cs`](Assets/Editor/LevelEditorWindow.Actions.cs) — add a target-size field to the import UI and pass it into the importer calls.
- Behavior: a smaller cap produces a smaller board; the default (50) reproduces today's output exactly.
- No data-model or serialization changes; `BoardColorMap.MatchState` and `LevelData` are unchanged.
