# DiamondPuzzle — CLAUDE.md

Unity 2D gem/puzzle game. Người chơi chọn nhóm gem cùng/kề màu rồi đặt lên board hoặc tray. Board hiện được **sinh runtime từ Tilemap** — chưa có hệ thống lưu/load level.

Code chính nằm ở [Assets/01Scripts/](Assets/01Scripts/). Scene: [Assets/00Game/00Scene/Game.unity](Assets/00Game/00Scene/Game.unity).

## Kiến trúc gameplay

Luồng khởi tạo board: **Tilemap → BoardGeneratorItem → BoardCell + Item**

- [BoardGeneratorItem.cs](Assets/01Scripts/BoardGeneratorItem.cs) — `Start()` duyệt `boardTilemap.cellBounds`; mỗi tile tạo 1 `BoardCell` tại `GetCellCenterWorld(tilePos)`, rồi spawn gem.
- [BoardTile.cs](Assets/01Scripts/BoardTile.cs) — `Tile` ScriptableObject, mang 1 `acceptedColorState` (màu mà ô chấp nhận khoá gem vào). Vẽ asset này lên `boardTilemap` để định nghĩa layout + vùng màu.
- [BoardItemTile.cs](Assets/01Scripts/BoardItemTile.cs) — `Tile` override gem cho từng ô qua `itemSpawnTilemap`: `itemPrefab`, `colorOverride`, `lockInBoard`.
- [Board.cs](Assets/01Scripts/Board.cs) — manager trung tâm: chọn nhóm (BFS), đặt lên board/tray. Tra cứu ô qua `Dictionary<Vector2Int, BoardCell>`.
- [BoardManager.cs](Assets/01Scripts/BoardManager.cs) — nhận input chạm/chuột, route tap → action của `Board`.
- [BoardBFS.cs](Assets/01Scripts/BoardBFS.cs) — gom nhóm liên thông + vùng đặt; hàng xóm board là 8 hướng, tray là tuyến tính ±1.
- [GridBoardSpawner.cs](Assets/01Scripts/GridBoardSpawner.cs) — chỉ là ví dụ hardcode layout 4×6 vẽ lên tilemap lúc Awake; có thể bỏ khi vẽ tilemap thủ công.

## Mô hình dữ liệu (cốt lõi cho Level Editor)

| Khái niệm | Dữ liệu | Nguồn |
|---|---|---|
| Ô board | `(BoardX, BoardY)` int + `List<ColorState> acceptedColorStates` | [BoardCell.cs](Assets/01Scripts/BoardCell.cs) |
| Gem | `ColorState ColorState` + `IsLockedInBoard` | [Item.cs](Assets/01Scripts/Item.cs) / [ColorGem.cs](Assets/01Scripts/ColorGem.cs) |
| Tray | dãy slot tuyến tính theo `SlotIndex`, vùng tạm chứa gem | [Tray.cs](Assets/01Scripts/Tray.cs), [TrayCell.cs](Assets/01Scripts/TrayCell.cs) |
| Màu | enum: `None, Beige, Black, Blue, Brown, Red, BlueSky, Yellow` | [ColorState.cs](Assets/01Scripts/ColorState.cs) |
| Toạ độ | `Vector2Int`; world = `Tilemap.GetCellCenterWorld` | — |

Quy ước màu: ô khoá gem khi gem **cùng** màu ô (`BoardCell.AcceptsColorState`). Bộ sinh mặc định cố gán gem **khác** màu ô để tạo thử thách (backtracking trong `BuildInitialSpawnPlan`).

## Editor hiện có

- [Assets/Editor/DiamondSceneSetup.cs](Assets/Editor/DiamondSceneSetup.cs) — `MenuItem "DiamondPuzzle/▶ Setup Scene Tự Động"`, auto-dựng scene. Không có `[CustomEditor]`/gizmo.
- **Chưa có** serialization (JSON/SO/save) nào — level là ephemeral.

## Kế hoạch Level Editor (đã chốt)

- **Lưu level dạng JSON file** (không dùng tilemap làm nguồn dữ liệu nữa cho level thật).
- **EditorWindow custom vẽ grid**: click ô để đặt màu ô / gem / cờ locked, save/load ra `.json`.
- Cần: (1) class data serializable `{ cells: [{x,y,acceptedColor}], gems: [{x,y,color,locked}], tray slots }`; (2) loader để `BoardGeneratorItem` (hoặc thành phần mới) dựng board từ JSON thay vì tilemap; (3) EditorWindow đọc/ghi JSON.

## Lưu ý môi trường

- Có **Unity MCP** kết nối (`mcp__unityMCP__*`) — thao tác Editor/scene/asset trực tiếp được.
- Shell chính là PowerShell; Bash tool cũng có.
## Quy tắc edit
- Không comment linh tinh dài dòng, chỉ comment những hàm rắc rối.
- Chỉ quét những file cần thiết
- Chỉ thực hiện sửa/viết code khi đã thật sự hiểu yêu cầu và có đủ context làm
- Nếu gặp bước không hiểu ý tôi hoặc phân vân phải hỏi lại tôi