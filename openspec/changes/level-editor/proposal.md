## Why

Level hiện được sinh ephemeral từ Tilemap lúc runtime, không lưu lại được — game designer (GD) không thể thiết kế, lưu và chơi lại một level cụ thể. Cần một công cụ trong Unity Editor để GD vẽ board bằng tay, sinh item, lưu ra JSON và chơi thử ngay.

## What Changes

- Thêm **mô hình dữ liệu level serializable** (`LevelData`) lưu board layout dạng mảng số (mỗi số = `ColorState`), lớp item, kích thước lưới và tray; đọc/ghi JSON tại `Assets/06Level`.
- Thêm **runtime loader** dựng board từ `LevelData` thay cho con đường Tilemap, để vào Play mode chơi đúng gameplay thật.
- Thêm **EditorWindow custom** vẽ lưới `width×height` (tối đa ~25×25), cho phép GD click đặt board/ item/ cờ locked bằng tay, với các nút **New / Save / Load / Play**. Nút Play load thẳng level đang xếp (chưa lưu cũng được).
- Thêm **import ảnh → level**: đọc ảnh nxn pixel (≤25×25), lấy màu từng pixel, suy ra board fill vào ô tương ứng dựa trên bảng mã màu.
- Thêm **bảng mã màu Board** (`BoardColorMap` ScriptableObject): mỗi `ColorState` ↔ 1 mã hex, dùng chung cho import ảnh và hiển thị màu ô trong editor.
- Thêm **auto-spawn item**: GD đặt board xong, bấm 1 nút để tự rải item đúng số lượng từng màu board (tái dùng thuật toán phân bổ hiện có); GD vẫn chỉnh tay được sau đó.
- Thêm **cảnh báo lệch số lượng**: nếu số item từng màu không khớp số board chấp nhận màu đó, hiện warning cho GD.

## Capabilities

### New Capabilities
- `level-data-format`: Mô hình `LevelData` serializable (board layout mảng số theo `ColorState`, lớp item, grid size, tray) + đọc/ghi JSON tại `Assets/06Level` + runtime loader dựng board.
- `level-editor-window`: EditorWindow vẽ lưới cấu hình `width×height`, chỉnh tay board/item/locked, nút New/Save/Load/Play.
- `image-to-level-import`: Đọc ảnh nxn, ánh xạ màu pixel → `ColorState` qua `BoardColorMap` để fill board cells.
- `item-auto-spawn`: Tự phân bổ item khớp số lượng từng màu board + cảnh báo khi lệch.

### Modified Capabilities
<!-- Không có capability spec sẵn nào trong openspec/specs/ thay đổi requirement. -->

## Impact

- **Code mới**: `LevelData` (data model), `LevelLoader`/`LevelBoardBuilder` (runtime build từ JSON), `LevelEditorWindow` (Editor), `BoardColorMap` (ScriptableObject), `ImageLevelImporter`, `ItemAutoSpawner` (logic phân bổ + validate).
- **Code hiện có liên quan**: tái dùng `BoardCell`, `Item`/`ColorGem`, `ColorState`, `Tray`; tái dùng/ tách thuật toán phân bổ màu từ [BoardGeneratorItem.cs](Assets/01Scripts/BoardGeneratorItem.cs) (`BuildInitialSpawnPlan`). `BoardGeneratorItem` đường Tilemap vẫn giữ, loader JSON là con đường song song.
- **Asset mới**: thư mục `Assets/06Level` (chứa `.json`), 1 `BoardColorMap` asset.
- **Dependencies**: chỉ Unity built-in (`JsonUtility`/ `Texture2D`/ `EditorWindow`); không thêm package ngoài.
