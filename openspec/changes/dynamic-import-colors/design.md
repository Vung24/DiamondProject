## Context

`ColorState` là enum cố định (`None=0 … Purple=12`). Import ảnh hiện match pixel → `ColorState` qua `BoardColorMap`; pixel ngoài tolerance → `None` (bỏ). Board/item lưu `ColorState` (int) trong `LevelData`. Render: BoardTile sprite (tilemap) cho ô, ItemVisualConfig sprite cho gem. Tile `White` có thể bị cờ **Lock Color**.

Yêu cầu: bắt màu lạ khi import thành **màu động** (loại riêng), tô lên nền `White`, hiện tạm trên palette, lưu theo level, reset khi load/New.

## Goals / Non-Goals

**Goals:**
- Màu động có identity riêng, không đụng enum; đếm/match/Auto-Spawn coi là loại độc lập.
- Gom pixel lạ theo cụm gần nhau, cap ~16, vượt thì gom màu gần nhất + cảnh báo.
- Lưu bảng màu động trong `LevelData`; load/New reset.
- Render ô/gem màu động = sprite `White` tô màu (editor + runtime).
- Palette Paint Board/Item thêm swatch động tạm thời.

**Non-Goals:**
- Không thêm giá trị enum mới cho từng màu động (động = ngoài enum).
- Không đổi gameplay/BFS; chỉ mở rộng màu.
- Không hỗ trợ màu động ở con đường Tilemap cũ (`BoardGeneratorItem`).

## Decisions

### 1. Identity màu động = int ngoài enum
Dùng dải id riêng: `DynamicBase = 1000`, màu động thứ `d` → giá trị `(ColorState)(1000 + d)` (enum là int nên cast hợp lệ). Cap 16 → id `1000..1015`.
Helper: `ColorIds.IsDynamic(ColorState v) => (int)v >= DynamicBase`, `DynamicIndex(v) => (int)v - DynamicBase`.
Logic hiện tại dùng **so sánh bằng + tra Dictionary** (không `switch` vét cạn trên `ColorState`) nên giá trị ngoài enum chạy đúng: đếm, `AcceptsColorState` (equality), `ItemColorDistributor` (theo identity), validation.
*Alternative:* đổi toàn bộ sang `int colorCode` thay `ColorState` — loại vì refactor rộng, rủi ro cao; cast-int đủ dùng.

### 2. Data model — `LevelData`
Thêm `List<DynamicColorEntry> dynamicColors` với `DynamicColorEntry { int id; Color color; }` (`JsonUtility` serialize `Color` được). `board[]`/`items[].color` chứa id động như số bình thường. Editor/runtime tra `id → Color` từ list này.

### 3. Import — gom cụm + cap
Trong [ImageLevelImporter](Assets/01Scripts/Level/ImageLevelImporter.cs):
- Pass 1: với mỗi ô (pixel hoặc block sau downscale) tính màu đại diện; `MatchState` → defined `ColorState` hoặc `None`. Pixel trong suốt → `None` (trống). Pixel **opaque + None** → ứng viên "lạ".
- Gom cụm greedy: mỗi màu lạ tìm cụm có centroid trong `clusterThreshold`; có thì nhập (cập nhật centroid trung bình), không thì tạo cụm mới nếu **chưa đủ cap**, vượt cap → gom vào cụm gần nhất + bật cờ cảnh báo.
- Pass 2: ô lạ → id động của cụm gần nhất.
- Output mới: `out List<DynamicColorEntry> dynamicColors`, `out bool capReached`. `clusterThreshold` mặc định ≈ `tolerance` (field riêng để tinh chỉnh).

### 4. Render tô màu `White`
- **Editor**: `DrawSprite` thêm tham số `tint`; ô/gem động vẽ sprite `White` (`BoardSprite(White)`/`ItemSprite(White)`) với `GUI.color = dynamicColor`. Swatch palette tương tự.
- **Runtime ô** ([LevelBoardBuilder](Assets/01Scripts/Level/LevelBoardBuilder.cs)): ô động → `SetTile(pos, whiteTile)`, `boardTilemap.SetTileFlags(pos, TileFlags.None)` rồi `SetColor(pos, dynamicColor)` (gỡ Lock Color per-cell để tô được).
- **Runtime gem**: mở rộng [ColorGem](Assets/01Scripts/ColorGem.cs): `SetupDynamic(int id, Color tint)` lưu `colorState=(ColorState)id`, `visualKey=White`, `tint`; `RefreshSprite` lấy sprite theo `visualKey` cho trạng thái hiện tại và đặt `spriteRenderer.color = tint`. Màu thường: `visualKey=colorState`, `tint=white`.
- Thiếu asset `White` → fallback placeholder + cảnh báo (không vẽ rỗng).

### 5. Editor palette + reset
Window giữ `List<DynamicColorEntry> dynamicColors`. `DrawBoardPalette`/`DrawItemPalette` nối thêm swatch động sau màu defined; chọn được làm `selectedBoardColor/itemColor` (id động). Reset: `NewLevel` xoá list; `FromLevelData`/Import nạp list của level/ảnh. `ColorOf`/render tra `id→Color`.

### 6. Persist & build
`ToLevelData` ghi `dynamicColors`; `FromLevelData` nạp. `LevelBoardBuilder.Build` đọc `data.dynamicColors` → map id→Color cho cả tô tile lẫn gem.

## Risks / Trade-offs

- **Giá trị `ColorState` ngoài enum** → chỉ an toàn nếu không có `switch` vét cạn; đã rà: code dùng equality/Dictionary. Cần giữ quy ước này khi thêm code sau.
- **Tilemap Lock Color** → builder gỡ flag per-cell bằng `SetTileFlags` trước `SetColor`.
- **`ColorGem` tint giữ qua trạng thái** (select/lock/tray) → tint lưu trong gem, áp lại mỗi `RefreshSprite`.
- **Cap 16** → ảnh nhiều sắc thái mất chi tiết; cảnh báo cho GD biết, có thể tăng `clusterThreshold` để gom mạnh hơn.
- **Màu động chỉ ở đường JSON/LevelBoardBuilder**, không hỗ trợ đường Tilemap cũ (Non-Goal).

## Open Questions

- `clusterThreshold` mặc định bao nhiêu so với `tolerance`? (đề xuất: bằng `tolerance`, cho chỉnh riêng ở apply).
- Màu hiển thị của swatch động khi **chưa có** sprite `White`: dùng ô màu đặc (color fill) thay vì tô sprite? (đề xuất: fallback color fill).
