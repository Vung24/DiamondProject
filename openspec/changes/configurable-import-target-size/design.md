## Context

`ImageLevelImporter` converts a source image into a `ColorState[,]` board layout. The output grid is capped by `public const int MaxSize = 50`. Both pipelines call the shared helper:

```csharp
private static void TargetSize(int w, int h, out int outW, out int outH)
{
    if (w <= MaxSize && h <= MaxSize) { outW = w; outH = h; return; }
    var scale = (float)MaxSize / Mathf.Max(w, h);
    outW = Mathf.Max(1, Mathf.RoundToInt(w * scale));
    outH = Mathf.Max(1, Mathf.RoundToInt(h * scale));
}
```

`Build` (Average/DominantColor) calls it at line ~97; `BuildOklab` (the `GenerateLevelFinal` path) calls it at line ~443. The cap is invoked once per build and the rest of each pipeline already operates on the resulting `outW/outH` (block-average and per-cell label voting both map source-pixel blocks into the output grid), so they downscale correctly to any smaller target with no further change.

The Level Editor (`LevelEditorWindow` + `.Actions.cs`) drives imports. `ImportImage` passes loose params; `ImportImageOklab` builds an `OklabOptions` object. There is no UI field for output size today.

## Goals / Non-Goals

**Goals:**
- Let the caller choose the target grid cap; downscale to it when the source is larger.
- Keep the same cap mechanism (fit larger dimension, preserve aspect ratio, clamp ≥1).
- Default to 50 so existing output is byte-for-byte unchanged when no size is given.
- Expose the size in the editor for both import actions.

**Non-Goals:**
- Changing the aggregation math (block-average / vote) — only the target dimensions change.
- Independent non-uniform width/height targets (we keep a single max-dimension cap that preserves aspect ratio).
- Upscaling beyond the source (a cap larger than the source still yields 1:1).
- Any serialization or `LevelData` change.

## Decisions

### Decision 1: Single max-dimension cap, threaded as a parameter

Keep one integer "max grid dimension" rather than separate target width/height. It matches the existing aspect-ratio-preserving behavior and the designer's mental model ("make it smaller"), and is the minimal change to `TargetSize`.

`TargetSize` gains a `maxSize` parameter:

```csharp
private static void TargetSize(int w, int h, int maxSize, out int outW, out int outH)
```

`MaxSize` const stays as the **default value** (50), referenced by callers that don't pass one.

**Alternative considered:** separate `targetWidth`/`targetHeight`. Rejected — invites non-proportional squashing and a bigger UI/contract change for no requested benefit.

### Decision 2: Plumb the value through both entry points

- OKLab path: add `public int maxSize = MaxSize;` to `OklabOptions`. `BuildOklab` passes `opt.maxSize` to `TargetSize`. This keeps the OKLab call sites (`TryBuildLayoutOklab*`) signature-stable.
- Average/Dominant path: add an optional `int maxSize = MaxSize` parameter to `TryBuildLayout`, `TryBuildLayoutFromFile`, and `Build`. Defaulted so no existing caller breaks.

**Alternative considered:** a static mutable `MaxSize` set before each call. Rejected — hidden global state, not thread/reentrancy friendly, and surprising for a static utility.

### Decision 3: Editor surfaces one shared "Target Size" field

Add a single `targetSize` int field (persisted like the other import settings) shown in the import UI, clamped to a sane minimum (≥1, e.g. via `Mathf.Max(1, IntField)`). `ImportImage` passes it as the new param; `ImportImageOklab` sets `opt.maxSize`. One field drives both actions to avoid divergent sizes.

## Risks / Trade-offs

- [Very small targets (e.g. 5×5) may merge distinct features into one cell] → Expected and acceptable; it is the designer's explicit choice. Coverage/vote logic already handles sparse cells.
- [A caller relying on the old fixed 50 behavior] → Default parameter value is 50, so behavior is identical unless a size is explicitly passed.
- [UI field set to 0 or negative] → Clamp to ≥1 in the editor; `TargetSize` also clamps each output dimension to ≥1.
