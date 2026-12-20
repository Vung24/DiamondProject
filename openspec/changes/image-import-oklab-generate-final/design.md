## Context

`ImageLevelImporter` currently downscales in sRGB with RGB-Euclid matching and greedy clustering (see [ImageLevelImporter.cs](../../../Assets/01Scripts/Level/ImageLevelImporter.cs)). Two editor actions consume it: `GenerateLevel` (Average) and `GenerateLevelSlidingWindow` (DominantColor) in [LevelEditorWindow.Actions.cs](../../../Assets/Editor/LevelEditorWindow.Actions.cs). The new OKLab pipeline is specified in `ImageLevelImporter_NewAlgorithm_Spec.md`. The user requirement: add the new pipeline as a third path behind a new `GenerateLevelFinal` button and keep the two existing methods working untouched (do not delete them yet). The output contract `Result { layout, dynamicColors, capReached }` must stay stable so `ImportImage()`/`AutoSpawnItems()` are unaffected.

## Goals / Non-Goals

**Goals:**
- Implement the classify-then-vote OKLab pipeline (steps A–D of the source spec) producing the existing `Result` shape.
- Deterministic output via seeded `System.Random` + L-sorted centroids.
- Add `GenerateLevelFinal()` action and toolbar button, reusing existing source/color-map inputs.
- Expose the key new params (coverageThreshold, alphaEpsilon, kmeansSeed) in the editor.

**Non-Goals:**
- Removing `Average`/`DominantColor` modes or their buttons (deferred to a later cleanup).
- Step E (feature preservation / denoise) — kept off / out of scope for this change; may be added behind flags later.
- Changing runtime board loading or the JSON format.

## Decisions

- **Add a new mode, do not replace.** Extend `DownscaleMode` with a third value (e.g. `OklabVote`) OR add a dedicated public entry method `TryBuildLayoutOklab(...)`. Decision: add a dedicated method `TryBuildLayoutOklab` / `TryBuildLayoutOklabFromFile` so the new pipeline's distinct parameters (coverageThreshold, alphaEpsilon, seed) don't pollute the old signatures. The existing `Build` and helpers (`BlockAverage`, `BlockDominant`, `Cluster`, RGB `Nearest`/`ColorDistance`) stay exactly as-is. Rationale: zero risk to the two shipped methods; clear separation; the spec's "replace" intent is honored only inside the new path.
- **Single color space throughout the new path.** All matching/clustering/snapping in OKLab via `dE2`. Precompute palette OKLab once; store an `OkLab` struct array parallel to pixels (≈3MB for 250k px) for speed. Helpers: `SrgbToLinear`, `LinearToOkLab`, `OkLabToLinear`, `LinearToSrgb`, `OkLabToSRGB`, `DistSq`, `KMeansPlusPlus`.
- **Palette-first, then k-means++.** Match each opaque pixel to `BoardColorMap` in OKLab within `tolerance²`; unmatched pixels (weighted by alpha) feed seeded weighted k-means++ (k=Cap, prune small clusters, merge to Cap with `capReached`). Centroids sorted by L for stable ids via `ColorIds.FromIndex`.
- **Coverage-based transparency.** Per cell: `coverage = Σalpha(opaque) / windowArea`; `None` if `< coverageThreshold`, else argmax of label votes; ties → smaller enum. Reuse the existing non-overlapping window bounds and `TargetSize`.
- **Determinism.** Fixed `kmeansSeed` (default 12345) seeds both subsampling and k-means++ init; no `UnityEngine.Random`. Guard `Mathf.Pow(x,1/3)` with `Mathf.Max(0,x)`.
- **Editor wiring.** New `GenerateLevelFinal()` mirrors `GenerateLevel()` (`if (ImportImage(...)) AutoSpawnItems()`), calling an `ImportImage` overload that routes to the OKLab path. New button placed after "Generate (Window)". New params surfaced in `DrawSettings` under the Image Import block; reuse `tolerance`, `colorMap`, `sourceImage`.

## Risks / Trade-offs

- **Performance on large images** → subsample k-means to `kmeansSubsampleMax` (40000) and keep OKLab precompute O(n); spec target <2s for 1000×1000.
- **Parameter tuning needed** → defaults from spec §8 are starting points; expose in editor so designers can tune without recompiling.
- **Code duplication of window/sizing helpers** → acceptable; the old helpers are frozen and the new path uses its own copies to avoid coupling that could regress shipped behavior.
- **`Mathf.Pow` NaN on negatives** → clamp lms inputs to ≥0.
- **Physical limit at ~10:1 compression** → documented; thin features may vanish (Step E intentionally deferred).

## Migration Plan

Additive only — no migration. Both old buttons remain; new button is opt-in. Rollback = remove the new method/button; old paths are untouched.

## Open Questions

- Should the new params be persisted in `EditorPrefs` like the color map path, or are session defaults enough for now? (Leaning: session defaults, persist later if needed.)
