## 1. OKLab color utilities

- [x] 1.1 Add an `OkLab` struct `{ float L, a, b; }` and `DistSq(OkLab, OkLab)` to `ImageLevelImporter`.
- [x] 1.2 Add `SrgbToLinear(float)` and `LinearToSrgb(float)` per-channel helpers (R/G/B only).
- [x] 1.3 Add `LinearToOkLab(r,g,b)` and `OkLabToLinear(OkLab)` using the standard OKLab matrices, clamping cube-root inputs with `Mathf.Max(0,x)`.
- [x] 1.4 Add `OkLabToSRGB(OkLab)` returning a sRGB `Color` (OKLab→linear→sRGB) for dynamic color display values.

## 2. Palette + classification (OKLab)

- [x] 2.1 Precompute the OKLab value of every `BoardColorMap` entry once per import (skip None/transparent entries), keyed to its `ColorState`.
- [x] 2.2 Build the per-pixel OKLab array from `GetPixels()` (sRGB→linear→OKLab), keeping alpha as weight `w`.
- [x] 2.3 Implement palette-first match: opaque pixel within `tolerance²` (OKLab) → fixed `ColorState`, excluded from clustering; otherwise add (OKLab, weight) to the unmatched set.

## 3. Deterministic k-means++ dynamic colors

- [x] 3.1 Implement deterministic subsampling of the unmatched set when it exceeds `kmeansSubsampleMax`, using seeded `System.Random(kmeansSeed)`.
- [x] 3.2 Implement weighted k-means++ init (seeded) + Lloyd iterations (max `kmeansMaxIter`, stop when movement < epsilon); re-seed empty clusters with the farthest point.
- [x] 3.3 Drop clusters below `minClusterWeight`; if effective clusters > `ColorIds.Cap`, merge nearest centroid pairs until == Cap and set `capReached = true`.
- [x] 3.4 Sort surviving centroids by ascending L; emit each as `DynamicColorEntry(ColorIds.FromIndex(i), OkLabToSRGB(centroid))`.

## 4. Label snapping + vote-on-label reduction

- [x] 4.1 Build the label set (used fixed-palette states + dynamic ids) each with an OKLab representative; assign every opaque pixel (`w ≥ alphaEpsilon`) its nearest label (snap).
- [x] 4.2 Compute output grid size via existing `TargetSize`; iterate non-overlapping windows (same bounds math as the current importer).
- [x] 4.3 Per cell: tally label votes weighted by alpha and `opaqueWeight`; `coverage = opaqueWeight / windowArea`; set `None` if `coverage < coverageThreshold`, else argmax (tie → smaller enum value).
- [x] 4.4 Assemble and return `Result { layout, dynamicColors, capReached }` from new public methods `TryBuildLayoutOklab(...)` and `TryBuildLayoutOklabFromFile(...)` (existing Average/Dominant methods left unchanged).

## 5. Editor wiring (GenerateLevelFinal)

- [x] 5.1 Add `GenerateLevelFinal()` in `LevelEditorWindow.Actions.cs` (mirror `GenerateLevel`: import via OKLab path then `AutoSpawnItems()`), routing through an `ImportImage` overload that calls the new importer methods.
- [x] 5.2 Add the `GenerateLevelFinal` toolbar button in `LevelEditorWindow.cs` after "Generate (Window)"; leave existing buttons/actions unchanged.
- [x] 5.3 Add editor fields for new params (`coverageThreshold` default 0.40, `alphaEpsilon` default 0.05, `kmeansSeed` default 12345) in `DrawSettings`, reusing existing `tolerance`/`colorMap`/`sourceImage`.

## 6. Verification

- [ ] 6.1 Confirm project compiles (no errors) via Unity / MCP `check_compile_errors`.
- [ ] 6.2 Determinism: generate the same image 5× → identical `layout` and `dynamicColors`.
- [ ] 6.3 Edge test: two pure regions with anti-aliasing → sharp boundary, no muddy dynamic color; cap test → `capReached` true and `dynamicColors ≤ Cap`.
- [ ] 6.4 Regression: "Generate Level" and "Generate (Window)" still produce their previous results and `ImportImage()`/`AutoSpawnItems()` are unchanged.
