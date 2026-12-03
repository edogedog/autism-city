using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using SundownCounty.Pil;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>missions_hud.py helpers: the interface palette and drawing primitives.</summary>
    public static class Ui
    {
        public const int W = 1152, H = 648;
        public static readonly Ink INK = (18, 26, 43, 234), DEEP = (15, 22, 39, 248);
        public static readonly Ink LINE = "#516078", CREAM = "#ffebcf", WHITE = "#f7f1e5", MINT = "#84e9ce", PINK = "#ff96a5", GOLD = "#ffc88e", MUTED = "#b5b7bf";

        public static readonly (string action, string key, string desc)[] GUIDE =
        {
            ("MOVE", "W A S D", "Move relative to the camera"), ("SPRINT / JUMP", "Shift / Space", "Run and clear low obstacles"),
            ("CAMERA", "Mouse / arrows", "Orbit. C recenters. V changes distance."), ("ENTER / EXIT", "F", "Approach a slow car. Press again to cancel."),
            ("DRIVE", "W S / A D", "Accelerate, brake or reverse / steer"), ("HANDBRAKE", "Space", "Hold through a corner to drift"),
            ("LIGHTS / DISPLAY", "H / F11", "Toggle headlights / switch fullscreen"), ("WEAPONS", "1–5 / hold Tab", "Choose directly or open the weapon wheel on foot"),
            ("AIM / ATTACK", "Right / left mouse", "Hold right to aim. Click left to strike or fire."), ("INTERACT", "E", "Shop, ride the wheel, buy popcorn or do a job"),
            ("VEST", "B", "Wear or remove a purchased vest"), ("CIGARETTES", "6 / left mouse", "Equip a pack / smoke one on foot"),
            ("COUNTY MAP", "M", "Press 1–0 to mark a destination"), ("PAUSE", "Esc", "Resume, review controls or save and quit"),
        };

        public static PilFont Font(int size, bool mono = false, bool bold = false) => Fonts.Get(size, mono, bold);

        public static void Text(PilDraw d, float x, float y, string s, int size = 16, Ink? fill = null, bool mono = false, bool bold = false, string anchor = "la")
            => d.Text(x, y, s, Font(size, mono, bold), fill ?? WHITE, anchor, 0);

        public static void Track(PilDraw d, float x, float y, string s, int size = 13, float spacing = 3, Ink? fill = null)
        {
            var f = Font(size, true, true);
            foreach (char c in s)
            {
                string ch = c.ToString();
                Text(d, x, y, ch, size, fill ?? MINT, true, true);
                x += f.TextLength(ch) + spacing;
            }
        }

        public static void Star(PilDraw d, float x, float y, float r, Ink fill)
        {
            var pts = new List<Vector2>();
            for (int k = 0; k < 10; k++)
            {
                double a = k * Math.PI / 5 - Math.PI / 2, radius = k % 2 == 0 ? r : r * .46;
                pts.Add(new Vector2((float)(x + Math.Cos(a) * radius), (float)(y + Math.Sin(a) * radius)));
            }
            d.Polygon(pts, fill);
        }

        public static void Arrow(PilDraw d, float x, float y, float a, float size, Ink fill)
        {
            var dir = Direction(a); float fx = dir.x, fz = dir.y, rx = fz, rz = -fx;
            var pts = new List<Vector2>();
            foreach (var (f, r) in new[] { (size, 0f), (-size * .7f, -size * .66f), (-size * .35f, 0f), (-size * .7f, size * .66f) })
                pts.Add(new Vector2(x + fx * f + rx * r, y - fz * f - rz * r));
            d.Polygon(pts, fill, "#183345");
        }

        static readonly Dictionary<int, (int x, int y)[]> SHAPES = new Dictionary<int, (int, int)[]>
        {
            [1] = new[] { (-14, -7), (17, -7), (17, -1), (0, -1), (-4, 11), (-11, 11), (-8, -1), (-14, -2) },
            [2] = new[] { (-26, -4), (-15, -4), (-12, -8), (6, -8), (6, -5), (25, -5), (25, -2), (9, -2), (4, 1), (6, 9), (0, 10), (-4, 2), (-8, 1), (-12, 7), (-16, 7), (-14, 0), (-25, 3) },
            [3] = new[] { (-25, -7), (-19, -7), (-18, -5), (18, -5), (22, -9), (26, -9), (26, 6), (21, 6), (18, 2), (-6, 2), (-7, 9), (-12, 9), (-13, 2), (-21, 2), (-25, 4) },
            [4] = new[] { (-29, 3), (-21, -2), (-15, -5), (25, -5), (28, -7), (28, -2), (11, -2), (10, 2), (-3, 2), (-4, 0), (-10, 0), (-14, 8), (-18, 8), (-17, 3), (-28, 9) },
        };

        public static void Icon(PilDraw d, float cx, float cy, int slot, float scale = 1, Ink? fill = null)
        {
            var ink = fill ?? CREAM;
            if (slot == 0)
            {
                d.RoundedRectangle(cx - 11 * scale, cy - 8 * scale, cx + 10 * scale, cy + 9 * scale, 4 * scale, ink);
                for (int k = 0; k < 4; k++)
                {
                    float x = cx + (k - 2) * 5 * scale;
                    d.RoundedRectangle(x, cy - 13 * scale, x + 4 * scale, cy - 3 * scale, 2 * scale, ink);
                }
                return;
            }
            var pts = new List<Vector2>();
            foreach (var (x, y) in SHAPES[slot]) pts.Add(new Vector2(cx + x * scale, cy + y * scale));
            d.Polygon(pts, ink);
        }
    }

    /// <summary>missions_hud.Atlas: the county atlas, rotating radar and route lines.</summary>
    public sealed class Atlas
    {
        const double SCALE = 1.25;
        readonly World w; readonly double x0 = World.MAP_LEFT, z0 = World.MAP_TOP;
        public readonly PilImage image; readonly PilImage mask;
        PilImage view;

        public Atlas(World world)
        {
            w = world;
            image = new PilImage((int)((World.MAP_RIGHT - World.MAP_LEFT) * SCALE), (int)(World.MAP_TOP * 2 * SCALE), "RGB", "#254451");
            var d = new PilDraw(image);
            void polygon(IEnumerable<(double x, double z)> points, Ink fill)
            {
                var list = new List<Vector2>(); foreach (var (x, z) in points) list.Add(XY(x, z)); d.Polygon(list, fill);
            }
            double north = World.NORTH, west = World.WEST;
            polygon(new[] { (west, -north), (84.0, -north), (84.0, north), (west, north) }, "#40575a");
            polygon(new[] { (140.0, -north), (314.0, -north), (314.0, north), (140.0, north) }, "#526967");
            var coast = new List<(double, double)> { (311.0, -north) };
            for (int z = (int)-north; z <= (int)north; z += 8) coast.Add((Coast(z), z));
            coast.Add((311.0, north));
            polygon(coast, "#b69f79");
            foreach (var lot in world.lots)
                if (lot.style == "park")
                {
                    var a = XY(lot.x - 20, lot.z + 20); var b = XY(lot.x + 20, lot.z - 20);
                    d.Rectangle(a.x, a.y, b.x, b.y, "#648b70");
                }
            foreach (var b in world.buildings)
            {
                var p = XY(b.x - b.w / 2.0, b.z + b.d / 2.0); var q = XY(b.x + b.w / 2.0, b.z - b.d / 2.0);
                d.Rectangle(p.x, p.y, q.x, q.y, "#697475");
            }
            foreach (var (lot, width, depth) in new[] { (Sites.APARTMENT_LOT, 31.3, 10.1), (Sites.PET_LOT, 15.8, 8.2) })
            {
                double front = lot.Equals(Sites.APARTMENT_LOT) ? lot.y - 14.0 : lot.y - 11.0;
                var p = XY(lot.x - width / 2, front + depth); var q = XY(lot.x + width / 2, front);
                d.Rectangle(p.x, p.y, q.x, q.y, "#827d73");
            }
            // Owner adjustments: the brick block behind Las Palmas, Club La Cueva and the liquor store across its alley.
            foreach (var (x0, z0, x1, z1) in new[] { (177.0, 229.5, 207.0, 243.0), (-373.0, 11.6, -351.8, 42.0), (-347.2, 11.6, -331.0, 38.0) })
            {
                var p = XY(x0, z1); var q = XY(x1, z0);
                d.Rectangle(p.x, p.y, q.x, q.y, "#827d73");
            }
            foreach (var (a, b) in world.edges)
            {
                var line = new List<Vector2> { XY(a.x, a.y), XY(b.x, b.y) };
                d.Line(line, "#253a49", 14);
                d.Line(line, a.x != 64 || b.x != 160 ? "#91a09a" : "#d1b892", 5);
            }
            foreach (var ramp in world.ramps)
            {
                var p = XY(ramp.x, ramp.z);
                d.Polygon("#dbba81", (p.x, p.y - 5), (p.x - 4, p.y + 3), (p.x + 4, p.y + 3));
            }
            mask = new PilImage(149, 149, "L"); new PilDraw(mask).Ellipse(1, 1, 147, 147, Ink.Gray(255));
        }

        public Vector2 XY(double x, double z) => new Vector2(PyRound((x - x0) * SCALE), PyRound((z0 - z) * SCALE));

        static float Length(List<Vector2> nodes)
        {
            float total = 0;
            for (int i = 0; i + 1 < nodes.Count; i++) total += Dist(nodes[i], nodes[i + 1]);
            return total;
        }

        List<Vector2> Path(Vector2Int a, Vector2Int b)
        {
            var list = new List<Vector2>();
            foreach (var n in w.Route(a, b)) list.Add(n);
            return list;
        }

        public List<Vector2> Route(County g)
        {
            var output = new List<Vector2>();
            var target = g.Destination;
            if (target == null) return output;
            var t = target.Value; var pos = g.pos;
            if (g.missions.dogJob != null)
            {
                foreach (var (door, lot) in new[] { (Sites.BELL, Sites.APARTMENT_LOT), (Sites.PET, Sites.PET_LOT), (Sites.PORCH, Sites.HOUSE_LOT) })
                {
                    bool club = lot.Equals(Sites.HOUSE_LOT);
                    var parking = club ? Sites.CLUB_CURB : Sites.Curb(lot);
                    if (!t.Equals(door) && !t.Equals(parking)) continue;
                    // The crew's door is up the alley behind the club, not straight across from the curb.
                    var alley = new List<Vector2> { Sites.ALLEY_MOUTH, new Vector2(Sites.ALLEY_X, Sites.CLUB_DOOR.y) };
                    if (g.car == null && Dist(pos, t) < 22)
                    {
                        if (!club || !t.Equals(door) || pos.y > Sites.ALLEY_MOUTH.y + 1) return new List<Vector2> { pos, t };
                        output.Add(pos); output.AddRange(alley); output.Add(t); return output;
                    }
                    var street = new Vector2(lot.x, lot.y - 32);
                    var last = new List<Vector2> { street, parking };
                    if (t.Equals(door))
                    {
                        if (club) last.AddRange(alley);
                        last.Add(door);
                    }
                    if (Mathf.Abs(pos.x - street.x) < 30 && Mathf.Abs(pos.y - street.y) < 10) { output.Add(pos); output.AddRange(last); return output; }
                    var a = w.Nearest(pos.x, pos.y);
                    List<Vector2> best = null; float shortest = float.MaxValue;
                    foreach (int side in new[] { -1, 1 })
                    {
                        var nodes = Path(a, new Vector2Int((int)(lot.x + side * 32), (int)street.y));
                        float length = Length(nodes);
                        if (length < shortest) { shortest = length; best = nodes; }
                    }
                    output.Add(pos); output.AddRange(best); output.AddRange(last);
                    return output;
                }
            }
            if (g.missions.active == null && t.Equals(Pier.GATE))
            {
                if (pos.x > 313 && Mathf.Abs(pos.y - 163) < 11) return new List<Vector2> { pos, t };
                output.Add(pos); output.AddRange(Path(w.Nearest(pos.x, pos.y), new Vector2Int(288, 192)));
                output.AddRange(new[] { new Vector2(301, 192), new Vector2(309, 163), new Vector2(314, 159), t });
                return output;
            }
            bool shop = t.Equals(World.SHOP) || t.Equals(Sites.BOUTIQUE.Door);
            foreach (var m in Sites.MARKETS) shop |= t.Equals(m.Door);
            if (g.missions.active == null && shop)
            {
                var door = t.Equals(World.SHOP) ? Armory.DOOR : t;
                var turn = new Vector2(w.Nearest(door.x + 11, door.y).x, door.y);
                if (Dist(pos, door) < 13)
                    return !t.Equals(World.SHOP) || g.armory.Inside() ? new List<Vector2> { pos, t } : new List<Vector2> { pos, door, t };
                var a = w.Nearest(pos.x, pos.y); var b = w.Nearest(turn.x, turn.y);
                output.Add(pos); output.AddRange(Path(a, b)); output.Add(turn); output.Add(door);
                if (!door.Equals(t)) output.Add(t);
                return output;
            }
            output.Add(pos); output.AddRange(Path(w.Nearest(pos.x, pos.y), w.Nearest(t.x, t.y))); output.Add(t);
            return output;
        }

        public static List<(Vector2 p, string label, Ink tint)> Pins(County g)
        {
            var items = new List<(Vector2, string, Ink)>
            {
                (World.PHONE, "D", Ui.MINT), (World.SHOP, "+", Ui.GOLD), (World.GARAGE, "G", "#9cd8ff"), (World.HOME_DOOR, "H", "#a6eeae"),
                (CornerStore.DOOR, "9", "#ffd087"), (Pier.GATE, "P", "#ffaeb7"),
            };
            for (int i = 1; i < Sites.MARKETS.Length; i++) items.Add((Sites.MARKETS[i].Door, "9", "#ffd087"));
            items.Add((Sites.BOUTIQUE.Door, "C", "#f2b2bc"));
            foreach (var block in g.population.blocks.active)
                if (!block.broken) items.Add((block.center, "!", block.delay > 0 ? Ui.GOLD : Ui.PINK));
            var run = g.missions.heist; var target = g.missions.target;
            if (g.missions.active == null || (target != null && target.Value.Equals(Sites.BELL))) items.Add((Sites.BELL, "28", Ui.GOLD));
            if (target != null && !target.Value.Equals(Sites.BELL)) items.Add((target.Value, "•", Ui.PINK));
            if (run != null && run.car != null && run.car != g.car) items.Add((new Vector2(run.car.x, run.car.z), "V", Ui.GOLD));
            return items;
        }

        public void Radar(County g, PilImage img, PilDraw d)
        {
            const int size = 149, radius = 74; int cx = 108, cy = Ui.H - 111;
            var pos = g.pos; float px = pos.x, pz = pos.y; var me = XY(px, pz); int mx = (int)me.x, my = (int)me.y;
            int side = g.car != null ? 126 : 103;
            var tile = image.Crop(mx - side, my - side, mx + side, my + side);
            var td = new PilDraw(tile);
            Vector2 local(float x, float z) { var p = XY(x, z); return new Vector2(p.x - mx + side, p.y - my + side); }
            var route = Route(g);
            if (route.Count > 0)
            {
                var pts = new List<Vector2>(); foreach (var p in route) pts.Add(local(p.x, p.y));
                td.Line(pts, Ui.MINT, 4);
            }
            foreach (var c in g.population.cars)
                if (c.role == "police" && !c.dead)
                {
                    var p = local(c.x, c.z); td.Ellipse(p.x - 2, p.y - 2, p.x + 2, p.y + 2, Ui.PINK);
                }
            tile = tile.Rotate(g.camYaw);
            double half = side * .69;
            tile = tile.Crop(PyRound(side - half), PyRound(side - half), PyRound(side + half), PyRound(side + half)).Resize(size, size, PilImage.Filter.Bilinear);
            d.Ellipse(cx - radius - 4, cy - radius - 4, cx + radius + 4, cy + radius + 4, Ui.INK, Ui.CREAM, 2);
            img.Paste(tile, cx - radius, cy - radius, mask);
            double yaw = g.camYaw * Math.PI / 180, m = radius * SCALE / half;
            var destination = g.Destination;
            foreach (var (p, label, tint) in Pins(g))
            {
                double dx = p.x - px, dz = p.y - pz, xx = (dx * Math.Cos(yaw) - dz * Math.Sin(yaw)) * m, yy = -(dx * Math.Sin(yaw) + dz * Math.Cos(yaw)) * m;
                double length = Math.Sqrt(xx * xx + yy * yy);
                if (length > 69)
                {
                    if (destination == null || !p.Equals(destination.Value)) continue;
                    xx *= 66 / length; yy *= 66 / length;
                }
                float ex = (float)(cx + xx), ey = (float)(cy + yy);
                d.Ellipse(ex - 7, ey - 7, ex + 7, ey + 7, tint, Ui.INK);
                Ui.Text(d, ex, ey, label, 10, Ui.DEEP, true, true, "mm");
            }
            Ui.Arrow(d, cx, cy, (g.car != null ? g.car.yaw : g.yaw) - g.camYaw, 10, Ui.CREAM);
            float nx = (float)(-Math.Sin(yaw) * 67), ny = (float)(-Math.Cos(yaw) * 67);
            Ui.Text(d, cx + nx, cy + ny, "N", 11, Ui.WHITE, true, true, "mm");
            Ui.Text(d, cx, Ui.H - 20, District(px, pz).ToUpperInvariant(), 11, Ui.CREAM, true, true, "mm");
        }

        static readonly (string key, string name)[] PLACES =
        {
            ("1", "Dispatch phone"), ("2", "Gulf Arms"), ("3", "Repair garage"), ("4", "Salt House"), ("5", "9 Eleven / Ocean Drive"),
            ("6", "Palma Pier"), ("7", "Mariposa clothing"), ("8", "9 Eleven / Salt Flats"), ("9", "9 Eleven / Palmetto"), ("0", "9 Eleven / Port"),
        };

        public void Full(County g, PilImage img, PilDraw d)
        {
            d.Rectangle(0, 0, Ui.W, Ui.H, Ui.DEEP);
            Ui.Text(d, 42, 27, "County atlas", 44, Ui.CREAM, bold: true);
            Ui.Track(d, 46, 91, "SUNDOWN COUNTY  /  STREET DIRECTORY", 11, 2);
            int mapH = 465, mapW = PyRound(mapH * image.w / (double)image.h);
            int bx = 41 + FloorDiv(765 - mapW, 2); int bx1 = bx + mapW, by0 = 126, by1 = 126 + mapH;
            // The resized atlas is the same every frame; the original resampled it on each redraw.
            if (view == null || view.w != bx1 - bx || view.h != by1 - by0) view = image.Resize(bx1 - bx, by1 - by0, PilImage.Filter.Lanczos);
            img.Paste(view, bx, by0);
            Vector2 xy(Vector2 p)
            {
                var q = XY(p.x, p.y);
                return new Vector2((float)(bx + q.x * view.w / (double)image.w), (float)(by0 + q.y * view.h / (double)image.h));
            }
            var route = Route(g);
            if (route.Count > 0)
            {
                var pts = new List<Vector2>(); foreach (var p in route) pts.Add(xy(p));
                d.Line(pts, Ui.MINT, 3);
            }
            foreach (var (p, label, tint) in Pins(g))
            {
                var q = xy(p); d.Ellipse(q.x - 9, q.y - 9, q.x + 9, q.y + 9, tint, Ui.INK, 2); Ui.Text(d, q.x, q.y, label, 12, Ui.DEEP, true, true, "mm");
            }
            var me = xy(g.pos); Ui.Arrow(d, me.x, me.y, g.car != null ? g.car.yaw : g.yaw, 11, Ui.CREAM);
            for (int i = 0; i < PLACES.Length; i++)
            {
                int y = 160 + i * 27; Ui.Text(d, 851, y, PLACES[i].key, 16, Ui.MINT, true, true); Ui.Text(d, 879, y, PLACES[i].name, 15, Ui.CREAM);
            }
            Ui.Text(d, 850, 132, "SET GPS", 12, Ui.MUTED, true, true);
            Ui.Text(d, 850, 451, "Current district", 13, Ui.MUTED, true);
            Ui.Text(d, 850, 473, District(g.pos.x, g.pos.y), 22, Ui.CREAM, bold: true);
            Ui.Text(d, 850, 528, "Contracts cleared", 13, Ui.MUTED, true);
            Ui.Text(d, 850, 551, g.completed.Count + " / " + Missions.JOBS.Length, 29, Ui.MINT, true);
            Ui.Text(d, 43, 611, "M / ESC   RETURN TO CITY", 13, Ui.CREAM, true);
        }
    }

    /// <summary>missions_hud.HUD: the keyboard/mouse-driven interface, drawn at 12 Hz into one RGBA overlay.</summary>
    public sealed class HUD
    {
        public const int W = Ui.W, H = Ui.H;
        readonly County g; readonly Atlas atlas;
        readonly Texture2D tex; readonly PilImage frame = new PilImage(W, H, "RGBA");
        readonly List<((float a, float b, float c, float e) box, string action)> hot = new List<((float, float, float, float), string)>();
        public float acc = 1; public int selection;
        readonly PilImage titleLayer;

        public HUD(County g)
        {
            this.g = g; atlas = new Atlas(g.world);
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { name = "county interface", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            frame.WriteTo(tex);
            g.renderer.SetOverlay(tex);
            titleLayer = TitleLayer();
        }

        /// <summary>Batch captures of plain world views detach the interface overlay.</summary>
        public void Attach(bool on) => g.renderer.SetOverlay(on ? tex : null);

        static PilImage TitleLayer()
        {
            var im = new PilImage(W, H, "RGBA"); var d = new PilDraw(im);
            for (int x = 0; x < 690; x++)
            {
                int a = PyRound(232 * (1 - Math.Pow(x / 690.0, 1.6)));
                d.Line(x, 0, x, H, (21, 27, 46, a));
            }
            // Typeset the logotype on its own layer so the italic slant is resolution independent.
            var badge = new PilImage(520, 121, "RGBA"); var bd = new PilDraw(badge);
            var face = Ui.Font(78, bold: true);
            bd.Text(10, 14, "SUNDOWN", face, "#cc7182", "la", 2, "#5b465e");
            bd.Text(8, 8, "SUNDOWN", face, Ui.CREAM, "la", 1, Ui.CREAM);
            badge = badge.TransformAffineBicubic(badge.w, badge.h, new[] { 1, .16, -17, 0, 1, 0 });
            im.AlphaComposite(badge, 48, 143);
            Ui.Track(d, 68, 248, "C O U N T Y", 27, 6, Ui.GOLD);
            d.Line(68, 300, 398, 300, "#b18589", 1);
            Ui.Track(d, 68, 113, "MIRAMAR  •  LEONIDA COAST", 12, 2, Ui.MINT);
            Ui.Text(d, 68, 331, "A city at the end of the dial.", 22, Ui.WHITE);
            Ui.Text(d, 68, 369, "Five street contracts and five multi-stage heists.", 15, Ui.MUTED);
            Ui.Text(d, 67, 594, "DOOR 28    /    BUILD 08", 13, Ui.GOLD, true);
            return im;
        }

        void Button(PilDraw d, float x, float y, float w, float h, string label, string action, bool selected = false)
        {
            Ink bg = selected ? Ui.MINT : new Ink(35, 46, 64, 239), fg = selected ? Ui.DEEP : Ui.CREAM;
            d.RoundedRectangle(x, y, x + w, y + h, 6, bg, selected ? Ui.MINT : Ui.LINE, 1);
            Ui.Text(d, x + 17, y + h / 2, label, 16, fg, bold: true, anchor: "lm"); hot.Add(((x, y, x + w, y + h), action));
        }

        public string ActionAt(float x, float y)
        {
            foreach (var ((a, b, c, e), action) in hot)
                if (a <= x && x <= c && b <= y && y <= e) return action;
            return null;
        }

        void Wheel(PilDraw d)
        {
            float cx = W / 2f, cy = H / 2f; int n = Combat.WEAPONS.Length;
            float arc = 360f / n;
            for (int i = 0; i < n; i++)
            {
                float angle = -90 + i * arc; bool chosen = i == g.wheelSelected;
                d.Pieslice(cx - 162, cy - 162, cx + 162, cy + 162, angle - arc / 2 + 2, angle + arc / 2 - 2, chosen ? new Ink(77, 121, 126, 242) : Ui.INK, chosen ? Ui.MINT : Ui.LINE, 2);
                double a = angle * Math.PI / 180; float x = (float)(cx + Math.Cos(a) * 110), y = (float)(cy + Math.Sin(a) * 110);
                Ui.Icon(d, x, y, i, 1.12f, i == 4 && !g.ownsShotgun ? Ui.MUTED : Ui.CREAM);
                Ui.Text(d, x, y + 27, (i + 1).ToString(), 13, Ui.MINT, true, true, "mm");
            }
            d.Ellipse(cx - 61, cy - 61, cx + 61, cy + 61, Ui.DEEP, Ui.LINE, 2);
            Ui.Text(d, cx, cy - 7, Combat.WEAPONS[g.wheelSelected].ToUpperInvariant().Replace("ASSAULT ", "").Replace("ROCKET ", ""), 12, Ui.CREAM, true, true, "mm");
            string quantity = g.wheelSelected == 4 && !g.ownsShotgun ? "LOCKED" : g.wheelSelected != 0 ? g.combat.ammo[g.wheelSelected].ToString() : "∞";
            Ui.Text(d, cx, cy + 16, quantity, 16, Ui.MINT, true, true, "mm");
        }

        void DrivingHud(PilDraw d)
        {
            float x = W - 35, y = H - 99; var car = g.car;
            d.RoundedRectangle(x - 228, y - 38, x, y + 63, 8, Ui.INK);
            Ui.Text(d, x - 17, y - 22, car.name.ToUpperInvariant(), 12, Ui.MINT, true, true, "ra");
            Ui.Text(d, x - 72, y + 31, PyRound(Mathf.Abs(car.speed) * 3.6).ToString("000", CultureInfo.InvariantCulture), 38, Ui.CREAM, true, true, "rs");
            Ui.Text(d, x - 17, y + 29, "KM/H", 14, Ui.MUTED, true, true, "rs");
            d.Rectangle(x - 209, y + 45, x - 20, y + 49, "#4b5164");
            d.Rectangle(x - 209, y + 45, x - 209 + 189 * Mathf.Max(0, car.hp / car.maxHp), y + 49, Ui.GOLD);
        }

        void Play(PilImage img, PilDraw d)
        {
            atlas.Radar(g, img, d);
            d.RoundedRectangle(W - 248, 25, W - 28, 122, 8, Ui.INK);
            Ui.Text(d, W - 231, 37, "CASH", 11, Ui.MUTED, true, true);
            Ui.Text(d, W - 44, 34, "$" + g.cash.ToString("#,0", CultureInfo.InvariantCulture), 24, Ui.CREAM, true, true, "ra");
            var bars = new[] { ("HP", g.health, Ui.MINT), ("AR", g.vestOn ? g.armor : 0f, (Ink)"#8fbded"), ("ST", g.provisions.stamina, g.provisions.boost != 0 ? Ui.GOLD : (Ink)"#a8ce85") };
            for (int j = 0; j < bars.Length; j++)
            {
                var (name, value, col) = bars[j];
                int yy = 75 + j * 17; Ui.Text(d, W - 231, yy - 4, name, 11, Ui.WHITE, true, true);
                d.Rectangle(W - 201, yy, W - 45, yy + 5, "#495265");
                if (value > 0) d.Rectangle(W - 201, yy, W - 201 + 156 * Mathf.Min(value, 100) / 100, yy + 5, col);
            }
            int stars = g.wanted.Stars;
            if (stars != 0)
            {
                d.RoundedRectangle(W - 235, 134, W - 28, 173, 6, Ui.INK);
                for (int k = 0; k < 5; k++) Ui.Star(d, W - 209 + k * 36, 153, 11, k < stars ? Ui.PINK : (Ink)"#566076");
                if (g.wanted.quiet > 2) Ui.Text(d, W - 31, 181, "LOSING THE TAIL", 11, Ui.MINT, true, true, "ra");
            }
            if (g.car != null) DrivingHud(d);
            else
            {
                int slot = g.combat.slot;
                d.RoundedRectangle(W - 205, H - 82, W - 28, H - 27, 7, Ui.INK);
                if (g.provisions.equipped)
                {
                    d.RoundedRectangle(W - 182, H - 65, W - 160, H - 43, 3, Ui.CREAM);
                    d.Rectangle(W - 182, H - 57, W - 160, H - 48, "#b86e62");
                }
                else Ui.Icon(d, W - 175, H - 55, slot, .87f, Ui.MINT);
                Ui.Text(d, W - 44, H - 68, g.provisions.equipped ? "Cigarettes" : Combat.WEAPONS[slot], 14, Ui.CREAM, bold: true, anchor: "ra");
                string load = g.provisions.equipped ? g.provisions.pack + " LEFT" : slot != 0 ? g.combat.ammo[slot] + (slot == 4 ? " SHELLS" : " ROUNDS") : "MELEE";
                Ui.Text(d, W - 44, H - 47, load, 11, Ui.MUTED, true, anchor: "ra");
                if (g.aiming || g.combat.recoil > .05f)
                {
                    int x = W / 2, y = H / 2, gap = 4 + (int)(g.combat.recoil * 8);
                    foreach (var (sx, sy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        d.Line(x + sx * gap, y + sy * gap, x + sx * (gap + 7), y + sy * (gap + 7), Ui.WHITE, 2);
                    if (g.combat.hitmarker > 0)
                        foreach (int a in new[] { -1, 1 })
                            foreach (int b in new[] { -1, 1 }) d.Line(x + 5 * a, y + 5 * b, x + 10 * a, y + 10 * b, Ui.PINK, 2);
                }
                float progress = float.MinValue; foreach (var mk in g.markets) progress = Mathf.Max(progress, mk.progress);
                if (progress > 0)
                {
                    int x = W / 2, y = H / 2 + 46;
                    d.RoundedRectangle(x - 64, y - 9, x + 64, y + 16, 4, Ui.INK);
                    Ui.Text(d, x, y - 1, "REGISTER", 10, Ui.GOLD, true, true, "mm");
                    d.Rectangle(x - 51, y + 8, x + 51, y + 11, Ui.LINE);
                    d.Rectangle(x - 51, y + 8, x - 51 + 102 * Mathf.Min(1, progress / CornerStore.HANDOFF), y + 11, Ui.GOLD);
                }
            }
            var job = g.missions;
            if (job.active != null)
            {
                d.RoundedRectangle(26, 26, 523, 105, 7, Ui.INK);
                Ui.Text(d, 42, 37, Missions.JOBS[job.active.Value].name.ToUpperInvariant(), 13, Ui.MINT, true, true);
                if (job.timeLeft != null)
                {
                    int seconds = Math.Max(0, (int)Math.Ceiling(job.timeLeft.Value));
                    Ui.Text(d, 505, 37, $"{seconds / 60}:{seconds % 60:00}", 13, Ui.GOLD, true, true, "ra");
                }
                string message = job.heist != null && job.heist.MissingCar ? "Return to the marked " + job.heist.car.name + "." : job.instruction;
                Ui.Text(d, 42, 64, message, 14, Ui.WHITE);
            }
            else Ui.Text(d, 29, 24, "SUNDOWN  /  COUNTY", 15, Ui.CREAM, true, true);
            if (g.clock < g.subtitleUntil && g.mode == "play")
            {
                float half = Ui.Font(19, bold: true).TextLength(g.subtitle) / 2 + 19;
                d.RoundedRectangle(W / 2f - half, H - 129, W / 2f + half, H - 91, 6, Ui.DEEP);
                Ui.Text(d, W / 2f, H - 111, g.subtitle, 19, Ui.CREAM, bold: true, anchor: "mm");
            }
            if (!string.IsNullOrEmpty(g.prompt) && g.mode == "play")
            {
                float width = Ui.Font(14, true, true).TextLength(g.prompt) + 36;
                float x = W / 2f - width / 2; d.RoundedRectangle(x, H - 66, x + width, H - 30, 6, Ui.INK, Ui.LINE);
                Ui.Text(d, W / 2f, H - 48, g.prompt, 14, Ui.CREAM, true, true, "mm");
            }
            if (g.toastTime > 0 && g.mode == "play")
            {
                float width = Mathf.Min(840, Ui.Font(17, bold: true).TextLength(g.toast) + 50), x = (W - width) / 2;
                d.RoundedRectangle(x, 128, x + width, 166, 8, Ui.DEEP, Ui.LINE);
                Ui.Text(d, W / 2f, 147, g.toast, 17, Ui.MINT, bold: true, anchor: "mm");
            }
            if (g.damageFlash > .05f)
                d.Rectangle(3, 3, W - 4, H - 4, null, new Ink(255, 109, 121, PyRound(160 * g.damageFlash)), 4);
            if (g.respawnTime > 0) Ui.Text(d, W / 2f, H / 2f, "WASHED OUT", 45, Ui.CREAM, bold: true, anchor: "mm");
        }

        void Menu(PilImage img, PilDraw d)
        {
            string mode = g.mode;
            if (mode == "title")
            {
                img.AlphaComposite(titleLayer);
                Button(d, 68, 424, 286, 47, "Enter the county     ↵", "start", true);
                Button(d, 68, 484, 196, 39, "Field guide", "help");
                Button(d, 835, 566, 270, 42, g.display.wanted ? "Windowed    F11" : "Fullscreen    F11", "fullscreen");
                if (File.Exists(g.home.path)) Button(d, 68, 539, 286, 39, "Load Salt House tape    L", "home_load");
                return;
            }
            if (mode == "clothing")
            {
                var shop = g.wardrobe; var group = Outfits.CATALOG[shop.page];
                d.RoundedRectangle(30, 28, 469, 613, 12, Ui.DEEP, Ui.LINE, 2);
                Ui.Track(d, 57, 53, "MARIPOSA  /  MIRAMAR", 12, 2, Ui.MINT);
                Ui.Text(d, 54, 78, "Fitting room", 37, Ui.CREAM, bold: true);
                Ui.Text(d, 57, 135, "Wallet   $" + g.cash, 16, Ui.GOLD, true);
                Button(d, 54, 176, 49, 36, "←", "outfit_prev");
                Button(d, 389, 176, 49, 36, "→", "outfit_next");
                Ui.Text(d, 247, 194, Outfits.GROUPS[shop.page], 20, Ui.CREAM, bold: true, anchor: "mm");
                for (int i = 0; i < group.Length; i++)
                {
                    var (key, label, price) = group[i];
                    string tag = shop.equipped[shop.page] == key ? "Wearing" : shop.owned.Contains(key) || key == "" ? "Owned" : "$" + price;
                    Button(d, 54, 234 + i * 42, 384, 35, $"{i + 1}   {label}    {tag}", "wear_" + i, selection == i);
                }
                Ui.Text(d, 55, 555, string.IsNullOrEmpty(g.storeMessage) ? "↑ ↓  TRY ON    ENTER  WEAR / BUY" : g.storeMessage, 12, Ui.MINT, true);
                Ui.Text(d, 55, 578, "← →  CATEGORY       ESC  LEAVE", 12, Ui.MUTED, true);
                return;
            }
            if (mode == "map") { atlas.Full(g, img, d); return; }
            d.Rectangle(0, 0, W, H, new Ink(16, 22, 39, 202));
            if (mode == "help")
            {
                d.RoundedRectangle(112, 31, 1041, 615, 11, Ui.DEEP, Ui.LINE);
                Ui.Track(d, 148, 60, "FIELD GUIDE", 12, 3);
                Ui.Text(d, 149, 84, "Controls", 33, Ui.CREAM, bold: true);
                for (int i = 0; i < Ui.GUIDE.Length; i++)
                {
                    var (action, key, desc) = Ui.GUIDE[i]; int y = 134 + i * 29;
                    if (i % 2 == 0) d.Rectangle(144, y - 2, 1004, y + 26, "#263348");
                    Ui.Text(d, 155, y + 1, action, 12, Ui.MINT, true, true);
                    Ui.Text(d, 372, y, key, 14, Ui.CREAM, bold: true); Ui.Text(d, 600, y, desc, 14, Ui.MUTED);
                }
                Button(d, 148, 554, 138, 39, "Back  /  Esc", "back", true); return;
            }
            d.RoundedRectangle(185, 80, 967, 570, 11, Ui.DEEP, Ui.LINE, 2);
            int x = 229; Ui.Track(d, x, 113, "SUNDOWN COUNTY   /   MIRAMAR", 12, 2);
            if (mode == "dispatch")
            {
                int page = selection / 5;
                Ui.Text(d, x, 149, page != 0 ? "Heist desk" : "Street contracts", 38, Ui.CREAM, bold: true);
                Button(d, 715, 152, 198, 35, page != 0 ? "Street contracts  ←" : "Heist desk  →", "board");
                Ui.Text(d, x, 208, Missions.JOBS[selection].contact + "   /   " + Missions.JOBS[selection].tagline, 14, Ui.MUTED);
                for (int row = 0; row < 5 && page * 5 + row < Missions.JOBS.Length; row++)
                {
                    int i = page * 5 + row; var j = Missions.JOBS[i]; int yy = 249 + row * 51;
                    string txt = $"{(i + 1) % 10}    {j.name}" + (g.completed.Contains(i) ? "    ✓" : "");
                    Button(d, x, yy, 690, 43, txt, "job" + i, selection == i);
                    Ui.Text(d, 899, yy + 21, "$" + j.reward, 15, selection == i ? Ui.DEEP : Ui.GOLD, true, true, "rm");
                }
                Ui.Text(d, x, 525, "← →  DESK       ↑ ↓  SELECT       ENTER  ACCEPT       ESC  HANG UP", 12, Ui.MUTED, true);
            }
            else if (mode == "safehouse")
            {
                Ui.Text(d, x, 149, "Salt House", 41, Ui.CREAM, bold: true);
                Ui.Text(d, x, 208, "Tape desk  /  wallet, loadout, cleared jobs and the car parked outside.", 15, Ui.MUTED);
                string note = g.missions.heist != null ? "The current heist stage will be recorded."
                    : g.missions.active != null ? "The active street contract will restart from its briefing."
                    : "Your next session can start here with the recorded tape.";
                Ui.Text(d, x, 241, note, 15, Ui.GOLD);
                var options = g.home.Options();
                for (int i = 0; i < options.Count; i++) Button(d, x, 293 + i * 57, 635, 43, (i + 1) + "    " + options[i].label, options[i].action, selection == i);
                Ui.Text(d, x, 512, string.IsNullOrEmpty(g.home.message) ? "PARK A CAR OUTSIDE IN THE MARKED BAY TO RECORD IT" : g.home.message, 12, Ui.MINT, true);
            }
            else if (mode == "tuner")
            {
                var run = g.missions.heist; int goal = run.Current.dial[run.dialStep];
                Ui.Text(d, x, 149, "Signal console", 40, Ui.CREAM, bold: true);
                Ui.Text(d, x, 211, "Turn the dial to the requested band and lock each tone.", 16, Ui.MUTED);
                Ui.Track(d, x, 264, "REQUESTED   " + Heists.CHANNELS[goal], 14, 2, Ui.GOLD);
                Ui.Text(d, 905, 265, $"{run.dialStep + 1} / {run.Current.dial.Length}", 16, Ui.MINT, true, true, "ra");
                Ink[] colors = { "#f99a99", "#88d8c8", "#b7afed", "#efc181" };
                for (int i = 0; i < Heists.CHANNELS.Length; i++)
                {
                    int xx = x + i * 170; bool active = i == run.channel;
                    d.RoundedRectangle(xx, 310, xx + 153, 381, 6, active ? colors[i] : (Ink)"#263348", colors[i], 2);
                    Ui.Text(d, xx + 76, 346, Heists.CHANNELS[i], 18, active ? Ui.DEEP : colors[i], true, true, "mm");
                }
                Button(d, x, 425, 138, 40, "←  Lower", "tune_left");
                Button(d, x + 153, 425, 150, 40, "Higher  →", "tune_right");
                Button(d, x + 330, 425, 225, 40, "Lock tone    ↵", "tune_enter", true);
                Ui.Text(d, x, 514, "← →  TUNE       ENTER  LOCK       ESC  STEP AWAY", 12, Ui.MUTED, true);
            }
            else if (mode == "groceries")
            {
                Ui.Text(d, x, 140, "9 Eleven", 39, Ui.CREAM, bold: true);
                Ui.Text(d, x, 198, g.provisions.market.site.name + "   /   Wallet $" + g.cash, 17, Ui.GOLD, true);
                string[] notes = { "Drink now  /  +5 HP, +9 stamina", "Eat now  /  +8 HP", "Pocket 5  /  Equip with 6" };
                for (int i = 0; i < Provisions.GOODS.Length; i++)
                {
                    var (_, name, price) = Provisions.GOODS[i]; int y = 242 + i * 67;
                    Button(d, x, y, 690, 51, $"{i + 1}   {name}    ${price}", "grocer_" + i, selection == i);
                    Ui.Text(d, x + 672, y + 25, notes[i], 13, selection == i ? Ui.DEEP : Ui.MINT, true, anchor: "rm");
                }
                Ui.Text(d, x, 495, string.IsNullOrEmpty(g.storeMessage) ? "ENTER  BUY      ESC  LEAVE" : g.storeMessage, 13, Ui.MINT, true);
            }
            else if (mode == "shop")
            {
                Ui.Text(d, x, 141, "Gulf Arms", 38, Ui.CREAM, bold: true);
                Ui.Text(d, x, 195, "Wallet  /  $" + g.cash, 18, Ui.GOLD, true);
                for (int i = 0; i < County.stock.Length; i++)
                    Button(d, x, 230 + i * 45, 690, 38, (i + 1) + "    " + County.stock[i].label, "buy" + i, selection == i);
                Ui.Text(d, x, 530, string.IsNullOrEmpty(g.storeMessage) ? "ESC   LEAVE COUNTER" : g.storeMessage, 13, Ui.MINT, true);
            }
            else if (mode == "result")
            {
                var m = g.missions;
                Ui.Track(d, x, 173, m.resultHeading, 14, 3, Ui.GOLD);
                Ui.Text(d, x, 209, Missions.JOBS[m.last].name, 41, Ui.CREAM, bold: true);
                Ui.Text(d, x, 289, m.result, 19, Ui.WHITE);
                if (m.success) Ui.Text(d, x, 340, "+ $" + Missions.JOBS[m.last].reward, 30, Ui.MINT, true, true);
                Button(d, x, 423, 396, 48, m.success ? "Return to the city    ↵" : "Retry contract    ↵", "result_primary", true);
                if (!m.success) Button(d, x, 489, 280, 38, "Return to free roam", "resume");
            }
            else
            {
                Ui.Text(d, x, 150, "Paused", 46, Ui.CREAM, bold: true);
                var options = g.PauseOptions();
                for (int i = 0; i < options.Count; i++) Button(d, x, 230 + i * 53, 530, 42, options[i].label, options[i].action, selection == i);
            }
        }

        public void Draw(float dt = 0, bool force = false)
        {
            // Letterboxing is static until a pause, resize or mode change invalidates the overlay.
            if (g.mode == "cinematic" && acc < 1 && !force) return;
            acc += dt;
            if (acc < 1 / 12f && !force) return;
            acc = 0; hot.Clear();
            Array.Clear(frame.px, 0, frame.px.Length);
            var img = frame; var d = new PilDraw(img);
            if (g.mode == "play" || g.mode == "wheel")
            {
                Play(img, d);
                if (g.mode == "wheel") Wheel(d);
            }
            else if (g.mode == "cinematic")
            {
                d.Rectangle(0, 0, W, 27, new Ink(16, 17, 18, 255));
                d.Rectangle(0, H - 27, W, H, new Ink(16, 17, 18, 255));
                if (g.missions.dogJob.manualPause)
                    Ui.Text(d, W / 2, H / 2, "PAUSED   /   ESC TO RESUME", 19, Ui.CREAM, true, anchor: "mm");
            }
            else Menu(img, d);
            img.WriteTo(tex);
        }
    }
}
