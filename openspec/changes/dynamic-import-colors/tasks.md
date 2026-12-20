## 1. Dynamic color identity & data model

- [x] 1.1 Tạo `ColorIds` (static): `DynamicBase=1000`, `Cap=16`, `IsDynamic(ColorState)`, `DynamicIndex(ColorState)`, `FromIndex(int)`
- [x] 1.2 Mở rộng `LevelData`: thêm `List<DynamicColorEntry> dynamicColors` + class `DynamicColorEntry { int id; Color color; }`; helper `TryGetDynamicColor(id, out Color)`
- [x] 1.3 Đảm bảo `LevelIO` round-trip `dynamicColors` (JsonUtility serialize `Color` — kiểm tra)

## 2. Import: capture + cluster + cap

- [x] 2.1 Thêm cấu trúc gom cụm trong `ImageLevelImporter`: gom màu opaque-không-khớp theo `clusterThreshold` (greedy centroid)
- [x] 2.2 Áp cap (16): vượt thì gom vào cụm gần nhất, set `capReached`
- [x] 2.3 Sửa `TryBuildLayout*` trả thêm `out List<DynamicColorEntry> dynamicColors, out bool capReached`; ô lạ → id động; trong suốt → None; defined → như cũ
- [x] 2.4 Tích hợp với 2 chế độ downscale (Average/DominantColor) — tính màu đại diện rồi mới phân loại defined/dynamic

## 3. Editor: palette động + render tint + reset

- [x] 3.1 Window giữ `List<DynamicColorEntry> dynamicColors`; `ColorOf`/lookup tra id→Color
- [x] 3.2 `DrawSprite` thêm tham số `tint`; ô/gem động vẽ sprite `White` tô màu (fallback color fill nếu thiếu White sprite)
- [x] 3.3 `DrawBoardPalette`/`DrawItemPalette` nối swatch động sau màu defined; chọn được làm `selectedBoardColor/itemColor`
- [x] 3.4 `ImportImage` nạp `dynamicColors` từ importer; hiện cảnh báo khi `capReached`
- [x] 3.5 Reset: `NewLevel` xoá list; `FromLevelData` nạp list của level; load level khác thay thế
- [x] 3.6 `ToLevelData`/`FromLevelData` ghi/đọc `dynamicColors`; validation + Auto-Spawn coi mỗi id động là loại riêng (kiểm tra `GetMismatches`, `DistributeBestEffort`)

## 4. Runtime build: tô tile + gem

- [x] 4.1 `LevelBoardBuilder.Build` dựng map `id→Color` từ `data.dynamicColors`
- [x] 4.2 Ô động: `SetTile(pos, whiteTile)` + `SetTileFlags(pos, TileFlags.None)` + `SetColor(pos, color)` (cần tile `White`)
- [x] 4.3 `ColorGem.SetupDynamic(int id, Color tint)`: `colorState=id`, `visualKey=White`, lưu tint; `RefreshSprite` dùng `visualKey` + `spriteRenderer.color=tint`
- [x] 4.4 `SpawnItems`: item màu động gọi `SetupDynamic`; màu thường giữ `SetupColorState`
- [x] 4.5 Thiếu asset `White` (tile/gem) → fallback placeholder + `Debug.LogWarning`

## 5. Setup & assets

- [x] 5.1 Builder thu thập White tile qua setup (FindAllBoardTiles); runtime gỡ Lock Color per-cell bằng `SetTileFlags(None)` nên tô được kể cả tile khoá màu
- [x] 5.2 `clusterThreshold` field trong window + importer, mặc định = `tolerance`

## 6. Verify

- [ ] 6.1 Compile sạch (read_console)
- [ ] 6.2 Import ảnh có vùng màu lạ → sinh đúng số màu động (gom cụm), hiện swatch, vẽ tô màu đúng
- [ ] 6.3 Save → Load round-trip giữ màu động; load level khác reset; New xoá
- [ ] 6.4 Play: ô + gem màu động hiện tô màu đúng; Auto-Spawn/validation đếm màu động như loại riêng
- [ ] 6.5 Ảnh nhiều sắc thái vượt cap → gom + cảnh báo
