## 1. Level data model & JSON I/O

- [x] 1.1 Tạo `LevelData` + `ItemEntry` `[Serializable]` (width, height, board `int[]` row-major, items, traySlotCount, name)
- [x] 1.2 Tạo `LevelIO` static: `Save(LevelData, path)` / `Load(path)` qua `JsonUtility`, ghi/đọc dưới `Assets/06Level`, tạo thư mục nếu thiếu
- [x] 1.3 Xử lý lỗi load (file thiếu/JSON sai) trả về kết quả an toàn, không phá level đang có
- [x] 1.4 Tạo thư mục `Assets/06Level` trong project

## 2. Color map & shared distributor

- [x] 2.1 Tạo `BoardColorMap` ScriptableObject (list `{ColorState, Color}`) + `GetColor(state)` + `MatchState(Color, tolerance)` (nearest, ngoài tolerance/alpha thấp → None)
- [x] 2.2 Tạo asset `BoardColorMap` mặc định trong `Assets/06Level` (hoặc `Assets/Resources`), điền tạm hex cho từng ColorState (chờ GD chỉnh)
- [x] 2.3 Tách lõi phân bổ màu từ `BuildInitialSpawnPlan`/`TryAssignSpawnColors` ra `ItemColorDistributor` static (input: accepted-color mỗi ô + palette; output: gán màu hoặc thất bại)
- [x] 2.4 Refactor [BoardGeneratorItem.cs](Assets/01Scripts/BoardGeneratorItem.cs) gọi `ItemColorDistributor`, giữ nguyên hành vi

## 3. Runtime build from data

- [x] 3.1 Tạo `LevelBoardBuilder` MonoBehaviour: `Build(LevelData)` dựng `BoardCell` từ prefab tại world `origin + (x*cellSize, y*cellSize)`, gọi `board.SetBoardCells`
- [x] 3.2 Spawn item: với mỗi `ItemEntry` instantiate `ColorGem`, `SetupColorState(color)`, `MoveToCell(cell, locked)`
- [x] 3.3 Dựng tray theo `traySlotCount`
- [x] 3.4 Lấy `cellSize`/`origin` từ Grid trong scene nếu có, fallback hằng số

## 4. Runtime loader & playtest hook

- [x] 4.1 Tạo `LevelLoader` MonoBehaviour (Game scene): `Start()` chọn nguồn — playtest request (editor) > defaultLevel — rồi gọi `LevelBoardBuilder.Build`
- [x] 4.2 (#if UNITY_EDITOR) Đọc `EditorPrefs` `leveleditor.playtestPath`, load file tạm nếu có
- [x] 4.3 Gán `LevelLoader`/`LevelBoardBuilder` vào Game scene (menu `DiamondPuzzle/Setup Level Loader` tự gắn Board/Tray/BoardManager + wire)

## 5. Editor window — grid & manual editing

- [x] 5.1 Tạo `LevelEditorWindow : EditorWindow` + `MenuItem` mở cửa sổ; model edit `EditorCell[,]`
- [x] 5.2 Trường width/height (≤25); resize giữ ô còn trong bound, bỏ ô ngoài bound
- [x] 5.3 Vẽ lưới + tô ô theo `BoardColorMap`, vẽ marker item theo màu item
- [x] 5.4 Toolbar chế độ: paint board / paint item / toggle locked / erase + palette màu
- [x] 5.5 Click ô áp dụng chế độ hiện tại lên `EditorCell`

## 6. Editor window — New/Save/Load/Play

- [x] 6.1 Nút New: reset lưới rỗng theo size hiện tại
- [x] 6.2 Nút Save: convert `EditorCell[,]` → `LevelData`, hỏi tên, ghi `Assets/06Level/<name>.json`
- [x] 6.3 Nút Load: chọn file `.json`, parse → `LevelData` → `EditorCell[,]`
- [x] 6.4 Nút Play: ghi `LevelData` hiện tại ra `__playtest.json`, set EditorPrefs, mở `Game.unity`, vào Play mode

## 7. Image import

- [x] 7.1 Tạo `ImageLevelImporter`: chọn ảnh, đọc `Texture2D` (blit qua RenderTexture nếu không readable)
- [x] 7.2 Từ chối ảnh >25×25, báo lỗi, giữ nguyên lưới
- [x] 7.3 Map từng pixel → `ColorState` qua `BoardColorMap`, set grid size = ảnh, lật trục y cho đúng hướng
- [x] 7.4 Nút Import Image trong window áp kết quả vào `EditorCell[,]`

## 8. Auto-spawn & validation

- [x] 8.1 Nút Auto-Spawn Items: gọi `ItemColorDistributor` trên các ô board hiện tại, gán item; báo nếu không có phân bổ hợp lệ
- [x] 8.2 Đảm bảo item auto vẫn chỉnh tay được sau đó (chỉ ghi đè khi bấm nút)
- [x] 8.3 Validate liên tục: so số item từng màu vs số ô chấp nhận màu đó; `HelpBox` cảnh báo màu nào lệch bao nhiêu
- [x] 8.4 Ẩn cảnh báo khi mọi màu khớp

## 9. Verify

- [x] 9.1 Kiểm tra compile sạch qua `read_console` (Unity MCP) — 0 errors
- [x] 9.2 Play dựng đúng board từ JSON (level_01: 42 cells, 6 tray, trong tầm camera, 0 lỗi)
- [ ] 9.3 Import 1 ảnh nhỏ → layout đúng hướng/màu; Auto-Spawn cho cảnh báo đúng khi cố tình lệch (chờ GD thử)
