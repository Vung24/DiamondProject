## Why

Khi import ảnh, pixel có màu **ngoài tolerance** (không khớp màu board nào trong `BoardColorMap`) hiện bị bỏ thành ô trống. Với ảnh nhiều sắc thái, GD mất nhiều vùng và phải tự thêm màu mới vào enum/asset. Cần cách **bắt màu lạ ngay khi import** thành các loại màu dùng tạm, không phải định nghĩa trước, để tái hiện ảnh đầy đủ.

## What Changes

- Khi import ảnh, pixel **ngoài tolerance** không còn bị bỏ trống mà được **gom theo cụm màu gần nhau** thành các **màu động** (dynamic colors) — mỗi cụm là **một loại riêng**, không gộp vào `White` hay vào nhau.
- Mỗi màu động được **hiển thị bằng tile/gem `White` tô (tint) sang màu cụm đó**; về mặt logic (đếm số lượng, match board/item, Auto-Spawn) nó là **một loại độc lập**.
- Giới hạn **tối đa ~16 màu động**; vượt cap thì gom pixel vào màu động gần nhất + cảnh báo.
- Màu động **hiện tạm trên palette Paint Board và Paint Item** của editor để GD chỉnh tay khi đang edit level.
- Màu động được **lưu theo level trong JSON**; **load level khác thì reset/thay** bằng bảng màu động của level mới; **New** cũng xoá hết.

## Capabilities

### New Capabilities
- `dynamic-import-colors`: Import gom pixel ngoài tolerance thành các màu động theo cụm gần nhau, có cap + cảnh báo khi vượt.
- `dynamic-color-model`: Biểu diễn & lưu màu động trong `LevelData`, dựng runtime bằng tile/gem `White` được tô màu; load/New reset.
- `dynamic-color-editor-palette`: Hiện màu động tạm trên palette Paint Board/Item trong editor; đếm/validate/Auto-Spawn coi mỗi màu động là loại riêng.

### Modified Capabilities
<!-- Các capability của change level-editor chưa archive; thay đổi nằm ở phần mở rộng, mô tả trong các capability mới ở trên. -->

## Impact

- **Data model**: mở rộng [LevelData.cs](Assets/01Scripts/Level/LevelData.cs) thêm danh sách màu động (id + Color); board/item value dùng dải id riêng cho màu động.
- **Import**: [ImageLevelImporter.cs](Assets/01Scripts/Level/ImageLevelImporter.cs) — bước gom cụm màu lạ + sinh màu động (cap).
- **Editor**: [LevelEditorWindow.cs](Assets/Editor/LevelEditorWindow.cs) — palette động, render ô/gem tô màu, reset khi New/Load.
- **Runtime**: [LevelBoardBuilder.cs](Assets/01Scripts/Level/LevelBoardBuilder.cs) — vẽ tile/gem `White` tô màu động (tilemap `SetColor` / `SpriteRenderer.color`); cần `White` BoardTile **không Lock Color**.
- **Phân bổ**: [ItemColorDistributor.cs](Assets/01Scripts/Level/ItemColorDistributor.cs) — hoạt động sẵn với id màu bất kỳ (màu động là loại riêng).
- Không thêm package ngoài; `JsonUtility` serialize `Color` được.
