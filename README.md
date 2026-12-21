# VTARCH Block Studio (v5.9)

Plugin **.NET 8 WPF Dark-Mode** chuyên dụng cho **Autodesk AutoCAD / AutoCAD Architecture 2025 – 2026** do **VTARCH** (`vtarchvn`) phát triển — tối ưu tốc độ vẽ kiến trúc, đo diện tích, chuẩn hóa nét màu Studio và xuất PDF/Ảnh 4K–8K trực tiếp trong AutoCAD.

---

## Cài đặt nhanh 1-Click (Không cần Visual Studio / .NET SDK)

1. Bấm nút xanh **`Code` → `Download ZIP`** ở góc trên bên phải và **giải nén** ra máy.
2. Nhấp đúp chạy file **`Install-VTARCH-BlockStudio.bat`**.
3. Đóng và mở lại **AutoCAD 2025 / 2026** → gõ lệnh **`VTSTUDIO`** (hoặc bấm tab **VTARCH** trên Ribbon) để sử dụng ngay!

> **Gỡ cài đặt:** chỉ cần chạy file **`Uninstall-VTARCH-BlockStudio.bat`**.
> **Yêu cầu hệ thống:** Autodesk AutoCAD / AutoCAD Architecture **2025 hoặc 2026** (Windows 64-bit).

---

## Tính năng nổi bật (v5.9)

### 1. Vẽ Cửa, Cửa sổ & Cửa cuốn Dynamic gốc AutoCAD
- Hỗ trợ: **Cửa đi 1 cánh, 2 cánh, cửa lùa, cửa sổ 2/4 cánh, vách kính, Cửa cuốn Gara (`RollingShutter`)**.
- **Click 3 điểm** (*Bản lề → Khóa → Mép tường đối diện*) tự đo chiều dày tường & hướng mở.
- **3 chế độ khoét tường**: `Wipeout` ẩn khung (tự liền tường khi di chuyển), Cắt tách tường, hoặc Không cắt.
- **100% Dynamic Block gốc AutoCAD**: gửi file `.dwg` sang máy không cài plugin vẫn kéo/lật/sửa bình thường, không sinh Layer rác.

### 2. Tủ bếp, Cầu thang, Nội thất & Ký hiệu nhanh
- **Tủ bếp**: Bếp thẳng (2 điểm) & Bếp chữ L (3 điểm) kèm chậu rửa, bếp từ, tủ lạnh.
- **Nội thất & Cầu thang**: Giường ngủ, tủ quần áo, bàn ăn, cầu thang bộ tự chia bậc.
- **Tiện ích mặt bằng**: Dim nhanh 3 lớp (`VTDIM3`), Thống kê cửa ra bảng AutoCAD + Excel (`VTSCHED`), Dọn Layer rác (`VTCLEAN`), Lật Trái/Phải (`VTFLIPLR`), Lật Trong/Ngoài (`VTFLIPIO`), Đổi Base Point không nhảy vị trí (`VTBASEPT`).

### 3. Tính diện tích phòng 3 chế độ (`VTROOM` / `VTAREA_PT` / `VTAREA_PL`)
- **Quét hình chữ nhật**: chọn 2 góc, có tùy chọn tự ghi thêm kích thước **`Dài × Rộng`** (vd: `12.55 m² (2.65×4.74m)`).
- **Kích điểm đa giác tự do (`VTAREA_PT`)**: đo nhanh phòng méo, phòng chữ L.
- **Chọn khung Polyline / Hatch / Cạnh (`VTAREA_PL`)**: hỗ trợ cả Polyline khép kín thủ công.

### 4. In nhanh PDF & Xuất Ảnh 4K / 5K / 8K chuẩn Studio (`VTPLOT`, `VTIMG`, `VTPLOTSET`)
- **In nhanh PDF A3 / A4**: quét vùng trên Model Space, tự xoay Ngang/Dọc vừa khít trang.
- **Xuất Ảnh siêu nét trực tiếp** (không cần qua PDF): **PNG 4K / 5K / 8K**, **JPG 4K**, **PNG nền trong suốt 4K**.
- **3 Bộ Màu Studio TrueColor tích hợp sẵn** (giúp bản vẽ nền trắng đậm nét, có chiều sâu, không bạc màu Dim/Trục):
  1. **Bộ 1 — VTARCH Đen Than – Vàng Đồng** *(Mặc định, sang trọng — phù hợp trình duyệt chủ đầu tư)*
  2. **Bộ 2 — Xanh Navy – Xám Hiện Đại** *(Tối giản, hiện đại)*
  3. **Bộ 3 — Đen – Xám Kỹ Thuật Sắc Nét** *(Chuẩn hồ sơ thi công đơn sắc phân cấp đậm–nhạt)*

### 5. In hàng loạt nhiều Layout & Quản lý tên tờ (`INPRO`, `SETKTSEQ`, `RESETPRO`)
- **`SETKTSEQ`**: đánh số tự động hàng loạt Layout (`KT-01`, `KT-02`...).
- **`INPRO`**: xuất nhiều Layout gộp thành 1 file PDF duy nhất.
- **`RESETPRO`**: đặt lại tên Layout mặc định.

---

## Danh sách lệnh nhanh trong AutoCAD

| Lệnh | Chức năng |
|---|---|
| `VTSTUDIO` | Mở bảng điều khiển **VTARCH Block Studio** |
| `VTROOM` / `VTAREA_PT` / `VTAREA_PL` | Tính diện tích phòng (Chữ nhật / Kích điểm / Chọn Polyline) |
| `VTDIM3` | Dim nhanh đa lớp |
| `VTSCHED` | Thống kê cửa ra bảng CAD & CSV/Excel |
| `VTCLEAN` | Dọn Layer rác |
| `VTPLOT` | In nhanh PDF A3 / A4 |
| `VTIMG` | Xuất ảnh nhanh 4K / 5K / 8K |
| `VTPLOTSET` | Chuẩn hóa nét & màu Studio cho toàn bộ Layer |
| `INPRO` / `SETKTSEQ` / `RESETPRO` | In gộp nhiều Layout PDF & đánh số Layout tự động |

---

## Dành cho lập trình viên (Tự build từ mã nguồn)
```powershell
dotnet build VTARCH.BlockStudio.csproj -c Release
```
*(Yêu cầu .NET 8 SDK và AutoCAD 2025/2026 cài đặt trên máy.)*

---

© **VTARCH** — [github.com/vtarchvn/vtarch-block-studio](https://github.com/vtarchvn/vtarch-block-studio)
