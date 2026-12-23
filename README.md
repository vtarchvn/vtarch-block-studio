# VTARCH Block Studio v7.0 — All-in-One (AutoCAD + AI MCP + SketchUp 3D)

Bộ công cụ **miễn phí cho cộng đồng kiến trúc sư & kỹ sư Việt Nam** do **VTARCH** (`vtarchvn`) phát triển cho **Autodesk AutoCAD / AutoCAD Architecture 2025 – 2026**:
- **Plugin vẽ kiến trúc tốc độ cao (.NET 8 WPF Dark-Mode)**
- **Tích hợp sẵn AI MCP (`RTK.AcadBridge` + `RTK.McpServer`)** để **Google Antigravity** & **Claude Desktop** nhìn thấy và **vẽ trực tiếp trong AutoCAD** theo bộ nguyên tắc chuẩn VTARCH
- **Plugin SketchUp `.rbz` 1-Click** xuất mặt bằng sạch `Z=0`, xếp tầng & tự dựng tường 3D

---

## HƯỚNG DẪN CÀI ĐẶT & SỬ DỤNG NHANH (KHÔNG CẦN BIẾT CODE)

### Bước 1: Cài đặt vào AutoCAD (1 Click)
1. Bấm nút xanh **`Code` → `Download ZIP`** ở góc trên bên phải trang này và **giải nén** ra máy.
2. Nhấp đúp chạy file **`Install-VTARCH-BlockStudio.bat`** *(tự cài cả VTARCH Block Studio v7.0 + AI MCP Server + RTK.AcadBridge)*.
3. Đóng và mở lại **AutoCAD 2025 / 2026** → gõ lệnh **`VTSTUDIO`** (hoặc bấm tab **`VTARCH`** trên thanh Ribbon).

> **Yêu cầu:** Windows 64-bit, AutoCAD / AutoCAD Architecture **2025 hoặc 2026**. (Gỡ cài đặt: chạy `Uninstall-VTARCH-BlockStudio.bat`).

---

### Bước 2: Kích hoạt AI vẽ trực tiếp trong AutoCAD (Antigravity / Claude Desktop)
1. Trong AutoCAD, mở bảng **`VTSTUDIO`** → chọn tab **`In & Tiện ích`** → mục **`AI MCP`**.
2. Bấm **`Cài vào Antigravity (1-Click)`** *(hoặc **`Cài vào Claude Desktop`**)* — plugin tự cấu hình file JSON và bật sẵn mã bảo mật `token` cục bộ.
3. Khởi động lại **Antigravity / Claude Desktop** → từ giờ bạn chỉ cần chat (ví dụ: *"Kiểm tra lỗi bản vẽ đang mở"*, *"Đề xuất và vẽ phương án căn hộ Studio cho vùng tôi đang chọn"*...) là AI tự vẽ thẳng lên file `.dwg`!
4. Muốn **tắt / bật nhanh** hoặc chuyển sang chế độ **Chỉ đọc (`Read-Only`)** bất kỳ lúc nào: bấm ngay nút **`Bật / Tắt AI MCP`** trên bảng Studio hoặc nút **`AI`** trên Ribbon AutoCAD (`VTMCP`).

#### Nguyên tắc vẽ chuẩn VTARCH tích hợp sẵn cho AI:
Mọi AI khi kết nối qua `RTK.McpServer` đều tự động tuân thủ:
- Vẽ đúng tỷ lệ thật **`1:1 mm`** trên Model Space, dùng đúng **13 Layer chuẩn VTARCH** & **`ByLayer`**.
- Ưu tiên tái sử dụng **Block thật** có sẵn trong bản vẽ hoặc vẽ đồ nội thất chuẩn kích thước công thái học.
- Dùng font **`VTARCH_TEXT` (Arial Unicode)** không lỗi dấu tiếng Việt & DimStyle **`VTARCH_1-100`**.
- Tự chạy kiểm tra **0/0/0** (0 chữ đè chữ, 0 chữ đè đồ, 0 cửa/đồ va chạm) và đảm bảo logic hộp gen/MEP trước khi báo xong.

---

### Bước 3: Xuất sang SketchUp 3D không cần gõ lệnh (`.rbz`)
1. Mở **SketchUp** (2017 → 2026) → vào **`Extensions → Extension Manager → Install Extension`** → chọn file **`SketchUp_Plugin/VTARCH_SketchUp_Import3D.rbz`** (chỉ cài 1 lần duy nhất).
2. **Bên AutoCAD**: bấm **`Xuất 1 tầng → SketchUp`** (`VTSU`) hoặc **`Xếp nhiều tầng → SU`** (`VTSU_STACK`) và quét mặt bằng.
   *(Tự động phá tường `AEC_WALL` tránh mất nét, phá Dynamic Block đúng trạng thái hiển thị, lọc sạch Dim/Text/Hatch, Flatten `Z=0`, dời về gốc `(0,0)` và chia sẵn Tag 3D!)*
3. **Bên SketchUp**: bấm **`Extensions → VTARCH CAD → 3D → Nhập file vừa xuất từ AutoCAD (1-Click 3D)`** → tự nhập đúng `mm`, tự đóng mặt (**Auto-Face**) và tự **Push/Pull tường & cột** lên đúng chiều cao tầng!

---

## TỔNG HỢP TÍNH NĂNG NỔI BẬT (v7.0)

| Nhóm tính năng | Chi tiết |
|---|---|
| **AI MCP All-in-One** | Bật/Tắt & Chế độ Chỉ đọc ngay trong CAD (`VTMCP`), cài 1-Click cho **Antigravity** & **Claude Desktop**, nhúng sẵn nguyên tắc vẽ kiến trúc chuẩn VTARCH |
| **Layer, Text & DimStyle chuẩn** | 1 Click tạo đủ **13 Layer chuẩn VTARCH** (`VTLAYERS`), lưu/nạp bộ Layer riêng, 8 nút chuyển Layer nhanh, 4 nút Ẩn/Hiện nhóm Layer, tạo `VTARCH_TEXT` + 3 DimStyle (`1/50`, `1/75`, `1/100`), ép `ByLayer` & xóa Layer rác (`VTBYLAYER`) |
| **Layout A3/A4 & 4 Mẫu Khung Tên** | Quét vùng Model → tự tạo Layout A3/A4 1:1 (`VTLAYOUT`) kèm **Khung mẫu tích hợp sẵn**, **Khung cột phải TCVN có Attribute (Arial Unicode)**, **Khung ngang tối giản**, hoặc **nạp file `.DWG` riêng**; tự khóa Viewport (`VTVPSCALE` / `VTVPLOCK`) |
| **In PDF đúng tỷ lệ & Ảnh 4K–8K** | In nhanh PDF A3/A4 khóa cứng tỷ lệ **`1/50`–`1/200`** hoặc `Fit` (`VTPLOT`), xuất thẳng **PNG 4K/5K/8K & JPG 4K** (`VTIMG`), **3 Bộ Màu Studio TrueColor**, tùy chỉnh **Nơi lưu / Save As**, in gộp nhiều Layout (`INPRO` / `SETKTSEQ` / `RESETPRO`) |
| **Xuất SketchUp 3D + `.rbz`** | Lọc rác 2D, tự phá `AEC_WALL` & Dynamic Block, `Z=0`, dời gốc `(0,0)`, xếp chồng nhiều tầng theo trục (`VTSU` / `VTSU_STACK`) + plugin `.rbz` tự đóng mặt & dựng tường 3D |
| **Vẽ Kiến trúc nhanh** | Cửa đi/cửa sổ/cửa cuốn Dynamic gốc (`Wipeout` tự khoét tường), Tủ bếp thẳng/L, Nội thất, Cầu thang, Đo diện tích phòng 3 chế độ (`VTROOM` / `VTAREA_PT` / `VTAREA_PL`) kèm `Dài × Rộng`, Dim 3 lớp (`VTDIM3`), Thống kê cửa (`VTSCHED`) |

---

## Danh sách lệnh nhanh trong AutoCAD

| Lệnh | Chức năng |
|---|---|
| `VTSTUDIO` | Mở bảng điều khiển **VTARCH Block Studio v7.0** |
| `VTMCP` / `VTMCP_AGY` | Bật/Tắt nhanh **AI MCP** / Cấu hình 1-Click cho **Antigravity** |
| `VTLAYERS` / `VTSTYLE` / `VTBYLAYER` | Tạo 13 Layer chuẩn / TextStyle & DimStyle / Ép `ByLayer` & dọn rác |
| `VTLAYOUT` / `VTVPSCALE` / `VTVPLOCK` | Tạo Layout A3 + Khung tên / Đổi tỷ lệ & Khóa Viewport |
| `VTPLOT` / `VTIMG` / `INPRO` | In nhanh PDF đúng tỷ lệ / Xuất Ảnh 4K–8K / In gộp nhiều Layout |
| `VTSU` / `VTSU_STACK` | Xuất sạch `Z=0` sang SketchUp (1 tầng / Xếp nhiều tầng 3D) |
| `VTROOM` / `VTAREA_PT` / `VTAREA_PL` | Đo diện tích phòng (Chữ nhật / Kích điểm / Chọn Polyline) |
| `VTDIM3` / `VTSCHED` | Dim nhanh đa lớp / Thống kê cửa ra CAD & Excel |

---

© **VTARCH** — [github.com/vtarchvn/vtarch-block-studio](https://github.com/vtarchvn/vtarch-block-studio)
