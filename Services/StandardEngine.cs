using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.GraphicsInterface;

namespace VTARCH.BlockStudio.Services
{
    public static class StandardEngine
    {
        public sealed class LayerDef
        {
            public string Name { get; set; }
            public byte R { get; set; }
            public byte G { get; set; }
            public byte B { get; set; }
            public LineWeight Weight { get; set; }
            public string Linetype { get; set; } = "Continuous";
            public int TransPct { get; set; }
            public bool IsPlottable { get; set; } = true;
        }

        public static string CustomLayersFilePath
        {
            get
            {
                string dir = Path.GetDirectoryName(LibraryStore.StorePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(dir, "VTARCH_Layers.txt");
            }
        }

        public static bool HasCustomLayerPreset => File.Exists(CustomLayersFilePath);

        public static List<LayerDef> GetBuiltInVtarchLayers(int themeIndex)
        {
            // Theme 0: Đen Than – Vàng Đồng | Theme 1: Xanh Navy – Xám Hiện Đại | Theme 2: Đen – Xám Kỹ Thuật
            if (themeIndex == 1)
            {
                return new List<LayerDef>
                {
                    new LayerDef { Name = "KT- Cot",       R = 22,  G = 34,  B = 52,  Weight = LineWeight.LineWeight040, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Net Cat",   R = 26,  G = 40,  B = 60,  Weight = LineWeight.LineWeight035, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Mat Cat",   R = 195, G = 50,  B = 50,  Weight = LineWeight.LineWeight025, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT-Cua",        R = 37,  G = 99,  B = 168, Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Ghi Chu",   R = 22,  G = 32,  B = 46,  Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Net Thay",  R = 78,  G = 92,  B = 108, Weight = LineWeight.LineWeight015, Linetype = "Continuous",     TransPct = 10 },
                    new LayerDef { Name = "KT - Noi That", R = 108, G = 118, B = 130, Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 15 },
                    new LayerDef { Name = "KT-KH Truc",    R = 68,  G = 86,  B = 108, Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 10 },
                    new LayerDef { Name = "KT- Net Manh",  R = 118, G = 126, B = 136, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 20 },
                    new LayerDef { Name = "KT- Dim",       R = 98,  G = 116, B = 134, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 15 },
                    new LayerDef { Name = "KT - Truc",     R = 122, G = 136, B = 150, Weight = LineWeight.LineWeight009, Linetype = "ACAD_ISO04W100", TransPct = 20 },
                    new LayerDef { Name = "KT- Net Khuat", R = 112, G = 124, B = 136, Weight = LineWeight.LineWeight009, Linetype = "DASHED2",        TransPct = 20 },
                    new LayerDef { Name = "KT- Hatch",     R = 168, G = 174, B = 182, Weight = LineWeight.LineWeight005, Linetype = "Continuous",     TransPct = 40 }
                };
            }
            if (themeIndex == 2)
            {
                return new List<LayerDef>
                {
                    new LayerDef { Name = "KT- Cot",       R = 18,  G = 18,  B = 18,  Weight = LineWeight.LineWeight040, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Net Cat",   R = 24,  G = 24,  B = 24,  Weight = LineWeight.LineWeight035, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Mat Cat",   R = 30,  G = 30,  B = 30,  Weight = LineWeight.LineWeight025, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT-Cua",        R = 65,  G = 65,  B = 65,  Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Ghi Chu",   R = 20,  G = 20,  B = 20,  Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Net Thay",  R = 75,  G = 75,  B = 75,  Weight = LineWeight.LineWeight015, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT - Noi That", R = 115, G = 115, B = 115, Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 10 },
                    new LayerDef { Name = "KT-KH Truc",    R = 80,  G = 80,  B = 80,  Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 0 },
                    new LayerDef { Name = "KT- Net Manh",  R = 120, G = 120, B = 120, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 15 },
                    new LayerDef { Name = "KT- Dim",       R = 105, G = 105, B = 105, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 10 },
                    new LayerDef { Name = "KT - Truc",     R = 125, G = 125, B = 125, Weight = LineWeight.LineWeight009, Linetype = "ACAD_ISO04W100", TransPct = 15 },
                    new LayerDef { Name = "KT- Net Khuat", R = 115, G = 115, B = 115, Weight = LineWeight.LineWeight009, Linetype = "DASHED2",        TransPct = 15 },
                    new LayerDef { Name = "KT- Hatch",     R = 170, G = 170, B = 170, Weight = LineWeight.LineWeight005, Linetype = "Continuous",     TransPct = 35 }
                };
            }
            // Default 0: VTARCH Đen Than – Vàng Đồng
            return new List<LayerDef>
            {
                new LayerDef { Name = "KT- Cot",       R = 28,  G = 32,  B = 38,  Weight = LineWeight.LineWeight040, Linetype = "Continuous",     TransPct = 0 },
                new LayerDef { Name = "KT- Net Cat",   R = 32,  G = 36,  B = 42,  Weight = LineWeight.LineWeight035, Linetype = "Continuous",     TransPct = 0 },
                new LayerDef { Name = "KT- Mat Cat",   R = 185, G = 45,  B = 45,  Weight = LineWeight.LineWeight025, Linetype = "Continuous",     TransPct = 0 },
                new LayerDef { Name = "KT-Cua",        R = 165, G = 110, B = 50,  Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                new LayerDef { Name = "KT- Ghi Chu",   R = 25,  G = 28,  B = 34,  Weight = LineWeight.LineWeight018, Linetype = "Continuous",     TransPct = 0 },
                new LayerDef { Name = "KT- Net Thay",  R = 85,  G = 88,  B = 94,  Weight = LineWeight.LineWeight015, Linetype = "Continuous",     TransPct = 10 },
                new LayerDef { Name = "KT - Noi That", R = 105, G = 98,  B = 90,  Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 15 },
                new LayerDef { Name = "KT-KH Truc",    R = 75,  G = 88,  B = 102, Weight = LineWeight.LineWeight013, Linetype = "Continuous",     TransPct = 10 },
                new LayerDef { Name = "KT- Net Manh",  R = 120, G = 116, B = 110, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 20 },
                new LayerDef { Name = "KT- Dim",       R = 95,  G = 112, B = 128, Weight = LineWeight.LineWeight009, Linetype = "Continuous",     TransPct = 15 },
                new LayerDef { Name = "KT - Truc",     R = 115, G = 128, B = 142, Weight = LineWeight.LineWeight009, Linetype = "ACAD_ISO04W100", TransPct = 20 },
                new LayerDef { Name = "KT- Net Khuat", R = 115, G = 118, B = 124, Weight = LineWeight.LineWeight009, Linetype = "DASHED2",        TransPct = 20 },
                new LayerDef { Name = "KT- Hatch",     R = 165, G = 162, B = 156, Weight = LineWeight.LineWeight005, Linetype = "Continuous",     TransPct = 40 }
            };
        }

        private static ObjectId EnsureLinetype(Database db, Transaction tr, LinetypeTable ltt, string ltName)
        {
            if (string.IsNullOrWhiteSpace(ltName) || string.Equals(ltName, "Continuous", StringComparison.OrdinalIgnoreCase))
                return ltt.Has("Continuous") ? ltt["Continuous"] : ObjectId.Null;

            if (ltt.Has(ltName)) return ltt[ltName];

            string[] fallbacks = ltName.IndexOf("ISO04", StringComparison.OrdinalIgnoreCase) >= 0
                ? new[] { ltName, "CENTER2", "CENTER", "DASHDOT" }
                : new[] { ltName, "DASHED2", "DASHED", "HIDDEN2", "HIDDEN" };

            foreach (string cand in fallbacks)
            {
                if (ltt.Has(cand)) return ltt[cand];
                foreach (string linFile in new[] { "acadiso.lin", "acad.lin" })
                {
                    try
                    {
                        db.LoadLineTypeFile(cand, linFile);
                        if (ltt.Has(cand)) return ltt[cand];
                    }
                    catch { }
                }
            }
            return ltt.Has("Continuous") ? ltt["Continuous"] : ObjectId.Null;
        }

        public static string SetupStandardLayers(int themeIndex = 0, bool useCustomPreset = false)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            List<LayerDef> defs = null;
            bool loadedFromCustom = false;
            if (useCustomPreset && File.Exists(CustomLayersFilePath))
            {
                defs = LoadCustomLayerDefs();
                if (defs != null && defs.Count > 0) loadedFromCustom = true;
            }
            if (defs == null || defs.Count == 0)
                defs = GetBuiltInVtarchLayers(themeIndex);

            int created = 0, updated = 0;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);

                foreach (var d in defs)
                {
                    if (string.IsNullOrWhiteSpace(d.Name)) continue;
                    LayerTableRecord ltr;
                    if (lyt.Has(d.Name))
                    {
                        ltr = (LayerTableRecord)tr.GetObject(lyt[d.Name], OpenMode.ForWrite);
                        updated++;
                    }
                    else
                    {
                        ltr = new LayerTableRecord { Name = d.Name };
                        lyt.Add(ltr);
                        tr.AddNewlyCreatedDBObject(ltr, true);
                        created++;
                    }

                    ltr.Color = Color.FromRgb(d.R, d.G, d.B);
                    ltr.LineWeight = d.Weight;
                    ltr.IsPlottable = d.IsPlottable;

                    ObjectId ltId = EnsureLinetype(db, tr, ltt, d.Linetype);
                    if (!ltId.IsNull) ltr.LinetypeObjectId = ltId;

                    if (d.TransPct > 0)
                    {
                        byte alpha = (byte)Math.Max(25, Math.Min(255, (int)Math.Round(255.0 * (100 - d.TransPct) / 100.0)));
                        ltr.Transparency = new Transparency(alpha);
                    }
                    else
                    {
                        ltr.Transparency = new Transparency(255);
                    }
                }

                tr.Commit();
            }

            try { Application.SetSystemVariable("LWDISPLAY", 1); } catch { }
            try { Application.SetSystemVariable("PSLTSCALE", 1); } catch { }
            doc.Editor.Regen();

            string srcLabel = loadedFromCustom ? "Bộ Layer RIÊNG đã lưu" : $"Bộ 13 Layer chuẩn VTARCH (Màu #{themeIndex + 1})";
            return $"Đã áp {srcLabel}: tạo mới {created}, cập nhật {updated} layer!";
        }

        public static string SaveCurrentDrawingLayers()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            var rows = new List<string> { "# VTARCH Custom Layer Preset (Name|R,G,B|LineWeightInt|Linetype|TransPct|Plot)" };
            int count = 0;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var allUserLayers = new List<LayerTableRecord>();

                foreach (ObjectId id in lyt)
                {
                    var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (ltr.IsDependent) continue; // skip xref layers
                    if (string.Equals(ltr.Name, "0", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ltr.Name, "Defpoints", StringComparison.OrdinalIgnoreCase))
                        continue;
                    allUserLayers.Add(ltr);
                }

                // Prefer KT* layers if drawing has them, otherwise save all non-xref user layers
                var ktLayers = allUserLayers.Where(l => l.Name.StartsWith("KT", StringComparison.OrdinalIgnoreCase)).ToList();
                var target = ktLayers.Count >= 4 ? ktLayers : allUserLayers;

                foreach (var ltr in target.OrderBy(l => l.Name))
                {
                    var cv = ltr.Color.ColorValue;
                    string ltName = "Continuous";
                    try
                    {
                        var lrec = (LinetypeTableRecord)tr.GetObject(ltr.LinetypeObjectId, OpenMode.ForRead);
                        if (!string.IsNullOrWhiteSpace(lrec.Name)) ltName = lrec.Name;
                    }
                    catch { }

                    int transPct = 0;
                    try
                    {
                        if (ltr.Transparency.IsByAlpha)
                            transPct = (int)Math.Round(100.0 - (ltr.Transparency.Alpha * 100.0 / 255.0));
                    }
                    catch { }

                    rows.Add($"{ltr.Name}|{cv.R},{cv.G},{cv.B}|{(int)ltr.LineWeight}|{ltName}|{transPct}|{(ltr.IsPlottable ? 1 : 0)}");
                    count++;
                }

                tr.Commit();
            }

            if (count == 0) return "Bản vẽ chưa có layer nào để lưu.";
            Directory.CreateDirectory(Path.GetDirectoryName(CustomLayersFilePath) ?? ".");
            File.WriteAllLines(CustomLayersFilePath, rows, new UTF8Encoding(false));
            return $"Đã lưu {count} layer từ bản vẽ này vào bộ chuẩn riêng (VTARCH_Layers.txt)!";
        }

        private static List<LayerDef> LoadCustomLayerDefs()
        {
            var list = new List<LayerDef>();
            if (!File.Exists(CustomLayersFilePath)) return list;
            foreach (string raw in File.ReadAllLines(CustomLayersFilePath, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 4) continue;
                string[] rgb = parts[1].Split(',');
                if (rgb.Length != 3) continue;
                byte.TryParse(rgb[0], out byte r);
                byte.TryParse(rgb[1], out byte g);
                byte.TryParse(rgb[2], out byte b);
                int.TryParse(parts[2], out int lwInt);
                int transPct = parts.Length > 4 && int.TryParse(parts[4], out int tp) ? tp : 0;
                bool plot = parts.Length <= 5 || parts[5] != "0";
                list.Add(new LayerDef
                {
                    Name = parts[0].Trim(),
                    R = r,
                    G = g,
                    B = b,
                    Weight = Enum.IsDefined(typeof(LineWeight), lwInt) ? (LineWeight)lwInt : LineWeight.LineWeight015,
                    Linetype = parts[3].Trim(),
                    TransPct = transPct,
                    IsPlottable = plot
                });
            }
            return list;
        }

        public static string SetCurrentLayer(string layerName, int themeIndex = 0)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
                ObjectId id;
                if (lyt.Has(layerName))
                {
                    id = lyt[layerName];
                    var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForWrite);
                    ltr.IsOff = false;
                    ltr.IsFrozen = false;
                }
                else
                {
                    var def = GetBuiltInVtarchLayers(themeIndex).FirstOrDefault(x => string.Equals(x.Name, layerName, StringComparison.OrdinalIgnoreCase));
                    var ltr = new LayerTableRecord { Name = layerName };
                    if (def != null)
                    {
                        ltr.Color = Color.FromRgb(def.R, def.G, def.B);
                        ltr.LineWeight = def.Weight;
                        ObjectId ltId = EnsureLinetype(db, tr, ltt, def.Linetype);
                        if (!ltId.IsNull) ltr.LinetypeObjectId = ltId;
                    }
                    id = lyt.Add(ltr);
                    tr.AddNewlyCreatedDBObject(ltr, true);
                }
                db.Clayer = id;
                tr.Commit();
            }
            return $"Đang vẽ trên layer: {layerName}";
        }

        public static string ToggleLayerGroup(string groupKey)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            int affected = 0;
            bool turnedOff = false;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (groupKey == "ALL_ON")
                {
                    foreach (ObjectId id in lyt)
                    {
                        var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                        if (ltr.IsOff || ltr.IsFrozen)
                        {
                            ltr.UpgradeOpen();
                            ltr.IsOff = false;
                            if (id != db.Clayer) ltr.IsFrozen = false;
                            affected++;
                        }
                    }
                    tr.Commit();
                    doc.Editor.Regen();
                    return affected == 0 ? "Tất cả Layer đều đang bật sẵn." : $"Đã bật sáng lại {affected} Layer!";
                }

                var matched = new List<LayerTableRecord>();
                foreach (ObjectId id in lyt)
                {
                    var ltr = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    string n = ltr.Name;
                    bool hit = false;
                    if (groupKey == "FURN")
                        hit = n.IndexOf("Noi That", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("FURN", StringComparison.OrdinalIgnoreCase) >= 0;
                    else if (groupKey == "DIMTEXT")
                        hit = n.IndexOf("Dim", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Ghi Chu", StringComparison.OrdinalIgnoreCase) >= 0;
                    else if (groupKey == "HATCH")
                        hit = n.IndexOf("Hatch", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (hit) matched.Add(ltr);
                }

                if (matched.Count == 0) return "Không tìm thấy nhóm Layer tương ứng trong bản vẽ.";

                // If any matched layer is currently ON, turn all OFF; otherwise turn all ON
                bool anyOn = matched.Any(l => !l.IsOff);
                turnedOff = anyOn;
                foreach (var ltr in matched)
                {
                    ltr.UpgradeOpen();
                    if (turnedOff && ltr.ObjectId == db.Clayer && lyt.Has("0"))
                        db.Clayer = lyt["0"];
                    ltr.IsOff = turnedOff;
                    affected++;
                }

                tr.Commit();
            }

            doc.Editor.Regen();
            string label = groupKey == "FURN" ? "Nội thất" : (groupKey == "DIMTEXT" ? "Dim & Ghi chú" : "Hatch");
            return $"Đã {(turnedOff ? "ẨN" : "HIỆN")} nhóm {label} ({affected} layer).";
        }

        public static string SetupStandardStyles(int activeScaleDenom = 100)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            if (activeScaleDenom != 50 && activeScaleDenom != 75 && activeScaleDenom != 100)
                activeScaleDenom = 100;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                // 1. Ensure clean Unicode TextStyle: VTARCH_TEXT
                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForWrite);
                ObjectId textStyleId;
                TextStyleTableRecord tstr;
                if (tst.Has("VTARCH_TEXT"))
                {
                    textStyleId = tst["VTARCH_TEXT"];
                    tstr = (TextStyleTableRecord)tr.GetObject(textStyleId, OpenMode.ForWrite);
                }
                else
                {
                    tstr = new TextStyleTableRecord { Name = "VTARCH_TEXT" };
                    textStyleId = tst.Add(tstr);
                    tr.AddNewlyCreatedDBObject(tstr, true);
                }
                tstr.Font = new FontDescriptor("Arial", false, false, 0, 0);
                tstr.TextSize = 0.0;
                tstr.XScale = 0.90;
                db.Textstyle = textStyleId;

                // 2. Ensure Architectural Tick block (_ArchTick) for crisp architectural dims
                ObjectId archTickId = EnsureArchTickBlock(db, tr);

                // 3. Create / update 3 standard architectural DimStyles: 1/50, 1/75, 1/100
                var dst = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForWrite);
                ObjectId activeDimId = ObjectId.Null;

                foreach (int sc in new[] { 50, 75, 100 })
                {
                    string dsName = $"VTARCH_1-{sc}";
                    DimStyleTableRecord dsr;
                    ObjectId dsId;
                    if (dst.Has(dsName))
                    {
                        dsId = dst[dsName];
                        dsr = (DimStyleTableRecord)tr.GetObject(dsId, OpenMode.ForWrite);
                    }
                    else
                    {
                        dsr = new DimStyleTableRecord { Name = dsName };
                        dsId = dst.Add(dsr);
                        tr.AddNewlyCreatedDBObject(dsr, true);
                    }

                    dsr.Dimtxsty = textStyleId;
                    dsr.Dimscale = sc;
                    dsr.Dimtxt = 2.3;      // 2.3 mm on plotted A3 paper
                    dsr.Dimasz = 1.8;      // Architectural tick size
                    dsr.Dimexe = 1.5;      // Extension line beyond dim line
                    dsr.Dimexo = 2.0;      // Extension line offset from origin
                    dsr.Dimdle = 1.5;      // Extend dim line past tick
                    dsr.Dimgap = 0.8;      // Gap between text and dim line
                    dsr.Dimtad = 1;        // Text above dimension line
                    dsr.Dimtih = false;    // Align text with dim line inside
                    dsr.Dimtoh = false;    // Align text with dim line outside
                    dsr.Dimtix = true;     // Keep text between ext lines when possible
                    dsr.Dimdec = 0;        // Millimeters integer precision
                    dsr.Dimzin = 8;        // Suppress trailing zeros
                    dsr.Dimclrd = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                    dsr.Dimclre = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                    dsr.Dimclrt = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                    if (!archTickId.IsNull)
                    {
                        dsr.Dimblk = archTickId;
                        dsr.Dimblk1 = archTickId;
                        dsr.Dimblk2 = archTickId;
                    }

                    if (sc == activeScaleDenom) activeDimId = dsId;
                }

                if (!activeDimId.IsNull)
                {
                    db.Dimstyle = activeDimId;
                    var activeRec = (DimStyleTableRecord)tr.GetObject(activeDimId, OpenMode.ForRead);
                    db.SetDimstyleData(activeRec);
                }

                tr.Commit();
            }

            // Tune LTSCALE so dashed & axis lines show crisply at selected architectural scale
            try { Application.SetSystemVariable("LTSCALE", activeScaleDenom * 0.25); } catch { }
            try { Application.SetSystemVariable("PSLTSCALE", 1); } catch { }
            try { Application.SetSystemVariable("MSLTSCALE", 1); } catch { }
            doc.Editor.Regen();

            return $"Đã tạo TextStyle VTARCH_TEXT & 3 DimStyle (1/50, 1/75, 1/100) — đang chọn tỷ lệ 1/{activeScaleDenom}!";
        }

        private static ObjectId EnsureArchTickBlock(Database db, Transaction tr)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has("_ArchTick")) return bt["_ArchTick"];
            if (bt.Has("_Oblique")) return bt["_Oblique"];

            bt.UpgradeOpen();
            var btr = new BlockTableRecord { Name = "_ArchTick" };
            ObjectId id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            var tick = new Autodesk.AutoCAD.DatabaseServices.Polyline(2);
            tick.AddVertexAt(0, new Autodesk.AutoCAD.Geometry.Point2d(-0.5, -0.5), 0, 0.14, 0.14);
            tick.AddVertexAt(1, new Autodesk.AutoCAD.Geometry.Point2d(0.5, 0.5), 0, 0.14, 0.14);
            tick.Layer = "0";
            tick.ColorIndex = 0; // ByBlock
            btr.AppendEntity(tick);
            tr.AddNewlyCreatedDBObject(tick, true);
            return id;
        }

        public static string ForceAllEntitiesByLayerAndRemapJunk()
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            var db = doc.Database;

            int fixedEnts = 0, remappedEnts = 0, purgedLayers = 0;

            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lyt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                // Ensure target standard layers exist
                foreach (string req in new[] { "KT - Noi That", "KT- Ghi Chu" })
                {
                    if (!lyt.Has(req))
                    {
                        var lr = new LayerTableRecord { Name = req };
                        lyt.Add(lr);
                        tr.AddNewlyCreatedDBObject(lr, true);
                    }
                }

                // Identify imported junk layers (Chinese furniture / FF-FURN / temp layers)
                var junkToFurn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var junkToText = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ObjectId lid in lyt)
                {
                    var ltr = (LayerTableRecord)tr.GetObject(lid, OpenMode.ForRead);
                    if (ltr.IsDependent) continue;
                    string n = ltr.Name;
                    if (n.StartsWith("KT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "0", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "Defpoints", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "WIPEOUT", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (n.IndexOf("文字", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("标注", StringComparison.OrdinalIgnoreCase) >= 0)
                        junkToText.Add(n);
                    else if (n.IndexOf("淡显", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             n.IndexOf("家居", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             n.StartsWith("FF-", StringComparison.OrdinalIgnoreCase) ||
                             n.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
                        junkToFurn.Add(n);
                }

                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId btrId in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                    if (btr.IsFromExternalReference) continue;
                    bool isModelOrPaper = btr.IsLayout;

                    foreach (ObjectId entId in btr)
                    {
                        if (entId.IsErased) continue;
                        var ent = tr.GetObject(entId, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;

                        bool needColor = ent.ColorIndex != 256 || !ent.Color.IsByLayer;
                        bool needLw = ent.LineWeight != LineWeight.ByLayer;
                        bool needRemapFurn = junkToFurn.Contains(ent.Layer);
                        bool needRemapText = junkToText.Contains(ent.Layer);

                        if (!needColor && !needLw && !needRemapFurn && !needRemapText) continue;

                        try
                        {
                            ent.UpgradeOpen();
                            if (needColor)
                                ent.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                            if (needLw)
                                ent.LineWeight = LineWeight.ByLayer;
                            if (needRemapFurn)
                            {
                                ent.Layer = isModelOrPaper ? "KT - Noi That" : "0";
                                remappedEnts++;
                            }
                            else if (needRemapText)
                            {
                                ent.Layer = isModelOrPaper ? "KT- Ghi Chu" : "0";
                                remappedEnts++;
                            }
                            fixedEnts++;
                        }
                        catch { }
                    }
                }

                // Purge now-unused junk layers
                var toPurge = new ObjectIdCollection();
                foreach (string jn in junkToFurn.Concat(junkToText))
                    if (lyt.Has(jn)) toPurge.Add(lyt[jn]);

                if (toPurge.Count > 0)
                {
                    db.Purge(toPurge);
                    foreach (ObjectId pid in toPurge)
                    {
                        try
                        {
                            var ltr = (LayerTableRecord)tr.GetObject(pid, OpenMode.ForWrite);
                            ltr.Erase();
                            purgedLayers++;
                        }
                        catch { }
                    }
                }

                tr.Commit();
            }

            doc.Editor.Regen();
            return $"Đã ép ByLayer cho {fixedEnts} đối tượng, gom {remappedEnts} nét rác & xóa {purgedLayers} Layer rác!";
        }
    }
}
