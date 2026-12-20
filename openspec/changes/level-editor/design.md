## Context

Board hiện dựng runtime từ Tilemap qua [BoardGeneratorItem.cs](Assets/01Scripts/BoardGeneratorItem.cs); không có serialization. Dữ liệu cốt lõi đã rõ: `BoardCell` mang `(x,y)` + `List<ColorState> acceptedColorStates`; `Item`/`ColorGem` mang `ColorState` + `IsLockedInBoard`; `Tray` là dãy slot tuyến tính; `ColorState` là enum int (`None=0..Yellow=7`). Thuật toán phân bổ màu item theo số ô từng màu đã tồn tại trong `BuildInitialSpawnPlan`/`TryAssignSpawnColors`.

Mục tiêu: thêm con đường **JSON → board** song song với Tilemap, cộng một EditorWindow để GD thiết kế level. Playtest chỉ diễn ra trong Unity Editor.

## Goals / Non-Goals

**Goals:**
- `LevelData` serializable bằng `JsonUtility`, board layout là mảng số (mỗi số = `ColorState`).
- Runtime loader dựng board/item/tray từ `LevelData`, tái dùng `BoardCell`/`ColorGem`/`Tray`.
- EditorWindow: lưới `width×height` ≤25, chỉnh tay board/item/locked, nút New/Save/Load/Play.
- Import ảnh ≤25×25 → layout qua `BoardColorMap`.
- Auto-spawn item khớp số lượng từng màu (tái dùng thuật toán cũ) + cảnh báo lệch.

**Non-Goals:**
- Không làm runtime editor trong build phát hành.
- Không đảm bảo load level từ build standalone (level nằm trong `Assets/06Level`, không phải Resources/StreamingAssets) — chỉ phục vụ playtest trong Editor.
- Không bỏ con đường Tilemap hiện có.
- Không chỉnh sửa gameplay/BFS/selection.

## Decisions

### 1. Mô hình dữ liệu & JSON
Dùng class `[Serializable]` + `JsonUtility` (built-in, không thêm dependency).
```
LevelData { int width; int height; int[] board;         // row-major, board[y*width+x] = (int)ColorState
            List<ItemEntry> items; int traySlotCount; string name; }
ItemEntry { int x; int y; int color; bool locked; }      // color = (int)ColorState
```
Board lưu mảng số phẳng đúng yêu cầu "lưu lại bằng 1 mảng số"; `0` = không có ô. `JsonUtility` serialize được `int[]`/`List` và enum-as-int.
*Alternative cân nhắc:* ScriptableObject asset — loại vì user chốt JSON; Newtonsoft — loại vì JsonUtility đủ và không cần thêm package.

### 2. Toạ độ & dựng world
`LevelBoardBuilder` (MonoBehaviour, đặt trong Game scene) có `cellSize` và `origin` serialize. World pos của ô `(x,y)` = `origin + new Vector3(x*cellSize, y*cellSize, 0)`. Quy ước `y` tăng lên trên (đồng nhất với tilemap hiện tại). Khi import ảnh, lật trục y (pixel hàng 0 ở trên) để hướng ảnh khớp lưới.
Builder tạo `BoardCell` từ prefab hiện có, gọi `cell.Setup(x,y, {color})`, `board.SetBoardCells(...)`; spawn `ColorGem` qua `SetupColorState` + `MoveToCell(cell, locked)`; tray tạo theo `traySlotCount`.

### 3. Loader cho Play (cả "đang xếp" lẫn file)
- Thêm `LevelLoader` (MonoBehaviour, Game scene): `Start()` quyết định nguồn level theo thứ tự: (a) yêu cầu playtest từ editor nếu có; (b) `defaultLevel` (TextAsset/đường dẫn) gán sẵn; rồi gọi `LevelBoardBuilder.Build(levelData)`.
- **Play từ editor (kể cả chưa lưu):** Window ghi `LevelData` hiện tại ra file tạm `Assets/06Level/__playtest.json` và set 1 cờ qua `EditorPrefs` (`leveleditor.playtestPath`). `LevelLoader` (trong `#if UNITY_EDITOR`) đọc `EditorPrefs` → load file tạm. Sau đó mở `Game.unity` và `EditorApplication.isPlaying = true`.
*Alternative:* static field giữ LevelData — loại vì domain reload khi vào Play mode xoá static; file tạm + EditorPrefs sống sót qua reload.

### 4. Tái dùng thuật toán phân bổ màu
Tách phần lõi của `BuildInitialSpawnPlan`/`TryAssignSpawnColors` ra `ItemColorDistributor` (static, thuần dữ liệu): input = danh sách ô (mỗi ô có accepted color) + palette; output = màu gán cho từng ô sao cho tổng mỗi màu = số ô chấp nhận màu đó và màu item ≠ màu ô. `BoardGeneratorItem` và auto-spawn của editor cùng gọi class này (DRY). `BoardGeneratorItem` giữ nguyên hành vi.

### 5. BoardColorMap & import ảnh
`BoardColorMap` (ScriptableObject): `List<{ColorState state; Color color;}>`. Dùng cho cả tô màu ô trong editor và match pixel. Match = tìm `state` có `color` gần nhất theo khoảng cách RGB, trong `tolerance`; ngoài tolerance hoặc alpha thấp → `None`.
Đọc ảnh: load `Texture2D`; nếu texture không Read/Write enabled, blit qua `RenderTexture` rồi `ReadPixels` (không cần đổi import settings). Từ chối ảnh >25×25.

### 6. EditorWindow
Giữ model edit 2D `EditorCell { ColorState board; bool hasItem; ColorState itemColor; bool locked; }`. Vẽ lưới bằng `GUILayout`/`Rect` + `Handles`; tô ô bằng màu từ `BoardColorMap`, item là chấm nhỏ tô theo màu item. Toolbar: chọn chế độ (paint board / paint item / locked toggle / erase), palette màu, các nút New/Save/Load/Play/Import Image/Auto-Spawn. Validate lệch số lượng chạy mỗi lần đổi grid, hiện `HelpBox` cảnh báo từng màu lệch bao nhiêu. Convert `EditorCell[,]` ↔ `LevelData` khi save/load/play.

## Risks / Trade-offs

- **Texture không readable** → blit qua RenderTexture để đọc pixel, tránh phải sửa import settings của asset.
- **Level trong Assets/06Level không load được ở build phát hành** → chấp nhận (Non-Goal: chỉ playtest trong Editor). Nếu sau cần ship, thêm bước copy sang Resources/StreamingAssets.
- **Domain reload khi vào Play mode xoá state** → dùng file tạm + EditorPrefs thay cho biến static.
- **`JsonUtility` không serialize Dictionary / mảng top-level** → đã bọc trong class `LevelData`, dùng `int[]` + `List<ItemEntry>`; không vướng.
- **Không tồn tại phân bổ hợp lệ** (palette/ràng buộc không thoả) → `ItemColorDistributor` trả thất bại; auto-spawn báo cho GD thay vì tạo board sai âm thầm.
- **Lệch số item/board do GD chỉnh tay** → validate liên tục + cảnh báo, không tự ý sửa của GD.

## Open Questions

- Tray slot count mặc định khi tạo level mới? (đề xuất: bằng tổng số ô hoặc một hằng cấu hình — chốt ở bước apply).
- `cellSize`/`origin` cho board dựng từ data: lấy từ Grid hiện có trong scene hay hằng số? (đề xuất: đọc từ Grid component nếu có, fallback hằng).
