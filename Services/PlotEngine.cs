using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.PlottingServices;

namespace VTARCH.BlockStudio.Services
{
    public static class PlotEngine
    {
        private static string SettingsPath
        {
            get
            {
                string dir = Path.GetDirectoryName(LibraryStore.StorePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(dir, "VTARCH_PlotSettings.txt");
            }
        }

        public static string LoadCustomOutputFolder()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return "";
                foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    if (line.StartsWith("OUT_DIR=", StringComparison.OrdinalIgnoreCase))
                        return line.Substring(8).Trim();
                }
            }
            catch { }
            return "";
        }

        public static bool LoadAskEveryTime()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return false;
                foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    if (line.StartsWith("ASK_SAVE=", StringComparison.OrdinalIgnoreCase))
                        return line.Substring(9).Trim() == "1";
                }
            }
            catch { }
            return false;
        }

        public static string LoadCustomTitleBlockDwg()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return "";
                foreach (string line in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    if (line.StartsWith("TITLEBLOCK_DWG=", StringComparison.OrdinalIgnoreCase))
                        return line.Substring(15).Trim();
                }
            }
            catch { }
            return "";
        }

        public static void SaveOutputSettings(string customFolder, bool askEveryTime, string customTitleBlockDwg = null)
        {
            try
            {
                string tbDwg = customTitleBlockDwg ?? LoadCustomTitleBlockDwg();
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath) ?? ".");
                File.WriteAllLines(SettingsPath, new[]
                {
                    "OUT_DIR=" + (customFolder ?? "").Trim(),
                    "ASK_SAVE=" + (askEveryTime ? "1" : "0"),
                    "TITLEBLOCK_DWG=" + (tbDwg ?? "").Trim()
                }, new UTF8Encoding(false));
            }
            catch { }
        }

        public static string ResolveOutputDir(Document doc, string customFolder)
        {
            string cf = (customFolder ?? "").Trim();
            if (!string.IsNullOrEmpty(cf))
            {
                try
                {
                    Directory.CreateDirectory(cf);
                    return cf;
                }
                catch { }
            }
            string dwgPath = doc?.Name ?? "";
            if (!string.IsNullOrEmpty(dwgPath) && File.Exists(dwgPath))
                return Path.GetDirectoryName(dwgPath) ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        private static string ResolveFinalOutputPath(string dir, string defaultFileName, string filter, string defaultExt, bool askEveryTime)
        {
            if (!askEveryTime)
                return Path.Combine(dir ?? "", defaultFileName);

            var dlg = new SaveFileDialog
            {
                Title = "VTARCH — Chọn nơi lưu file xuất",
                InitialDirectory = Directory.Exists(dir) ? dir : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                FileName = defaultFileName,
                Filter = filter,
                DefaultExt = defaultExt,
                OverwritePrompt = true
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }
        // themeIndex: 0 = VTARCH Đen Than - Vàng Đồng, 1 = Xanh Navy - Xám Hiện Đại, 2 = Kỹ thuật Đen - Xám Sắc Nét
        private static Dictionary<string, (Color col, LineWeight lw, int transPct, bool forceContinuous)> GetThemeSpecs(int themeIndex)
        {
            if (themeIndex == 1) // Xanh Navy - Xám Hiện Đại
            {
                return new Dictionary<string, (Color, LineWeight, int, bool)>(StringComparer.OrdinalIgnoreCase)
                {
                    ["KT- Cot"] = (Color.FromRgb(22, 34, 52), LineWeight.LineWeight040, 0, false),
                    ["KT- Net Cat"] = (Color.FromRgb(26, 40, 60), LineWeight.LineWeight035, 0, false),
                    ["KT- Mat Cat"] = (Color.FromRgb(195, 50, 50), LineWeight.LineWeight025, 0, false),
                    ["KT- Ghi Chu"] = (Color.FromRgb(22, 32, 46), LineWeight.LineWeight018, 0, false),
                    ["KT-Cua"] = (Color.FromRgb(37, 99, 168), LineWeight.LineWeight018, 0, false),
                    ["KT- Net Thay"] = (Color.FromRgb(78, 92, 108), LineWeight.LineWeight015, 10, false),
                    ["KT - Noi That"] = (Color.FromRgb(108, 118, 130), LineWeight.LineWeight013, 15, false),
                    ["KT- Dim"] = (Color.FromRgb(98, 116, 134), LineWeight.LineWeight009, 15, false),
                    ["KT - Truc"] = (Color.FromRgb(122, 136, 150), LineWeight.LineWeight009, 20, false),
                    ["KT-KH Truc"] = (Color.FromRgb(68, 86, 108), LineWeight.LineWeight013, 10, false),
                    ["KT- Net Khuat"] = (Color.FromRgb(112, 124, 136), LineWeight.LineWeight009, 20, false),
                    ["KT- Net Manh"] = (Color.FromRgb(118, 126, 136), LineWeight.LineWeight009, 20, true),
                    ["KT- Hatch"] = (Color.FromRgb(168, 174, 182), LineWeight.LineWeight005, 40, false)
                };
            }
            if (themeIndex == 2) // Kỹ thuật Đen - Xám Sắc Nét
            {
                return new Dictionary<string, (Color, LineWeight, int, bool)>(StringComparer.OrdinalIgnoreCase)
                {
                    ["KT- Cot"] = (Color.FromRgb(18, 18, 18), LineWeight.LineWeight040, 0, false),
                    ["KT- Net Cat"] = (Color.FromRgb(24, 24, 24), LineWeight.LineWeight035, 0, false),
                    ["KT- Mat Cat"] = (Color.FromRgb(30, 30, 30), LineWeight.LineWeight025, 0, false),
                    ["KT- Ghi Chu"] = (Color.FromRgb(20, 20, 20), LineWeight.LineWeight018, 0, false),
                    ["KT-Cua"] = (Color.FromRgb(65, 65, 65), LineWeight.LineWeight018, 0, false),
                    ["KT- Net Thay"] = (Color.FromRgb(75, 75, 75), LineWeight.LineWeight015, 0, false),
                    ["KT - Noi That"] = (Color.FromRgb(115, 115, 115), LineWeight.LineWeight013, 10, false),
                    ["KT- Dim"] = (Color.FromRgb(105, 105, 105), LineWeight.LineWeight009, 10, false),
                    ["KT - Truc"] = (Color.FromRgb(125, 125, 125), LineWeight.LineWeight009, 15, false),
                    ["KT-KH Truc"] = (Color.FromRgb(80, 80, 80), LineWeight.LineWeight013, 0, false),
                    ["KT- Net Khuat"] = (Color.FromRgb(115, 115, 115), LineWeight.LineWeight009, 15, false),
                    ["KT- Net Manh"] = (Color.FromRgb(120, 120, 120), LineWeight.LineWeight009, 15, true),
                    ["KT- Hatch"] = (Color.FromRgb(170, 170, 170), LineWeight.LineWeight005, 35, false)
                };
            }
            // Default 0: VTARCH Đen Than - Vàng Đồng (Sang trọng / Trình CĐT)
            return new Dictionary<string, (Color, LineWeight, int, bool)>(StringComparer.OrdinalIgnoreCase)
            {
                ["KT- Cot"] = (Color.FromRgb(28, 32, 38), LineWeight.LineWeight040, 0, false),
                ["KT- Net Cat"] = (Color.FromRgb(32, 36, 42), LineWeight.LineWeight035, 0, false),
                ["KT- Mat Cat"] = (Color.FromRgb(185, 45, 45), LineWeight.LineWeight025, 0, false),
                ["KT- Ghi Chu"] = (Color.FromRgb(25, 28, 34), LineWeight.LineWeight018, 0, false),
                ["KT-Cua"] = (Color.FromRgb(165, 110, 50), LineWeight.LineWeight018, 0, false),
                ["KT- Net Thay"] = (Color.FromRgb(85, 88, 94), LineWeight.LineWeight015, 10, false),
                ["KT - Noi That"] = (Color.FromRgb(105, 98, 90), LineWeight.LineWeight013, 15, false),
                ["KT- Dim"] = (Color.FromRgb(95, 112, 128), LineWeight.LineWeight009, 15, false),
                ["KT - Truc"] = (Color.FromRgb(115, 128, 142), LineWeight.LineWeight009, 20, false),
                ["KT-KH Truc"] = (Color.FromRgb(75, 88, 102), LineWeight.LineWeight013, 10, false),
                ["KT- Net Khuat"] = (Color.FromRgb(115, 118, 124), LineWeight.LineWeight009, 20, false),
                ["KT- Net Manh"] = (Color.FromRgb(120, 116, 110), LineWeight.LineWeight009, 20, true),
                ["KT- Hatch"] = (Color.FromRgb(165, 162, 156), LineWeight.LineWeight005, 40, false)
            };
        }

        public static string NormalizePlotLayers(bool colorAccentMode, int themeIndex = 0)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;
            int updated = 0;
            var specs = GetThemeSpecs(themeIndex);

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                ObjectId contId = ltt.Has("Continuous") ? ltt["Continuous"] : ObjectId.Null;

                foreach (ObjectId id in lyt)
                {
                    var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (!specs.TryGetValue(ltr.Name, out var spec)) continue;

                    ltr.UpgradeOpen();
                    ltr.Color = spec.col;
                    ltr.LineWeight = spec.lw;
                    if (spec.transPct > 0)
                    {
                        byte alpha = (byte)Math.Max(25, Math.Min(255, (int)Math.Round(255.0 * (100 - spec.transPct) / 100.0)));
                        ltr.Transparency = new Transparency(alpha);
                    }
                    else
                    {
                        ltr.Transparency = new Transparency(255);
                    }
                    if (spec.forceContinuous && !contId.IsNull)
                        ltr.LinetypeObjectId = contId;
                    updated++;
                }

                // Configure active layout Page Setup for crisp A3 PDF with Transparency + Lineweights
                try
                {
                    var lm = LayoutManager.Current;
                    var layId = lm.GetLayoutId(lm.CurrentLayout);
                    var lay = (Layout)tr.GetObject(layId, OpenMode.ForWrite);
                    var psv = PlotSettingsValidator.Current;
                    using (var ps = new PlotSettings(lay.ModelType))
                    {
                        ps.CopyFrom(lay);
                        psv.SetPlotConfigurationName(ps, "DWG To PDF.pc3", null);
                        psv.RefreshLists(ps);
                        var media = psv.GetCanonicalMediaNameList(ps);
                        string bestA3 = null;
                        foreach (string m in media)
                        {
                            if (m.IndexOf("ISO_full_bleed_A3", StringComparison.OrdinalIgnoreCase) >= 0 && m.IndexOf("420", StringComparison.OrdinalIgnoreCase) >= 0)
                            { bestA3 = m; break; }
                        }
                        if (bestA3 == null)
                        {
                            foreach (string m in media)
                            {
                                if (m.IndexOf("ISO_A3", StringComparison.OrdinalIgnoreCase) >= 0 && m.IndexOf("420", StringComparison.OrdinalIgnoreCase) >= 0)
                                { bestA3 = m; break; }
                            }
                        }
                        if (bestA3 != null) psv.SetCanonicalMediaName(ps, bestA3);

                        string ctb = colorAccentMode ? "acad.ctb" : "monochrome.ctb";
                        var styles = psv.GetPlotStyleSheetList();
                        if (styles.Contains(ctb)) psv.SetCurrentStyleSheet(ps, ctb);

                        ps.PrintLineweights = true;
                        ps.PlotPlotStyles = true;
                        ps.PlotTransparency = true;
                        ps.ShowPlotStyles = true;
                        lay.CopyFrom(ps);
                    }
                }
                catch { }

                tr.Commit();
            }

            // Set system variables OUTSIDE transaction (safe for AutoCAD Architecture 2026)
            try { Application.SetSystemVariable("PSLTSCALE", 1); } catch { }
            try { Application.SetSystemVariable("WIPEOUTFRAME", 0); } catch { }
            try { Application.SetSystemVariable("LWDISPLAY", 1); } catch { }
            try { Application.SetSystemVariable("PLOTTRANSPARENCYOVERRIDE", 2); } catch { }

            string modeLabel = colorAccentMode ? "Trình CĐT (acad.ctb + độ mờ phân cấp)" : "Kỹ thuật A3 (monochrome.ctb + độ mờ phân cấp)";
            return $"Đã chuẩn hóa {updated} layer nét in ({modeLabel}) & bật xem nét trực tiếp!";
        }

        public static string QuickExportPdfWindow(bool colorAccentMode, string paper = "A3", string customFolder = null, bool askSave = false, int scaleDenom = 0)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            // 1. Pick 2 corners of area to print
            var p1Res = ed.GetPoint("\n[VTARCH In PDF] Chọn góc 1 vùng cần xuất PDF: ");
            if (p1Res.Status != PromptStatus.OK) return "Đã hủy in PDF.";
            var p2Res = ed.GetCorner("\n[VTARCH In PDF] Chọn góc 2 vùng cần xuất PDF: ", p1Res.Value);
            if (p2Res.Status != PromptStatus.OK) return "Đã hủy in PDF.";

            Point3d pt1Wcs = p1Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d pt2Wcs = p2Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            if (Math.Abs(pt2Wcs.X - pt1Wcs.X) < 10 || Math.Abs(pt2Wcs.Y - pt1Wcs.Y) < 10)
                return "Vùng chọn quá nhỏ.";

            // CRITICAL: AutoCAD PlotSettingsValidator.SetPlotWindowArea requires DCS (Display Coordinate System) points!
            Point3d pt1Dcs = pt1Wcs, pt2Dcs = pt2Wcs;
            using (var view = ed.GetCurrentView())
            {
                var dcs2wcs = Matrix3d.PlaneToWorld(view.ViewDirection);
                dcs2wcs = Matrix3d.Displacement(view.Target - Point3d.Origin) * dcs2wcs;
                dcs2wcs = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * dcs2wcs;
                var wcs2dcs = dcs2wcs.Inverse();
                pt1Dcs = pt1Wcs.TransformBy(wcs2dcs);
                pt2Dcs = pt2Wcs.TransformBy(wcs2dcs);
            }
            double minX = Math.Min(pt1Dcs.X, pt2Dcs.X), maxX = Math.Max(pt1Dcs.X, pt2Dcs.X);
            double minY = Math.Min(pt1Dcs.Y, pt2Dcs.Y), maxY = Math.Max(pt1Dcs.Y, pt2Dcs.Y);

            // 2. Output PDF path (custom folder or beside DWG, optional SaveFileDialog)
            string dwgPath = doc.Name;
            string dir = ResolveOutputDir(doc, customFolder ?? LoadCustomOutputFolder());
            string baseName = (!string.IsNullOrEmpty(dwgPath) && File.Exists(dwgPath))
                ? Path.GetFileNameWithoutExtension(dwgPath)
                : "VTARCH_Drawing";
            string tag = colorAccentMode ? "CDT" : "KT";
            string scaleTag = scaleDenom > 0 ? $"1-{scaleDenom}" : "FIT";
            string defaultName = $"{baseName}_{paper}_{scaleTag}_{tag}_{DateTime.Now:HHmmss}.pdf";
            string pdfPath = ResolveFinalOutputPath(dir, defaultName, "PDF Document (*.pdf)|*.pdf", ".pdf", askSave);
            if (string.IsNullOrEmpty(pdfPath)) return "Đã hủy chọn nơi lưu PDF.";
            string fitWarning = "";
            if (scaleDenom > 0)
            {
                bool isA4Paper = string.Equals(paper, "A4", StringComparison.OrdinalIgnoreCase);
                double pW = isA4Paper ? 297.0 : 420.0;
                double pH = isA4Paper ? 210.0 : 297.0;
                double wMm = Math.Abs(pt2Wcs.X - pt1Wcs.X) / scaleDenom;
                double hMm = Math.Abs(pt2Wcs.Y - pt1Wcs.Y) / scaleDenom;
                double maxSide = Math.Max(wMm, hMm), minSide = Math.Min(wMm, hMm);
                if (maxSide > pW || minSide > pH)
                    fitWarning = $" (Chú ý: vùng quét ở 1/{scaleDenom} lớn hơn khổ {paper}, có thể bị cắt mép)";
            }

            // Ensure background plot is OFF temporarily so single-sheet plot completes synchronously & cleanly
            object oldBgPlot = Application.GetSystemVariable("BACKGROUNDPLOT");
            try
            {
                Application.SetSystemVariable("BACKGROUNDPLOT", 0);
                Application.SetSystemVariable("PLOTTRANSPARENCYOVERRIDE", 2);
                Application.SetSystemVariable("WIPEOUTFRAME", 0);
            }
            catch { }

            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lm = LayoutManager.Current;
                    var lay = (Layout)tr.GetObject(lm.GetLayoutId(lm.CurrentLayout), OpenMode.ForRead);

                    var pi = new PlotInfo { Layout = lay.ObjectId };
                    var ps = new PlotSettings(lay.ModelType);
                    ps.CopyFrom(lay);

                    var psv = PlotSettingsValidator.Current;
                    psv.SetPlotConfigurationName(ps, "DWG To PDF.pc3", null);
                    psv.RefreshLists(ps);

                    string targetKey = paper == "A4" ? "ISO_full_bleed_A4" : "ISO_full_bleed_A3";
                    string fallbackKey = paper == "A4" ? "ISO_A4" : "ISO_A3";
                    string chosenMedia = null;
                    var mediaList = psv.GetCanonicalMediaNameList(ps);
                    foreach (string m in mediaList)
                    {
                        if (m.IndexOf(targetKey, StringComparison.OrdinalIgnoreCase) >= 0) { chosenMedia = m; break; }
                    }
                    if (chosenMedia == null)
                    {
                        foreach (string m in mediaList)
                        {
                            if (m.IndexOf(fallbackKey, StringComparison.OrdinalIgnoreCase) >= 0) { chosenMedia = m; break; }
                        }
                    }
                    if (chosenMedia != null) psv.SetCanonicalMediaName(ps, chosenMedia);

                    string ctb = colorAccentMode ? "acad.ctb" : "monochrome.ctb";
                    if (psv.GetPlotStyleSheetList().Contains(ctb))
                        psv.SetCurrentStyleSheet(ps, ctb);

                    psv.SetPlotWindowArea(ps, new Extents2d(minX, minY, maxX, maxY));
                    psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                    if (scaleDenom > 0)
                    {
                        psv.SetPlotPaperUnits(ps, PlotPaperUnit.Millimeters);
                        psv.SetUseStandardScale(ps, false);
                        psv.SetCustomPrintScale(ps, new CustomScale(1.0, scaleDenom));
                    }
                    else
                    {
                        psv.SetUseStandardScale(ps, true);
                        psv.SetStdScaleType(ps, StdScaleType.ScaleToFit);
                    }
                    psv.SetPlotCentered(ps, true);

                    bool isLandscape = (maxX - minX) >= (maxY - minY);
                    psv.SetPlotRotation(ps, isLandscape ? PlotRotation.Degrees090 : PlotRotation.Degrees000);

                    ps.PrintLineweights = true;
                    ps.PlotPlotStyles = true;
                    ps.PlotTransparency = true;

                    pi.OverrideSettings = ps;
                    var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                    piv.Validate(pi);

                    if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                        return "AutoCAD đang bận in, vui lòng thử lại sau vài giây.";

                    using (var pe = PlotFactory.CreatePublishEngine())
                    using (var ppd = new PlotProgressDialog(false, 1, true))
                    {
                        ppd.set_PlotMsgString(PlotMessageIndex.DialogTitle, "VTARCH — Đang xuất PDF " + paper);
                        ppd.set_PlotMsgString(PlotMessageIndex.CancelJobButtonMessage, "Hủy");
                        ppd.set_PlotMsgString(PlotMessageIndex.SheetProgressCaption, "Đang xuất bản vẽ...");
                        ppd.LowerPlotProgressRange = 0;
                        ppd.UpperPlotProgressRange = 100;
                        ppd.PlotProgressPos = 0;
                        ppd.OnBeginPlot();
                        ppd.IsVisible = true;

                        pe.BeginPlot(ppd, null);
                        pe.BeginDocument(pi, doc.Name, null, 1, true, pdfPath);

                        var ppi = new PlotPageInfo();
                        pe.BeginPage(ppi, pi, true, null);
                        pe.BeginGenerateGraphics(null);
                        pe.EndGenerateGraphics(null);
                        pe.EndPage(null);

                        pe.EndDocument(null);
                        pe.EndPlot(null);
                        ppd.OnEndPlot();
                    }

                    tr.Commit();
                }

                if (File.Exists(pdfPath))
                {
                    try { Process.Start(new ProcessStartInfo(pdfPath) { UseShellExecute = true }); } catch { }
                    string scInfo = scaleDenom > 0 ? $" (Chuẩn 1/{scaleDenom})" : " (Fit)";
                    return $"Đã xuất & mở PDF{scInfo}: {Path.GetFileName(pdfPath)}{fitWarning}";
                }
                return "Không tạo được file PDF (kiểm tra máy in DWG To PDF.pc3).";
            }
            catch (Exception ex)
            {
                return "Lỗi xuất PDF: " + ex.Message;
            }
            finally
            {
                try { if (oldBgPlot != null) Application.SetSystemVariable("BACKGROUNDPLOT", oldBgPlot); } catch { }
            }
        }

        public static string QuickExportImageWindow(bool colorAccentMode, string preset = "PNG_4K", string customFolder = null, bool askSave = false)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            // 1. Pick 2 corners of area to export
            var p1Res = ed.GetPoint("\n[VTARCH Xuất Ảnh] Chọn góc 1 vùng cần xuất ảnh: ");
            if (p1Res.Status != PromptStatus.OK) return "Đã hủy xuất ảnh.";
            var p2Res = ed.GetCorner("\n[VTARCH Xuất Ảnh] Chọn góc 2 vùng cần xuất ảnh: ", p1Res.Value);
            if (p2Res.Status != PromptStatus.OK) return "Đã hủy xuất ảnh.";

            Point3d pt1Wcs = p1Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d pt2Wcs = p2Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            if (Math.Abs(pt2Wcs.X - pt1Wcs.X) < 10 || Math.Abs(pt2Wcs.Y - pt1Wcs.Y) < 10)
                return "Vùng chọn quá nhỏ.";

            // Convert WCS -> DCS (required by PlotSettingsValidator.SetPlotWindowArea!)
            Point3d pt1Dcs = pt1Wcs, pt2Dcs = pt2Wcs;
            using (var view = ed.GetCurrentView())
            {
                var dcs2wcs = Matrix3d.PlaneToWorld(view.ViewDirection);
                dcs2wcs = Matrix3d.Displacement(view.Target - Point3d.Origin) * dcs2wcs;
                dcs2wcs = Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target) * dcs2wcs;
                var wcs2dcs = dcs2wcs.Inverse();
                pt1Dcs = pt1Wcs.TransformBy(wcs2dcs);
                pt2Dcs = pt2Wcs.TransformBy(wcs2dcs);
            }
            double minX = Math.Min(pt1Dcs.X, pt2Dcs.X), maxX = Math.Max(pt1Dcs.X, pt2Dcs.X);
            double minY = Math.Min(pt1Dcs.Y, pt2Dcs.Y), maxY = Math.Max(pt1Dcs.Y, pt2Dcs.Y);

            // Resolve PC3 device, extension, and crisp resolution
            bool isJpg = preset.StartsWith("JPG", StringComparison.OrdinalIgnoreCase);
            bool isTrans = preset.IndexOf("TRANS", StringComparison.OrdinalIgnoreCase) >= 0;
            string pc3 = isJpg ? "PublishToWeb JPG.pc3" : (isTrans ? "PublishToWeb PNG (Transparent).pc3" : "PublishToWeb PNG.pc3");
            string ext = isJpg ? ".jpg" : ".png";
            string resKey = preset.Contains("8K") ? "8K_UHD" : (preset.Contains("5K") ? "5K_" : "4K_UHD");

            string dwgPath = doc.Name;
            string dir = ResolveOutputDir(doc, customFolder ?? LoadCustomOutputFolder());
            string baseName = (!string.IsNullOrEmpty(dwgPath) && File.Exists(dwgPath))
                ? Path.GetFileNameWithoutExtension(dwgPath)
                : "VTARCH_Drawing";
            string tag = colorAccentMode ? "CDT" : "KT";
            string defaultName = $"{baseName}_{preset}_{tag}_{DateTime.Now:HHmmss}{ext}";
            string filter = isJpg ? "JPEG Image (*.jpg)|*.jpg" : "PNG Image (*.png)|*.png";
            string imgPath = ResolveFinalOutputPath(dir, defaultName, filter, ext, askSave);
            if (string.IsNullOrEmpty(imgPath)) return "Đã hủy chọn nơi lưu Ảnh.";

            object oldBgPlot = Application.GetSystemVariable("BACKGROUNDPLOT");
            try
            {
                Application.SetSystemVariable("BACKGROUNDPLOT", 0);
                Application.SetSystemVariable("PLOTTRANSPARENCYOVERRIDE", 2);
                Application.SetSystemVariable("WIPEOUTFRAME", 0);
            }
            catch { }

            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lm = LayoutManager.Current;
                    var lay = (Layout)tr.GetObject(lm.GetLayoutId(lm.CurrentLayout), OpenMode.ForRead);

                    var pi = new PlotInfo { Layout = lay.ObjectId };
                    var ps = new PlotSettings(lay.ModelType);
                    ps.CopyFrom(lay);

                    var psv = PlotSettingsValidator.Current;
                    psv.SetPlotConfigurationName(ps, pc3, null);
                    psv.RefreshLists(ps);

                    string chosenMedia = null;
                    var mediaList = psv.GetCanonicalMediaNameList(ps);
                    foreach (string m in mediaList)
                    {
                        if (m.IndexOf(resKey, StringComparison.OrdinalIgnoreCase) >= 0) { chosenMedia = m; break; }
                    }
                    if (chosenMedia == null)
                    {
                        foreach (string m in mediaList)
                        {
                            if (m.IndexOf("4K", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("Sun_Hi-Res", StringComparison.OrdinalIgnoreCase) >= 0)
                            { chosenMedia = m; break; }
                        }
                    }
                    if (chosenMedia != null) psv.SetCanonicalMediaName(ps, chosenMedia);

                    string ctb = colorAccentMode ? "acad.ctb" : "monochrome.ctb";
                    if (psv.GetPlotStyleSheetList().Contains(ctb))
                        psv.SetCurrentStyleSheet(ps, ctb);

                    psv.SetPlotWindowArea(ps, new Extents2d(minX, minY, maxX, maxY));
                    psv.SetPlotType(ps, Autodesk.AutoCAD.DatabaseServices.PlotType.Window);
                    psv.SetUseStandardScale(ps, true);
                    psv.SetStdScaleType(ps, StdScaleType.ScaleToFit);
                    psv.SetPlotCentered(ps, true);

                    bool isLandscape = (maxX - minX) >= (maxY - minY);
                    // Raster 4K/5K/8K media is already landscape (3840x2160), so Degrees000 = landscape, Degrees090 = portrait!
                    psv.SetPlotRotation(ps, isLandscape ? PlotRotation.Degrees000 : PlotRotation.Degrees090);

                    ps.PrintLineweights = true;
                    ps.PlotPlotStyles = true;
                    ps.PlotTransparency = true;

                    pi.OverrideSettings = ps;
                    var piv = new PlotInfoValidator { MediaMatchingPolicy = MatchingPolicy.MatchEnabled };
                    piv.Validate(pi);

                    if (PlotFactory.ProcessPlotState != ProcessPlotState.NotPlotting)
                        return "AutoCAD đang bận in, vui lòng thử lại sau vài giây.";

                    using (var pe = PlotFactory.CreatePublishEngine())
                    using (var ppd = new PlotProgressDialog(false, 1, true))
                    {
                        ppd.set_PlotMsgString(PlotMessageIndex.DialogTitle, "VTARCH — Đang xuất ảnh siêu nét " + preset);
                        ppd.set_PlotMsgString(PlotMessageIndex.CancelJobButtonMessage, "Hủy");
                        ppd.set_PlotMsgString(PlotMessageIndex.SheetProgressCaption, "Đang render ảnh độ phân giải cao...");
                        ppd.LowerPlotProgressRange = 0;
                        ppd.UpperPlotProgressRange = 100;
                        ppd.PlotProgressPos = 0;
                        ppd.OnBeginPlot();
                        ppd.IsVisible = true;

                        pe.BeginPlot(ppd, null);
                        pe.BeginDocument(pi, doc.Name, null, 1, true, imgPath);

                        var ppi = new PlotPageInfo();
                        pe.BeginPage(ppi, pi, true, null);
                        pe.BeginGenerateGraphics(null);
                        pe.EndGenerateGraphics(null);
                        pe.EndPage(null);

                        pe.EndDocument(null);
                        pe.EndPlot(null);
                        ppd.OnEndPlot();
                    }

                    tr.Commit();
                }

                if (File.Exists(imgPath))
                {
                    try { Process.Start(new ProcessStartInfo(imgPath) { UseShellExecute = true }); } catch { }
                    return "Đã xuất & mở Ảnh nét: " + Path.GetFileName(imgPath);
                }
                return "Không tạo được file ảnh (kiểm tra máy in " + pc3 + ").";
            }
            catch (Exception ex)
            {
                return "Lỗi xuất ảnh: " + ex.Message;
            }
            finally
            {
                try { if (oldBgPlot != null) Application.SetSystemVariable("BACKGROUNDPLOT", oldBgPlot); } catch { }
            }
        }

        // =====================================================================
        // LAYOUT MANAGEMENT & BATCH MULTI-PAGE PDF PUBLISH (INPRO / SETKTSEQ / RESETPRO)
        // =====================================================================
        public static List<string> GetOrderedLayouts()
        {
            var result = new List<string>();
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return result;
            var db = doc.Database;
            try
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ld = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                    var list = new List<(int order, string name)>();
                    foreach (DBDictionaryEntry entry in ld)
                    {
                        var lay = (Layout)tr.GetObject(entry.Value, OpenMode.ForRead);
                        if (!lay.ModelType && !string.Equals(lay.LayoutName, "Model", StringComparison.OrdinalIgnoreCase))
                            list.Add((lay.TabOrder, lay.LayoutName));
                    }
                    result = list.OrderBy(x => x.order).Select(x => x.name).ToList();
                    tr.Commit();
                }
            }
            catch { }
            return result;
        }

        public static string RenumberLayouts(List<string> selectedNames, string prefix, int startNum, bool padTwoDigits)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            if (selectedNames == null || selectedNames.Count == 0) return "Hãy chọn ít nhất 1 Layout trong danh sách.";
            if (startNum < 1) return "Số bắt đầu phải >= 1.";
            prefix = (prefix ?? "").Trim();

            var db = doc.Database;
            try
            {
                using (doc.LockDocument())
                {
                    var lm = LayoutManager.Current;
                    // Pass 1: Temporary unique names to prevent duplicate-name collisions
                    var tmpNames = new List<string>();
                    for (int i = 0; i < selectedNames.Count; i++)
                    {
                        string tmp = "TMP_VTSEQ_" + i + "_" + (Environment.TickCount & 0xFFFF);
                        if (lm.LayoutExists(selectedNames[i]))
                        {
                            lm.RenameLayout(selectedNames[i], tmp);
                            tmpNames.Add(tmp);
                        }
                    }

                    // Pass 2: Final sequential names (e.g. KT-01, KT-02... or KT-1, KT-2...)
                    int n = startNum;
                    string firstNew = "", lastNew = "";
                    for (int i = 0; i < tmpNames.Count; i++)
                    {
                        string numStr = padTwoDigits ? n.ToString("D2") : n.ToString();
                        string newName = prefix + numStr;
                        // Avoid collision with unselected existing layouts
                        while (lm.LayoutExists(newName))
                        {
                            n++;
                            numStr = padTwoDigits ? n.ToString("D2") : n.ToString();
                            newName = prefix + numStr;
                        }
                        lm.RenameLayout(tmpNames[i], newName);
                        if (i == 0) firstNew = newName;
                        lastNew = newName;
                        n++;
                    }
                    return $"Đã đánh số {tmpNames.Count} Layout: {firstNew} → {lastNew}.";
                }
            }
            catch (Exception ex)
            {
                return "Lỗi đánh số Layout: " + ex.Message;
            }
        }

        public static string ResetLayoutNames(List<string> selectedNames)
        {
            return RenumberLayouts(selectedNames, "Layout", 1, padTwoDigits: false);
        }

        public static string PublishLayoutsToSinglePdf(List<string> layoutNames, string customFolder = null, bool askSave = false)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            if (layoutNames == null || layoutNames.Count == 0) return "Hãy chọn ít nhất 1 Layout để in gộp PDF.";

            string dwgPath = doc.Name;
            if (string.IsNullOrEmpty(dwgPath) || !File.Exists(dwgPath))
                return "Hãy Ctrl+S lưu bản vẽ .dwg trước khi in gộp nhiều Layout (INPRO).";

            string dir = ResolveOutputDir(doc, customFolder ?? LoadCustomOutputFolder());
            string baseName = Path.GetFileNameWithoutExtension(dwgPath);
            string defaultName = $"{baseName}_INPRO_{DateTime.Now:HHmmss}.pdf";
            string pdfPath = ResolveFinalOutputPath(dir, defaultName, "PDF Document (*.pdf)|*.pdf", ".pdf", askSave);
            if (string.IsNullOrEmpty(pdfPath)) return "Đã hủy chọn nơi lưu PDF INPRO.";
            dir = Path.GetDirectoryName(pdfPath) ?? dir;
            string dsdPath = Path.Combine(Path.GetTempPath(), $"VTARCH_INPRO_{DateTime.Now:HHmmss}.dsd");

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("[DWF6Version]");
                sb.AppendLine("Ver=1");
                sb.AppendLine("[DWF6MinorVersion]");
                sb.AppendLine("MinorVer=1");

                foreach (string lay in layoutNames)
                {
                    sb.AppendLine($"[DWF6Sheet:{baseName}-{lay}]");
                    sb.AppendLine($"DWG={dwgPath}");
                    sb.AppendLine($"Layout={lay}");
                    sb.AppendLine("Setup=");
                    sb.AppendLine($"OriginalSheetPath={dwgPath}");
                    sb.AppendLine("Has Plot Port=0");
                    sb.AppendLine("Has3DDWF=0");
                }

                sb.AppendLine("[Target]");
                sb.AppendLine("Type=6");
                sb.AppendLine($"DWF={pdfPath}");
                sb.AppendLine($"OUT={dir}");
                sb.AppendLine("PWD=");
                sb.AppendLine("[AutoCAD Block Data]");
                sb.AppendLine("IncludeBlockInfo=0");
                sb.AppendLine("BlockTmplFilePath=");
                sb.AppendLine("[SheetSet Properties]");
                sb.AppendLine("IsSheetSet=FALSE");
                sb.AppendLine("IsHomogeneous=TRUE");
                sb.AppendLine("SheetSet Name=");
                sb.AppendLine("NoOfCopies=1");
                sb.AppendLine("PlotStampOn=FALSE");
                sb.AppendLine("ViewFile=TRUE");
                sb.AppendLine("JobID=0");
                sb.AppendLine("SelectionSetName=");
                sb.AppendLine("AcadProfile=");
                sb.AppendLine("CategoryName=");
                sb.AppendLine("LogFilePath=");
                sb.AppendLine("IncludeLayer=TRUE");
                sb.AppendLine("LineMerge=FALSE");
                sb.AppendLine("CurrentPrecision=");
                sb.AppendLine("PromptForDwfName=FALSE");
                sb.AppendLine("PwdProtectPublishedDWF=FALSE");
                sb.AppendLine("PromptForPwd=FALSE");
                sb.AppendLine("RepublishingMarkups=FALSE");
                sb.AppendLine("PublishSheetSetMetadata=FALSE");
                sb.AppendLine("PublishSheetMetadata=FALSE");
                sb.AppendLine("3DDWFOptions=0 0");
                sb.AppendLine("[PdfOptions]");
                sb.AppendLine("IncludeHyperlinks=TRUE");
                sb.AppendLine("CreateBookmarks=TRUE");
                sb.AppendLine("CaptureFontsInDrawing=TRUE");
                sb.AppendLine("ConvertTextToGeometry=FALSE");
                sb.AppendLine("VectorResolution=1200");
                sb.AppendLine("RasterResolution=300");
                sb.AppendLine("PdfA=0");

                File.WriteAllText(dsdPath, sb.ToString(), new UTF8Encoding(false));

                // Launch AutoCAD native -PUBLISH using DSD (same reliable engine as INPRO_FINAL2.lsp!)
                string escapedDsd = dsdPath.Replace("\\", "/");
                doc.SendStringToExecute($"_.-PUBLISH \"{escapedDsd}\" ", true, false, false);
                return $"Đang xuất gộp {layoutNames.Count} Layout → {Path.GetFileName(pdfPath)}...";
            }
            catch (Exception ex)
            {
                return "Lỗi INPRO: " + ex.Message;
            }
        }
    }
}
