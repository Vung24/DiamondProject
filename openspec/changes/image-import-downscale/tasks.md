## 1. Downscale core

- [x] 1.1 Add a helper in `ImageLevelImporter` that computes target grid dimensions from source `w×h` and `MaxSize`: keep `w×h` when within cap, else scale by `MaxSize / max(w,h)` with `max(1, round(...))` per dimension (aspect preserved, neither side > `MaxSize`).
- [x] 1.2 Add a block-average helper that, given the source `Color[]` (from `GetPixels`), source `w×h`, and output `(ox, oy, outW, outH)`, averages opaque (`alpha >= 0.5`) pixels in the mapped block and returns the average color plus the opaque count.

## 2. Wire into BuildFromReadable

- [x] 2.1 Replace the `width/height > MaxSize` rejection in `BuildFromReadable` with the downscale path; compute target dims via 1.1.
- [x] 2.2 Read source pixels once via `readable.GetPixels()`; for each output cell compute the block average (1.2). If opaque count is 0, set cell to `ColorState.None`; otherwise set cell to `map.MatchState(avgColor, tolerance)`.
- [x] 2.3 Keep the existing 1:1 mapping (one source pixel per cell, no averaging) when the image is already within `MaxSize`.
- [x] 2.4 Keep decode-failure and missing-`BoardColorMap` error paths; remove the "exceeds size" error.

## 3. Verify

- [x] 3.1 Import a 200×200 image in the Level Editor → grid is 50×50, no error dialog.
- [x] 3.2 Import a 1000×1000 image → grid is 50×50, colors read as expected block averages.
- [x] 3.3 Import a non-square image (e.g. 300×150) → larger side capped at 50, aspect preserved (e.g. 50×25).
- [x] 3.4 Import an image with transparent regions → transparent blocks resolve to empty cells (`None`).
- [x] 3.5 Import an image already ≤ 50×50 → unchanged 1:1 result (regression check).
