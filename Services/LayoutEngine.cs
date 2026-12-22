using System;
using System.Collections.Generic;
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
        // templateMode: 0 = Khung mẫu của tôi (bundled VTARCH_KhungTen_Chuan.dwg), 1 = Khung cột phải chuẩn TCVN (Attribute), 2 = Khung ngang tối giản VTARCH, 3 = File .DWG riêng
        public static string CreateLayoutFromModelWindow(
            string sheetCode,
            string sheetTitle,
            string projectName,
            int scaleDenom = 100,
            string paper = "A3",
            bool colorAccentMode = true,
            int templateMode = 0,
            string customDwgPath = null,
            string clientName = "CHỦ ĐẦU TƯ",
            int themeIndex = 0)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            if (scaleDenom <= 0) scaleDenom = 100;
            sheetCode = string.IsNullOrWhiteSpace(sheetCode) ? "KT-01" : sheetCode.Trim();
            sheetTitle = string.IsNullOrWhiteSpace(sheetTitle) ? "MẶT BẰNG KIẾN TRÚC" : sheetTitle.Trim().ToUpperInvariant();
            projectName = string.IsNullOrWhiteSpace(projectName) ? "CÔNG TRÌNH NHÀ Ở" : projectName.Trim().ToUpperInvariant();
            clientName = string.IsNullOrWhiteSpace(clientName) ? "CHỦ ĐẦU TƯ" : clientName.Trim().ToUpperInvariant();

            string resolvedDwg = customDwgPath;
            if (templateMode == 0)
            {
                resolvedDwg = FindBundledTitleBlockPath("VTARCH_KhungTen_Chuan");
                if (string.IsNullOrWhiteSpace(resolvedDwg))
                    templateMode = 1; // fallback to TCVN Attribute block if bundled DWG missing
            }
            else if (templateMode == 3 && (string.IsNullOrWhiteSpace(customDwgPath) || !File.Exists(customDwgPath)))
            {
                return "Chưa chọn file Khung tên .dwg hợp lệ — hãy bấm 'Chọn .dwg...' trước!";
            }

            // Synchronize layer colors, lineweights & transparency with the selected Studio Theme FIRST!
            PlotEngine.NormalizePlotLayers(colorAccentMode, themeIndex);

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

                        // 3. Remove AutoCAD's default auto-generated viewport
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

                        // Ensure standard layers exist
                        EnsureLayerSimple(db, tr, "Defpoints", Color.FromColorIndex(ColorMethod.ByAci, 7), LineWeight.LineWeight009, plottable: false);
                        EnsureLayerSimple(db, tr, "KT- Net Cat", Color.FromRgb(32, 36, 42), LineWeight.LineWeight035, plottable: true);
                        EnsureLayerSimple(db, tr, "KT- Net Manh", Color.FromRgb(120, 116, 110), LineWeight.LineWeight009, plottable: true);
                        EnsureLayerSimple(db, tr, "KT- Ghi Chu", Color.FromRgb(25, 28, 34), LineWeight.LineWeight018, plottable: true);

                        ObjectId textStyleId = EnsureVtarchTextStyle(db, tr);

                        // Attribute values map for auto-filling
                        var attValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["CONG_TY"] = "VTARCH ARCHITECTURE",
                            ["DIA_CHI_CTY"] = "Nha Trang • www.vtarch.vn",
                            ["CHU_DAU_TU"] = clientName,
                            ["CONG_TRINH"] = projectName,
                            ["DIA_DIEM"] = "VIỆT NAM",
                            ["HANG_MUC"] = "KIẾN TRÚC",
                            ["TEN_BAN_VE"] = sheetTitle,
                            ["TY_LE"] = $"1/{scaleDenom}",
                            ["SO_HIEU"] = sheetCode,
                            ["KY_HIEU"] = sheetCode,
                            ["NGAY"] = DateTime.Now.ToString("dd/MM/yyyy"),
                            ["GIAM_DOC"] = "KTS. VTARCH",
                            ["CHU_TRI"] = "KTS. VTARCH",
                            ["THIET_KE"] = "VTARCH TEAM",
                            ["THE_HIEN"] = "VTARCH TEAM"
                        };

                        // 4. Insert selected Title Block template and compute clean Viewport bounds
                        double mL = 15.0, mR = 8.0, mT = 8.0, mB = 8.0;
                        double innerX0 = mL, innerY0 = mB, innerX1 = paperW - mR, innerY1 = paperH - mT;
                        double vpX0, vpY0, vpX1, vpY1;

                        if (templateMode == 0 || templateMode == 3)
                        {
                            // Bundled user's title block (0) or external custom .DWG (3)
                            InsertCustomDwgTitleBlock(db, tr, btr, resolvedDwg, paperW, paperH, attValues);
                            double rightReserve = isA4 ? 58.0 : 76.0;
                            vpX0 = innerX0 + 3.0;
                            vpY0 = innerY0 + 3.0;
                            vpX1 = innerX1 - rightReserve;
                            vpY1 = innerY1 - 3.0;
                        }
                        else if (templateMode == 2)
                        {
                            // Horizontal Studio Title Bar (Bottom strip)
                            double tbH = isA4 ? 26.0 : 30.0;
                            DrawHorizontalTitleBlock(btr, tr, paperW, paperH, mL, mR, mT, mB, tbH, isA4, textStyleId, projectName, sheetTitle, sheetCode, scaleDenom);
                            vpX0 = innerX0 + 3.0;
                            vpY0 = innerY0 + tbH + 3.0;
                            vpX1 = innerX1 - 3.0;
                            vpY1 = innerY1 - 3.0;
                        }
                        else
                        {
                            // Mode 1: Right-Column TCVN Title Block as reusable Attribute Block!
                            double colW = isA4 ? 56.0 : 68.0;
                            InsertTcvnRightColumnBlock(db, tr, btr, paperW, paperH, mL, mR, mT, mB, colW, isA4, textStyleId, attValues);
                            vpX0 = innerX0 + 3.0;
                            vpY0 = innerY0 + 3.0;
                            vpX1 = innerX1 - colW - 3.0;
                            vpY1 = innerY1 - 3.0;
                        }

                        double vpW = Math.Max(40.0, vpX1 - vpX0);
                        double vpH = Math.Max(40.0, vpY1 - vpY0);

                        // Check if picked Model window fits at selected scale
                        double reqW = winW / scaleDenom;
                        double reqH = winH / scaleDenom;
                        if (reqW > vpW || reqH > vpH)
                        {
                            int suggest = (int)Math.Ceiling(Math.Max(winW / vpW, winH / vpH) / 25.0) * 25;
                            fitWarning = $" (Lưu ý: hình hơi lớn hơn khung {paper} ở 1/{scaleDenom}, gợi ý 1/{Math.Max(scaleDenom + 25, suggest)})";
                        }

                        // 5. Create Scaled & Auto-Locked Viewport on Defpoints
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
                try { Application.SetSystemVariable("LWDISPLAY", 1); } catch { }
                try { Application.SetSystemVariable("PLOTTRANSPARENCYOVERRIDE", 2); } catch { }
                ed.Regen();
                doc.SendStringToExecute("_.ZOOM _E ", true, false, false);

                string tplLabel = templateMode == 0 ? "Khung mẫu của bạn" : (templateMode == 1 ? "Khung cột phải TCVN" : (templateMode == 2 ? "Khung ngang Studio" : "Khung .DWG riêng"));
                return $"Đã tạo Layout [{layoutName}] ({paper} 1/{scaleDenom} • {tplLabel} • Màu #{themeIndex + 1})!{fitWarning}";
            }
            catch (Exception ex)
            {
                return "Lỗi tạo Layout: " + ex.Message;
            }
        }

        // =====================================================================
        // TEMPLATE 1: RIGHT-COLUMN TCVN TITLE BLOCK (BLOCK WITH ATTRIBUTES)
        // =====================================================================
        private static void InsertTcvnRightColumnBlock(
            Database db, Transaction tr, BlockTableRecord paperSpace,
            double paperW, double paperH, double mL, double mR, double mT, double mB, double colW,
            bool isA4, ObjectId textStyleId, Dictionary<string, string> attValues)
        {
            string blkName = isA4 ? "VT_KHUNGTEN_A4_TCVN" : "VT_KHUNGTEN_A3_TCVN";
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            ObjectId blkId;

            if (bt.Has(blkName))
            {
                blkId = bt[blkName];
                // Upgrade any legacy block definition in this drawing to clean Arial Unicode VTARCH_TEXT
                var existingDef = (BlockTableRecord)tr.GetObject(blkId, OpenMode.ForRead);
                foreach (ObjectId eid in existingDef)
                {
                    if (eid.IsErased) continue;
                    var e = tr.GetObject(eid, OpenMode.ForRead);
                    if (e is DBText dt && dt.TextStyleId != textStyleId) { dt.UpgradeOpen(); dt.TextStyleId = textStyleId; }
                    else if (e is MText mt && mt.TextStyleId != textStyleId) { mt.UpgradeOpen(); mt.TextStyleId = textStyleId; }
                    else if (e is AttributeDefinition ad && ad.TextStyleId != textStyleId) { ad.UpgradeOpen(); ad.TextStyleId = textStyleId; }
                }
            }
            else
            {
                var def = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
                blkId = bt.Add(def);
                tr.AddNewlyCreatedDBObject(def, true);

                double x0 = mL, y0 = mB, x1 = paperW - mR, y1 = paperH - mT;
                double cx0 = x1 - colW; // Left edge of right title column
                double sc = isA4 ? 0.78 : 1.0;

                // Paper guide (Defpoints) & outer border
                AddPaperRect(def, tr, 0, 0, paperW, paperH, "Defpoints", 0.0);
                AddPaperRect(def, tr, x0, y0, x1, y1, "KT- Net Cat", 0.45);
                AddPaperLine(def, tr, cx0, y0, cx0, y1, "KT- Net Cat");

                // Build vertical stack from TOP (y1) downwards matching classic TCVN / khung ten dh layout:
                double curY = y1;
                double hLogo = 34 * sc;
                double hNotes = 54 * sc;
                double hClient = 46 * sc;
                double hStaff = 58 * sc;
                double hRev = 26 * sc;
                double hCat = 18 * sc;
                double hTitle = 28 * sc;
                // Remaining bottom height -> Scale + Sheet Code

                // 1. Brand / Company block
                double yLogoB = curY - hLogo;
                AddPaperLine(def, tr, cx0, yLogoB, x1, yLogoB, "KT- Net Cat");
                AddAttDef(def, tr, "CONG_TY", "Tên công ty", "VTARCH", (cx0 + x1) * 0.5, curY - hLogo * 0.38, 6.0 * sc, textStyleId, "KT- Ghi Chu", center: true);
                AddAttDef(def, tr, "DIA_CHI_CTY", "Địa chỉ / Web", "Nha Trang • www.vtarch.vn", (cx0 + x1) * 0.5, curY - hLogo * 0.76, 2.0 * sc, textStyleId, "KT- Net Manh", center: true);
                curY = yLogoB;

                // 2. Technical Coordination Notes (GHI CHÚ)
                double yNotesB = curY - hNotes;
                AddPaperLine(def, tr, cx0, yNotesB, x1, yNotesB, "KT- Net Manh");
                AddPaperText(def, tr, "GHI CHÚ:", cx0 + 2.5, curY - 4.0 * sc, 2.2 * sc, textStyleId, "KT- Ghi Chu", center: false);
                AddPaperMText(def, tr,
                    "- Trước khi thi công, đơn vị thi công phải kiểm tra kích thước thực tế và phối hợp bản vẽ các bộ môn KT - KC - MEP.\n- Nếu phát hiện sai khác phải báo ngay cho đơn vị thiết kế xử lý.",
                    cx0 + 2.5, curY - 7.5 * sc, colW - 5.0, 1.85 * sc, textStyleId, "KT- Net Manh");
                curY = yNotesB;

                // 3. Client / Project / Location
                double yClientB = curY - hClient;
                AddPaperLine(def, tr, cx0, yClientB, x1, yClientB, "KT- Net Cat");
                AddPaperText(def, tr, "CHỦ ĐẦU TƯ:", cx0 + 2.5, curY - 4.0 * sc, 1.9 * sc, textStyleId, "KT- Net Manh", center: false);
                AddAttDef(def, tr, "CHU_DAU_TU", "Chủ đầu tư", "CHỦ ĐẦU TƯ", (cx0 + x1) * 0.5, curY - 10.5 * sc, 2.8 * sc, textStyleId, "KT- Ghi Chu", center: true);
                AddPaperLine(def, tr, cx0, curY - 15.5 * sc, x1, curY - 15.5 * sc, "KT- Net Manh");

                AddPaperText(def, tr, "CÔNG TRÌNH:", cx0 + 2.5, curY - 19.5 * sc, 1.9 * sc, textStyleId, "KT- Net Manh", center: false);
                AddAttDef(def, tr, "CONG_TRINH", "Tên công trình", "CÔNG TRÌNH NHÀ Ở", (cx0 + x1) * 0.5, curY - 26.5 * sc, 3.0 * sc, textStyleId, "KT- Ghi Chu", center: true);
                AddPaperLine(def, tr, cx0, curY - 32.0 * sc, x1, curY - 32.0 * sc, "KT- Net Manh");

                AddPaperText(def, tr, "ĐỊA ĐIỂM:", cx0 + 2.5, curY - 36.0 * sc, 1.9 * sc, textStyleId, "KT- Net Manh", center: false);
                AddAttDef(def, tr, "DIA_DIEM", "Địa điểm", "VIỆT NAM", (cx0 + x1) * 0.5, curY - 41.5 * sc, 2.3 * sc, textStyleId, "KT- Ghi Chu", center: true);
                curY = yClientB;

                // 4. Staff signatures (Giám đốc / Chủ trì / Thiết kế / Thể hiện)
                double yStaffB = curY - hStaff;
                AddPaperLine(def, tr, cx0, yStaffB, x1, yStaffB, "KT- Net Cat");
                double splitStaff = cx0 + colW * 0.36;
                AddPaperLine(def, tr, splitStaff, yStaffB, splitStaff, curY, "KT- Net Manh");
                string[][] staffRows = new[]
                {
                    new[] { "GIÁM ĐỐC", "GIAM_DOC", "KTS. VTARCH" },
                    new[] { "CHỦ TRÌ",  "CHU_TRI",  "KTS. VTARCH" },
                    new[] { "THIẾT KẾ", "THIET_KE", "VTARCH TEAM" },
                    new[] { "THỂ HIỆN", "THE_HIEN", "VTARCH TEAM" }
                };
                double rowH = hStaff / 4.0;
                for (int i = 0; i < 4; i++)
                {
                    double ryTop = curY - i * rowH;
                    double ryBot = ryTop - rowH;
                    if (i > 0) AddPaperLine(def, tr, cx0, ryTop, x1, ryTop, "KT- Net Manh");
                    AddPaperText(def, tr, staffRows[i][0], (cx0 + splitStaff) * 0.5, (ryTop + ryBot) * 0.5, 1.85 * sc, textStyleId, "KT- Net Manh", center: true);
                    AddAttDef(def, tr, staffRows[i][1], staffRows[i][0], staffRows[i][2], (splitStaff + x1) * 0.5, (ryTop + ryBot) * 0.5, 2.2 * sc, textStyleId, "KT- Ghi Chu", center: true);
                }
                curY = yStaffB;

                // 5. Revision Table (HIỆU CHỈNH: LẦN | NGÀY | DUYỆT)
                double yRevB = curY - hRev;
                AddPaperLine(def, tr, cx0, yRevB, x1, yRevB, "KT- Net Cat");
                double rHdr = yRevB + hRev * 0.62;
                AddPaperLine(def, tr, cx0, rHdr, x1, rHdr, "KT- Net Manh");
                double rCol1 = cx0 + colW * 0.22, rCol2 = cx0 + colW * 0.64;
                AddPaperLine(def, tr, rCol1, yRevB, rCol1, rHdr, "KT- Net Manh");
                AddPaperLine(def, tr, rCol2, yRevB, rCol2, rHdr, "KT- Net Manh");
                AddPaperText(def, tr, "HIỆU CHỈNH", (cx0 + x1) * 0.5, (curY + rHdr) * 0.5, 1.9 * sc, textStyleId, "KT- Ghi Chu", center: true);
                AddPaperText(def, tr, "LẦN", (cx0 + rCol1) * 0.5, rHdr - 3.5 * sc, 1.7 * sc, textStyleId, "KT- Net Manh", center: true);
                AddPaperText(def, tr, "NGÀY", (rCol1 + rCol2) * 0.5, rHdr - 3.5 * sc, 1.7 * sc, textStyleId, "KT- Net Manh", center: true);
                AddPaperText(def, tr, "DUYỆT", (rCol2 + x1) * 0.5, rHdr - 3.5 * sc, 1.7 * sc, textStyleId, "KT- Net Manh", center: true);
                AddPaperText(def, tr, "00", (cx0 + rCol1) * 0.5, yRevB + 4.0 * sc, 1.9 * sc, textStyleId, "KT- Ghi Chu", center: true);
                AddAttDef(def, tr, "NGAY", "Ngày xuất", "01/01/2026", (rCol1 + rCol2) * 0.5, yRevB + 4.0 * sc, 1.9 * sc, textStyleId, "KT- Ghi Chu", center: true);
                curY = yRevB;

                // 6. Category (HẠNG MỤC)
                double yCatB = curY - hCat;
                AddPaperLine(def, tr, cx0, yCatB, x1, yCatB, "KT- Net Manh");
                AddPaperText(def, tr, "HẠNG MỤC:", cx0 + 2.5, curY - 3.8 * sc, 1.8 * sc, textStyleId, "KT- Net Manh", center: false);
                AddAttDef(def, tr, "HANG_MUC", "Hạng mục", "KIẾN TRÚC", (cx0 + x1) * 0.5, yCatB + 6.0 * sc, 2.8 * sc, textStyleId, "KT- Ghi Chu", center: true);
                curY = yCatB;

                // 7. Drawing Title (TÊN BẢN VẼ)
                double yTitleB = curY - hTitle;
                AddPaperLine(def, tr, cx0, yTitleB, x1, yTitleB, "KT- Net Cat");
                AddPaperText(def, tr, "TÊN BẢN VẼ:", cx0 + 2.5, curY - 4.0 * sc, 1.85 * sc, textStyleId, "KT- Net Manh", center: false);
                AddAttDef(def, tr, "TEN_BAN_VE", "Tên bản vẽ", "MẶT BẰNG KIẾN TRÚC", (cx0 + x1) * 0.5, (curY - 5.0 * sc + yTitleB) * 0.5, 3.2 * sc, textStyleId, "KT- Ghi Chu", center: true);
                curY = yTitleB;

                // 8. Bottom Box: TỶ LỆ (Left) | SỐ HIỆU BẢN VẼ (Right)
                double splitBot = cx0 + colW * 0.42;
                AddPaperLine(def, tr, splitBot, y0, splitBot, curY, "KT- Net Cat");
                AddPaperText(def, tr, "TỶ LỆ", (cx0 + splitBot) * 0.5, curY - 4.5 * sc, 1.9 * sc, textStyleId, "KT- Net Manh", center: true);
                AddAttDef(def, tr, "TY_LE", "Tỷ lệ", "1/100", (cx0 + splitBot) * 0.5, (y0 + curY - 5.0 * sc) * 0.5, 3.4 * sc, textStyleId, "KT- Ghi Chu", center: true);

                AddPaperText(def, tr, "SỐ HIỆU BẢN VẼ", (splitBot + x1) * 0.5, curY - 4.5 * sc, 1.9 * sc, textStyleId, "KT- Net Manh", center: true);
                AddAttDef(def, tr, "SO_HIEU", "Số hiệu bản vẽ", "KT-01", (splitBot + x1) * 0.5, (y0 + curY - 5.0 * sc) * 0.5, 4.8 * sc, textStyleId, "KT- Ghi Chu", center: true);
            }

            // Insert BlockReference into Paper Space & populate all AttributeReferences!
            var br = new BlockReference(Point3d.Origin, blkId) { Layer = "0" };
            paperSpace.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);

            var defRead = (BlockTableRecord)tr.GetObject(blkId, OpenMode.ForRead);
            foreach (ObjectId eid in defRead)
            {
                if (eid.IsErased) continue;
                var ad = tr.GetObject(eid, OpenMode.ForRead) as AttributeDefinition;
                if (ad == null || ad.Constant) continue;

                var ar = new AttributeReference();
                ar.SetAttributeFromBlock(ad, br.BlockTransform);
                if (attValues.TryGetValue(ad.Tag, out string val))
                    ar.TextString = val;
                br.AttributeCollection.AppendAttribute(ar);
                tr.AddNewlyCreatedDBObject(ar, true);
            }
        }

        // =====================================================================
        // TEMPLATE 2: HORIZONTAL STUDIO TITLE BAR (BOTTOM STRIP)
        // =====================================================================
        private static void DrawHorizontalTitleBlock(
            BlockTableRecord btr, Transaction tr,
            double paperW, double paperH, double mL, double mR, double mT, double mB, double tbH,
            bool isA4, ObjectId textStyleId, string projectName, string sheetTitle, string sheetCode, int scaleDenom)
        {
            double innerX0 = mL, innerY0 = mB, innerX1 = paperW - mR, innerY1 = paperH - mT;
            AddPaperRect(btr, tr, 0, 0, paperW, paperH, "Defpoints", 0.0);
            AddPaperRect(btr, tr, innerX0, innerY0, innerX1, innerY1, "KT- Net Cat", 0.5);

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

            AddPaperText(btr, tr, "VTARCH", (innerX0 + x1) * 0.5, innerY0 + tbH * 0.62, isA4 ? 5.2 : 6.2, textStyleId, "KT- Ghi Chu", center: true);
            AddPaperText(btr, tr, "ARCHITECTURE & INTERIOR", (innerX0 + x1) * 0.5, innerY0 + tbH * 0.25, isA4 ? 1.8 : 2.1, textStyleId, "KT- Net Manh", center: true);

            AddPaperText(btr, tr, "CÔNG TRÌNH:", x1 + 3.0, innerY0 + tbH * 0.72, 2.0, textStyleId, "KT- Net Manh", center: false);
            AddPaperText(btr, tr, projectName, x1 + 3.0, innerY0 + tbH * 0.34, isA4 ? 2.6 : 3.2, textStyleId, "KT- Ghi Chu", center: false);

            AddPaperText(btr, tr, "TÊN BẢN VẼ:", x2 + 3.0, innerY0 + tbH * 0.72, 2.0, textStyleId, "KT- Net Manh", center: false);
            AddPaperText(btr, tr, sheetTitle, x2 + 3.0, innerY0 + tbH * 0.34, isA4 ? 3.0 : 3.8, textStyleId, "KT- Ghi Chu", center: false);

            AddPaperText(btr, tr, "TỶ LỆ", (x3 + x4) * 0.5, innerY0 + tbH * 0.76, 1.9, textStyleId, "KT- Net Manh", center: true);
            AddPaperText(btr, tr, $"1/{scaleDenom}", (x3 + x4) * 0.5, innerY0 + tbH * 0.45, isA4 ? 3.2 : 3.8, textStyleId, "KT- Ghi Chu", center: true);
            AddPaperText(btr, tr, DateTime.Now.ToString("dd/MM/yyyy"), (x3 + x4) * 0.5, innerY0 + tbH * 0.16, 1.8, textStyleId, "KT- Net Manh", center: true);

            AddPaperText(btr, tr, "KÝ HIỆU", (x4 + innerX1) * 0.5, innerY0 + tbH * 0.76, 1.9, textStyleId, "KT- Net Manh", center: true);
            AddPaperText(btr, tr, sheetCode, (x4 + innerX1) * 0.5, innerY0 + tbH * 0.36, isA4 ? 4.2 : 5.2, textStyleId, "KT- Ghi Chu", center: true);
        }

        // =====================================================================
        // TEMPLATE 3: EXTERNAL USER .DWG TITLE BLOCK IMPORTER
        // =====================================================================
        private static void InsertCustomDwgTitleBlock(
            Database db, Transaction tr, BlockTableRecord paperSpace,
            string dwgPath, double paperW, double paperH, Dictionary<string, string> attValues)
        {
            string safeName = "VT_CUSTOM_TB_" + Path.GetFileNameWithoutExtension(dwgPath).Replace(" ", "_");
            if (safeName.Length > 48) safeName = safeName.Substring(0, 48);

            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            ObjectId blkId;
            if (bt.Has(safeName))
            {
                blkId = bt[safeName];
            }
            else
            {
                using (var extDb = new Database(false, true))
                {
                    extDb.ReadDwgFile(dwgPath, FileShare.Read, true, "");
                    blkId = db.Insert(safeName, extDb, true);
                }
            }

            var br = new BlockReference(Point3d.Origin, blkId) { Layer = "0" };
            paperSpace.AppendEntity(br);
            tr.AddNewlyCreatedDBObject(br, true);

            // Auto-fit imported title block cleanly to paper (420x297 or 297x210) if drawn at 100x or A4->A3
            try
            {
                var ext = br.GeometricExtents;
                double bw = ext.MaxPoint.X - ext.MinPoint.X;
                double bh = ext.MaxPoint.Y - ext.MinPoint.Y;
                if (bw > 10 && bh > 10)
                {
                    double sx = paperW / bw, sy = paperH / bh;
                    double fitScale = Math.Min(sx, sy);
                    // Only rescale if significantly off from paper size (> 12% difference)
                    if (Math.Abs(fitScale - 1.0) > 0.12)
                        br.ScaleFactors = new Scale3d(fitScale, fitScale, fitScale);

                    var ext2 = br.GeometricExtents;
                    double dx = (paperW - (ext2.MaxPoint.X - ext2.MinPoint.X)) * 0.5 - ext2.MinPoint.X;
                    double dy = (paperH - (ext2.MaxPoint.Y - ext2.MinPoint.Y)) * 0.5 - ext2.MinPoint.Y;
                    br.TransformBy(Matrix3d.Displacement(new Vector3d(dx, dy, 0)));
                }
            }
            catch { }

            // Auto-populate any matching AttributeDefinitions inside user's custom DWG block
            var defRead = (BlockTableRecord)tr.GetObject(blkId, OpenMode.ForRead);
            foreach (ObjectId eid in defRead)
            {
                if (eid.IsErased) continue;
                var ad = tr.GetObject(eid, OpenMode.ForRead) as AttributeDefinition;
                if (ad == null || ad.Constant) continue;
                var ar = new AttributeReference();
                ar.SetAttributeFromBlock(ad, br.BlockTransform);
                if (attValues.TryGetValue(ad.Tag, out string val))
                    ar.TextString = val;
                br.AttributeCollection.AppendAttribute(ar);
                tr.AddNewlyCreatedDBObject(ar, true);
            }
        }

        // =====================================================================
        // VIEWPORT SCALE & LOCK HELPERS
        // =====================================================================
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

        private static string FindBundledTitleBlockPath(string baseName)
        {
            string dllDir = Path.GetDirectoryName(typeof(LayoutEngine).Assembly.Location) ?? "";
            string blocksDir = Path.GetDirectoryName(LibraryStore.StorePath) ?? "";
            string[] candidates = new[]
            {
                Path.Combine(dllDir, "Templates", "TitleBlocks", baseName + ".dwg"),
                Path.Combine(blocksDir, "Templates", "TitleBlocks", baseName + ".dwg"),
                Path.Combine(dllDir, "..", "Templates", "TitleBlocks", baseName + ".dwg")
            };
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            return null;
        }

        private static ObjectId EnsureVtarchTextStyle(Database db, Transaction tr)
        {
            var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForWrite);
            ObjectId id;
            TextStyleTableRecord tstr;
            if (tst.Has("VTARCH_TEXT"))
            {
                id = tst["VTARCH_TEXT"];
                tstr = (TextStyleTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            }
            else
            {
                tstr = new TextStyleTableRecord { Name = "VTARCH_TEXT" };
                id = tst.Add(tstr);
                tr.AddNewlyCreatedDBObject(tstr, true);
            }
            // Always guarantee clean TrueType Arial Unicode for Vietnamese accents!
            tstr.FileName = "";
            tstr.BigFontFileName = "";
            tstr.Font = new Autodesk.AutoCAD.GraphicsInterface.FontDescriptor("Arial", false, false, 0, 0);
            tstr.TextSize = 0.0;
            tstr.XScale = 0.90;
            return id;
        }

        private static void AddPaperRect(BlockTableRecord btr, Transaction tr, double x0, double y0, double x1, double y1, string layer, double width)
        {
            var pl = new Autodesk.AutoCAD.DatabaseServices.Polyline(4);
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
            txt.HorizontalMode = center ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextLeft;
            txt.VerticalMode = TextVerticalMode.TextVerticalMid;
            txt.AlignmentPoint = new Point3d(x, y, 0);
            btr.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }

        private static void AddPaperMText(BlockTableRecord btr, Transaction tr, string content, double x, double y, double width, double height, ObjectId styleId, string layer)
        {
            var mt = new MText
            {
                Contents = content,
                Location = new Point3d(x, y, 0),
                Width = width,
                TextHeight = height,
                TextStyleId = styleId,
                Layer = layer,
                ColorIndex = 256,
                Attachment = AttachmentPoint.TopLeft
            };
            btr.AppendEntity(mt);
            tr.AddNewlyCreatedDBObject(mt, true);
        }

        private static void AddAttDef(BlockTableRecord def, Transaction tr, string tag, string prompt, string defaultVal, double x, double y, double height, ObjectId styleId, string layer, bool center)
        {
            var ad = new AttributeDefinition
            {
                Tag = tag,
                Prompt = prompt,
                TextString = defaultVal,
                Height = height,
                TextStyleId = styleId,
                Layer = layer,
                ColorIndex = 256,
                Position = new Point3d(x, y, 0),
                Verifiable = false,
                LockPositionInBlock = true
            };
            ad.HorizontalMode = center ? TextHorizontalMode.TextCenter : TextHorizontalMode.TextLeft;
            ad.VerticalMode = TextVerticalMode.TextVerticalMid;
            ad.AlignmentPoint = new Point3d(x, y, 0);
            def.AppendEntity(ad);
            tr.AddNewlyCreatedDBObject(ad, true);
        }
    }
}
