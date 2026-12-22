using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace VTARCH.BlockStudio.Services
{
    public static class SketchUpEngine
    {
        private sealed class FloorCapture
        {
            public int FloorIndex { get; set; }
            public Point3d WinMin { get; set; }
            public Point3d WinMax { get; set; }
            public Point3d Anchor { get; set; }
            public double ElevationZ { get; set; }
            public double FloorHeightMm { get; set; }
            public ObjectIdCollection EntityIds { get; set; }
        }

        public static string ExportSingleFloorToSketchUp(
            bool includeFurniture = false,
            bool includeAxes = true,
            bool generateRuby3D = true,
            double wallHeightMm = 3600.0,
            string customFolder = null,
            bool askSave = false)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            var p1Res = ed.GetPoint("\n[VTARCH → SketchUp] Chọn góc 1 vùng mặt bằng cần xuất: ");
            if (p1Res.Status != PromptStatus.OK) return "Đã hủy xuất SketchUp.";
            var p2Res = ed.GetCorner("\n[VTARCH → SketchUp] Chọn góc 2 vùng mặt bằng cần xuất: ", p1Res.Value);
            if (p2Res.Status != PromptStatus.OK) return "Đã hủy xuất SketchUp.";

            Point3d pt1 = p1Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d pt2 = p2Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            double minX = Math.Min(pt1.X, pt2.X), maxX = Math.Max(pt1.X, pt2.X);
            double minY = Math.Min(pt1.Y, pt2.Y), maxY = Math.Max(pt1.Y, pt2.Y);
            if ((maxX - minX) < 10 || (maxY - minY) < 10) return "Vùng chọn quá nhỏ.";

            ObjectIdCollection pickedIds = CollectCleanIdsInWindow(doc, db, ed, p1Res.Value, p2Res.Value, includeFurniture, includeAxes);
            if (pickedIds.Count == 0) return "Không tìm thấy nét tường/cột/cửa hợp lệ trong vùng chọn.";

            string outDwg = ResolveSketchUpDwgPath(doc, customFolder, askSave, "SKETCHUP");
            if (string.IsNullOrEmpty(outDwg)) return "Đã hủy chọn nơi lưu file SketchUp.";

            var floor = new FloorCapture
            {
                FloorIndex = 0, // single floor -> clean 01_TUONG..06_NOITHAT tags
                WinMin = new Point3d(minX, minY, 0),
                WinMax = new Point3d(maxX, maxY, 0),
                Anchor = new Point3d(minX, minY, 0),
                ElevationZ = 0.0,
                FloorHeightMm = wallHeightMm,
                EntityIds = pickedIds
            };

            return BuildSketchUpOutput(doc, db, new List<FloorCapture> { floor }, outDwg, generateRuby3D);
        }

        public static string ExportMultiFloorStackToSketchUp(
            bool includeFurniture = false,
            bool includeAxes = true,
            bool generateRuby3D = true,
            double defaultHeightMm = 3600.0,
            string customFolder = null,
            bool askSave = false)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var ed = doc.Editor;
            var db = doc.Database;

            var floors = new List<FloorCapture>();
            double currentZ = 0.0;
            int floorIdx = 1;

            while (true)
            {
                var p1Opts = new PromptPointOptions($"\n[Xếp tầng → SketchUp] TẦNG {floorIdx}: Chọn góc 1 vùng mặt bằng (Enter/ESC để xong & xuất {floors.Count} tầng): ")
                {
                    AllowNone = true
                };
                var p1Res = ed.GetPoint(p1Opts);
                if (p1Res.Status != PromptStatus.OK) break;

                var p2Res = ed.GetCorner($"\n[Xếp tầng → SketchUp] TẦNG {floorIdx}: Chọn góc 2 vùng mặt bằng: ", p1Res.Value);
                if (p2Res.Status != PromptStatus.OK) break;

                var ancRes = ed.GetPoint($"\n[Xếp tầng → SketchUp] TẦNG {floorIdx}: Click điểm GỐC TRỤC chuẩn (VD: giao trục 1-A): ");
                if (ancRes.Status != PromptStatus.OK) break;

                double suggestedH = floorIdx == 1 ? defaultHeightMm : (floorIdx == 2 ? 3400.0 : 3300.0);
                var hOpts = new PromptDoubleOptions($"\n[Xếp tầng → SketchUp] Chiều cao TẦNG {floorIdx} (mm)")
                {
                    DefaultValue = suggestedH,
                    UseDefaultValue = true,
                    AllowNegative = false,
                    AllowZero = false
                };
                var hRes = ed.GetDouble(hOpts);
                double floorH = hRes.Status == PromptStatus.OK ? hRes.Value : suggestedH;

                ObjectIdCollection ids = CollectCleanIdsInWindow(doc, db, ed, p1Res.Value, p2Res.Value, includeFurniture, includeAxes);
                if (ids.Count == 0)
                {
                    ed.WriteMessage($"\n[VTARCH] Tầng {floorIdx} không có đối tượng hợp lệ, bỏ qua.");
                    continue;
                }

                Point3d pt1 = p1Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                Point3d pt2 = p2Res.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                Point3d anc = ancRes.Value.TransformBy(ed.CurrentUserCoordinateSystem);

                floors.Add(new FloorCapture
                {
                    FloorIndex = floorIdx,
                    WinMin = new Point3d(Math.Min(pt1.X, pt2.X), Math.Min(pt1.Y, pt2.Y), 0),
                    WinMax = new Point3d(Math.Max(pt1.X, pt2.X), Math.Max(pt1.Y, pt2.Y), 0),
                    Anchor = new Point3d(anc.X, anc.Y, 0),
                    ElevationZ = currentZ,
                    FloorHeightMm = floorH,
                    EntityIds = ids
                });

                ed.WriteMessage($"\n[VTARCH] Đã lấy Tầng {floorIdx} ({ids.Count} đối tượng, cao độ Z=+{currentZ / 1000.0:0.00}m, H={floorH:0}mm).");
                currentZ += floorH;
                floorIdx++;
            }

            if (floors.Count == 0) return "Đã hủy xuất xếp tầng SketchUp.";

            string outDwg = ResolveSketchUpDwgPath(doc, customFolder, askSave, $"SKETCHUP_{floors.Count}TANG");
            if (string.IsNullOrEmpty(outDwg)) return "Đã hủy chọn nơi lưu file SketchUp.";

            return BuildSketchUpOutput(doc, db, floors, outDwg, generateRuby3D);
        }

        private static ObjectIdCollection CollectCleanIdsInWindow(
            Document doc, Database db, Editor ed, Point3d ucsP1, Point3d ucsP2, bool includeFurniture, bool includeAxes)
        {
            var result = new ObjectIdCollection();
            var psr = ed.SelectCrossingWindow(ucsP1, ucsP2);
            if (psr.Status != PromptStatus.OK || psr.Value == null) return result;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (SelectedObject so in psr.Value)
                {
                    if (so == null || so.ObjectId.IsNull || so.ObjectId.IsErased) continue;
                    var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;

                    // Always exclude 2D annotation / heavy clutter that breaks SketchUp faces
                    if (ent is Dimension || ent is DBText || ent is MText || ent is Hatch ||
                        ent is Wipeout || ent is Leader || ent is MLeader || ent is Table ||
                        ent is Viewport || ent is RasterImage || ent is Ole2Frame)
                        continue;

                    string lay = ent.Layer ?? "";
                    if (!includeFurniture && IsFurnitureLayer(lay)) continue;
                    if (!includeAxes && IsAxisLayer(lay)) continue;
                    if (lay.IndexOf("Dim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lay.IndexOf("Ghi Chu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lay.IndexOf("Hatch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lay.IndexOf("WIPEOUT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        lay.IndexOf("Defpoints", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    result.Add(so.ObjectId);
                }
                tr.Commit();
            }
            return result;
        }

        private static string BuildSketchUpOutput(
            Document doc, Database srcDb, List<FloorCapture> floors, string outDwgPath, bool generateRuby3D)
        {
            int totalCloned = 0;
            try
            {
                using (doc.LockDocument())
                using (var dstDb = new Database(true, true))
                {
                    dstDb.Insunits = UnitsValue.Millimeters;

                    foreach (var fl in floors)
                    {
                        string prefix = fl.FloorIndex > 0 ? $"T{fl.FloorIndex}_" : "";
                        var idMap = new IdMapping();
                        ObjectId dstMsId;

                        using (var tr = dstDb.TransactionManager.StartTransaction())
                        {
                            var bt = (BlockTable)tr.GetObject(dstDb.BlockTableId, OpenMode.ForRead);
                            dstMsId = bt[BlockTableRecord.ModelSpace];

                            // Ensure clean 3D SketchUp Tags (Layers)
                            EnsureTagLayer(dstDb, tr, prefix + "01_TUONG", Color.FromRgb(40, 44, 52));
                            EnsureTagLayer(dstDb, tr, prefix + "02_COT", Color.FromRgb(220, 75, 55));
                            EnsureTagLayer(dstDb, tr, prefix + "03_CUA", Color.FromRgb(185, 130, 55));
                            EnsureTagLayer(dstDb, tr, prefix + "04_THANG_NETTHAY", Color.FromRgb(55, 145, 200));
                            EnsureTagLayer(dstDb, tr, prefix + "05_TRUC", Color.FromRgb(140, 148, 158));
                            EnsureTagLayer(dstDb, tr, prefix + "06_NOITHAT", Color.FromRgb(65, 165, 110));
                            tr.Commit();
                        }

                        srcDb.WblockCloneObjects(fl.EntityIds, dstMsId, idMap, DuplicateRecordCloning.Ignore, false);

                        double dx = -fl.Anchor.X;
                        double dy = -fl.Anchor.Y;
                        double zTarget = fl.ElevationZ;

                        using (var tr = dstDb.TransactionManager.StartTransaction())
                        {
                            var dstMs = (BlockTableRecord)tr.GetObject(dstMsId, OpenMode.ForWrite);
                            var clonedPrimary = new List<Entity>();
                            foreach (IdPair pair in idMap)
                            {
                                if (!pair.IsPrimary || !pair.IsCloned || pair.Value.IsNull || pair.Value.IsErased) continue;
                                var ent = tr.GetObject(pair.Value, OpenMode.ForWrite) as Entity;
                                if (ent != null) clonedPrimary.Add(ent);
                            }

                            foreach (var ent in clonedPrimary)
                            {
                                string tag = MapToSketchUpTag(ent.Layer ?? "", prefix);
                                bool isAec = ent.GetRXClass().Name.StartsWith("AecDb", StringComparison.OrdinalIgnoreCase);
                                bool isDynBlock = ent is BlockReference br && (br.IsDynamicBlock || br.Name.StartsWith("*U", StringComparison.OrdinalIgnoreCase));

                                // Explode AEC_WALL (so SketchUp doesn't drop walls!) & Dynamic Blocks (so SketchUp doesn't show all hidden visibility states!)
                                if (isAec || isDynBlock)
                                {
                                    var explodedCurves = new List<Entity>();
                                    CollectExplodedCleanCurves(ent, explodedCurves, depth: 0);
                                    if (explodedCurves.Count > 0)
                                    {
                                        foreach (var sub in explodedCurves)
                                        {
                                            dstMs.AppendEntity(sub);
                                            tr.AddNewlyCreatedDBObject(sub, true);
                                            sub.Layer = tag;
                                            sub.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                                            sub.LineWeight = LineWeight.ByLayer;
                                            FlattenAndShiftEntity(sub, dx, dy, zTarget);
                                            totalCloned++;
                                        }
                                        ent.Erase();
                                        continue;
                                    }
                                }

                                ent.Layer = tag;
                                ent.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                                ent.LineWeight = LineWeight.ByLayer;
                                FlattenAndShiftEntity(ent, dx, dy, zTarget);
                                totalCloned++;
                            }
                            tr.Commit();
                        }
                    }

                    // Save as AutoCAD 2018 DWG (100% compatible with SketchUp 2019–2026)
                    dstDb.SaveAs(outDwgPath, DwgVersion.AC1032);
                }

                string rbInfo = "";
                string pointerTarget = outDwgPath;
                if (generateRuby3D)
                {
                    string rbPath = Path.ChangeExtension(outDwgPath, ".rb");
                    WriteSketchUpRubyScript(rbPath, outDwgPath, floors);
                    pointerTarget = rbPath;
                    rbInfo = $" + Auto-3D ({Path.GetFileName(rbPath)})";
                    try { System.Windows.Clipboard.SetText($"load \"{rbPath.Replace("\\", "/")}\""); } catch { }
                }

                // Write pointer file for VTARCH SketchUp .rbz 1-Click Import button!
                try
                {
                    string ptrDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VTARCH");
                    Directory.CreateDirectory(ptrDir);
                    File.WriteAllText(Path.Combine(ptrDir, "last_sketchup_export.txt"), pointerTarget, new UTF8Encoding(false));
                }
                catch { }

                // Open folder highlighting exported DWG
                try
                {
                    Process.Start("explorer.exe", $"/select,\"{outDwgPath}\"");
                }
                catch { }

                string stackInfo = floors.Count > 1 ? $"{floors.Count} tầng xếp chồng" : "1 tầng";
                return $"Đã xuất SketchUp ({stackInfo}, {totalCloned} nét sạch): {Path.GetFileName(outDwgPath)}{rbInfo} — Sang SketchUp bấm nút VTARCH CAD → 3D là xong!";
            }
            catch (Exception ex)
            {
                return "Lỗi xuất SketchUp: " + ex.Message;
            }
        }

        private static void CollectExplodedCleanCurves(Entity source, List<Entity> output, int depth)
        {
            if (source == null || depth > 3) return;
            using (var pieces = new DBObjectCollection())
            {
                try { source.Explode(pieces); }
                catch { return; }

                foreach (DBObject obj in pieces)
                {
                    if (!(obj is Entity sub)) { obj.Dispose(); continue; }

                    // Skip clutter generated when exploding AEC_WALL or Dynamic Blocks
                    if (sub is Hatch || sub is Wipeout || sub is DBText || sub is MText ||
                        sub is Dimension || sub is Leader || sub is MLeader || sub is Solid ||
                        sub is AttributeDefinition || sub is AttributeReference || sub is DBPoint)
                    {
                        sub.Dispose();
                        continue;
                    }

                    // Keep clean 2D curves directly
                    if (sub is Line || sub is Polyline || sub is Polyline2d || sub is Arc ||
                        sub is Circle || sub is Ellipse || sub is Spline)
                    {
                        output.Add(sub);
                    }
                    else if (sub is BlockReference || sub.GetRXClass().Name.StartsWith("AecDb", StringComparison.OrdinalIgnoreCase))
                    {
                        // Recursively explode nested sub-blocks / AEC sub-components
                        CollectExplodedCleanCurves(sub, output, depth + 1);
                        sub.Dispose();
                    }
                    else
                    {
                        sub.Dispose();
                    }
                }
            }
        }

        private static void FlattenAndShiftEntity(Entity ent, double dx, double dy, double targetZ)
        {
            try
            {
                if (ent is Line ln)
                {
                    ln.StartPoint = new Point3d(ln.StartPoint.X + dx, ln.StartPoint.Y + dy, targetZ);
                    ln.EndPoint = new Point3d(ln.EndPoint.X + dx, ln.EndPoint.Y + dy, targetZ);
                }
                else if (ent is Polyline pl)
                {
                    pl.Elevation = targetZ;
                    pl.TransformBy(Matrix3d.Displacement(new Vector3d(dx, dy, 0)));
                }
                else if (ent is Circle cir)
                {
                    cir.Center = new Point3d(cir.Center.X + dx, cir.Center.Y + dy, targetZ);
                }
                else if (ent is Arc arc)
                {
                    arc.Center = new Point3d(arc.Center.X + dx, arc.Center.Y + dy, targetZ);
                }
                else if (ent is BlockReference br)
                {
                    br.Position = new Point3d(br.Position.X + dx, br.Position.Y + dy, targetZ);
                }
                else
                {
                    double curZ = 0;
                    try { curZ = ent.GeometricExtents.MinPoint.Z; } catch { }
                    ent.TransformBy(Matrix3d.Displacement(new Vector3d(dx, dy, targetZ - curZ)));
                }
            }
            catch { }
        }

        private static string MapToSketchUpTag(string srcLayer, string prefix)
        {
            if (srcLayer.IndexOf("Cot", StringComparison.OrdinalIgnoreCase) >= 0) return prefix + "02_COT";
            if (srcLayer.IndexOf("Net Cat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                srcLayer.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0 ||
                srcLayer.IndexOf("Tuong", StringComparison.OrdinalIgnoreCase) >= 0) return prefix + "01_TUONG";
            if (srcLayer.IndexOf("Cua", StringComparison.OrdinalIgnoreCase) >= 0 ||
                srcLayer.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0) return prefix + "03_CUA";
            if (IsAxisLayer(srcLayer)) return prefix + "05_TRUC";
            if (IsFurnitureLayer(srcLayer)) return prefix + "06_NOITHAT";
            return prefix + "04_THANG_NETTHAY";
        }

        private static bool IsFurnitureLayer(string lay)
        {
            return lay.IndexOf("Noi That", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("FURN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("Plants", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("家居", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("淡显", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsAxisLayer(string lay)
        {
            return lay.IndexOf("Truc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("Axis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   lay.IndexOf("Grid", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void EnsureTagLayer(Database db, Transaction tr, string name, Color col)
        {
            var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            if (lyt.Has(name)) return;
            var ltr = new LayerTableRecord { Name = name, Color = col };
            lyt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static string ResolveSketchUpDwgPath(Document doc, string customFolder, bool askSave, string suffix)
        {
            string dir = PlotEngine.ResolveOutputDir(doc, customFolder ?? PlotEngine.LoadCustomOutputFolder());
            string dwgPath = doc.Name;
            string baseName = (!string.IsNullOrEmpty(dwgPath) && File.Exists(dwgPath))
                ? Path.GetFileNameWithoutExtension(dwgPath)
                : "VTARCH_Drawing";
            string defaultName = $"{baseName}_{suffix}_{DateTime.Now:HHmmss}.dwg";

            if (!askSave)
                return Path.Combine(dir, defaultName);

            var dlg = new SaveFileDialog
            {
                Title = "VTARCH — Chọn nơi lưu file DWG sạch cho SketchUp",
                InitialDirectory = Directory.Exists(dir) ? dir : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                FileName = defaultName,
                Filter = "AutoCAD 2018 DWG (*.dwg)|*.dwg",
                DefaultExt = ".dwg",
                OverwritePrompt = true
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        private static void WriteSketchUpRubyScript(string rbPath, string dwgPath, List<FloorCapture> floors)
        {
            string escapedDwg = dwgPath.Replace("\\", "/");
            var sb = new StringBuilder();
            sb.AppendLine("# ==========================================================================");
            sb.AppendLine("# VTARCH AutoCAD -> SketchUp Auto-3D Importer (v6.5)");
            sb.AppendLine("# Cach dung trong SketchUp: Extensions -> Developer -> Ruby Console");
            sb.AppendLine($"# Dan dong sau va nhan Enter:  load \"{rbPath.Replace("\\", "/")}\"");
            sb.AppendLine("# ==========================================================================");
            sb.AppendLine("model = Sketchup.active_model");
            sb.AppendLine($"dwg_path = \"{escapedDwg}\"");
            sb.AppendLine("model.start_operation('VTARCH Auto-3D from AutoCAD', true)");
            sb.AppendLine("begin");
            sb.AppendLine("  before = model.entities.to_a");
            sb.AppendLine("  ok = model.import(dwg_path, { :show_summary => false, :merge_coplanar_faces => true, :preserve_origin => true })");
            sb.AppendLine("  if ok");
            sb.AppendLine("    added = model.entities.to_a - before");
            sb.AppendLine("    # Height map per tag prefix (in mm)");
            sb.AppendLine("    height_map = {");
            foreach (var fl in floors)
            {
                string prefix = fl.FloorIndex > 0 ? $"T{fl.FloorIndex}_" : "";
                sb.AppendLine($"      \"{prefix}01_TUONG\" => {fl.FloorHeightMm.ToString("0", CultureInfo.InvariantCulture)}.mm,");
                sb.AppendLine($"      \"{prefix}02_COT\" => {fl.FloorHeightMm.ToString("0", CultureInfo.InvariantCulture)}.mm,");
            }
            sb.AppendLine("    }");
            sb.AppendLine("    # Collect edges inside imported group/component or root");
            sb.AppendLine("    containers = added.select { |e| e.is_a?(Sketchup::Group) || e.is_a?(Sketchup::ComponentInstance) }");
            sb.AppendLine("    target_ents_list = containers.empty? ? [model.entities] : containers.map { |c| c.definition.entities }");
            sb.AppendLine("    extruded = 0");
            sb.AppendLine("    target_ents_list.each do |ents|");
            sb.AppendLine("      height_map.each do |tag_name, h_len|");
            sb.AppendLine("        tag_edges = ents.grep(Sketchup::Edge).select { |e| e.layer && e.layer.name.casecmp?(tag_name) }");
            sb.AppendLine("        next if tag_edges.empty?");
            sb.AppendLine("        tag_edges.each { |e| e.find_faces rescue nil }");
            sb.AppendLine("        faces = ents.grep(Sketchup::Face).select { |f| f.edges.any? { |e| e.layer && e.layer.name.casecmp?(tag_name) } && f.normal.parallel?(Z_AXIS) }");
            sb.AppendLine("        faces.each do |f|");
            sb.AppendLine("          next unless f.valid?");
            sb.AppendLine("          f.reverse! if f.normal.z < 0");
            sb.AppendLine("          f.pushpull(h_len) rescue nil");
            sb.AppendLine("          extruded += 1");
            sb.AppendLine("        end");
            sb.AppendLine("      end");
            sb.AppendLine("    end");
            sb.AppendLine("    model.active_view.zoom_extents");
            sb.AppendLine("    UI.messagebox(\"VTARCH Auto-3D xong! Da dung khoi #{extruded} mang tuong/cot tu AutoCAD.\")");
            sb.AppendLine("  else");
            sb.AppendLine("    UI.messagebox('Khong import duoc file DWG: ' + dwg_path)");
            sb.AppendLine("  end");
            sb.AppendLine("ensure");
            sb.AppendLine("  model.commit_operation");
            sb.AppendLine("end");

            File.WriteAllText(rbPath, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
