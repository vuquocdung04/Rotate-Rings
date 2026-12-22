# Rank List (bảng xếp hạng giả lập)

Popup hiện khi qua level. Dữ liệu là **giả**, chỉ để chạy hiệu ứng: người chơi bắt đầu ở hạng 42–43 rồi trượt lên hạng 34.

## 1. Luồng

```
Piece.TryBreak ─► Piece.Broken (static event)
                     │
LevelFlow ◄──────────┘  còn piece nào chưa vỡ?  không ─► Cleared
   │                                                     │
   │  PostEvent(EventID.LEVEL_COMPLETE), chờ ~0.6s        │
   └─► PopupManager.Show<RankListBox>() ◄────────────────┘
          │
          └─ btnContinue ─► Close() ─► level kế (UseProfile.Level++ khi không Testing) ─► LevelLoader.LoadCurrent()
```

- `Piece`: thêm `public static event Action<Piece> Broken;`, gọi trong `TryBreak()` sau khi đặt `IsBroken = true`.
- `LevelFlow` (gắn trên object `Level`, cạnh `LevelLoader`): nghe `Broken`, quét `Piece.All` (bỏ qua `IsBroken`), hết piece thì qua level. `Win()` public để ép qua level.
- **Nút Win** trong `GameConfigWindow`: chỉ bật khi đang Play, gọi `FindFirstObjectByType<LevelFlow>().Win()`.

## 2. Prefab

`RankListBox : BaseBox, IPopupScale`. Addressable key = `RankListBox` (PopupManager load theo tên type), thêm entry vào `PopupCatalogSO`.

```
RankListBox            CanvasGroup, GraphicRaycaster, RankListBox
└─ mainPanel           khung popup
   ├─ title / timer
   ├─ Viewport         RectMask2D, hiện ~7 dòng
   │  └─ Content       các dòng bot, KHÔNG dùng LayoutGroup (để tween vị trí)
   │     └─ PlayerRow  dòng người chơi, luôn SetAsLastSibling để đè lên bot
   └─ btnContinue
```

Dòng (`RankRow`): `txtRank`, `imgAvatar`, `txtName`, `txtAcorn`. Mọi sprite là field trên Inspector để thay art không cần sửa code.

## 3. Dữ liệu giả

| Thông số | Giá trị |
|---|---|
| `firstRank` .. `lastRank` | 30 .. 45 (16 slot) |
| `startRank` | `Random.Range(42, 44)` |
| `targetRank` | 34 |
| Tên bot | mảng tên cố định, xáo trộn mỗi lần mở |
| Quả thông bot | giảm dần theo hạng: `top - (rank - firstRank) * step + jitter`, luôn giữ thứ tự |
| Quả thông người chơi | đầu = số của bot ngay dưới `startRank` − 1; cuối = số của bot hạng 34 cũ + 1 |

## 4. Bố cục slot

Không dùng LayoutGroup. Vị trí dòng tính tay:

```csharp
float SlotY(int rank) => -(rank - firstRank) * rowStep;   // rowStep = chiều cao dòng + khoảng cách
```

Content cao `(lastRank - firstRank + 1) * rowStep`. Cuộn bằng `content.anchoredPosition.y`, kẹp trong `[0, contentH - viewportH]`.

## 5. Timeline hiệu ứng (DOTween, `SetUpdate(true)`, `SetLink(gameObject)`)

| t (s) | Việc |
|---|---|
| 0 | Popup scale-in (`IPopupScale`). Cuộn sẵn để `startRank` nằm giữa viewport. |
| 0.35 | PlayerRow nhấc lên: `DOScale(1.06)` + bóng đổ, nút Continue khoá. |
| 0.5 → 1.7 | Tween `playerPos` từ `SlotY(startRank)` tới `SlotY(targetRank)`, `Ease.InOutCubic`. |
| trong lúc trượt | `OnUpdate`: `rank = Round(-playerPos / rowStep) + firstRank`; khi `rank` giảm qua một bot, bot đó `DOAnchorPosY(SlotY(rank+1), 0.15f)` và `txtRank` +1. `txtRank` người chơi = `rank`. Content cuộn theo người chơi. |
| song song | `txtAcorn` người chơi đếm từ số đầu đến số cuối (`TMP_Text.CountTo`). |
| 1.7 | PlayerRow hạ xuống `DOScale(1)` + `DOPunchScale`, bật nút Continue. |

## 6. Lưu ý

- Mỗi lần `InitState()`: kill tween cũ, sinh lại dữ liệu giả, đặt lại vị trí/scale của mọi dòng.
- Dòng bot tạo một lần (pool 16 dòng), chỉ đổi dữ liệu khi mở lại.
- Popup không đọc/ghi save; số quả thông thật vẫn ở `UseProfile.Acorn`.

## 7. File

| File | Mới / sửa |
|---|---|
| `01_RotateRings/Scripts/Piece.cs` | sửa: event `Broken` |
| `01_RotateRings/Scripts/LevelFlow.cs` | mới |
| `01_RotateRings/Scripts/UI/RankListBox.cs`, `RankRow.cs` | mới |
| `01_RotateRings/Scripts/Editor/GameConfigWindow.cs` | sửa: nút Win |
| `00_Game/Prefabs/Popups/RankListBox.prefab` | mới, Addressable `RankListBox` |
| `Resources/PopupCatalogSO.asset` | thêm entry `RankListBox` |
