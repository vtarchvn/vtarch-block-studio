using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using VTARCH.BlockStudio.Models;

namespace VTARCH.BlockStudio.Services
{
    public sealed class PreviewSegment
    {
        public double X1, Y1, X2, Y2;
        public bool IsDashed;
    }

    public sealed class PickedCadBlock
    {
        public ObjectId RefId { get; set; } = ObjectId.Null;
        public string BlockName { get; set; } = "";
        public string Payload { get; set; } = "";
    }

    public static class CadBlockEngine
    {
        private const string RegAppName = "VTARCH_STUDIO";
        private static readonly Color ByBlock = Color.FromColorIndex(ColorMethod.ByBlock, 0);
        private static readonly Color ByLayer = Color.FromColorIndex(ColorMethod.ByLayer, 256);

        private static Document ActiveDoc => Application.DocumentManager.MdiActiveDocument;

        private static void FocusDrawing()
        {
            try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); } catch { }
        }

        private static string SafeLayer(Transaction tr, Database db, string preferred)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (!string.IsNullOrWhiteSpace(preferred) && lt.Has(preferred))
                return preferred;
            return "0";
        }

        private static string NextBlockName(BlockTable bt, string prefix)
        {
            int n = 1;
            while (bt.Has(prefix + "_" + n)) n++;
            return prefix + "_" + n;
        }

        // =====================================================================
        // XDATA METADATA (FOR LIVE PICK -> EDIT -> UPDATE & SCHEDULE)
        // =====================================================================
        private static void EnsureRegApp(Transaction tr, Database db)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (!rat.Has(RegAppName))
            {
                rat.UpgradeOpen();
                var rec = new RegAppTableRecord { Name = RegAppName };
                rat.Add(rec);
                tr.AddNewlyCreatedDBObject(rec, true);
            }
        }

        private static void WriteXData(Transaction tr, Database db, DBObject obj, string payload)
        {
            if (obj == null || string.IsNullOrEmpty(payload)) return;
            EnsureRegApp(tr, db);
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, RegAppName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, payload)))
            {
                obj.XData = rb;
            }
        }

        private static string ReadXData(DBObject obj)
        {
            if (obj == null) return null;
            using (var rb = obj.GetXDataForApplication(RegAppName))
            {
                if (rb == null) return null;
                foreach (TypedValue tv in rb)
                {
                    if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString && tv.Value is string s)
                        return s;
                }
            }
            return null;
        }

        // =====================================================================
        // PRIMITIVES (ALWAYS LAYER 0 + BYBLOCK -> ZERO JUNK LAYERS)
        // =====================================================================
        private static void AddLine(Transaction tr, BlockTableRecord btr, double x1, double y1, double x2, double y2)
        {
            var ln = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0))
            {
                Layer = "0", Color = ByBlock, LineWeight = LineWeight.ByLayer, Linetype = "ByLayer"
            };
            btr.AppendEntity(ln);
            tr.AddNewlyCreatedDBObject(ln, true);
        }

        private static void AddRect(Transaction tr, BlockTableRecord btr, double x1, double y1, double x2, double y2)
        {
            var pl = new Polyline(4);
            pl.AddVertexAt(0, new Point2d(x1, y1), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(x2, y1), 0, 0, 0);
            pl.AddVertexAt(2, new Point2d(x2, y2), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(x1, y2), 0, 0, 0);
            pl.Closed = true;
            pl.Layer = "0"; pl.Color = ByBlock; pl.LineWeight = LineWeight.ByLayer; pl.Linetype = "ByLayer";
            btr.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
        }

        private static void AddCircle(Transaction tr, BlockTableRecord btr, double cx, double cy, double r)
        {
            var c = new Circle(new Point3d(cx, cy, 0), Vector3d.ZAxis, r)
            {
                Layer = "0", Color = ByBlock, LineWeight = LineWeight.ByLayer, Linetype = "ByLayer"
            };
            btr.AppendEntity(c);
            tr.AddNewlyCreatedDBObject(c, true);
        }

        private static void AddArc(Transaction tr, BlockTableRecord btr, double cx, double cy, double r, double startRad, double endRad)
        {
            var a = new Arc(new Point3d(cx, cy, 0), Vector3d.ZAxis, r, startRad, endRad)
            {
                Layer = "0", Color = ByBlock, LineWeight = LineWeight.ByLayer, Linetype = "ByLayer"
            };
            btr.AppendEntity(a);
            tr.AddNewlyCreatedDBObject(a, true);
        }

        private static void ClearBlockEntities(Transaction tr, BlockTableRecord btr)
        {
            foreach (ObjectId eid in btr)
            {
                var e = tr.GetObject(eid, OpenMode.ForWrite) as Entity;
                e?.Erase();
            }
        }

        private static void AddWipeoutMask(Transaction tr, Database db, BlockTableRecord btr, double x1, double y1, double x2, double y2)
        {
            try
            {
                // NEVER call Application.SetSystemVariable inside an active Transaction (causes AutoCAD Architecture hang!)
                double minX = Math.Min(x1, x2), maxX = Math.Max(x1, x2);
                double minY = Math.Min(y1, y2) - 3.0, maxY = Math.Max(y1, y2) + 3.0;
                var pts = new Point2dCollection
                {
                    new Point2d(minX, minY),
                    new Point2d(maxX, minY),
                    new Point2d(maxX, maxY),
                    new Point2d(minX, maxY),
                    new Point2d(minX, minY)
                };
                var wo = new Wipeout();
                wo.SetDatabaseDefaults(db);
                wo.SetFrom(pts, Vector3d.ZAxis);
                wo.Layer = "0";
                wo.Color = ByBlock;
                btr.AppendEntity(wo);
                tr.AddNewlyCreatedDBObject(wo, true);

                var dot = (DrawOrderTable)tr.GetObject(btr.DrawOrderTableId, OpenMode.ForWrite);
                dot.MoveToBottom(new ObjectIdCollection { wo.ObjectId });
            }
            catch { }
        }

        // =====================================================================
        // DOOR / WINDOW / GLASS PARTITION BUILDER
        // =====================================================================
        private static void PopulateDoorBlockDef(Transaction tr, Database db, BlockTableRecord btr, DoorSpec s)
        {
            ClearBlockEntities(tr, btr);

            double w = Math.Max(300.0, s.Width);
            double wt = Math.Max(40.0, s.WallThickness);
            double fw = Math.Max(20.0, Math.Min(s.FrameWidth, w * 0.18));
            double lt = Math.Max(16.0, Math.Min(s.LeafThickness, 100.0));
            double angRad = Math.Max(15.0, Math.Min(135.0, s.SwingAngleDeg)) * Math.PI / 180.0;

            double pxOff = s.Pivot == DoorPivot.Center ? -w / 2.0 : (s.Pivot == DoorPivot.RightJamb ? -w : 0.0);
            double sy = s.FlipInOut ? -1.0 : 1.0;

            Func<double, double> tx = x => (s.FlipLeftRight ? (w - x) : x) + pxOff;
            Func<double, double> ty = y => y * sy;

            Action<double, double, double, double> lineT = (x1, y1, x2, y2) =>
                AddLine(tr, btr, tx(x1), ty(y1), tx(x2), ty(y2));
            Action<double, double, double, double> rectT = (x1, y1, x2, y2) =>
            {
                double ax = tx(x1), ay = ty(y1), bx = tx(x2), by = ty(y2);
                AddRect(tr, btr, Math.Min(ax, bx), Math.Min(ay, by), Math.Max(ax, bx), Math.Max(ay, by));
            };

            // Add Wipeout mask behind all door/window geometry so moving the block auto-heals & auto-cuts walls
            if (s.CutMode == WallCutMode.Wipeout)
            {
                AddWipeoutMask(tr, db, btr, tx(0), ty(-wt), tx(w), ty(0));
            }

            if (s.Kind == DoorKind.Window2 || s.Kind == DoorKind.Window4)
            {
                // Jambs + outer/inner sill lines + glass mullions
                rectT(0, -wt, fw, 0);
                rectT(w - fw, -wt, w, 0);
                lineT(0, -wt, w, -wt);
                lineT(0, 0, w, 0);

                double yMid = -wt / 2.0;
                int panels = s.Kind == DoorKind.Window4 ? 4 : 2;
                double clearW = Math.Max(100, w - 2 * fw);
                double pw = clearW / panels;

                for (int i = 0; i < panels; i++)
                {
                    double x0 = fw + i * pw;
                    double x1 = x0 + pw;
                    double off = (i % 2 == 0) ? 10.0 : -10.0;
                    rectT(x0, yMid + off - 12, x1, yMid + off + 12);
                    lineT(x0, yMid + off, x1, yMid + off);
                }
            }
            else if (s.Kind == DoorKind.GlassPartition)
            {
                double cap = Math.Min(35.0, fw);
                rectT(0, -wt * 0.7, cap, -wt * 0.3);
                rectT(w - cap, -wt * 0.7, w, -wt * 0.3);
                double yMid = -wt / 2.0;
                lineT(cap, yMid - 8, w - cap, yMid - 8);
                lineT(cap, yMid + 8, w - cap, yMid + 8);
                // Mullions every ~1000mm
                int segs = Math.Max(1, (int)Math.Round((w - 2 * cap) / 1000.0));
                for (int i = 1; i < segs; i++)
                {
                    double mx = cap + (w - 2 * cap) * i / segs;
                    rectT(mx - 12, yMid - 18, mx + 12, yMid + 18);
                }
            }
            else if (s.Kind == DoorKind.RollingShutter)
            {
                // Rolling shutter (Cửa cuốn): wall jamb cuts + U guide rails + double slat lines + overhead roller box
                double railW = Math.Max(50.0, Math.Min(fw, 100.0));
                double railH = Math.Min(70.0, wt * 0.7);
                double yMid = -wt / 2.0;
                double boxDepth = Math.Max(wt + 150.0, 350.0);

                // Wall cut jambs
                lineT(0, -wt, 0, 0);
                lineT(w, -wt, w, 0);
                // Left & Right U guide rails
                rectT(0, yMid - railH / 2.0, railW, yMid + railH / 2.0);
                rectT(w - railW, yMid - railH / 2.0, w, yMid + railH / 2.0);
                // Slat curtain lines
                lineT(railW, yMid - 18.0, w - railW, yMid - 18.0);
                lineT(railW, yMid, w - railW, yMid);
                lineT(railW, yMid + 18.0, w - railW, yMid + 18.0);
                // Overhead roller drum box (projects toward +Y inside)
                double boxTop = -wt + boxDepth;
                rectT(0, -wt, w, boxTop);
                lineT(0, -wt, w, boxTop);
            }
            else
            {
                // Door jambs
                rectT(0, -wt, fw, 0);
                rectT(w - fw, -wt, w, 0);

                if (s.ShowCasing)
                {
                    rectT(-15, -wt - 12, fw + 10, -wt);
                    rectT(-15, 0, fw + 10, 12);
                    rectT(w - fw - 10, -wt - 12, w + 15, -wt);
                    rectT(w - fw - 10, 0, w + 15, 12);
                }

                if (s.ShowThreshold)
                {
                    lineT(fw, -wt, w - fw, -wt);
                    lineT(fw, 0, w - fw, 0);
                }

                Action<double, double, bool> drawLeaf = (hingeX, leafLen, swingRight) =>
                {
                    double dir = swingRight ? 1.0 : -1.0;
                    double ux = dir * Math.Cos(angRad), uy = Math.Sin(angRad);
                    double nx = -uy * dir, ny = ux * dir;

                    double p0x = hingeX, p0y = 0.0;
                    double p1x = p0x + ux * leafLen, p1y = p0y + uy * leafLen;
                    double p2x = p1x + nx * lt, p2y = p1y + ny * lt;
                    double p3x = p0x + nx * lt, p3y = p0y + ny * lt;

                    var pl = new Polyline(4);
                    pl.AddVertexAt(0, new Point2d(tx(p0x), ty(p0y)), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(tx(p1x), ty(p1y)), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(tx(p2x), ty(p2y)), 0, 0, 0);
                    pl.AddVertexAt(3, new Point2d(tx(p3x), ty(p3y)), 0, 0, 0);
                    pl.Closed = true; pl.Layer = "0"; pl.Color = ByBlock;
                    btr.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);

                    if (s.ShowGlassSlot)
                    {
                        double g0 = leafLen * 0.18, g1 = leafLen * 0.82;
                        lineT(p0x + ux * g0 + nx * (lt * 0.5), p0y + uy * g0 + ny * (lt * 0.5),
                              p0x + ux * g1 + nx * (lt * 0.5), p0y + uy * g1 + ny * (lt * 0.5));
                    }

                    if (s.ShowHandle)
                    {
                        double hd = leafLen - 75.0;
                        double hx = p0x + ux * hd + nx * lt;
                        double hy = p0y + uy * hd + ny * lt;
                        double hx2 = hx + nx * 28.0, hy2 = hy + ny * 28.0;
                        double hx3 = hx2 - ux * 95.0, hy3 = hy2 - uy * 95.0;
                        lineT(hx, hy, hx2, hy2);
                        lineT(hx2, hy2, hx3, hy3);
                    }

                    double cx = tx(hingeX), cy = ty(0.0);
                    double closedX = tx(hingeX + dir * leafLen), closedY = ty(0.0);
                    double openX = tx(p1x), openY = ty(p1y);
                    double aClosed = Math.Atan2(closedY - cy, closedX - cx);
                    double aOpen = Math.Atan2(openY - cy, openX - cx);
                    double cross = (closedX - cx) * (openY - cy) - (closedY - cy) * (openX - cx);
                    if (cross >= 0) AddArc(tr, btr, cx, cy, leafLen, aClosed, aOpen);
                    else AddArc(tr, btr, cx, cy, leafLen, aOpen, aClosed);
                };

                double clearW = Math.Max(150.0, w - 2.0 * fw);
                if (s.Kind == DoorKind.Single)
                {
                    drawLeaf(fw, clearW, true);
                }
                else if (s.Kind == DoorKind.Double)
                {
                    double half = clearW / 2.0;
                    drawLeaf(fw, half, true);
                    drawLeaf(w - fw, half, false);
                }
                else if (s.Kind == DoorKind.Sliding1)
                {
                    // Single sliding door for glass partition / bedroom / WC (slides right along +Y face)
                    double railEnd = w + clearW - 30.0;
                    lineT(fw, 4.0, railEnd, 4.0);
                    lineT(fw, 22.0, railEnd, 22.0);
                    rectT(fw - 10.0, 5.0, w - fw + 30.0, 5.0 + lt);
                    if (s.ShowGlassSlot)
                        lineT(fw + 20.0, 5.0 + lt * 0.5, w - fw, 5.0 + lt * 0.5);
                    if (s.ShowHandle)
                        rectT(fw + 45.0, 5.0 + lt, fw + 155.0, 15.0 + lt);
                    // Slide direction arrow
                    double ay = 5.0 + lt + 65.0;
                    double ax0 = fw + clearW * 0.22, ax1 = fw + clearW * 0.80;
                    lineT(ax0, ay, ax1, ay);
                    lineT(ax1, ay, ax1 - 75.0, ay + 30.0);
                    lineT(ax1, ay, ax1 - 75.0, ay - 30.0);
                }
                else // Sliding (2 leaves)
                {
                    double panelW = clearW * 0.52;
                    double yMid = -wt / 2.0;
                    rectT(fw, yMid + 2, fw + panelW, yMid + 2 + lt);
                    rectT(w - fw - panelW, yMid - 2 - lt, w - fw, yMid - 2);
                    lineT(fw, yMid, w - fw, yMid);
                }
            }

            if (s.ShowDoorTag && !string.IsNullOrWhiteSpace(s.DoorTag))
            {
                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : db.Textstyle;
                var txt = new DBText
                {
                    Layer = "0", Color = ByBlock, TextStyleId = tsId, Height = 135.0,
                    TextString = s.DoorTag.Trim(),
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                    Position = new Point3d(tx(w / 2.0), ty(-wt - 190.0), 0),
                    AlignmentPoint = new Point3d(tx(w / 2.0), ty(-wt - 190.0), 0)
                };
                btr.AppendEntity(txt);
                tr.AddNewlyCreatedDBObject(txt, true);
            }

            WriteXData(tr, db, btr, s.Serialize());
        }

        private static ObjectId CreateDoorBlockDef(Transaction tr, Database db, DoorSpec s)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            string prefix = s.Kind == DoorKind.Window2 || s.Kind == DoorKind.Window4 ? "VT_CS"
                : (s.Kind == DoorKind.GlassPartition ? "VT_VK" : "VT_CUA");
            string blkName = NextBlockName(bt, prefix);
            var btr = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
            bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            PopulateDoorBlockDef(tr, db, btr, s);
            return btr.ObjectId;
        }

        // Auto-trim BOTH AEC_WALL (AutoCAD Architecture) AND Line walls across opening [0, w]
        private static int AutoTrimWalls(Transaction tr, BlockTableRecord ms, Point3d p1, double ang, double w, double wallT, double sign)
        {
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            Func<Point3d, Point2d> toLocal = p =>
            {
                double dx = p.X - p1.X, dy = p.Y - p1.Y;
                return new Point2d(dx * ca + dy * sa, -dx * sa + dy * ca);
            };
            Func<double, double, double, Point3d> toWorld = (lx, ly, z) =>
                new Point3d(p1.X + lx * ca - ly * sa, p1.Y + lx * sa + ly * ca, z);

            double yEdge0 = 0.0;
            double yEdge1 = sign * wallT;
            double yCenter = yEdge1 * 0.5;

            var linesToErase = new List<Line>();
            var linesToAdd = new List<Line>();
            var aecWallsToSplit = new List<(Entity Wall, double Wy, double XMin, double XMax, bool Forward, double Z)>();

            foreach (ObjectId eid in ms)
            {
                var ent = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                if (ent == null) continue;

                // 1. AutoCAD Architecture AEC_WALL
                if (ent.GetRXClass().DxfName == "AEC_WALL")
                {
                    try
                    {
                        var wt = ent.GetType();
                        var pStart = wt.GetProperty("StartPoint");
                        var pEnd = wt.GetProperty("EndPoint");
                        var pWidth = wt.GetProperty("Width");
                        if (pStart == null || pEnd == null) continue;

                        var ws = (Point3d)pStart.GetValue(ent);
                        var we = (Point3d)pEnd.GetValue(ent);
                        double wWidth = pWidth != null ? Convert.ToDouble(pWidth.GetValue(ent)) : wallT;

                        var a = toLocal(ws);
                        var b = toLocal(we);
                        if (Math.Abs(a.Y - b.Y) > 6.0) continue;

                        double wy = (a.Y + b.Y) * 0.5;
                        if (Math.Abs(wy - yCenter) > (wallT + wWidth) * 0.65 + 25.0) continue;

                        double xMin = Math.Min(a.X, b.X), xMax = Math.Max(a.X, b.X);
                        if (xMax <= 5.0 || xMin >= w - 5.0) continue;

                        aecWallsToSplit.Add((ent, wy, xMin, xMax, b.X >= a.X, ws.Z));
                    }
                    catch { }
                    continue;
                }

                // 2. Standard Line walls
                if (ent is Line ln)
                {
                    var a = toLocal(ln.StartPoint);
                    var b = toLocal(ln.EndPoint);
                    if (Math.Abs(a.Y - b.Y) > 3.0) continue;

                    double y = (a.Y + b.Y) * 0.5;
                    bool nearEdge = Math.Abs(y - yEdge0) < 8.0 || Math.Abs(y - yEdge1) < 8.0;
                    if (!nearEdge) continue;

                    double xMin = Math.Min(a.X, b.X), xMax = Math.Max(a.X, b.X);
                    if (xMax <= 2.0 || xMin >= w - 2.0) continue;

                    linesToErase.Add(ln);
                    if (xMin < -2.0)
                    {
                        linesToAdd.Add(new Line(toWorld(xMin, y, ln.StartPoint.Z), toWorld(0.0, y, ln.StartPoint.Z))
                        {
                            Layer = ln.Layer, Color = ln.Color, LineWeight = ln.LineWeight, Linetype = ln.Linetype
                        });
                    }
                    if (xMax > w + 2.0)
                    {
                        linesToAdd.Add(new Line(toWorld(w, y, ln.StartPoint.Z), toWorld(xMax, y, ln.StartPoint.Z))
                        {
                            Layer = ln.Layer, Color = ln.Color, LineWeight = ln.LineWeight, Linetype = ln.Linetype
                        });
                    }
                }
            }

            int trimmedCount = 0;

            // Apply AEC_WALL splits (preserving style, hatch, layer, and justification direction)
            foreach (var item in aecWallsToSplit)
            {
                try
                {
                    var ent = item.Wall;
                    var setMethod = ent.GetType().GetMethod("Set", new[] { typeof(Point3d), typeof(Point3d), typeof(Vector3d) });
                    if (setMethod == null) continue;

                    bool hasLeft = item.XMin < -5.0;
                    bool hasRight = item.XMax > w + 5.0;

                    Point3d lStart = item.Forward ? toWorld(item.XMin, item.Wy, item.Z) : toWorld(0.0, item.Wy, item.Z);
                    Point3d lEnd = item.Forward ? toWorld(0.0, item.Wy, item.Z) : toWorld(item.XMin, item.Wy, item.Z);
                    Point3d rStart = item.Forward ? toWorld(w, item.Wy, item.Z) : toWorld(item.XMax, item.Wy, item.Z);
                    Point3d rEnd = item.Forward ? toWorld(item.XMax, item.Wy, item.Z) : toWorld(w, item.Wy, item.Z);

                    if (hasLeft && hasRight)
                    {
                        var clone = (Entity)ent.Clone();
                        setMethod.Invoke(clone, new object[] { rStart, rEnd, Vector3d.ZAxis });
                        ms.AppendEntity(clone);
                        tr.AddNewlyCreatedDBObject(clone, true);
                        clone.RecordGraphicsModified(true);

                        ent.UpgradeOpen();
                        setMethod.Invoke(ent, new object[] { lStart, lEnd, Vector3d.ZAxis });
                        ent.RecordGraphicsModified(true);
                    }
                    else if (hasLeft)
                    {
                        ent.UpgradeOpen();
                        setMethod.Invoke(ent, new object[] { lStart, lEnd, Vector3d.ZAxis });
                        ent.RecordGraphicsModified(true);
                    }
                    else if (hasRight)
                    {
                        ent.UpgradeOpen();
                        setMethod.Invoke(ent, new object[] { rStart, rEnd, Vector3d.ZAxis });
                        ent.RecordGraphicsModified(true);
                    }
                    else
                    {
                        ent.UpgradeOpen();
                        ent.Erase();
                    }
                    trimmedCount++;
                }
                catch { }
            }

            foreach (var ln in linesToErase) { ln.UpgradeOpen(); ln.Erase(); trimmedCount++; }
            foreach (var seg in linesToAdd) { ms.AppendEntity(seg); tr.AddNewlyCreatedDBObject(seg, true); }

            return trimmedCount;
        }

        public static ObjectId LastPlacedRefId { get; private set; } = ObjectId.Null;

        private static string IncrementTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return "D1";
            int i = tag.Length - 1;
            while (i >= 0 && char.IsDigit(tag[i])) i--;
            string prefix = tag.Substring(0, i + 1);
            string numStr = tag.Substring(i + 1);
            if (int.TryParse(numStr, out int n)) return prefix + (n + 1);
            return tag + "2";
        }

        public static string ToggleAllDoorTags(bool showTags)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            int count = 0;
            var processedDefs = new HashSet<ObjectId>();
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                foreach (ObjectId eid in ms)
                {
                    var br = tr.GetObject(eid, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    string payload = ReadXData(br);
                    var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                    if (string.IsNullOrEmpty(payload)) payload = ReadXData(btr);
                    if (string.IsNullOrEmpty(payload) || !payload.StartsWith("DOOR|")) continue;

                    var ds = DoorSpec.Deserialize(payload);
                    if (ds == null) continue;
                    ds.ShowDoorTag = showTags;
                    string newPayload = ds.Serialize();

                    if (!processedDefs.Contains(btr.ObjectId))
                    {
                        btr.UpgradeOpen();
                        PopulateDoorBlockDef(tr, doc.Database, btr, ds);
                        processedDefs.Add(btr.ObjectId);
                    }
                    br.UpgradeOpen();
                    WriteXData(tr, doc.Database, br, newPayload);
                    count++;
                }
                tr.Commit();
            }
            doc.Editor.Regen();
            return count == 0
                ? "Chua co cua VTARCH nao trong ban ve."
                : $"Da {(showTags ? "HIEN" : "AN")} ma cua cho {count} cua tren ban ve!";
        }

        private static string FindDoorTemplatePath(string tplName)
        {
            string dllDir = Path.GetDirectoryName(typeof(CadBlockEngine).Assembly.Location) ?? "";
            string blocksDir = Path.GetDirectoryName(LibraryStore.StorePath) ?? "";
            string[] candidates = new[]
            {
                Path.Combine(dllDir, "Templates", "Doors", tplName + ".dwg"),
                Path.Combine(blocksDir, "Templates", "Doors", tplName + ".dwg"),
                Path.Combine(blocksDir, "VTARCH_BlockStudio", "Templates", "Doors", tplName + ".dwg"),
                Path.Combine(dllDir, "..", "Templates", "Doors", tplName + ".dwg"),
            };
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            return null;
        }

        private static void SetDynProp(BlockReference br, string propName, object val)
        {
            if (br == null || !br.IsDynamicBlock) return;
            foreach (DynamicBlockReferenceProperty p in br.DynamicBlockReferencePropertyCollection)
            {
                if (p.ReadOnly) continue;
                if (string.Equals(p.PropertyName, propName, StringComparison.OrdinalIgnoreCase))
                {
                    try { p.Value = val; } catch { }
                    return;
                }
            }
        }

        public static string PlaceNativeDynamicDoor3Points(DoorSpec spec, bool continuous = false)
        {
            // Native AutoCAD Dynamic Block templates (1-leaf & 2-leaf) — 100% plugin-free on other machines!
            if (spec.Kind != DoorKind.Single && spec.Kind != DoorKind.Double)
                return PlaceDoor3Points(spec, continuous, false);

            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            string tplName = spec.Kind == DoorKind.Double ? "Cua di 2 canh" : "Cua di 1 canh";
            int placedCount = 0;
            string lastMsg = "Da huy.";

            while (true)
            {
                string prompt1 = continuous && placedCount > 0
                    ? $"\n[Dynamic Door #{placedCount + 1} - ESC de dung] Diem 1 - Mep tuong phia ban le: "
                    : "\nDiem 1 - Mep tuong phia ban le: ";
                var r1 = ed.GetPoint(prompt1);
                if (r1.Status != PromptStatus.OK) break;
                var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Mep tuong phia khoa (cung mat tuong): ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r2.Status != PromptStatus.OK) break;
                var r3 = ed.GetPoint(new PromptPointOptions("\nDiem 3 - Mep tuong doi dien tai Diem 2 (do day tuong + huong mo): ") { BasePoint = r2.Value, UseBasePoint = true });
                if (r3.Status != PromptStatus.OK) break;

                Point3d p1 = r1.Value, p2 = r2.Value, p3 = r3.Value;
                double w = p1.DistanceTo(p2);
                if (w < 300) { lastMsg = "Khoang cach qua nho."; if (!continuous) break; continue; }
                double ang = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);
                double cross = (p2.X - p1.X) * (p3.Y - p2.Y) - (p2.Y - p1.Y) * (p3.X - p2.X);
                double sign = cross < 0 ? -1.0 : 1.0;
                double wallT = Math.Abs(cross) / w;
                if (wallT < 40) wallT = spec.WallThickness;

                double nx = sign * (-Math.Sin(ang));
                double ny = sign * Math.Cos(ang);
                var pIns = new Point3d(p1.X + nx * wallT, p1.Y + ny * wallT, 0);

                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var db = doc.Database;
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                    ObjectId blkId = ObjectId.Null;

                    if (bt.Has(tplName))
                    {
                        blkId = bt[tplName];
                    }
                    else
                    {
                        string tplPath = FindDoorTemplatePath(tplName);
                        if (string.IsNullOrEmpty(tplPath))
                            return PlaceDoor3Points(spec, continuous, false);
                        using (var sideDb = new Database(false, true))
                        {
                            sideDb.ReadDwgFile(tplPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                            blkId = db.Insert(tplName, sideDb, true);
                        }
                        NormalizeBlockDef(tr, db, blkId, stripOverlays: false);
                    }

                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    if (spec.CutMode != WallCutMode.None)
                        AutoTrimWalls(tr, ms, p1, ang, w, wallT, sign);

                    var br = new BlockReference(pIns, blkId)
                    {
                        Layer = SafeLayer(tr, db, spec.TargetLayer),
                        Rotation = ang,
                        Color = ByLayer
                    };
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);

                    // Apply exact native Dynamic Block parameters (Stretch Width + Wall Thickness + Opening Angle)
                    double clearW = Math.Max(400.0, Math.Round(w - 100.0, 1));
                    string angStr = Math.Round(spec.SwingAngleDeg) + "°";
                    if (spec.Kind == DoorKind.Single)
                    {
                        SetDynProp(br, "Distance", clearW);
                        SetDynProp(br, "Distance1", Math.Round(wallT, 1));
                        SetDynProp(br, "Lookup", angStr);
                    }
                    else
                    {
                        SetDynProp(br, "Distance2", clearW);
                        SetDynProp(br, "Distance4", Math.Round(wallT, 1));
                        SetDynProp(br, "Lookup", angStr);
                    }

                    // Mirror cleanly if opening side or flip requested (native Dynamic Grips stay 100% intact!)
                    bool flipIO = (sign < 0) ^ spec.FlipInOut;
                    if (flipIO)
                    {
                        var axis = new Line3d(pIns, new Vector3d(Math.Cos(ang), Math.Sin(ang), 0));
                        br.TransformBy(Matrix3d.Mirroring(axis));
                    }
                    if (spec.FlipLeftRight)
                    {
                        var mid = new Point3d(pIns.X + Math.Cos(ang) * (w * 0.5), pIns.Y + Math.Sin(ang) * (w * 0.5), 0);
                        var axis = new Line3d(mid, new Vector3d(-Math.Sin(ang), Math.Cos(ang), 0));
                        br.TransformBy(Matrix3d.Mirroring(axis));
                    }

                    LastPlacedRefId = br.ObjectId;
                    tr.Commit();
                }

                ed.Regen();
                placedCount++;
                lastMsg = $"Da dat Dynamic Block goc [{tplName}] {Math.Round(w)}x{Math.Round(wallT)} mm (gui may khac dung binh thuong)!";
                if (!continuous) break;
            }
            return continuous && placedCount > 1 ? $"Da dat lien tuc {placedCount} cua Dynamic goc!" : lastMsg;
        }

        public static string PlaceDoor3Points(DoorSpec spec, bool continuous = false, bool autoIncrementTag = false)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            int placedCount = 0;
            string currentTag = spec.DoorTag;
            string lastSummary = "Da huy.";

            while (true)
            {
                string prompt1 = continuous && placedCount > 0
                    ? $"\n[Cua #{placedCount + 1} - ESC de dung] Diem 1 - Mep tuong phia ban le: "
                    : "\nDiem 1 - Mep tuong phia ban le: ";
                var r1 = ed.GetPoint(prompt1);
                if (r1.Status != PromptStatus.OK) break;
                var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Mep tuong phia khoa (cung mat tuong): ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r2.Status != PromptStatus.OK) break;
                var r3 = ed.GetPoint(new PromptPointOptions("\nDiem 3 - Mep tuong doi dien tai Diem 2 (do day tuong + huong mo): ") { BasePoint = r2.Value, UseBasePoint = true });
                if (r3.Status != PromptStatus.OK) break;

                Point3d p1 = r1.Value, p2 = r2.Value, p3 = r3.Value;
                double w = p1.DistanceTo(p2);
                if (w < 200) { lastSummary = "Khoang cach qua nho."; if (!continuous) break; continue; }
                double ang = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X);
                double cross = (p2.X - p1.X) * (p3.Y - p2.Y) - (p2.Y - p1.Y) * (p3.X - p2.X);
                double sign = cross < 0 ? -1.0 : 1.0;
                double wallT = Math.Abs(cross) / w;
                if (wallT < 20) wallT = spec.WallThickness;

                double nx = sign * (-Math.Sin(ang));
                double ny = sign * Math.Cos(ang);
                var pIns = new Point3d(p1.X + nx * wallT, p1.Y + ny * wallT, 0);

                var localSpec = new DoorSpec
                {
                    Kind = spec.Kind,
                    Width = Math.Round(w, 1),
                    Height = spec.Height,
                    WallThickness = Math.Round(wallT, 1),
                    FrameWidth = spec.FrameWidth,
                    LeafThickness = spec.LeafThickness,
                    SwingAngleDeg = spec.SwingAngleDeg,
                    Pivot = DoorPivot.LeftJamb,
                    FlipLeftRight = spec.FlipLeftRight,
                    FlipInOut = (sign < 0) ^ spec.FlipInOut,
                    CutMode = spec.CutMode,
                    ShowHandle = spec.ShowHandle,
                    ShowCasing = spec.ShowCasing,
                    ShowThreshold = spec.ShowThreshold,
                    ShowGlassSlot = spec.ShowGlassSlot,
                    ShowDoorTag = spec.ShowDoorTag,
                    DoorTag = currentTag,
                    TargetLayer = spec.TargetLayer
                };

                int trimmed = 0;
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    ObjectId btrId = CreateDoorBlockDef(tr, doc.Database, localSpec);
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    if (spec.CutMode == WallCutMode.SplitWall)
                        trimmed = AutoTrimWalls(tr, ms, p1, ang, w, wallT, sign);

                    var br = new BlockReference(pIns, btrId)
                    {
                        Layer = SafeLayer(tr, doc.Database, localSpec.TargetLayer),
                        Rotation = ang,
                        Color = ByLayer
                    };
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);
                    LastPlacedRefId = br.ObjectId;
                    WriteXData(tr, doc.Database, br, localSpec.Serialize());
                    tr.Commit();
                }
                placedCount++;
                if (autoIncrementTag) currentTag = IncrementTag(currentTag);
                string modeNote = spec.CutMode == WallCutMode.Wipeout
                    ? " (Wipeout tu khoet/tu lien)."
                    : (trimmed > 0 ? $" (da cat tach {trimmed} doan tuong)." : " (0 layer rac).");
                lastSummary = $"Da dat {localSpec.KindDisplayName} {Math.Round(w)}x{Math.Round(wallT)} mm" + modeNote;

                if (!continuous) break;
            }

            if (continuous && placedCount > 1)
                return $"Da dat lien tuc {placedCount} cua thanh cong!";
            return lastSummary;
        }

        // Đặt cửa trực tiếp từ GÓC TƯỜNG chưa đánh dấu lỗ cửa: tự lùi 100/150/200mm chừa đố tường & lấy đúng bề rộng cửa!
        public static string PlaceDoorFromCorner(DoorSpec spec, double cornerOffsetMm, bool continuous = false, bool autoIncrementTag = false)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            double offset = Math.Max(0.0, cornerOffsetMm);
            double w = Math.Max(300.0, spec.Width);
            int placedCount = 0;
            string currentTag = spec.DoorTag;
            string lastSummary = "Da huy.";

            while (true)
            {
                string prompt1 = continuous && placedCount > 0
                    ? $"\n[Cua tu goc #{placedCount + 1} - Lui {Math.Round(offset)}mm, Rong {Math.Round(w)}mm - ESC dung] Diem 1 - Click GOC TUONG: "
                    : $"\n[Lui {Math.Round(offset)}mm, Rong {Math.Round(w)}mm] Diem 1 - Click GOC TUONG: ";
                var r1 = ed.GetPoint(prompt1);
                if (r1.Status != PromptStatus.OK) break;
                var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Click huong doc theo mat tuong dat cua: ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r2.Status != PromptStatus.OK) break;
                var r3 = ed.GetPoint(new PromptPointOptions("\nDiem 3 - Click mep tuong doi dien (do day tuong + huong mo): ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r3.Status != PromptStatus.OK) break;

                Point3d pCorner = r1.Value, pDir = r2.Value, pSide = r3.Value;
                if (pCorner.DistanceTo(pDir) < 10.0) { lastSummary = "Huong tuong qua ngan."; if (!continuous) break; continue; }

                double ang = Math.Atan2(pDir.Y - pCorner.Y, pDir.X - pCorner.X);
                double ux = Math.Cos(ang), uy = Math.Sin(ang);
                double cross = ux * (pSide.Y - pCorner.Y) - uy * (pSide.X - pCorner.X);
                double sign = cross < 0 ? -1.0 : 1.0;
                double wallT = Math.Abs(cross);
                if (wallT < 25.0 || wallT > 600.0) wallT = spec.WallThickness;

                // Shift start point along wall by cornerOffsetMm (chừa đố tường 100/150/200mm)
                Point3d p1 = new Point3d(pCorner.X + ux * offset, pCorner.Y + uy * offset, 0);
                double nx = sign * (-uy);
                double ny = sign * ux;
                Point3d pIns = new Point3d(p1.X + nx * wallT, p1.Y + ny * wallT, 0);

                var localSpec = new DoorSpec
                {
                    Kind = spec.Kind,
                    Width = Math.Round(w, 1),
                    Height = spec.Height,
                    WallThickness = Math.Round(wallT, 1),
                    FrameWidth = spec.FrameWidth,
                    LeafThickness = spec.LeafThickness,
                    SwingAngleDeg = spec.SwingAngleDeg,
                    Pivot = DoorPivot.LeftJamb,
                    FlipLeftRight = spec.FlipLeftRight,
                    FlipInOut = (sign < 0) ^ spec.FlipInOut,
                    CutMode = spec.CutMode,
                    ShowHandle = spec.ShowHandle,
                    ShowCasing = spec.ShowCasing,
                    ShowThreshold = spec.ShowThreshold,
                    ShowGlassSlot = spec.ShowGlassSlot,
                    ShowDoorTag = spec.ShowDoorTag,
                    DoorTag = currentTag,
                    TargetLayer = spec.TargetLayer
                };

                int trimmed = 0;
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    ObjectId btrId = CreateDoorBlockDef(tr, doc.Database, localSpec);
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    if (spec.CutMode == WallCutMode.SplitWall)
                        trimmed = AutoTrimWalls(tr, ms, p1, ang, w, wallT, sign);

                    var br = new BlockReference(pIns, btrId)
                    {
                        Layer = SafeLayer(tr, doc.Database, localSpec.TargetLayer),
                        Rotation = ang,
                        Color = ByLayer
                    };
                    ms.AppendEntity(br);
                    tr.AddNewlyCreatedDBObject(br, true);
                    LastPlacedRefId = br.ObjectId;
                    WriteXData(tr, doc.Database, br, localSpec.Serialize());
                    tr.Commit();
                }
                placedCount++;
                if (autoIncrementTag) currentTag = IncrementTag(currentTag);
                string modeNote = spec.CutMode == WallCutMode.Wipeout
                    ? " (Copy/Move tu trong tuong)."
                    : (trimmed > 0 ? $" (da cat {trimmed} doan tuong)." : ".");
                lastSummary = $"Da dat {localSpec.KindDisplayName} {Math.Round(w)}x{Math.Round(wallT)} mm (chua do {Math.Round(offset)}mm)" + modeNote;

                if (!continuous) break;
            }

            if (continuous && placedCount > 1)
                return $"Da dat lien tuc {placedCount} cua tu goc tuong (chua {Math.Round(offset)}mm)!";
            return lastSummary;
        }

        public static string PlaceDoor1Point(DoorSpec spec)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nChon diem dat cua: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var ra = ed.GetAngle(new PromptAngleOptions("\nGoc xoay <0>: ") { BasePoint = r1.Value, UseBasePoint = true, AllowNone = true });
            double ang = ra.Status == PromptStatus.OK ? ra.Value : 0.0;

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ObjectId btrId = CreateDoorBlockDef(tr, doc.Database, spec);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, btrId)
                {
                    Layer = SafeLayer(tr, doc.Database, spec.TargetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                LastPlacedRefId = br.ObjectId;
                WriteXData(tr, doc.Database, br, spec.Serialize());
                if (spec.CutMode == WallCutMode.Wipeout)
                {
                    var msOrder = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                    msOrder.MoveToTop(new ObjectIdCollection { br.ObjectId });
                }
                tr.Commit();
            }
            ed.Regen();
            return $"Da dat {spec.KindDisplayName} {Math.Round(spec.Width)} mm.";
        }

        // =====================================================================
        // KITCHEN BLOCK BUILDER + CLICK 2/3 POINTS
        // =====================================================================
        private static void PopulateKitchenBlockDef(Transaction tr, Database db, BlockTableRecord btr, KitchenSpec s)
        {
            ClearBlockEntities(tr, btr);

            double l1 = Math.Max(900, s.Length1);
            double l2 = Math.Max(900, s.Length2);
            double dep = Math.Max(400, s.Depth);

            Action<double, double, double, bool> drawSinkAt = (cx, cy, maxSpan, vert) =>
            {
                double sw = Math.Min(720, maxSpan * 0.65);
                double sh = Math.Min(440, dep * 0.72);
                if (!vert)
                {
                    AddRect(tr, btr, cx - sw / 2, cy - sh / 2, cx + sw / 2, cy + sh / 2);
                    AddRect(tr, btr, cx - sw / 2 + 40, cy - sh / 2 + 40, cx + sw / 2 - 40, cy + sh / 2 - 40);
                    AddCircle(tr, btr, cx, cy, 35);
                    AddCircle(tr, btr, cx, cy - sh / 2 - 30, 22);
                }
                else
                {
                    AddRect(tr, btr, cx - sh / 2, cy - sw / 2, cx + sh / 2, cy + sw / 2);
                    AddRect(tr, btr, cx - sh / 2 + 40, cy - sw / 2 + 40, cx + sh / 2 - 40, cy + sw / 2 - 40);
                    AddCircle(tr, btr, cx, cy, 35);
                    AddCircle(tr, btr, cx - sh / 2 - 30, cy, 22);
                }
            };

            Action<double, double, double, bool> drawCooktopAt = (cx, cy, maxSpan, vert) =>
            {
                double cw = Math.Min(s.Burners >= 3 ? 760 : 680, maxSpan * 0.65);
                double ch = Math.Min(420, dep * 0.70);
                if (!vert)
                {
                    AddRect(tr, btr, cx - cw / 2, cy - ch / 2, cx + cw / 2, cy + ch / 2);
                    if (s.Burners >= 3)
                    {
                        AddCircle(tr, btr, cx - cw * 0.28, cy, 95); AddCircle(tr, btr, cx - cw * 0.28, cy, 45);
                        AddCircle(tr, btr, cx, cy, 75); AddCircle(tr, btr, cx, cy, 35);
                        AddCircle(tr, btr, cx + cw * 0.28, cy, 105); AddCircle(tr, btr, cx + cw * 0.28, cy, 50);
                    }
                    else
                    {
                        AddCircle(tr, btr, cx - cw * 0.24, cy, 105); AddCircle(tr, btr, cx - cw * 0.24, cy, 50);
                        AddCircle(tr, btr, cx + cw * 0.24, cy, 105); AddCircle(tr, btr, cx + cw * 0.24, cy, 50);
                    }
                }
                else
                {
                    AddRect(tr, btr, cx - ch / 2, cy - cw / 2, cx + ch / 2, cy + cw / 2);
                    AddCircle(tr, btr, cx, cy - cw * 0.24, 105); AddCircle(tr, btr, cx, cy - cw * 0.24, 50);
                    AddCircle(tr, btr, cx, cy + cw * 0.24, 105); AddCircle(tr, btr, cx, cy + cw * 0.24, 50);
                }
            };

            if (s.Kind == KitchenKind.Straight)
            {
                double startX = s.HasFridge ? 680.0 : 0.0;
                if (s.HasFridge)
                {
                    AddRect(tr, btr, 0, 0, 650, dep);
                    AddLine(tr, btr, 0, 0, 650, dep);
                    AddLine(tr, btr, 650, 0, 0, dep);
                }
                double effL = Math.Max(800, l1 - startX);
                AddRect(tr, btr, startX, 0, startX + effL, dep);
                AddLine(tr, btr, startX, dep - 30, startX + effL, dep - 30);

                if (s.HasSink) drawSinkAt(startX + effL * s.SinkRatio, dep / 2.0, effL * 0.45, false);
                if (s.HasCooktop) drawCooktopAt(startX + effL * s.CooktopRatio, dep / 2.0, effL * 0.45, false);
            }
            else
            {
                double sx = s.FlipL ? -1.0 : 1.0;
                var pl = new Polyline(6);
                pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(sx * l1, 0), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(sx * l1, dep), 0, 0, 0);
                pl.AddVertexAt(3, new Point2d(sx * dep, dep), 0, 0, 0);
                pl.AddVertexAt(4, new Point2d(sx * dep, l2), 0, 0, 0);
                pl.AddVertexAt(5, new Point2d(0, l2), 0, 0, 0);
                pl.Closed = true; pl.Layer = "0"; pl.Color = ByBlock;
                btr.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);

                double span1 = Math.Max(400, l1 - dep);
                double span2 = Math.Max(400, l2 - dep);
                if (s.HasSink) drawSinkAt(sx * (dep + span1 * s.SinkRatio), dep / 2.0, span1, false);
                if (s.HasCooktop) drawCooktopAt(sx * (dep / 2.0), dep + span2 * s.CooktopRatio, span2, true);
                if (s.HasFridge)
                {
                    double fy = l2 + 30;
                    AddRect(tr, btr, Math.Min(0, sx * dep), fy, Math.Max(0, sx * dep), fy + 650);
                    AddLine(tr, btr, 0, fy, sx * dep, fy + 650);
                    AddLine(tr, btr, sx * dep, fy, 0, fy + 650);
                }
            }

            WriteXData(tr, db, btr, s.Serialize());
        }

        private static ObjectId CreateKitchenBlockDef(Transaction tr, Database db, KitchenSpec s)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            string blkName = NextBlockName(bt, s.Kind == KitchenKind.LShape ? "VT_BEP_L" : "VT_BEP");
            var btr = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
            bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            PopulateKitchenBlockDef(tr, db, btr, s);
            return btr.ObjectId;
        }

        public static string PlaceKitchenByPoints(KitchenSpec spec)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var localSpec = new KitchenSpec
            {
                Kind = spec.Kind,
                Length1 = spec.Length1,
                Length2 = spec.Length2,
                Depth = spec.Depth,
                FlipL = spec.FlipL,
                HasSink = spec.HasSink,
                HasCooktop = spec.HasCooktop,
                HasFridge = spec.HasFridge,
                Burners = spec.Burners,
                SinkRatio = spec.SinkRatio,
                CooktopRatio = spec.CooktopRatio,
                TargetLayer = spec.TargetLayer
            };

            Point3d pIns;
            double ang;

            if (spec.Kind == KitchenKind.Straight)
            {
                var r1 = ed.GetPoint("\nDiem 1 - Goc bat dau tu bep (sat tuong): ");
                if (r1.Status != PromptStatus.OK) return "Da huy.";
                var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Dau cuoi tu bep: ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r2.Status != PromptStatus.OK) return "Da huy.";
                double d = r1.Value.DistanceTo(r2.Value);
                if (d < 800) return "Chieu dai bep qua nho.";
                pIns = r1.Value;
                ang = Math.Atan2(r2.Value.Y - r1.Value.Y, r2.Value.X - r1.Value.X);
                localSpec.Length1 = Math.Round(d, 1);
            }
            else
            {
                var r1 = ed.GetPoint("\nDiem 1 - Goc vuong chu L (sat goc tuong): ");
                if (r1.Status != PromptStatus.OK) return "Da huy.";
                var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Dau mut nhanh 1 (nhanh chau rua): ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r2.Status != PromptStatus.OK) return "Da huy.";
                var r3 = ed.GetPoint(new PromptPointOptions("\nDiem 3 - Dau mut nhanh 2 (nhanh bep nau): ") { BasePoint = r1.Value, UseBasePoint = true });
                if (r3.Status != PromptStatus.OK) return "Da huy.";

                double d1 = r1.Value.DistanceTo(r2.Value);
                double d2 = r1.Value.DistanceTo(r3.Value);
                if (d1 < 800 || d2 < 800) return "Chieu dai nhanh bep qua nho.";

                double a1 = Math.Atan2(r2.Value.Y - r1.Value.Y, r2.Value.X - r1.Value.X);
                double cross = (r2.Value.X - r1.Value.X) * (r3.Value.Y - r1.Value.Y) - (r2.Value.Y - r1.Value.Y) * (r3.Value.X - r1.Value.X);

                pIns = r1.Value;
                localSpec.Length1 = Math.Round(d1, 1);
                localSpec.Length2 = Math.Round(d2, 1);
                if (cross >= 0)
                {
                    ang = a1;
                    localSpec.FlipL = false;
                }
                else
                {
                    ang = a1 + Math.PI;
                    localSpec.FlipL = true;
                }
            }

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ObjectId btrId = CreateKitchenBlockDef(tr, doc.Database, localSpec);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var br = new BlockReference(pIns, btrId)
                {
                    Layer = SafeLayer(tr, doc.Database, localSpec.TargetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                LastPlacedRefId = br.ObjectId;
                WriteXData(tr, doc.Database, br, localSpec.Serialize());
                tr.Commit();
            }
            ed.Regen();
            return localSpec.Kind == KitchenKind.LShape
                ? $"Da ve bep chu L {Math.Round(localSpec.Length1)}x{Math.Round(localSpec.Length2)} mm (0 layer rac)."
                : $"Da ve bep thang {Math.Round(localSpec.Length1)}x{Math.Round(localSpec.Depth)} mm (0 layer rac).";
        }

        public static string PlaceKitchen1Point(KitchenSpec spec)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nChon diem dat goc tu bep: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var ra = ed.GetAngle(new PromptAngleOptions("\nGoc xoay <0>: ") { BasePoint = r1.Value, UseBasePoint = true, AllowNone = true });
            double ang = ra.Status == PromptStatus.OK ? ra.Value : 0.0;

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ObjectId btrId = CreateKitchenBlockDef(tr, doc.Database, spec);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, btrId)
                {
                    Layer = SafeLayer(tr, doc.Database, spec.TargetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                WriteXData(tr, doc.Database, br, spec.Serialize());
                tr.Commit();
            }
            ed.Regen();
            return "Da dat Block tu bep sach (0 layer rac).";
        }

        // =====================================================================
        // PARAMETRIC FURNITURE BUILDER (BED / WARDROBE / DINING TABLE)
        // =====================================================================
        private static void PopulateFurnitureBlockDef(Transaction tr, Database db, BlockTableRecord btr, FurnitureSpec s)
        {
            ClearBlockEntities(tr, btr);
            double w = Math.Max(600, s.Width);
            double d = Math.Max(400, s.Depth);

            if (s.Kind == FurnitureKind.Bed)
            {
                // Bed frame (0..w, 0..d) with headboard at y=0
                AddRect(tr, btr, 0, 0, w, d);
                AddRect(tr, btr, 0, 0, w, 90); // headboard
                AddRect(tr, btr, 40, 110, w - 40, d - 40); // mattress
                // Pillows
                double pw = (w - 220) / 2.0;
                if (w >= 1350)
                {
                    AddRect(tr, btr, 80, 160, 80 + pw, 520);
                    AddRect(tr, btr, w - 80 - pw, 160, w - 80, 520);
                }
                else
                {
                    AddRect(tr, btr, 100, 160, w - 100, 520);
                }
                // Folded blanket line
                double by = d * 0.42;
                AddLine(tr, btr, 40, by, w - 40, by);
                AddLine(tr, btr, 40, by + 180, w - 40, by + 180);

                // Nightstands (0, 1 = right, 2 = both sides)
                double nw = 450, nd = 420;
                if (s.Nightstands >= 1)
                {
                    AddRect(tr, btr, w + 40, 0, w + 40 + nw, nd);
                    AddRect(tr, btr, w + 75, 35, w + 40 + nw - 35, nd - 35);
                }
                if (s.Nightstands >= 2)
                {
                    AddRect(tr, btr, -40 - nw, 0, -40, nd);
                    AddRect(tr, btr, -40 - nw + 35, 35, -75, nd - 35);
                }
            }
            else if (s.Kind == FurnitureKind.Wardrobe)
            {
                AddRect(tr, btr, 0, 0, w, d);
                AddLine(tr, btr, 0, d - 25, w, d - 25); // door panel line
                AddLine(tr, btr, 30, d * 0.48, w - 30, d * 0.48); // hanging rod
                int bays = Math.Max(2, (int)Math.Round(w / 550.0));
                double bw = w / bays;
                for (int i = 1; i < bays; i++)
                    AddLine(tr, btr, i * bw, 0, i * bw, d - 25);

                // Hanger ticks
                int hangers = Math.Max(4, (int)(w / 180.0));
                for (int i = 1; i < hangers; i++)
                {
                    double hx = w * i / hangers;
                    AddLine(tr, btr, hx - 15, d * 0.25, hx + 15, d * 0.72);
                }

                if (s.SlidingDoor)
                {
                    double pw = w * 0.52;
                    AddRect(tr, btr, 0, d - 35, pw, d - 15);
                    AddRect(tr, btr, w - pw, d - 15, w, d + 5);
                }
                else
                {
                    for (int i = 0; i < bays; i++)
                        AddLine(tr, btr, i * bw + 30, d + 12, (i + 1) * bw - 30, d + 12);
                }
            }
            else if (s.Kind == FurnitureKind.DiningTable)
            {
                AddRect(tr, btr, 0, 0, w, d);
                AddRect(tr, btr, 35, 35, w - 35, d - 35);
                int perSide = s.Seats >= 8 ? 3 : (s.Seats >= 6 ? 2 : 2);
                bool hasEnds = s.Seats >= 6;
                double cw = 420, cd = 380;

                // Top & bottom chairs
                for (int i = 0; i < perSide; i++)
                {
                    double cx = w * (i + 0.5) / perSide;
                    // Bottom
                    AddRect(tr, btr, cx - cw / 2, -cd - 40, cx + cw / 2, -40);
                    AddRect(tr, btr, cx - cw / 2, -cd - 40, cx + cw / 2, -cd + 30);
                    // Top
                    AddRect(tr, btr, cx - cw / 2, d + 40, cx + cw / 2, d + cd + 40);
                    AddRect(tr, btr, cx - cw / 2, d + cd - 30, cx + cw / 2, d + cd + 40);
                }
                if (hasEnds)
                {
                    double cy = d / 2.0;
                    AddRect(tr, btr, -cd - 40, cy - cw / 2, -40, cy + cw / 2);
                    AddRect(tr, btr, -cd - 40, cy - cw / 2, -cd + 30, cy + cw / 2);
                    AddRect(tr, btr, w + 40, cy - cw / 2, w + cd + 40, cy + cw / 2);
                    AddRect(tr, btr, w + cd - 30, cy - cw / 2, w + cd + 40, cy + cw / 2);
                }
            }
            else if (s.Kind == FurnitureKind.SofaI)
            {
                double arm = 140, back = 180;
                AddRect(tr, btr, 0, 0, w, d);
                AddRect(tr, btr, 0, 0, arm, d);
                AddRect(tr, btr, w - arm, 0, w, d);
                AddRect(tr, btr, arm, 0, w - arm, back);
                int cushions = Math.Max(2, (int)Math.Round((w - 2 * arm) / 680.0));
                double cw = (w - 2 * arm) / cushions;
                for (int i = 1; i < cushions; i++)
                    AddLine(tr, btr, arm + i * cw, back, arm + i * cw, d);
                if (s.SlidingDoor) // Optional coffee table in front
                {
                    double tw = Math.Min(1200, w * 0.58), td = 600;
                    double tx0 = (w - tw) / 2.0, ty0 = d + 380;
                    AddRect(tr, btr, tx0, ty0, tx0 + tw, ty0 + td);
                    AddRect(tr, btr, tx0 + 30, ty0 + 30, tx0 + tw - 30, ty0 + td - 30);
                }
            }
            else if (s.Kind == FurnitureKind.SofaL)
            {
                double arm = 140, back = 180;
                double chaiseW = Math.Min(950, w * 0.36);
                double chaiseL = Math.Max(d + 550, Math.Min(2100, d * 1.85));
                if (!s.FlipL)
                {
                    // Chaise on right
                    var pl = new Polyline(6);
                    pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(w, 0), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(w, chaiseL), 0, 0, 0);
                    pl.AddVertexAt(3, new Point2d(w - chaiseW, chaiseL), 0, 0, 0);
                    pl.AddVertexAt(4, new Point2d(w - chaiseW, d), 0, 0, 0);
                    pl.AddVertexAt(5, new Point2d(0, d), 0, 0, 0);
                    pl.Closed = true; pl.Layer = "0"; pl.Color = ByBlock;
                    btr.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    AddRect(tr, btr, 0, 0, arm, d);
                    AddRect(tr, btr, w - arm, 0, w, chaiseL);
                    AddRect(tr, btr, arm, 0, w - arm, back);
                    AddLine(tr, btr, w - chaiseW, back, w - chaiseW, d);
                    AddLine(tr, btr, (w - chaiseW + arm) * 0.5, back, (w - chaiseW + arm) * 0.5, d);
                    if (s.SlidingDoor)
                    {
                        double tw = Math.Max(700, (w - chaiseW) * 0.62), td = 600;
                        double tx0 = (w - chaiseW - tw) * 0.5, ty0 = d + 350;
                        AddRect(tr, btr, tx0, ty0, tx0 + tw, ty0 + td);
                    }
                }
                else
                {
                    // Chaise on left
                    var pl = new Polyline(6);
                    pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(w, 0), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(w, d), 0, 0, 0);
                    pl.AddVertexAt(3, new Point2d(chaiseW, d), 0, 0, 0);
                    pl.AddVertexAt(4, new Point2d(chaiseW, chaiseL), 0, 0, 0);
                    pl.AddVertexAt(5, new Point2d(0, chaiseL), 0, 0, 0);
                    pl.Closed = true; pl.Layer = "0"; pl.Color = ByBlock;
                    btr.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    AddRect(tr, btr, 0, 0, arm, chaiseL);
                    AddRect(tr, btr, w - arm, 0, w, d);
                    AddRect(tr, btr, arm, 0, w - arm, back);
                    AddLine(tr, btr, chaiseW, back, chaiseW, d);
                    AddLine(tr, btr, (chaiseW + w - arm) * 0.5, back, (chaiseW + w - arm) * 0.5, d);
                    if (s.SlidingDoor)
                    {
                        double tw = Math.Max(700, (w - chaiseW) * 0.62), td = 600;
                        double tx0 = chaiseW + (w - chaiseW - tw) * 0.5, ty0 = d + 350;
                        AddRect(tr, btr, tx0, ty0, tx0 + tw, ty0 + td);
                    }
                }
            }
            else if (s.Kind == FurnitureKind.WcSet)
            {
                // Complete WC layout along wall [0..w] x [0..d]: Lavabo + Toilet + Glass Shower
                double sx = s.FlipL ? -1.0 : 1.0;
                double ox = s.FlipL ? w : 0.0;
                Func<double, double> mx = x => ox + sx * x;
                Action<double, double, double, double> rT = (x1, y1, x2, y2) =>
                    AddRect(tr, btr, Math.Min(mx(x1), mx(x2)), Math.Min(y1, y2), Math.Max(mx(x1), mx(x2)), Math.Max(y1, y2));

                // 1. Lavabo vanity (0 .. lavW)
                double lavW = Math.Min(750, w * 0.30), lavD = 480;
                rT(0, 0, lavW, lavD);
                rT(lavW * 0.16, 70, lavW * 0.84, lavD - 60);
                AddCircle(tr, btr, mx(lavW * 0.5), lavD * 0.52, 24);

                // 2. Toilet (centered in middle zone)
                double showerW = Math.Min(950, w * 0.38);
                double wcCx = lavW + Math.Max(220, (w - lavW - showerW) * 0.5);
                rT(wcCx - 190, 20, wcCx + 190, 200); // tank
                rT(wcCx - 175, 200, wcCx + 175, 650); // bowl body
                AddCircle(tr, btr, mx(wcCx), 440, 130);

                // 3. Glass Shower Partition on end
                double shX = w - showerW;
                AddLine(tr, btr, mx(shX), 0, mx(shX), d);
                AddLine(tr, btr, mx(shX + 12), 0, mx(shX + 12), d);
                // Floor drain in shower
                double dCx = mx(shX + showerW * 0.5), dCy = d * 0.5;
                AddCircle(tr, btr, dCx, dCy, 45);
                AddLine(tr, btr, dCx - 32, dCy - 32, dCx + 32, dCy + 32);
                AddLine(tr, btr, dCx - 32, dCy + 32, dCx + 32, dCy - 32);
            }
            else if (s.Kind == FurnitureKind.StairU)
            {
                // U-shape 2-flight architectural staircase [0..w] x [0..d]
                double sx = s.FlipL ? -1.0 : 1.0;
                double ox = s.FlipL ? w : 0.0;
                Func<double, double> mx = x => ox + sx * x;

                double gap = Math.Min(160.0, w * 0.08);
                double fw = (w - gap) * 0.5;
                double landing = Math.Min(fw, d * 0.30);
                double runLen = Math.Max(600.0, d - landing);
                int totalSteps = Math.Max(13, Math.Min(29, s.Seats < 10 ? 21 : s.Seats));
                int risersPerFlight = Math.Max(5, (totalSteps - 1) / 2);
                double tread = runLen / risersPerFlight;

                AddRect(tr, btr, 0, 0, w, d);
                // Central stairwell gap
                AddLine(tr, btr, mx(fw), 0, mx(fw), runLen);
                AddLine(tr, btr, mx(w - fw), 0, mx(w - fw), runLen);
                AddLine(tr, btr, mx(fw), runLen, mx(w - fw), runLen);

                // Treads on both flights
                for (int i = 1; i <= risersPerFlight; i++)
                {
                    double y = i * tread;
                    AddLine(tr, btr, mx(0), y, mx(fw), y);
                    AddLine(tr, btr, mx(w - fw), y, mx(w), y);
                }

                // Walk line: circle at start -> Flight 1 -> across landing -> Flight 2 -> arrowhead
                double x1 = mx(fw * 0.5), x2 = mx(w - fw * 0.5), yLand = runLen + landing * 0.5;
                AddCircle(tr, btr, x1, tread * 0.5, 60);
                AddLine(tr, btr, x1, tread * 0.5, x1, yLand);
                AddLine(tr, btr, x1, yLand, x2, yLand);
                AddLine(tr, btr, x2, yLand, x2, tread * 0.5);
                AddLine(tr, btr, x2, tread * 0.5, x2 - sx * 90, tread * 0.5 + 150);
                AddLine(tr, btr, x2, tread * 0.5, x2 + sx * 90, tread * 0.5 + 150);

                // Optional step numbers + LEN label
                if (s.SlidingDoor)
                {
                    var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                    ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : db.Textstyle;
                    Action<double, double, string, double> addTxt = (tx, ty, str, h) =>
                    {
                        var t = new DBText
                        {
                            Layer = "0", Color = ByBlock, TextStyleId = tsId, Height = h, TextString = str,
                            HorizontalMode = TextHorizontalMode.TextCenter, VerticalMode = TextVerticalMode.TextVerticalMid,
                            Position = new Point3d(tx, ty, 0), AlignmentPoint = new Point3d(tx, ty, 0)
                        };
                        btr.AppendEntity(t); tr.AddNewlyCreatedDBObject(t, true);
                    };
                    for (int i = 0; i < risersPerFlight; i++)
                    {
                        double yMid = (i + 0.5) * tread;
                        addTxt(mx(fw * 0.25), yMid, (i + 1).ToString(), 95);
                        addTxt(mx(w - fw * 0.25), yMid, (totalSteps - i).ToString(), 95);
                    }
                    addTxt(x1, -150, "LEN", 120);
                }
            }
            else if (s.Kind == FurnitureKind.Elevator)
            {
                // Residential Elevator Shaft [0..w] x [0..d]
                double wallT = 110.0;
                double doorW = Math.Min(w - 2 * wallT - 100, Math.Max(650, w * 0.48));
                AddRect(tr, btr, 0, 0, w, d);
                AddRect(tr, btr, wallT, wallT, w - wallT, d - wallT);
                // Diagonal X inside shaft
                AddLine(tr, btr, wallT, wallT, w - wallT, d - wallT);
                AddLine(tr, btr, w - wallT, wallT, wallT, d - wallT);
                // Sliding door opening at front (y = 0..wallT)
                double dx0 = (w - doorW) * 0.5;
                AddRect(tr, btr, dx0, 0, dx0 + doorW, wallT);
                AddLine(tr, btr, dx0, wallT * 0.5, dx0 + doorW, wallT * 0.5);

                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : db.Textstyle;
                var txt = new DBText
                {
                    Layer = "0", Color = ByBlock, TextStyleId = tsId, Height = 135.0,
                    TextString = "THANG MAY",
                    HorizontalMode = TextHorizontalMode.TextCenter, VerticalMode = TextVerticalMode.TextVerticalMid,
                    Position = new Point3d(w * 0.5, d * 0.5, 0), AlignmentPoint = new Point3d(w * 0.5, d * 0.5, 0)
                };
                btr.AppendEntity(txt); tr.AddNewlyCreatedDBObject(txt, true);
            }

            WriteXData(tr, db, btr, s.Serialize());
        }

        private static ObjectId CreateFurnitureBlockDef(Transaction tr, Database db, FurnitureSpec s)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            string prefix = s.Kind switch
            {
                FurnitureKind.Bed => "VT_GIUONG",
                FurnitureKind.Wardrobe => "VT_TUQA",
                FurnitureKind.DiningTable => "VT_BANAN",
                FurnitureKind.SofaI => "VT_SOFA_I",
                FurnitureKind.SofaL => "VT_SOFA_L",
                FurnitureKind.WcSet => "VT_WC",
                FurnitureKind.StairU => "VT_THANG",
                FurnitureKind.Elevator => "VT_THANGMAY",
                _ => "VT_NT"
            };
            string blkName = NextBlockName(bt, prefix);
            var btr = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
            bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            PopulateFurnitureBlockDef(tr, db, btr, s);
            return btr.ObjectId;
        }

        public static string PlaceFurnitureByPoints(FurnitureSpec spec)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nDiem 1 - Goc bat dau do noi that: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Dau cuoi (do chieu rong/dai & goc xoay): ") { BasePoint = r1.Value, UseBasePoint = true });
            if (r2.Status != PromptStatus.OK) return "Da huy.";

            double dist = r1.Value.DistanceTo(r2.Value);
            if (dist < 400) return "Khoang cach qua nho.";
            double ang = Math.Atan2(r2.Value.Y - r1.Value.Y, r2.Value.X - r1.Value.X);

            var localSpec = new FurnitureSpec
            {
                Kind = spec.Kind,
                Width = Math.Round(dist, 1),
                Depth = spec.Depth,
                Nightstands = spec.Nightstands,
                SlidingDoor = spec.SlidingDoor,
                Seats = spec.Seats,
                FlipL = spec.FlipL,
                TargetLayer = spec.TargetLayer
            };

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ObjectId btrId = CreateFurnitureBlockDef(tr, doc.Database, localSpec);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, btrId)
                {
                    Layer = SafeLayer(tr, doc.Database, localSpec.TargetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                LastPlacedRefId = br.ObjectId;
                WriteXData(tr, doc.Database, br, localSpec.Serialize());
                tr.Commit();
            }
            ed.Regen();
            return $"Da ve noi that {Math.Round(localSpec.Width)}x{Math.Round(localSpec.Depth)} mm (0 layer rac).";
        }

        public static string PlaceFurniture1Point(FurnitureSpec spec)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nChon diem dat do noi that: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var ra = ed.GetAngle(new PromptAngleOptions("\nGoc xoay <0>: ") { BasePoint = r1.Value, UseBasePoint = true, AllowNone = true });
            double ang = ra.Status == PromptStatus.OK ? ra.Value : 0.0;

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                ObjectId btrId = CreateFurnitureBlockDef(tr, doc.Database, spec);
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, btrId)
                {
                    Layer = SafeLayer(tr, doc.Database, spec.TargetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                WriteXData(tr, doc.Database, br, spec.Serialize());
                tr.Commit();
            }
            ed.Regen();
            return $"Da dat noi that {Math.Round(spec.Width)}x{Math.Round(spec.Depth)} mm.";
        }

        // =====================================================================
        // LIVE PICK -> EDIT -> UPDATE (SINGLE OR ALL MATCHING INSTANCES)
        // =====================================================================
        public static string PickStudioBlockFromCad(out PickedCadBlock picked)
        {
            picked = null;
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            ObjectId targetId = ObjectId.Null;
            var implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                targetId = implied.Value[0].ObjectId;
            }
            else
            {
                var peo = new PromptEntityOptions("\nChon Block VTARCH tren ban ve de lay thong so: ");
                peo.SetRejectMessage("\nChon 1 Block.");
                peo.AddAllowedClass(typeof(BlockReference), true);
                var per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return "Da huy.";
                targetId = per.ObjectId;
            }

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = tr.GetObject(targetId, OpenMode.ForRead) as BlockReference;
                if (br == null) return "Doi tuong dang chon khong phai la Block.";
                string payload = ReadXData(br);
                var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                if (string.IsNullOrEmpty(payload)) payload = ReadXData(btr);
                if (string.IsNullOrEmpty(payload))
                    return $"Block [{btr.Name}] khong phai Block tham so VTARCH (dung Tab Thu vien de sua).";

                picked = new PickedCadBlock { RefId = br.ObjectId, BlockName = btr.Name, Payload = payload };
                LastPlacedRefId = br.ObjectId;
                tr.Commit();
            }
            return $"Da nap thong so tu Block [{picked.BlockName}] — sua thong so roi bam Cap nhat!";
        }

        public static string UpdateStudioBlock(ObjectId targetRefId, object newSpec, bool updateAllSameDef)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            if (targetRefId.IsNull || targetRefId.IsErased)
                return "Chua chon Block can cap nhat — bam 'Lay tu CAD' truoc.";

            int updatedCount = 1;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = tr.GetObject(targetRefId, OpenMode.ForWrite) as BlockReference;
                if (br == null) return "Block da bi xoa.";

                string payload = newSpec is DoorSpec ds ? ds.Serialize()
                    : (newSpec is KitchenSpec ks ? ks.Serialize()
                    : (newSpec is FurnitureSpec fs ? fs.Serialize() : ""));
                string layer = newSpec is DoorSpec d2 ? d2.TargetLayer
                    : (newSpec is KitchenSpec k2 ? k2.TargetLayer
                    : (newSpec is FurnitureSpec f2 ? f2.TargetLayer : br.Layer));

                if (updateAllSameDef)
                {
                    var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForWrite);
                    if (newSpec is DoorSpec ds1) PopulateDoorBlockDef(tr, doc.Database, btr, ds1);
                    else if (newSpec is KitchenSpec ks1) PopulateKitchenBlockDef(tr, doc.Database, btr, ks1);
                    else if (newSpec is FurnitureSpec fs1) PopulateFurnitureBlockDef(tr, doc.Database, btr, fs1);

                    var refs = btr.GetBlockReferenceIds(true, true);
                    updatedCount = refs.Count;
                    foreach (ObjectId rid in refs)
                    {
                        var r = tr.GetObject(rid, OpenMode.ForWrite) as BlockReference;
                        if (r != null)
                        {
                            r.Layer = SafeLayer(tr, doc.Database, layer);
                            WriteXData(tr, doc.Database, r, payload);
                        }
                    }
                }
                else
                {
                    ObjectId newBtrId = ObjectId.Null;
                    if (newSpec is DoorSpec ds2) newBtrId = CreateDoorBlockDef(tr, doc.Database, ds2);
                    else if (newSpec is KitchenSpec ks2) newBtrId = CreateKitchenBlockDef(tr, doc.Database, ks2);
                    else if (newSpec is FurnitureSpec fs2) newBtrId = CreateFurnitureBlockDef(tr, doc.Database, fs2);

                    if (!newBtrId.IsNull)
                    {
                        br.BlockTableRecord = newBtrId;
                        br.Layer = SafeLayer(tr, doc.Database, layer);
                        WriteXData(tr, doc.Database, br, payload);
                        if (newSpec is DoorSpec dsTop && dsTop.CutMode == WallCutMode.Wipeout)
                        {
                            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                            var msOrder = (DrawOrderTable)tr.GetObject(ms.DrawOrderTableId, OpenMode.ForWrite);
                            msOrder.MoveToTop(new ObjectIdCollection { br.ObjectId });
                        }
                    }
                }
                tr.Commit();
            }
            doc.Editor.Regen();
            return updateAllSameDef
                ? $"Da cap nhat dong loat {updatedCount} Block cung loai!"
                : "Da cap nhat 1 Block dang chon!";
        }

        // =====================================================================
        // AUTO MULTI-LAYER DIMENSIONS (DETAIL + TOTAL ALONG ANY AXIS)
        // =====================================================================
        public static string AutoDimMultiLayer(double layerSpacing = 550.0, string targetLayer = "KT- Dim")
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var pts = new List<Point3d>();
            while (true)
            {
                var ppo = new PromptPointOptions(pts.Count == 0
                    ? "\nClick diem dau tien can do Dim (Enter de ket thuc): "
                    : $"\nClick diem tiep theo #{pts.Count + 1} (Enter de dat day Dim): ")
                {
                    AllowNone = true
                };
                if (pts.Count > 0) { ppo.BasePoint = pts[pts.Count - 1]; ppo.UseBasePoint = true; }
                var res = ed.GetPoint(ppo);
                if (res.Status == PromptStatus.OK) pts.Add(res.Value);
                else if (res.Status == PromptStatus.None) break;
                else return "Da huy.";
            }

            if (pts.Count < 2) return "Can chon it nhat 2 diem de ve Dim.";

            var pLocRes = ed.GetPoint(new PromptPointOptions("\nClick vi tri dat lop Dim trong cung (huong ra ngoai): ")
            {
                BasePoint = pts[0], UseBasePoint = true
            });
            if (pLocRes.Status != PromptStatus.OK) return "Da huy.";

            // Snap axis to Horizontal or Vertical if within 15 deg, otherwise use exact p0->pLast angle
            Point3d pFirst = pts[0], pLast = pts[pts.Count - 1];
            double rawAng = Math.Atan2(pLast.Y - pFirst.Y, pLast.X - pFirst.X);
            double deg = ((rawAng * 180.0 / Math.PI) % 180.0 + 180.0) % 180.0;
            double ang = (deg < 15.0 || deg > 165.0) ? 0.0 : ((deg > 75.0 && deg < 105.0) ? Math.PI / 2.0 : rawAng);

            double ux = Math.Cos(ang), uy = Math.Sin(ang);
            double nx = -uy, ny = ux;

            // Sort points along the dimension axis and deduplicate within 5mm
            var ordered = pts
                .OrderBy(p => p.X * ux + p.Y * uy)
                .ToList();
            var cleanPts = new List<Point3d> { ordered[0] };
            for (int i = 1; i < ordered.Count; i++)
            {
                double projPrev = cleanPts[cleanPts.Count - 1].X * ux + cleanPts[cleanPts.Count - 1].Y * uy;
                double projCur = ordered[i].X * ux + ordered[i].Y * uy;
                if (Math.Abs(projCur - projPrev) > 5.0) cleanPts.Add(ordered[i]);
            }
            if (cleanPts.Count < 2) return "Cac diem trung nhau theo phuong do.";

            Point3d dimPt = pLocRes.Value;
            double sideDot = (dimPt.X - cleanPts[0].X) * nx + (dimPt.Y - cleanPts[0].Y) * ny;
            double outSign = sideDot >= 0 ? 1.0 : -1.0;

            int created = 0;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                string lay = SafeLayer(tr, db, targetLayer);

                Action<Point3d, Point3d, Point3d> addDim = (a, b, linePt) =>
                {
                    var d = new RotatedDimension(ang, a, b, linePt, null, db.Dimstyle)
                    {
                        Layer = lay,
                        Color = ByLayer
                    };
                    ms.AppendEntity(d);
                    tr.AddNewlyCreatedDBObject(d, true);
                    created++;
                };

                // Layer 1: Consecutive segments
                for (int i = 0; i < cleanPts.Count - 1; i++)
                    addDim(cleanPts[i], cleanPts[i + 1], dimPt);

                // Layer 2: Total dimension (only if > 2 points)
                if (cleanPts.Count >= 3)
                {
                    var outerPt = new Point3d(dimPt.X + outSign * nx * layerSpacing, dimPt.Y + outSign * ny * layerSpacing, 0);
                    addDim(cleanPts[0], cleanPts[cleanPts.Count - 1], outerPt);
                }
                tr.Commit();
            }
            ed.Regen();
            return $"Da ve {created} kich thuoc Dim (chi tiet + tong) len layer {targetLayer}!";
        }

        // =====================================================================
        // ARCHITECTURAL SYMBOLS (ROOM AREA TAG, ELEVATION MARK, SECTION LINE)
        // =====================================================================
        public static string PlaceRoomTagAutoArea(string roomName, bool pickInsideBoundary, string targetLayer, bool includeDims = false)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;
            string name = string.IsNullOrWhiteSpace(roomName) ? "PHONG" : roomName.Trim().ToUpperInvariant();

            Point3d insPt;
            double areaM2 = -1.0;
            double dimW = 0.0, dimH = 0.0;

            var r1 = ed.GetPoint($"\nClick goc 1 cua phong [{name}] (do m2): ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var r2 = ed.GetCorner(new PromptCornerOptions("\nClick goc doi dien: ", r1.Value));
            if (r2.Status != PromptStatus.OK) return "Da huy.";
            insPt = new Point3d((r1.Value.X + r2.Value.X) * 0.5, (r1.Value.Y + r2.Value.Y) * 0.5, 0);
            dimW = Math.Abs(r2.Value.X - r1.Value.X);
            dimH = Math.Abs(r2.Value.Y - r1.Value.Y);
            double a = dimW * dimH;
            if (a > 10000.0) areaM2 = a / 1_000_000.0;

            string dimSuffix = (includeDims && dimW > 100.0 && dimH > 100.0)
                ? $" ({dimW / 1000.0:0.00}×{dimH / 1000.0:0.00}m)"
                : "";
            string content = areaM2 > 0
                ? $"{name}\\P{{\\H0.82x;{areaM2:0.00} m²{dimSuffix}}}"
                : name;

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var tst = (TextStyleTable)tr.GetObject(doc.Database.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : doc.Database.Textstyle;
                var mt = new MText
                {
                    Location = insPt,
                    Attachment = AttachmentPoint.MiddleCenter,
                    TextHeight = 160.0,
                    TextStyleId = tsId,
                    Contents = content,
                    Layer = SafeLayer(tr, doc.Database, string.IsNullOrWhiteSpace(targetLayer) ? "KT- Ghi Chu" : targetLayer),
                    Color = ByLayer
                };
                ms.AppendEntity(mt);
                tr.AddNewlyCreatedDBObject(mt, true);
                tr.Commit();
            }
            return areaM2 > 0
                ? $"Đã ghi nhãn [{name} - {areaM2:0.00} m²{dimSuffix}]."
                : $"Đã ghi nhãn [{name}] (vùng quá nhỏ nên không đo được m²).";
        }

        private static void WriteRoomAreaLabel(Document doc, string name, double areaM2, Point3d insPt, string targetLayer)
        {
            string content = areaM2 > 0
                ? $"{name}\\P{{\\H0.82x;{areaM2:0.00} m²}}"
                : name;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                var tst = (TextStyleTable)tr.GetObject(doc.Database.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : doc.Database.Textstyle;
                var mt = new MText
                {
                    Location = insPt,
                    Attachment = AttachmentPoint.MiddleCenter,
                    TextHeight = 160.0,
                    TextStyleId = tsId,
                    Contents = content,
                    Layer = SafeLayer(tr, doc.Database, string.IsNullOrWhiteSpace(targetLayer) ? "KT- Ghi Chu" : targetLayer),
                    Color = ByLayer
                };
                ms.AppendEntity(mt);
                tr.AddNewlyCreatedDBObject(mt, true);
                tr.Commit();
            }
        }

        public static string PlaceRoomTagByPoints(string roomName, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            FocusDrawing();
            var ed = doc.Editor;
            string name = string.IsNullOrWhiteSpace(roomName) ? "PHÒNG" : roomName.Trim().ToUpperInvariant();

            var pts = new List<Point3d>();
            while (true)
            {
                var ppo = new PromptPointOptions(pts.Count == 0
                    ? $"\n[Đo m² kích điểm - {name}] Kích điểm 1: "
                    : $"\nKích điểm {pts.Count + 1} (Enter/Space để tính diện tích): ")
                {
                    AllowNone = pts.Count >= 3
                };
                if (pts.Count > 0)
                {
                    ppo.UseBasePoint = true;
                    ppo.BasePoint = pts[pts.Count - 1];
                }
                var pr = ed.GetPoint(ppo);
                if (pr.Status == PromptStatus.None && pts.Count >= 3) break;
                if (pr.Status != PromptStatus.OK) return "Đã hủy đo diện tích.";
                pts.Add(pr.Value.TransformBy(ed.CurrentUserCoordinateSystem));
                // Draw subtle rubber-band preview line on screen (non-persistent vector)
                if (pts.Count >= 2)
                    ed.DrawVector(pts[pts.Count - 2], pts[pts.Count - 1], 2, false);
            }

            // Close preview & compute exact Shoelace area + centroid
            ed.DrawVector(pts[pts.Count - 1], pts[0], 2, false);
            double sum = 0.0, cx = 0.0, cy = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                var p1 = pts[i];
                var p2 = pts[(i + 1) % pts.Count];
                double cross = p1.X * p2.Y - p2.X * p1.Y;
                sum += cross;
                cx += (p1.X + p2.X) * cross;
                cy += (p1.Y + p2.Y) * cross;
            }
            double areaMm2 = Math.Abs(sum) * 0.5;
            double areaM2 = areaMm2 / 1_000_000.0;
            Point3d centroid = Math.Abs(sum) > 1e-3
                ? new Point3d(cx / (3.0 * sum), cy / (3.0 * sum), 0)
                : new Point3d(pts.Average(p => p.X), pts.Average(p => p.Y), 0);

            var posOpt = new PromptPointOptions($"\nDiện tích = {areaM2:0.00} m² — Click vị trí đặt chữ (Enter đặt ngay tâm): ") { AllowNone = true };
            var posRes = ed.GetPoint(posOpt);
            Point3d insPt = posRes.Status == PromptStatus.OK
                ? posRes.Value.TransformBy(ed.CurrentUserCoordinateSystem)
                : centroid;

            WriteRoomAreaLabel(doc, name, areaM2, insPt, targetLayer);
            return $"Đã tính [{name}] = {areaM2:0.00} m² ({pts.Count} đỉnh).";
        }

        public static string PlaceRoomTagByObject(string roomName, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chưa có bản vẽ đang mở.";
            FocusDrawing();
            var ed = doc.Editor;
            string name = string.IsNullOrWhiteSpace(roomName) ? "PHÒNG" : roomName.Trim().ToUpperInvariant();

            PromptSelectionResult sel = ed.SelectImplied();
            if (sel.Status != PromptStatus.OK || sel.Value == null || sel.Value.Count == 0)
            {
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = $"\n[Đo m² - {name}] Chọn khung Polyline / Hatch / Circle hoặc các Cạnh khép kín (Enter để tính): "
                };
                sel = ed.GetSelection(pso);
            }
            if (sel.Status != PromptStatus.OK || sel.Value == null || sel.Value.Count == 0)
                return "Đã hủy chọn đối tượng.";

            double totalAreaMm2 = 0.0;
            Extents3d? totalExt = null;
            var openCurves = new DBObjectCollection();

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in sel.Value.GetObjectIds())
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;
                    try
                    {
                        var ext = ent.GeometricExtents;
                        if (totalExt == null) totalExt = ext;
                        else { var te = totalExt.Value; te.AddExtents(ext); totalExt = te; }
                    }
                    catch { }

                    if (ent is Polyline pl)
                    {
                        // Accept BOTH Closed polylines AND polylines drawn back to start point (Closed == false, gap ~ 0)!
                        double a = 0;
                        try { a = pl.Area; } catch { }
                        if (pl.NumberOfVertices >= 3 && a > 100.0)
                            totalAreaMm2 += a;
                        else
                            openCurves.Add(pl);
                    }
                    else if (ent is Polyline2d pl2)
                    {
                        double a = 0;
                        try { a = pl2.Area; } catch { }
                        if (a > 100.0) totalAreaMm2 += a;
                        else openCurves.Add(pl2);
                    }
                    else if (ent is Circle cir) totalAreaMm2 += cir.Area;
                    else if (ent is Ellipse ell && ell.Closed) totalAreaMm2 += ell.Area;
                    else if (ent is Hatch ht) { try { totalAreaMm2 += ht.Area; } catch { } }
                    else if (ent is Region reg) totalAreaMm2 += reg.Area;
                    else if (ent is Curve cv) openCurves.Add(cv);
                }

                // If user selected individual edges (Lines / Arcs / open Polylines), build Region(s) to compute exact enclosed area!
                if (openCurves.Count > 0)
                {
                    try
                    {
                        var regs = Region.CreateFromCurves(openCurves);
                        foreach (DBObject obj in regs)
                        {
                            if (obj is Region r)
                            {
                                totalAreaMm2 += r.Area;
                                r.Dispose();
                            }
                        }
                    }
                    catch { }
                }
                tr.Commit();
            }

            if (totalAreaMm2 < 100.0)
                return "Không tính được diện tích (hãy chọn Polyline/Hatch khép kín hoặc các cạnh tạo thành vòng kín).";

            double areaM2 = totalAreaMm2 / 1_000_000.0;
            Point3d center = totalExt.HasValue
                ? new Point3d((totalExt.Value.MinPoint.X + totalExt.Value.MaxPoint.X) * 0.5,
                              (totalExt.Value.MinPoint.Y + totalExt.Value.MaxPoint.Y) * 0.5, 0)
                : Point3d.Origin;

            var posOpt = new PromptPointOptions($"\nTổng diện tích = {areaM2:0.00} m² — Click vị trí đặt chữ (Enter đặt ngay tâm): ") { AllowNone = true };
            var posRes = ed.GetPoint(posOpt);
            Point3d insPt = posRes.Status == PromptStatus.OK
                ? posRes.Value.TransformBy(ed.CurrentUserCoordinateSystem)
                : center;

            WriteRoomAreaLabel(doc, name, areaM2, insPt, targetLayer);
            return $"Đã tính [{name}] = {areaM2:0.00} m² (từ {sel.Value.Count} đối tượng).";
        }

        public static string PlaceElevationMark(string elevText, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var ppr = ed.GetPoint("\nClick diem dat ky hieu cao do: ");
            if (ppr.Status != PromptStatus.OK) return "Da huy.";
            string label = string.IsNullOrWhiteSpace(elevText) ? "±0.000" : elevText.Trim();

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                string blkName = NextBlockName(bt, "VT_CAODO");
                var btr = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
                bt.Add(btr);
                tr.AddNewlyCreatedDBObject(btr, true);

                // Inverted triangle + horizontal leader bar + elevation text
                AddLine(tr, btr, 0, 0, -140, 200);
                AddLine(tr, btr, 0, 0, 140, 200);
                AddLine(tr, btr, -140, 200, 720, 200);
                AddLine(tr, btr, 0, 0, 0, 200);

                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : db.Textstyle;
                var txt = new DBText
                {
                    Layer = "0", Color = ByBlock, TextStyleId = tsId, Height = 150.0,
                    TextString = label,
                    Position = new Point3d(180, 235, 0)
                };
                btr.AppendEntity(txt);
                tr.AddNewlyCreatedDBObject(txt, true);

                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var br = new BlockReference(ppr.Value, btr.ObjectId)
                {
                    Layer = SafeLayer(tr, db, string.IsNullOrWhiteSpace(targetLayer) ? "KT- Ghi Chu" : targetLayer),
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                tr.Commit();
            }
            ed.Regen();
            return $"Da dat ky hieu cao do [{label}].";
        }

        public static string PlaceSectionLine(string sectionLabel, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nDiem 1 - Dau net mat cat: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var r2 = ed.GetPoint(new PromptPointOptions("\nDiem 2 - Cuoi net mat cat: ") { BasePoint = r1.Value, UseBasePoint = true });
            if (r2.Status != PromptStatus.OK) return "Da huy.";

            double len = r1.Value.DistanceTo(r2.Value);
            if (len < 300) return "Doan mat cat qua ngan.";
            double ang = Math.Atan2(r2.Value.Y - r1.Value.Y, r2.Value.X - r1.Value.X);
            string lbl = string.IsNullOrWhiteSpace(sectionLabel) ? "A" : sectionLabel.Trim().ToUpperInvariant();

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                string blkName = NextBlockName(bt, "VT_MATCAT");
                var btr = new BlockTableRecord { Name = blkName, Origin = Point3d.Origin };
                bt.Add(btr);
                tr.AddNewlyCreatedDBObject(btr, true);

                // Main cut axis + perpendicular view direction ticks + circles with label
                AddLine(tr, btr, 0, 0, len, 0);
                double rad = 220.0;
                Action<double> drawEnd = x =>
                {
                    AddLine(tr, btr, x, 0, x, 420);
                    AddLine(tr, btr, x, 420, x - 90, 290);
                    AddLine(tr, btr, x, 420, x + 90, 290);
                    AddCircle(tr, btr, x, -rad - 40, rad);
                };
                drawEnd(0);
                drawEnd(len);

                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
                ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : db.Textstyle;
                foreach (double x in new[] { 0.0, len })
                {
                    var txt = new DBText
                    {
                        Layer = "0", Color = ByBlock, TextStyleId = tsId, Height = 190.0,
                        TextString = lbl,
                        HorizontalMode = TextHorizontalMode.TextCenter,
                        VerticalMode = TextVerticalMode.TextVerticalMid,
                        Position = new Point3d(x, -rad - 40, 0),
                        AlignmentPoint = new Point3d(x, -rad - 40, 0)
                    };
                    btr.AppendEntity(txt);
                    tr.AddNewlyCreatedDBObject(txt, true);
                }

                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, btr.ObjectId)
                {
                    Layer = SafeLayer(tr, db, string.IsNullOrWhiteSpace(targetLayer) ? "KT- Mat Cat" : targetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                tr.Commit();
            }
            ed.Regen();
            return $"Da ve ky hieu mat cat [{lbl}-{lbl}].";
        }

        // =====================================================================
        // AUTO CLEAN DRAWING (FIX JUNK LAYERS & NORMALIZE BLOCKS)
        // =====================================================================
        public static string AutoCleanDrawing()
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";

            var standardLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "0", "Defpoints", "KT- Net Cat", "KT- Ghi Chu", "KT- Cot", "KT- Net Thay",
                "KT - Truc", "KT - Noi That", "KT- Cay", "KT- Net Khuat", "KT-Cua",
                "KT-KH Truc", "KT- Dim", "KT- Hatch", "KT- Nguoi", "KT- Net Manh",
                "KT- Mat Cat", "KT-Text"
            };

            int fixedEnts = 0, fixedBlocks = 0, purgedLayers = 0;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);

                // 1. Normalize ONLY user named block definitions (NEVER touch Anonymous *U/*D blocks or Xrefs!)
                foreach (ObjectId btrId in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                    if (btr.IsLayout || btr.IsFromExternalReference || btr.IsAnonymous || btr.Name.StartsWith("*")) continue;
                    bool isVtStudio = !string.IsNullOrEmpty(ReadXData(btr));
                    foreach (ObjectId eid in btr)
                    {
                        var e = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                        if (e == null) continue;
                        if (isVtStudio && e is Wipeout) continue;
                        if (!string.Equals(e.Layer, "0", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                e.UpgradeOpen();
                                e.Layer = "0";
                                e.Color = ByBlock;
                                fixedBlocks++;
                            }
                            catch { }
                        }
                    }
                }

                // 2. Re-assign ModelSpace entities on junk layers to matching VTARCH standard layers
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId eid in ms)
                {
                    var e = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                    if (e == null || standardLayers.Contains(e.Layer)) continue;

                    string lower = e.Layer.ToLowerInvariant();
                    string target = "KT - Noi That";
                    if (lower.Contains("cua") || lower.Contains("door") || lower.Contains("win")) target = "KT-Cua";
                    else if (lower.Contains("khuat") || lower.Contains("hid") || lower.Contains("dash")) target = "KT- Net Khuat";
                    else if (lower.Contains("dim")) target = "KT- Dim";
                    else if (lower.Contains("text") || lower.Contains("ghi")) target = "KT- Ghi Chu";
                    else if (lower.Contains("truc") || lower.Contains("grid")) target = "KT - Truc";
                    else if (lower.Contains("cot") || lower.Contains("col")) target = "KT- Cot";
                    else if (lower.Contains("cat") || lower.Contains("wall") || lower.Contains("tuong")) target = "KT- Net Cat";
                    else if (lower.Contains("cay") || lower.Contains("tree")) target = "KT- Cay";
                    else if (lower.Contains("hatch")) target = "KT- Hatch";

                    try
                    {
                        e.UpgradeOpen();
                        e.Layer = SafeLayer(tr, db, target);
                        fixedEnts++;
                    }
                    catch { }
                }

                // 3. Purge unused non-standard layers
                var candidateLayers = new ObjectIdCollection();
                foreach (ObjectId lid in lt)
                {
                    var ltr = (LayerTableRecord)tr.GetObject(lid, OpenMode.ForRead);
                    if (!standardLayers.Contains(ltr.Name) && lid != db.Clayer)
                        candidateLayers.Add(lid);
                }
                if (candidateLayers.Count > 0)
                {
                    db.Purge(candidateLayers);
                    foreach (ObjectId pid in candidateLayers)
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
            return $"Da don sach: {fixedEnts} doi tuong, {fixedBlocks} net Block, xoa {purgedLayers} layer rac!";
        }

        // =====================================================================
        // DOOR SCHEDULE (AUTO CAD TABLE + CSV FOR EXCEL — FULL OR BY FLOOR)
        // =====================================================================
        public static string GenerateDoorSchedule(bool insertCadTable, bool exportCsv, bool selectionOnly = false)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";

            var targetIds = new List<ObjectId>();
            if (selectionOnly)
            {
                FocusDrawing();
                var psr = doc.Editor.GetSelection(
                    new PromptSelectionOptions { MessageForAdding = "\nQuet chon vung mat bang (1 tang) can thong ke cua: " },
                    new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") }));
                if (psr.Status != PromptStatus.OK) return "Da huy.";
                targetIds.AddRange(psr.Value.GetObjectIds());
            }

            var rows = new List<(string Tag, string Kind, double W, double H, double WallT)>();

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                IEnumerable<ObjectId> sourceIds = selectionOnly
                    ? (IEnumerable<ObjectId>)targetIds
                    : ((BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead)).Cast<ObjectId>();

                foreach (ObjectId eid in sourceIds)
                {
                    var br = tr.GetObject(eid, OpenMode.ForRead) as BlockReference;
                    if (br == null) continue;
                    string payload = ReadXData(br);
                    if (string.IsNullOrEmpty(payload))
                    {
                        var btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                        payload = ReadXData(btr);
                    }
                    if (!string.IsNullOrEmpty(payload) && payload.StartsWith("DOOR|"))
                    {
                        var ds = DoorSpec.Deserialize(payload);
                        if (ds != null)
                        {
                            string tag = string.IsNullOrWhiteSpace(ds.DoorTag) ? ds.KindDisplayName : ds.DoorTag.Trim();
                            rows.Add((tag, ds.KindDisplayName, Math.Round(ds.Width), Math.Round(ds.Height), Math.Round(ds.WallThickness)));
                        }
                    }
                }
                tr.Commit();
            }

            if (rows.Count == 0)
                return "Chua tim thay cua VTARCH nao trong ModelSpace (hay dat cua bang VTSTUDIO truoc).";

            var grouped = rows
                .GroupBy(r => new { r.Tag, r.Kind, r.W, r.H, r.WallT })
                .OrderBy(g => g.Key.Tag, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.W)
                .Select((g, idx) => new
                {
                    Stt = idx + 1,
                    g.Key.Tag,
                    g.Key.Kind,
                    Size = $"{g.Key.W:0} x {g.Key.H:0}",
                    WallT = $"{g.Key.WallT:0}",
                    Qty = g.Count()
                })
                .ToList();

            string csvMsg = "";
            if (exportCsv)
            {
                try
                {
                    string dir = Path.GetDirectoryName(doc.Name);
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                        dir = Path.GetDirectoryName(LibraryStore.StorePath) ?? "";
                    string csvPath = Path.Combine(dir, "VTARCH_ThongKeCua.csv");
                    var sb = new StringBuilder();
                    sb.AppendLine("STT,Ma Cua,Loai Cua,Rong x Cao (mm),Day Tuong (mm),So Luong");
                    foreach (var r in grouped)
                        sb.AppendLine($"{r.Stt},\"{r.Tag}\",\"{r.Kind}\",\"{r.Size}\",{r.WallT},{r.Qty}");
                    sb.AppendLine($",TONG CONG,,,,{grouped.Sum(x => x.Qty)}");
                    File.WriteAllText(csvPath, sb.ToString(), new UTF8Encoding(true));
                    csvMsg = $" Da xuat CSV: {Path.GetFileName(csvPath)}.";
                }
                catch (Exception ex) { csvMsg = " Loi xuat CSV: " + ex.Message; }
            }

            if (insertCadTable)
            {
                FocusDrawing();
                var ppr = doc.Editor.GetPoint("\nChon diem dat Bang Thong Ke Cua: ");
                if (ppr.Status != PromptStatus.OK)
                    return "Da huy chen bang CAD." + csvMsg;

                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForWrite);
                    var tbl = new Table();
                    tbl.TableStyle = doc.Database.Tablestyle;
                    tbl.Position = ppr.Value;
                    tbl.Layer = SafeLayer(tr, doc.Database, "KT-Text");
                    tbl.Color = ByLayer;

                    int totalRows = grouped.Count + 3; // Title + Header + Data + Total
                    tbl.SetSize(totalRows, 6);
                    tbl.SetRowHeight(420);
                    tbl.Rows[0].Height = 560;
                    tbl.Rows[1].Height = 460;

                    double[] colW = { 650, 1200, 2400, 1800, 1100, 900 };
                    for (int c = 0; c < 6; c++) tbl.Columns[c].Width = colW[c];

                    var tst = (TextStyleTable)tr.GetObject(doc.Database.TextStyleTableId, OpenMode.ForRead);
                    ObjectId tsId = tst.Has("KT- Thuong") ? tst["KT- Thuong"] : doc.Database.Textstyle;

                    tbl.Cells[0, 0].TextString = "BANG THONG KE CUA (VTARCH)";
                    tbl.Cells[0, 0].TextHeight = 220;
                    tbl.Cells[0, 0].TextStyleId = tsId;

                    string[] headers = { "STT", "MA CUA", "LOAI CUA", "RONG x CAO", "TUONG", "SL" };
                    for (int c = 0; c < 6; c++)
                    {
                        tbl.Cells[1, c].TextString = headers[c];
                        tbl.Cells[1, c].TextHeight = 160;
                        tbl.Cells[1, c].TextStyleId = tsId;
                        tbl.Cells[1, c].Alignment = CellAlignment.MiddleCenter;
                    }

                    for (int i = 0; i < grouped.Count; i++)
                    {
                        var r = grouped[i];
                        int row = i + 2;
                        string[] vals = { r.Stt.ToString(), r.Tag, r.Kind, r.Size, r.WallT, r.Qty.ToString() };
                        for (int c = 0; c < 6; c++)
                        {
                            tbl.Cells[row, c].TextString = vals[c];
                            tbl.Cells[row, c].TextHeight = 150;
                            tbl.Cells[row, c].TextStyleId = tsId;
                            tbl.Cells[row, c].Alignment = c == 2 ? CellAlignment.MiddleLeft : CellAlignment.MiddleCenter;
                        }
                    }

                    int lastRow = totalRows - 1;
                    tbl.Cells[lastRow, 0].TextString = "";
                    tbl.Cells[lastRow, 1].TextString = "TONG";
                    tbl.Cells[lastRow, 5].TextString = grouped.Sum(x => x.Qty).ToString();
                    for (int c = 0; c < 6; c++)
                    {
                        tbl.Cells[lastRow, c].TextHeight = 160;
                        tbl.Cells[lastRow, c].TextStyleId = tsId;
                        tbl.Cells[lastRow, c].Alignment = CellAlignment.MiddleCenter;
                    }

                    tbl.GenerateLayout();
                    ms.AppendEntity(tbl);
                    tr.AddNewlyCreatedDBObject(tbl, true);
                    tr.Commit();
                }
                doc.Editor.Regen();
            }

            return $"Da thong ke {rows.Count} cua ({grouped.Count} loai)." + csvMsg;
        }

        // =====================================================================
        // LIBRARY & BLOCK TOOLS
        // =====================================================================
        public static string PickBlockNameFromCad(out string pickedName)
        {
            pickedName = null;
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;
            var peo = new PromptEntityOptions("\nChon 1 Block tren ban ve: ");
            peo.SetRejectMessage("\nDoi tuong nay khong phai la Block.");
            peo.AddAllowedClass(typeof(BlockReference), true);
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return "Da huy.";

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(per.ObjectId, OpenMode.ForRead);
                pickedName = br.IsDynamicBlock
                    ? ((BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead)).Name
                    : br.Name;
                tr.Commit();
            }
            return "Da chon Block: " + pickedName;
        }

        public static string InsertCatalogBlockClean(string dwgPath, string blockName, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null || string.IsNullOrWhiteSpace(blockName)) return "Chua chon Block.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint($"\nChon diem chen Dynamic Block [{blockName}]: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var ra = ed.GetAngle(new PromptAngleOptions("\nGoc xoay <0>: ") { BasePoint = r1.Value, UseBasePoint = true, AllowNone = true });
            double ang = ra.Status == PromptStatus.OK ? ra.Value : 0.0;

            int cleanedEnts = 0, purgedLayers = 0;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

                // Snapshot existing layers BEFORE import so we can purge 100% of any Chinese junk layers!
                var existingLayers = new HashSet<ObjectId>();
                foreach (ObjectId lid in lt) existingLayers.Add(lid);

                ObjectId blkId = ObjectId.Null;
                if (bt.Has(blockName))
                {
                    blkId = bt[blockName];
                }
                else
                {
                    if (!File.Exists(dwgPath)) return "Khong tim thay file nguon: " + dwgPath;
                    using (var sideDb = new Database(false, true))
                    {
                        sideDb.ReadDwgFile(dwgPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                        // Fast path: standalone pre-extracted ~30KB Wblock DWG -> direct db.Insert (<0.05s, 100% Native Dynamic!)
                        if (dwgPath.IndexOf(@"_blocks\", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            blkId = db.Insert(blockName, sideDb, true);
                        }
                        else
                        {
                            ObjectId srcBtrId = ObjectId.Null;
                            using (var str = sideDb.TransactionManager.StartTransaction())
                            {
                                var sbt = (BlockTable)str.GetObject(sideDb.BlockTableId, OpenMode.ForRead);
                                if (sbt.Has(blockName)) srcBtrId = sbt[blockName];
                                str.Commit();
                            }
                            if (srcBtrId.IsNull) return $"Khong tim thay Block [{blockName}] trong file thu vien.";

                            try
                            {
                                using (var wbDb = sideDb.Wblock(srcBtrId))
                                {
                                    blkId = db.Insert(blockName, wbDb, true);
                                }
                            }
                            catch
                            {
                                var ids = new ObjectIdCollection { srcBtrId };
                                var mapping = new IdMapping();
                                sideDb.WblockCloneObjects(ids, db.BlockTableId, mapping, DuplicateRecordCloning.Ignore, false);
                                if (mapping.Contains(srcBtrId)) blkId = mapping[srcBtrId].Value;
                            }
                        }
                    }

                    if (blkId.IsNull && bt.Has(blockName)) blkId = bt[blockName];
                    if (blkId.IsNull) return "Khong the nap Block tu file thu vien.";

                    // Normalize cloned block geometry to Layer 0 / ByBlock (without touching Dynamic Block eval graph!)
                    cleanedEnts += NormalizeBlockDef(tr, db, blkId, stripOverlays: false);
                }

                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, blkId)
                {
                    Layer = SafeLayer(tr, db, targetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);

                // Purge any new junk layers brought in by WblockCloneObjects
                var newLayers = new ObjectIdCollection();
                foreach (ObjectId lid in lt)
                {
                    if (!existingLayers.Contains(lid) && lid != db.Clayer)
                        newLayers.Add(lid);
                }
                if (newLayers.Count > 0)
                {
                    db.Purge(newLayers);
                    foreach (ObjectId pid in newLayers)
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
            ed.Regen();
            return $"Da chen [{blockName}] len {targetLayer} (don {cleanedEnts} net ve Layer 0, xoa {purgedLayers} layer rac)!";
        }

        public static List<PreviewSegment> ExtractExternalBlockPreview(string dwgPath, string blockName)
        {
            var segs = new List<PreviewSegment>();
            if (string.IsNullOrWhiteSpace(dwgPath) || !File.Exists(dwgPath) || string.IsNullOrWhiteSpace(blockName))
                return segs;
            try
            {
                using (var sideDb = new Database(false, true))
                {
                    sideDb.ReadDwgFile(dwgPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                    using (var tr = sideDb.TransactionManager.StartTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(sideDb.BlockTableId, OpenMode.ForRead);
                        if (!bt.Has(blockName)) return segs;
                        var btr = (BlockTableRecord)tr.GetObject(bt[blockName], OpenMode.ForRead);
                        foreach (ObjectId eid in btr)
                        {
                            var e = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                            if (e is Line ln)
                                segs.Add(new PreviewSegment { X1 = ln.StartPoint.X, Y1 = ln.StartPoint.Y, X2 = ln.EndPoint.X, Y2 = ln.EndPoint.Y });
                            else if (e is Polyline pl)
                            {
                                int n = pl.NumberOfVertices;
                                for (int i = 0; i < (pl.Closed ? n : n - 1); i++)
                                {
                                    var a = pl.GetPoint2dAt(i); var b = pl.GetPoint2dAt((i + 1) % n);
                                    segs.Add(new PreviewSegment { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y });
                                }
                            }
                            else if (e is Circle c)
                            {
                                for (int i = 0; i < 16; i++)
                                {
                                    double a1 = i * 2 * Math.PI / 16, a2 = (i + 1) * 2 * Math.PI / 16;
                                    segs.Add(new PreviewSegment
                                    {
                                        X1 = c.Center.X + c.Radius * Math.Cos(a1), Y1 = c.Center.Y + c.Radius * Math.Sin(a1),
                                        X2 = c.Center.X + c.Radius * Math.Cos(a2), Y2 = c.Center.Y + c.Radius * Math.Sin(a2)
                                    });
                                }
                            }
                            else if (e is Arc arc)
                            {
                                double sw = arc.EndAngle - arc.StartAngle; if (sw <= 0) sw += 2 * Math.PI;
                                for (int i = 0; i < 14; i++)
                                {
                                    double a1 = arc.StartAngle + sw * i / 14.0, a2 = arc.StartAngle + sw * (i + 1) / 14.0;
                                    segs.Add(new PreviewSegment
                                    {
                                        X1 = arc.Center.X + arc.Radius * Math.Cos(a1), Y1 = arc.Center.Y + arc.Radius * Math.Sin(a1),
                                        X2 = arc.Center.X + arc.Radius * Math.Cos(a2), Y2 = arc.Center.Y + arc.Radius * Math.Sin(a2)
                                    });
                                }
                            }
                            if (segs.Count > 1200) break;
                        }
                        tr.Commit();
                    }
                }
            }
            catch { }
            return segs;
        }

        public static string InsertLibraryItem(LibraryItem item, string targetLayer)
        {
            var doc = ActiveDoc;
            if (doc == null || item == null) return "Chua chon Block.";
            FocusDrawing();
            var ed = doc.Editor;

            var r1 = ed.GetPoint("\nChon diem chen Block [" + item.DisplayName + "]: ");
            if (r1.Status != PromptStatus.OK) return "Da huy.";
            var ra = ed.GetAngle(new PromptAngleOptions("\nGoc xoay <0>: ") { BasePoint = r1.Value, UseBasePoint = true, AllowNone = true });
            double ang = ra.Status == PromptStatus.OK ? ra.Value : 0.0;

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var db = doc.Database;
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                ObjectId blkId = ObjectId.Null;

                if (bt.Has(item.NameOrPath))
                {
                    blkId = bt[item.NameOrPath];
                }
                else if (File.Exists(item.NameOrPath))
                {
                    string safeName = Path.GetFileNameWithoutExtension(item.NameOrPath);
                    using (var sideDb = new Database(false, true))
                    {
                        sideDb.ReadDwgFile(item.NameOrPath, FileOpenMode.OpenForReadAndAllShare, true, "");
                        blkId = db.Insert(safeName, sideDb, true);
                    }
                    NormalizeBlockDef(tr, db, blkId, false);
                }
                else
                {
                    return "Khong tim thay Block [" + item.NameOrPath + "] trong ban ve.";
                }

                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var br = new BlockReference(r1.Value, blkId)
                {
                    Layer = SafeLayer(tr, db, targetLayer),
                    Rotation = ang,
                    Color = ByLayer
                };
                ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                tr.Commit();
            }
            ed.Regen();
            return "Da chen [" + item.DisplayName + "] len layer " + targetLayer + ".";
        }

        private static int NormalizeBlockDef(Transaction tr, Database db, ObjectId btrId, bool stripOverlays)
        {
            int count = 0;
            var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForWrite);
            foreach (ObjectId eid in btr)
            {
                var e = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                if (stripOverlays && (e is Wipeout || e is Hatch || e is Solid))
                {
                    e.UpgradeOpen();
                    e.Erase();
                    count++;
                    continue;
                }
                try
                {
                    e.UpgradeOpen();
                    e.Layer = "0";
                    e.Color = ByBlock;
                    e.LineWeight = LineWeight.ByLayer;
                    e.Linetype = "ByLayer";
                    count++;
                }
                catch { }
            }
            return count;
        }

        public static string CleanSelectedBlock(bool stripOverlays)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;
            var peo = new PromptEntityOptions("\nChon Block can don sach Layer 0 / ByBlock: ");
            peo.SetRejectMessage("\nChon 1 Block.");
            peo.AddAllowedClass(typeof(BlockReference), true);
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return "Da huy.";

            int n = 0;
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(per.ObjectId, OpenMode.ForRead);
                ObjectId defId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                n += NormalizeBlockDef(tr, doc.Database, defId, stripOverlays);
                if (br.IsDynamicBlock)
                {
                    var defBtr = (BlockTableRecord)tr.GetObject(defId, OpenMode.ForRead);
                    foreach (ObjectId aid in defBtr.GetAnonymousBlockIds())
                        n += NormalizeBlockDef(tr, doc.Database, aid, stripOverlays);
                }
                tr.Commit();
            }
            ed.Regen();
            return "Da chuan hoa " + n + " doi tuong trong Block ve Layer 0 / ByBlock.";
        }

        public static string ChangeSelectedBlockBasePoint()
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;
            var peo = new PromptEntityOptions("\nChon Block can doi diem goc (Base Point): ");
            peo.SetRejectMessage("\nChon 1 Block.");
            peo.AddAllowedClass(typeof(BlockReference), true);
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return "Da huy.";

            var ppr = ed.GetPoint("\nClick vi tri diem goc (Base Point) moi tren Block: ");
            if (ppr.Status != PromptStatus.OK) return "Da huy.";

            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(per.ObjectId, OpenMode.ForWrite);
                Point3d localNew = ppr.Value.TransformBy(br.BlockTransform.Inverse());
                Vector3d shiftLocal = Point3d.Origin - localNew;

                ObjectId defId = br.IsDynamicBlock ? br.DynamicBlockTableRecord : br.BlockTableRecord;
                var btr = (BlockTableRecord)tr.GetObject(defId, OpenMode.ForWrite);
                var matIn = Matrix3d.Displacement(shiftLocal);
                foreach (ObjectId eid in btr)
                {
                    var e = tr.GetObject(eid, OpenMode.ForWrite) as Entity;
                    e?.TransformBy(matIn);
                }
                foreach (ObjectId refId in btr.GetBlockReferenceIds(true, true))
                {
                    var r = tr.GetObject(refId, OpenMode.ForWrite) as BlockReference;
                    if (r == null) continue;
                    r.Position = localNew.TransformBy(r.BlockTransform);
                }
                tr.Commit();
            }
            ed.Regen();
            return "Da doi diem goc (Base Point) cua Block thanh cong!";
        }

        public static string FlipSelectedBlocks(bool leftRight)
        {
            var doc = ActiveDoc;
            if (doc == null) return "Chua co ban ve nao dang mo.";
            FocusDrawing();
            var ed = doc.Editor;

            ObjectId[] ids = null;
            var implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                ids = implied.Value.GetObjectIds();
            }
            else
            {
                var psr = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nChon Block can lat (Enter de xac nhan): " },
                    new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "INSERT") }));
                if (psr.Status != PromptStatus.OK) return "Da huy.";
                ids = psr.Value.GetObjectIds();
            }

            var flippedIds = new List<ObjectId>();
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (ObjectId oid in ids)
                {
                    var br = tr.GetObject(oid, OpenMode.ForWrite) as BlockReference;
                    if (br == null) continue;
                    var ex = br.GeometricExtents;
                    var mid = new Point3d((ex.MinPoint.X + ex.MaxPoint.X) / 2.0, (ex.MinPoint.Y + ex.MaxPoint.Y) / 2.0, 0);
                    double ang = br.Rotation;
                    Line3d mirrorAxis = leftRight
                        ? new Line3d(mid, new Vector3d(-Math.Sin(ang), Math.Cos(ang), 0))
                        : new Line3d(br.Position, new Vector3d(Math.Cos(ang), Math.Sin(ang), 0));
                    br.TransformBy(Matrix3d.Mirroring(mirrorAxis));
                    flippedIds.Add(oid);
                }
                tr.Commit();
            }
            ed.Regen();
            // Keep blocks selected so user can click Flip repeatedly without re-selecting!
            if (flippedIds.Count > 0)
            {
                try { ed.SetImpliedSelection(flippedIds.ToArray()); } catch { }
            }
            return $"Da lat {flippedIds.Count} Block ({(leftRight ? "Trai/Phai" : "Trong/Ngoai")}) — bam tiep de lat lai hoac ESC de bo chon.";
        }

        public static void OpenInBedit(string blockName)
        {
            var doc = ActiveDoc;
            if (doc == null || string.IsNullOrWhiteSpace(blockName)) return;
            FocusDrawing();
            doc.SendStringToExecute("_-BEDIT \"" + blockName + "\" ", true, false, false);
        }

        public static List<PreviewSegment> ExtractBlockPreview(string blockName)
        {
            var segs = new List<PreviewSegment>();
            var doc = ActiveDoc;
            if (doc == null || string.IsNullOrWhiteSpace(blockName)) return segs;
            try
            {
                using (doc.LockDocument())
                using (var tr = doc.Database.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    if (!bt.Has(blockName)) return segs;
                    var btr = (BlockTableRecord)tr.GetObject(bt[blockName], OpenMode.ForRead);
                    foreach (ObjectId eid in btr)
                    {
                        var e = tr.GetObject(eid, OpenMode.ForRead) as Entity;
                        if (e is Line ln)
                        {
                            segs.Add(new PreviewSegment { X1 = ln.StartPoint.X, Y1 = ln.StartPoint.Y, X2 = ln.EndPoint.X, Y2 = ln.EndPoint.Y });
                        }
                        else if (e is Polyline pl)
                        {
                            int n = pl.NumberOfVertices;
                            for (int i = 0; i < (pl.Closed ? n : n - 1); i++)
                            {
                                var a = pl.GetPoint2dAt(i);
                                var b = pl.GetPoint2dAt((i + 1) % n);
                                segs.Add(new PreviewSegment { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y });
                            }
                        }
                        else if (e is Circle c)
                        {
                            for (int i = 0; i < 20; i++)
                            {
                                double a1 = i * 2 * Math.PI / 20, a2 = (i + 1) * 2 * Math.PI / 20;
                                segs.Add(new PreviewSegment
                                {
                                    X1 = c.Center.X + c.Radius * Math.Cos(a1), Y1 = c.Center.Y + c.Radius * Math.Sin(a1),
                                    X2 = c.Center.X + c.Radius * Math.Cos(a2), Y2 = c.Center.Y + c.Radius * Math.Sin(a2)
                                });
                            }
                        }
                        else if (e is Arc arc)
                        {
                            double sweep = arc.EndAngle - arc.StartAngle;
                            if (sweep <= 0) sweep += 2 * Math.PI;
                            for (int i = 0; i < 16; i++)
                            {
                                double a1 = arc.StartAngle + sweep * i / 16.0;
                                double a2 = arc.StartAngle + sweep * (i + 1) / 16.0;
                                segs.Add(new PreviewSegment
                                {
                                    X1 = arc.Center.X + arc.Radius * Math.Cos(a1), Y1 = arc.Center.Y + arc.Radius * Math.Sin(a1),
                                    X2 = arc.Center.X + arc.Radius * Math.Cos(a2), Y2 = arc.Center.Y + arc.Radius * Math.Sin(a2)
                                });
                            }
                        }
                        if (segs.Count > 1500) break;
                    }
                    tr.Commit();
                }
            }
            catch { }
            return segs;
        }
    }
}
