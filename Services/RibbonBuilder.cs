using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;

namespace VTARCH.BlockStudio.Services
{
    public static class RibbonBuilder
    {
        private const string TabId = "VTARCH_RIBBON_TAB";

        public static void EnsureRibbonTab()
        {
            try
            {
                var ribbon = ComponentManager.Ribbon;
                if (ribbon == null) return;

                // Remove old VTARCH tab if reloading a newer version
                for (int i = ribbon.Tabs.Count - 1; i >= 0; i--)
                {
                    if (ribbon.Tabs[i].Id == TabId || ribbon.Tabs[i].Title == "VTARCH")
                        ribbon.Tabs.RemoveAt(i);
                }

                var tab = new RibbonTab { Title = "VTARCH", Id = TabId };

                // Panel 1: Block Studio + AI MCP
                var p1Src = new RibbonPanelSource { Title = "Block Studio" };
                var p1 = new RibbonPanel { Source = p1Src };

                p1Src.Items.Add(MakeButton("VTARCH\nBlock Studio", "VTSTUDIO", true, "VT", Color.FromRgb(180, 160, 125)));
                p1Src.Items.Add(MakeButton("Bật / Tắt\nAI MCP", "VTMCP", true, "AI", Color.FromRgb(16, 185, 129)));

                var row1 = new RibbonRowPanel();
                row1.Items.Add(MakeButton("Lật Trái/Phải", "VTFLIPLR", false, "↔", Color.FromRgb(148, 163, 184)));
                row1.Items.Add(new RibbonRowBreak());
                row1.Items.Add(MakeButton("Lật Trong/Ngoài", "VTFLIPIO", false, "↕", Color.FromRgb(148, 163, 184)));
                row1.Items.Add(new RibbonRowBreak());
                row1.Items.Add(MakeButton("Đổi Base Point", "VTBASEPT", false, "⌖", Color.FromRgb(239, 68, 68)));
                p1Src.Items.Add(row1);
                tab.Panels.Add(p1);

                // Panel 2: Mặt bằng & Chuẩn hóa
                var p2Src = new RibbonPanelSource { Title = "Mặt bằng & Chuẩn" };
                var p2 = new RibbonPanel { Source = p2Src };

                p2Src.Items.Add(MakeButton("Bộ Layer\nVTARCH", "VTLAYERS", true, "LA", Color.FromRgb(56, 189, 248)));
                p2Src.Items.Add(MakeButton("Dọn Layer\n& ByLayer", "VTBYLAYER", true, "CL", Color.FromRgb(16, 185, 129)));

                var row2 = new RibbonRowPanel();
                row2.Items.Add(MakeButton("Text & Dim chuẩn", "VTSTYLE", false, "ST", Color.FromRgb(180, 160, 125)));
                row2.Items.Add(new RibbonRowBreak());
                row2.Items.Add(MakeButton("Nhãn phòng (m²)", "VTROOM", false, "m²", Color.FromRgb(180, 160, 125)));
                row2.Items.Add(new RibbonRowBreak());
                row2.Items.Add(MakeButton("Dim nhanh đa lớp", "VTDIM3", false, "D3", Color.FromRgb(148, 163, 184)));
                p2Src.Items.Add(row2);
                tab.Panels.Add(p2);

                // Panel 3: Xuất bản vẽ (Tạo Layout A3 + In nhanh PDF + Xuất Ảnh 4K + SketchUp + INPRO)
                var p3Src = new RibbonPanelSource { Title = "Layout & Xuất file" };
                var p3 = new RibbonPanel { Source = p3Src };
                p3Src.Items.Add(MakeButton("Tạo Layout\nA3 1/100", "VTLAYOUT", true, "A3", Color.FromRgb(168, 85, 247)));
                p3Src.Items.Add(MakeButton("In nhanh\nPDF A3", "VTPLOT", true, "PDF", Color.FromRgb(239, 68, 68)));
                p3Src.Items.Add(MakeButton("Xuất Ảnh\n4K Nét", "VTIMG", true, "IMG", Color.FromRgb(16, 185, 129)));
                p3Src.Items.Add(MakeButton("Xuất sang\nSketchUp", "VTSU", true, "SU", Color.FromRgb(56, 189, 248)));
                p3Src.Items.Add(MakeButton("In gộp\nLayout", "INPRO", true, "LAY", Color.FromRgb(245, 158, 11)));
                tab.Panels.Add(p3);

                ribbon.Tabs.Add(tab);
            }
            catch { }
        }

        private static RibbonButton MakeButton(string text, string cmd, bool isLarge, string glyph, Color accent)
        {
            var img16 = RenderBadgeIcon(16, glyph, accent);
            var img32 = RenderBadgeIcon(32, glyph, accent);
            return new RibbonButton
            {
                Text = text,
                ShowText = true,
                ShowImage = true,
                Size = isLarge ? RibbonItemSize.Large : RibbonItemSize.Standard,
                Orientation = isLarge ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal,
                Image = img16,
                LargeImage = img32,
                CommandParameter = cmd + " ",
                CommandHandler = new AcadCmdHandler()
            };
        }

        private static ImageSource RenderBadgeIcon(int size, string glyph, Color accent)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new SolidColorBrush(Color.FromRgb(28, 33, 40));
                var pen = new Pen(new SolidColorBrush(accent), size >= 32 ? 2.0 : 1.2);
                dc.DrawRoundedRectangle(bg, pen, new Rect(1, 1, size - 2, size - 2), size * 0.22, size * 0.22);

                var ft = new FormattedText(
                    glyph,
                    System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size >= 32 ? 12.5 : 8.5,
                    new SolidColorBrush(accent),
                    1.0);
                dc.DrawText(ft, new Point((size - ft.Width) / 2.0, (size - ft.Height) / 2.0));
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private sealed class AcadCmdHandler : ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) => true;
            public void Execute(object parameter)
            {
                var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                string cmd = parameter as string ?? (parameter as RibbonCommandItem)?.CommandParameter as string;
                if (doc != null && !string.IsNullOrWhiteSpace(cmd))
                    doc.SendStringToExecute("\x03\x03" + cmd, true, false, false);
            }
        }
    }
}
