# VTARCH Block Studio (v6.7)

Plugin **.NET 8 WPF Dark-Mode** chuyên dụng cho **Autodesk AutoCAD / AutoCAD Architecture 2025 – 2026** do **VTARCH** (`vtarchvn`) phát triển — tối ưu tốc độ vẽ kiến trúc, khởi tạo bộ Layer & Dim/TextStyle chuẩn trong 1 click, đo diện tích, chuẩn hóa nét màu Studio và xuất PDF/Ảnh 4K–8K trực tiếp trong AutoCAD.

---

## Cài đặt nhanh 1-Click (Không cần Visual Studio / .NET SDK)

1. Bấm nút xanh **`Code` → `Download ZIP`** ở góc trên bên phải và **giải nén** ra máy.
2. Nhấp đúp chạy file **`Install-VTARCH-BlockStudio.bat`**.
3. Đóng và mở lại **AutoCAD 2025 / 2026** → gõ lệnh **`VTSTUDIO`** (hoặc bấm tab **VTARCH** trên Ribbon) để sử dụng ngay!

> **Gỡ cài đặt:** chỉ cần chạy file **`Uninstall-VTARCH-BlockStudio.bat`**.
> **Yêu cầu hệ thống:** Autodesk AutoCAD / AutoCAD Architecture **2025 hoặc 2026** (Windows 64-bit).

---

## Tính năng nổi bật (v6.7)

### 1. Bộ Layer chuẩn VTARCH, TextStyle/DimStyle & Chuẩn hóa ByLayer (MỚI ở v6.0)
- **Tạo đủ 13 Layer chuẩn VTARCH trong 1 Click (`VTLAYERS`)**: tự tạo đúng tên (`KT- Net Cat`, `KT- Cot`, `KT-Cua`, `KT - Noi That`, `KT - Truc`, `KT- Dim`, `KT- Hatch`, `KT- Net Khuat`...), tự nạp đường nét trục (`ACAD_ISO04W100`) & nét đứt (`DASHED2`), áp sẵn **1 trong 3 Bộ màu Studio TrueColor**.
- **Lưu & áp bộ Layer riêng của bạn**: bấm **`Lưu Layer file này`** → lưu vào `VTARCH_Layers.txt` để áp sang mọi bản vẽ mới sau này.
- **Chuyển nhanh Layer đang vẽ & Ẩn/Hiện nhanh**: 8 nút chuyển layer tức thì (*Tường / Cột / Cửa / Nội thất / Dim / Ghi chú / Trục / Khuất*) + 4 nút ẩn/hiện nhanh (*Nội thất*, *Dim & Chữ*, *Hatch*, *Hiện tất cả `VTLAYON`*).
- **TextStyle & DimStyle chuẩn kiến trúc (`VTSTYLE`)**: 1 click tạo `VTARCH_TEXT` (Unicode tiếng Việt sạch) + 3 DimStyle tỷ lệ **`1/50` – `1/75` – `1/100`** (gạch xéo Architectural Tick, chữ đúng 2.3mm khi in A3) + tự cân `LTSCALE`.
- **Ép ByLayer & Xóa Layer rác (`VTBYLAYER`)**: đưa toàn bộ màu/nét về `ByLayer`, gom layer rác nhập ngoài (`1-60%淡显`, `P-家居陈设`, `FF-FURN`...) về đúng layer chuẩn rồi Purge sạch.

### 2. Vẽ Cửa, Cửa sổ & Cửa cuốn Dynamic gốc AutoCAD
- Hỗ trợ: **Cửa đi 1 cánh, 2 cánh, cửa lùa, cửa sổ 2/4 cánh, vách kính, Cửa cuốn Gara (`RollingShutter`)**.
- **Click 3 điểm** (*Bản lề → Khóa → Mép tường đối diện*) tự đo chiều dày tường & hướng mở, 3 chế độ khoét tường (`Wipeout` / Cắt tường / Không cắt).
- **100% Dynamic Block gốc AutoCAD**: gửi file `.dwg` sang máy không cài plugin vẫn sửa bình thường, 0 Layer rác.

### 3. Tủ bếp, Cầu thang, Nội thất & Ký hiệu nhanh
- **Tủ bếp**: Bếp thẳng (2 điểm) & Bếp chữ L (3 điểm) kèm chậu rửa, bếp từ, tủ lạnh.
- **Nội thất & Cầu thang**: Giường ngủ, tủ quần áo, bàn ăn, sofa, WC, cầu thang bộ tự chia bậc, thang máy.
- **Tiện ích mặt bằng**: Dim nhanh đa lớp (`VTDIM3`), Thống kê cửa ra bảng CAD + Excel (`VTSCHED`), Lật Trái/Phải (`VTFLIPLR`), Lật Trong/Ngoài (`VTFLIPIO`), Đổi Base Point (`VTBASEPT`).

### 4. Tính diện tích phòng 3 chế độ (`VTROOM` / `VTAREA_PT` / `VTAREA_PL`)
- **Quét hình chữ nhật**: chọn 2 góc, có tùy chọn tự ghi thêm **`Dài × Rộng`** (vd: `12.55 m² (2.65×4.74m)`).
- **Kích điểm đa giác tự do (`VTAREA_PT`)** & **Chọn khung Polyline / Hatch / Cạnh (`VTAREA_PL`)**.

### 5. In nhanh PDF & Xuất Ảnh 4K / 5K / 8K chuẩn Studio (`VTPLOT`, `VTIMG`, `VTPLOTSET`)
- **In nhanh PDF A3 / A4 đúng tỷ lệ (`Fit` hoặc khóa cứng `1/50` – `1/75` – `1/100` – `1/125` – `1/150` – `1/200`)** & **Xuất Ảnh trực tiếp** (**PNG 4K / 5K / 8K**, **JPG 4K**, **PNG nền trong 4K**) không cần qua PDF.
- **Tạo Layout A3 / A4 chuẩn tỷ lệ + 4 Mẫu Khung Tên từ Model trong 1 Click (`VTLAYOUT`, cập nhật v6.4)**:
  1. **Mẫu 1 — Khung mẫu VTARCH tích hợp sẵn (`VTARCH_KhungTen_Chuan.dwg`)**: tự căn vừa khổ A3/A4 ngay khi tạo Layout.
  2. **Mẫu 2 — Khung cột phải chuẩn TCVN (Block có Attribute, 100% font Arial Unicode)**: tự điền thông tin & nhấp đúp sửa nhanh, không lỗi dấu tiếng Việt.
  3. **Mẫu 3 — Khung ngang tối giản VTARCH Studio**: thanh ngang đáy gọn, tối ưu chiều ngang mặt bằng.
  4. **Mẫu 4 — Nạp file Khung tên `.DWG` riêng**: chọn 1 lần file khung tên công ty bạn.
  - **Tự động đồng bộ màu Studio trên Layout** khớp 100% với Bộ màu bạn chọn ở mục In PDF / Xuất Ảnh + tự khóa Viewport (`VTVPSCALE` / `VTVPLOCK`), bật `DIMASSOC=2` / `PSLTSCALE=1`.
- **Tùy chỉnh nơi lưu linh hoạt**: chọn sẵn thư mục xuất mặc định (`Chọn...` / `Mở` / `↺` đặt lại) hoặc bật **`Hỏi nơi lưu & tên file mỗi lần xuất (Save As)`** — áp dụng cho cả In PDF, Xuất Ảnh và In gộp Layout (`INPRO`).
- **3 Bộ Màu Studio TrueColor tích hợp sẵn**:
  1. **Bộ 1 — VTARCH Đen Than – Vàng Đồng** *(Mặc định, sang trọng — trình duyệt CĐT)*
  2. **Bộ 2 — Xanh Navy – Xám Hiện Đại** *(Tối giản, hiện đại)*
  3. **Bộ 3 — Đen – Xám Kỹ Thuật Sắc Nét** *(Đơn sắc phân cấp đậm–nhạt)*
- **In gộp nhiều Layout (`INPRO`)**, đánh số tự động (`SETKTSEQ`), reset tên (`RESETPRO`).

### 6. Xuất sang SketchUp 3D siêu sạch, Xếp tầng & Plugin `.rbz` 1-Click (`VTSU`, `VTSU_STACK` — cập nhật v6.6)
- **Xuất 1 tầng sạch (`VTSU`, cập nhật v6.7)**: tự động lọc sạch `Dim / Text / Hatch / Wipeout`, **tự phá tường `AEC_WALL` thành nét 2D chuẩn (không mất nét tường)**, **tự tách đúng trạng thái hiển thị của Dynamic Block (hết chồng hình giường/nội thất)**, **Flatten `Z = 0`**, **dời về gốc `(0, 0, 0)`**, gom sẵn **5–6 Tag 3D** (`01_TUONG`..`06_NOITHAT`) và lưu định dạng **AutoCAD 2018 DWG**.
- **Xếp chồng nhiều tầng tự động (`VTSU_STACK`)**: chọn lần lượt từng tầng + click 1 điểm giao trục chuẩn + nhập chiều cao tầng → tự xếp thẳng tắp mọi tầng theo trục `X–Y` ở đúng cao độ `Z` với Tag riêng từng tầng (`T1_...`, `T2_...`).
- **Tặng kèm Plugin SketchUp `.rbz` (`SketchUp_Plugin/VTARCH_SketchUp_Import3D.rbz`) — 0 cần gõ lệnh**:
  - Cài 1 lần trong SketchUp: **`Extensions → Extension Manager → Install Extension → VTARCH_SketchUp_Import3D.rbz`**.
  - Từ đó trở đi, xuất xong bên AutoCAD chỉ cần sang SketchUp bấm **`Extensions → VTARCH CAD → 3D → Nhập file vừa xuất từ AutoCAD (1-Click 3D)`** là tự Import đúng `mm`, tự đóng mặt (**Auto-Face**) và tự **Push/Pull tường & cột** lên đúng chiều cao tầng!

---

## Danh sách lệnh nhanh trong AutoCAD

| Lệnh | Chức năng |
|---|---|
| `VTSTUDIO` | Mở bảng điều khiển **VTARCH Block Studio v6.7** |
| `VTSU` / `VTSU_STACK` | Xuất mặt bằng siêu sạch `Z=0` (1 tầng / Xếp chồng nhiều tầng) sang SketchUp + Script 3D `.rb` |
| `VTLAYOUT` | Tạo nhanh Layout A3 + Khung tên + Viewport chuẩn tỷ lệ đã khóa từ vùng chọn Model |
| `VTVPSCALE` / `VTVPLOCK` | Đổi tỷ lệ chuẩn & Khóa / Mở khóa Viewport bên Layout |
| `VTLAYERS` | Tạo đủ 13 Layer chuẩn VTARCH (1 click) |
| `VTSTYLE` | Tạo TextStyle `VTARCH_TEXT` & 3 DimStyle chuẩn (`1/50`, `1/75`, `1/100`) |
| `VTBYLAYER` | Ép toàn bộ đối tượng về `ByLayer` & dọn Layer rác |
| `VTLAYON` | Bật sáng lại tất cả Layer |
| `VTROOM` / `VTAREA_PT` / `VTAREA_PL` | Tính diện tích phòng (Chữ nhật / Kích điểm / Chọn Polyline) |
| `VTDIM3` | Dim nhanh đa lớp |
| `VTSCHED` | Thống kê cửa ra bảng CAD & CSV/Excel |
| `VTPLOT` / `VTIMG` / `VTPLOTSET` | In nhanh PDF A3/A4, Xuất Ảnh 4K–8K, Chuẩn nét màu Studio |
| `INPRO` / `SETKTSEQ` / `RESETPRO` | In gộp nhiều Layout PDF & đánh số Layout tự động |

---

## Dành cho lập trình viên (Tự build từ mã nguồn)
```powershell
dotnet build VTARCH.BlockStudio.csproj -c Release
```
*(Yêu cầu .NET 8 SDK và AutoCAD 2025/2026 cài đặt trên máy.)*

---

© **VTARCH** — [github.com/vtarchvn/vtarch-block-studio](https://github.com/vtarchvn/vtarch-block-studio)
