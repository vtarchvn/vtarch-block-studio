using System;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.PlottingServices;

namespace VTARCH.BlockStudio.Services
{
    public static class LayoutEngine
    {
        public static string CreateLayoutFromModelWindow(
            string sheetCode,
            string sheetTitle,
            string projectName,
            int scaleDenom = 100,
            string paper = "A3",
            bool colorAccentMode = true)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            if (scaleDenom <= 0) scaleDenom = 100;
            sheetCode = string.IsNullOrWhiteSpace(sheetCode) ? "KT-01" : sheetCode.Trim();
            sheetTitle = string.IsNullOrWhiteSpace(sheetTitle) ? "MẶT BẰNG KIẾN TRÚC" : sheetTitle.Trim().ToUpperInvariant();
            projectName = string.IsNullOrWhiteSpace(projectName) ? "CÔNG TRÌNH NHÀ Ở" : projectName.Trim().ToUpperInvariant();

            // 1. Ensure we are in Model Space to pick the floor plan window
            try
            {
                if (!string.Equals(LayoutManager.Current.CurrentLayout, "Model", StringComparison.OrdinalIgnoreCase))
                    LayoutManager.Current.CurrentLayout = "Model";
            }
            catch { }

            var p1Res = ed.GetPoint($"\n[VTARCH Tạo Layout {paper} 1/{scaleDenom}] Chọn góc 1 vùng mặt bằng bên Model: ");
            if (p1Res.Status != PromptStatus.OK) return "Đã hủy tạo Layout.";
            var p2Res = ed.GetCorner($"\n[VTARCH Tạo Layout {paper} 1/{scaleDenom}] Chọn góc 2 vùng mặt bằng bên Model: ", p1Res.Value);
            if (p2Res.Status != PromptStatus.OK) return "Đã hủy tạo Layout.";

            Point3d pt1 = p1Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d pt2 = p2Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            double cx = (pt1.X + pt2.X) * 0.5;
            double cy = (pt1.Y + pt2.Y) * 0.5;
            double winW = Math.Abs(pt2.X - pt1.X);
            double winH = Math.Abs(pt2.Y - pt1.Y);
            if (winW < 10 || winH < 10) return "Vùng chọn quá nhỏ.";

            // Paper dimensions in mm (Landscape)
            bool isA4 = string.Equals(paper, "A4", StringComparison.OrdinalIgnoreCase);
            double paperW = isA4 ? 297.0 : 420.0;
            double paperH = isA4 ? 210.0 : 297.0;

            string layoutName = sheetCode;
            string fitWarning = "";

            try
            {
                using (doc.LockDocument())
                {
                    var lm = LayoutManager.Current;
                    int suffix = 2;
                    while (lm.LayoutExists(layoutName))
                    {
                        layoutName = $"{sheetCode}-{suffix}";
                        suffix++;
                    }

                    ObjectId layoutId = lm.CreateLayout(layoutName);
                    lm.CurrentLayout = layoutName;

                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var lay = (Layout)tr.GetObject(layoutId, OpenMode.ForWrite);

                        // 2. Configure Page Setup: A3/A4 Landscape 1:1 (mm) with DWG To PDF.pc3
                        try
                        {
                            var psv = PlotSettingsValidator.Current;
                            using (var ps = new PlotSettings(false))
                            {
                                ps.CopyFrom(lay);
                                psv.SetPlotConfigurationName(ps, "DWG To PDF.pc3", null);
                                psv.RefreshLists(ps);

                                string targetKey = isA4 ? "ISO_full_bleed_A4" : "ISO_full_bleed_A3";
                                string fallbackKey = isA4 ? "ISO_A4" : "ISO_A3";
                                string chosenMedia = null;
                                var media = psv.GetCanonicalMediaNameList(ps);
                                foreach (string m in media)
                                {
                                    if (m.IndexOf(targetKey, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                        m.IndexOf(isA4 ? "297" : "420", StringComparison.OrdinalIgnoreCase) >= 0)
                                    { chosenMedia = m; break; }
                                }
                                if (chosenMedia == null)
                                {
                                    foreach (string m in media)
                                    {
                                        if (m.IndexOf(fallbackKey, StringComparison.OrdinalIgnoreCase) >= 0)
                                        { chosenMedia = m; break; }
                                    }
                                }
                                if (chosenMedia != null) psv.SetCanonicalMediaName(ps, chosenMedia);

                                psv.SetPlotPaperUnits(ps, PlotPaperUnit.Millimeters);
                                psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Layout);
                                psv.SetUseStandardScale(ps, true);
                                psv.SetStdScaleType(ps, StdScaleType.StdScale1To1);
                                psv.SetPlotRotation(ps, ps.PlotPaperSize.X >= ps.PlotPaperSize.Y ? PlotRotation.Degrees000 : PlotRotation.Degrees090);

                                string ctb = colorAccentMode ? "acad.ctb" : "monochrome.ctb";
                                if (psv.GetPlotStyleSheetList().Contains(ctb))
                                    psv.SetCurrentStyleSheet(ps, ctb);

                                ps.PrintLineweights = true;
                                ps.PlotPlotStyles = true;
                                ps.PlotTransparency = true;
                                ps.ShowPlotStyles = true;
                                lay.CopyFrom(ps);
                            }
                        }
                        catch { }

                        var btr = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForWrite);

                        // 3. Remove AutoCAD's default auto-generated viewport (keep only the Paper Space base viewport #1)
                        bool skippedFirstVp = false;
                        foreach (ObjectId eid in btr)
                        {
                            if (eid.IsErased) continue;
                            var ent = tr.GetObject(eid, OpenMode.ForRead) as Viewport;
                            if (ent == null) continue;
                            if (!skippedFirstVp && ent.Number == 1)
                            {
                                skippedFirstVp = true;
                                continue;
                            }
                            ent.UpgradeOpen();
                            ent.Erase();
                        }

                        // Ensure needed layers exist
                        EnsureLayerSimple(db, tr, "Defpoints", Color.FromColorIndex(ColorMethod.ByAci, 7), LineWeight.LineWeight009, plottable: false);
                        EnsureLayerSimple(db, tr, "KT- Net Cat", Color.FromRgb(32, 36, 42), LineWeight.LineWeight035, plottable: true);
                        EnsureLayerSimple(db, tr, "KT- Net Manh", Color.FromRgb(120, 116, 110), LineWeight.LineWeight009, plottable: true);
                        EnsureLayerSimple(db, tr, "KT- Ghi Chu", Color.FromRgb(25, 28, 34), LineWeight.LineWeight018, plottable: true);

                        ObjectId textStyleId = GetVtarchTextStyleId(db, tr);

                        // 4. Draw crisp VTARCH Title Block (1:1 mm on Paper Space)
                        double mL = 15.0, mR = 8.0, mT = 8.0, mB = 8.0;
                        double innerX0 = mL, innerY0 = mB, innerX1 = paperW - mR, innerY1 = paperH - mT;
                        double tbH = isA4 ? 26.0 : 30.0;

                        // Outer paper guide (Defpoints - no plot) & bold inner border
                        AddPaperRect(btr, tr, 0, 0, paperW, paperH, "Defpoints", 0.0);
                        AddPaperRect(btr, tr, innerX0, innerY0, innerX1, innerY1, "KT- Net Cat", 0.5);

                        // Bottom title strip spanning full width inside frame (modern studio horizontal bar!)
                        double tbY1 = innerY0 + tbH;
                        AddPaperLine(btr, tr, innerX0, tbY1, innerX1, tbY1, "KT- Net Cat");

                        double colBrand = isA4 ? 46.0 : 58.0;
                        double colProject = isA4 ? 78.0 : 120.0;
                        double colScale = isA4 ? 36.0 : 44.0;
                        double colCode = isA4 ? 34.0 : 42.0;
                        double x1 = innerX0 + colBrand;
                        double x2 = x1 + colProject;
                        double x4 = innerX1 - colCode;
                        double x3 = x4 - colScale;

                        AddPaperLine(btr, tr, x1, innerY0, x1, tbY1, "KT- Net Manh");
                        AddPaperLine(btr, tr, x2, innerY0, x2, tbY1, "KT- Net Manh");
                        AddPaperLine(btr, tr, x3, innerY0, x3, tbY1, "KT- Net Manh");
                        AddPaperLine(btr, tr, x4, innerY0, x4, tbY1, "KT- Net Manh");

                        // Brand cell
                        AddPaperText(btr, tr, "VTARCH", (innerX0 + x1) * 0.5, innerY0 + tbH * 0.62, isA4 ? 5.2 : 6.2, textStyleId, "KT- Ghi Chu", center: true);
                        AddPaperText(btr, tr, "ARCHITECTURE & INTERIOR", (innerX0 + x1) * 0.5, innerY0 + tbH * 0.25, isA4 ? 1.8 : 2.1, textStyleId, "KT- Net Manh", center: true);

                        // Project cell
                        AddPaperText(btr, tr, "CÔNG TRÌNH:", x1 + 3.0, innerY0 + tbH * 0.72, 2.0, textStyleId, "KT- Net Manh", center: false);
                        AddPaperText(btr, tr, projectName, x1 + 3.0, innerY0 + tbH * 0.34, isA4 ? 2.6 : 3.2, textStyleId, "KT- Ghi Chu", center: false);

                        // Drawing Title cell
                        AddPaperText(btr, tr, "TÊN BẢN VẼ:", x2 + 3.0, innerY0 + tbH * 0.72, 2.0, textStyleId, "KT- Net Manh", center: false);
                        AddPaperText(btr, tr, sheetTitle, x2 + 3.0, innerY0 + tbH * 0.34, isA4 ? 3.0 : 3.8, textStyleId, "KT- Ghi Chu", center: false);

                        // Scale & Date cell
                        AddPaperText(btr, tr, "TỶ LỆ", (x3 + x4) * 0.5, innerY0 + tbH * 0.76, 1.9, textStyleId, "KT- Net Manh", center: true);
                        AddPaperText(btr, tr, $"1/{scaleDenom}", (x3 + x4) * 0.5, innerY0 + tbH * 0.45, isA4 ? 3.2 : 3.8, textStyleId, "KT- Ghi Chu", center: true);
                        AddPaperText(btr, tr, DateTime.Now.ToString("dd/MM/yyyy"), (x3 + x4) * 0.5, innerY0 + tbH * 0.16, 1.8, textStyleId, "KT- Net Manh", center: true);

                        // Sheet Code cell
                        AddPaperText(btr, tr, "KÝ HIỆU", (x4 + innerX1) * 0.5, innerY0 + tbH * 0.76, 1.9, textStyleId, "KT- Net Manh", center: true);
                        AddPaperText(btr, tr, sheetCode, (x4 + innerX1) * 0.5, innerY0 + tbH * 0.36, isA4 ? 4.2 : 5.2, textStyleId, "KT- Ghi Chu", center: true);

                        // 5. Create Scaled & Auto-Locked Viewport inside the clean area above Title Strip
                        double vpPad = 3.0;
                        double vpX0 = innerX0 + vpPad;
                        double vpY0 = tbY1 + vpPad;
                        double vpX1 = innerX1 - vpPad;
                        double vpY1 = innerY1 - vpPad;
                        double vpW = Math.Max(40.0, vpX1 - vpX0);
                        double vpH = Math.Max(40.0, vpY1 - vpY0);

                        // Check if picked Model window fits at selected scale
                        double reqW = winW / scaleDenom;
                        double reqH = winH / scaleDenom;
                        if (reqW > vpW || reqH > vpH)
                        {
                            int suggest = (int)Math.Ceiling(Math.Max(winW / vpW, winH / vpH) / 25.0) * 25;
                            fitWarning = $" (Lưu ý: hình hơi lớn hơn khung {paper} ở 1/{scaleDenom}, gợi ý thử 1/{Math.Max(scaleDenom + 25, suggest)})";
                        }

                        var vp = new Viewport
                        {
                            CenterPoint = new Point3d((vpX0 + vpX1) * 0.5, (vpY0 + vpY1) * 0.5, 0),
                            Width = vpW,
                            Height = vpH,
                            Layer = "Defpoints"
                        };
                        btr.AppendEntity(vp);
                        tr.AddNewlyCreatedDBObject(vp, true);

                        vp.ViewDirection = Vector3d.ZAxis;
                        vp.ViewTarget = Point3d.Origin;
                        vp.ViewCenter = new Point2d(cx, cy);
                        vp.CustomScale = 1.0 / scaleDenom;
                        vp.On = true;
                        vp.Locked = true;

                        tr.Commit();
                    }
                }

                try { Application.SetSystemVariable("PSLTSCALE", 1); } catch { }
                try { Application.SetSystemVariable("DIMASSOC", 2); } catch { }
                try { Application.SetSystemVariable("WIPEOUTFRAME", 0); } catch { }
                doc.SendStringToExecute("_.ZOOM _E ", true, false, false);

                return $"Đã tạo Layout [{layoutName}] ({paper} chuẩn tỷ lệ 1/{scaleDenom}, đã khóa Viewport)!{fitWarning}";
            }
            catch (Exception ex)
            {
                return "Lỗi tạo Layout: " + ex.Message;
            }
        }

        public static string SetSelectedViewportScale(int scaleDenom)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;
            if (scaleDenom <= 0) scaleDenom = 100;

            var peo = new PromptEntityOptions($"\n[VTARCH Viewport] Chọn viền Viewport cần đặt tỷ lệ 1/{scaleDenom}: ");
            peo.SetRejectMessage("\nHãy chọn đúng đối tượng Viewport bên Layout.");
            peo.AddAllowedClass(typeof(Viewport), true);
            var res = ed.GetEntity(peo);
            if (res.Status != PromptStatus.OK) return "Đã hủy đổi tỷ lệ Viewport.";

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var vp = (Viewport)tr.GetObject(res.ObjectId, OpenMode.ForWrite);
                vp.Locked = false;
                vp.CustomScale = 1.0 / scaleDenom;
                vp.On = true;
                vp.Locked = true;
                tr.Commit();
            }

            try { Application.SetSystemVariable("PSLTSCALE", 1); } catch { }
            try { Application.SetSystemVariable("DIMASSOC", 2); } catch { }
            ed.Regen();
            return $"Đã đặt Viewport đúng tỷ lệ 1/{scaleDenom} và tự khóa chống trôi!";
        }

        public static string ToggleSelectedViewportLock()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            var peo = new PromptEntityOptions("\n[VTARCH Viewport] Chọn viền Viewport để Khóa / Mở khóa: ");
            peo.SetRejectMessage("\nHãy chọn đúng đối tượng Viewport bên Layout.");
            peo.AddAllowedClass(typeof(Viewport), true);
            var res = ed.GetEntity(peo);
            if (res.Status != PromptStatus.OK) return "Đã hủy.";

            bool nowLocked;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var vp = (Viewport)tr.GetObject(res.ObjectId, OpenMode.ForWrite);
                vp.Locked = !vp.Locked;
                nowLocked = vp.Locked;
                tr.Commit();
            }
            return nowLocked ? "Đã KHÓA Viewport (lăn chuột không bị lệch tỷ lệ)." : "Đã MỞ KHÓA Viewport (nhấp đúp vào trong để Pan căn hình, xong nhớ khóa lại!).";
        }

        private static void EnsureLayerSimple(Database db, Transaction tr, string name, Color col, LineWeight lw, bool plottable)
        {
            var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lyt.Has(name)) return;
            lyt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = name,
                Color = col,
                LineWeight = lw,
                IsPlottable = plottable
            };
            lyt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static ObjectId GetVtarchTextStyleId(Database db, Transaction tr)
        {
            var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (tst.Has("VTARCH_TEXT")) return tst["VTARCH_TEXT"];
            return db.Textstyle;
        }

        private static void AddPaperRect(BlockTableRecord btr, Transaction tr, double x0, double y0, double x1, double y1, string layer, double width)
        {
            var pl = new Polyline(4);
            pl.AddVertexAt(0, new Point2d(x0, y0), 0, width, width);
            pl.AddVertexAt(1, new Point2d(x1, y0), 0, width, width);
            pl.AddVertexAt(2, new Point2d(x1, y1), 0, width, width);
            pl.AddVertexAt(3, new Point2d(x0, y1), 0, width, width);
            pl.Closed = true;
            pl.Layer = layer;
            pl.ColorIndex = 256;
            btr.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
        }

        private static void AddPaperLine(BlockTableRecord btr, Transaction tr, double x0, double y0, double x1, double y1, string layer)
        {
            var ln = new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0))
            {
                Layer = layer,
                ColorIndex = 256
            };
            btr.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void AddPaperText(BlockTableRecord btr, Transaction tr, string content, double x, double y, double height, ObjectId styleId, string layer, bool center)
        {
            var txt = new DBText
            {
                TextString = content,
                Height = height,
                TextStyleId = styleId,
                Layer = layer,
                ColorIndex = 256,
                Position = new Point3d(x, y, 0)
            };
            if (center)
            {
                txt.HorizontalMode = TextHorizontalMode.TextCenter;
                txt.VerticalMode = TextVerticalMode.TextVerticalMid;
                txt.AlignmentPoint = new Point3d(x, y, 0);
            }
            else
            {
                txt.HorizontalMode = TextHorizontalMode.TextLeft;
                txt.VerticalMode = TextVerticalMode.TextVerticalMid;
                txt.AlignmentPoint = new Point3d(x, y, 0);
            }
            btr.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }
    }
}
