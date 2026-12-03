using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;
using static SundownCounty.PeopleDetail;

namespace SundownCounty
{
    /// <summary>don_actor.py: Don Culo's articulated cinematic model. Distances are in metres, facing positive Z.</summary>
    public sealed class Don
    {
        const string SKIN_TONE = "cab080", HAIR = "262226", BLUE = "87bfd5", SEAM = "b7dce4", SHADE = "628eae";
        const double TAU = Math.PI * 2;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        /// <summary>piece(): one mesh under a parent. The geometry is built once and shared by later performances.</summary>
        static GameObject Piece(GameObject parent, string name, string key, Action<Batch> draw)
            => Actors.Shared(name + "#don " + key, () => { var m = new Batch(); draw(m); return m; }).CopyTo(parent);

        static void TubePath(Batch m, Vector3[] points, float radius, Tint shade, int mat = PAINT, int sides = 8)
        {
            for (int i = 0; i + 1 < points.Length; i++) m.Tube(points[i], points[i + 1], radius, radius * .94f, shade, mat, sides);
        }

        static void Gown(Batch m)
        {
            Loft(m, 0, 0, new[] { (.48f, .277f, .22f, .0f), (.51f, .29f, .231f, 0f), (.67f, .281f, .225f, .012f),
                (.91f, .262f, .221f, .018f), (1.04f, .255f, .214f, .020f), (1.16f, .282f, .221f, .014f),
                (1.33f, .306f, .207f, 0f), (1.39f, .29f, .179f, -.005f), (1.43f, .176f, .126f, -.007f) }, BLUE, PAINT, 28);
            m.Tube(V(0, 1.36f, 0), V(0, 1.52f, .008f), .104f, .093f, SKIN_TONE, SKIN, 15);
            var rings = new[] { (.98, .26, .22, .02), (1.16, .282, .221, .014), (1.33, .306, .207, 0.0), (1.39, .29, .179, -.005), (1.43, .176, .126, -.007) };
            Vector3 cloth(double x, double y, double lift = .007)
            {
                for (int k = 0; k + 1 < rings.Length; k++)
                {
                    var (y0, w0, d0, c0) = rings[k]; var (y1, w1, d1, c1) = rings[k + 1];
                    if (y <= y1)
                    {
                        double f = Math.Max(0, (y - y0) / (y1 - y0)), w = w0 + (w1 - w0) * f, d = d0 + (d1 - d0) * f;
                        return V(x, y, c0 + (c1 - c0) * f + d * Math.Sqrt(Math.Max(.04, 1 - Math.Pow(x / w, 2))) + lift);
                    }
                }
                return V(x, y, .13 + lift);
            }
            // Tailor the neckline to the loft, leaving an actual V of skin between both terry lapels.
            for (int i = 0; i < 14; i++)
            {
                double u = i / 14.0, v = (i + 1) / 14.0;
                (Vector3, Vector3) line(double t)
                {
                    double y = 1.229 + t * .199;
                    return (cloth(.009 - .115 * t, y, .013), cloth(.013 + .093 * t, y, .013));
                }
                var (a, b) = line(u); var (c, d) = line(v);
                m.Quad(a, b, d, c, SKIN_TONE, SKIN);
            }
            foreach (var (x0, y0, x1, y1, width) in new[] { (.132, 1.426, -.145, .992, .052), (-.132, 1.426, .035, 1.193, .048) })
            {
                for (int i = 0; i < 21; i++)
                {
                    double u = i / 21.0, v = (i + 1) / 21.0;
                    double ax = x0 + (x1 - x0) * u, ay = y0 + (y1 - y0) * u, bx = x0 + (x1 - x0) * v, by = y0 + (y1 - y0) * v;
                    m.Quad(cloth(ax - width * .5, ay, .017), cloth(ax + width * .5, ay, .017),
                           cloth(bx + width * .5, by, .017), cloth(bx - width * .5, by, .017), "b3d7e2");
                    m.Tube(cloth(ax - width * .47, ay, .020), cloth(bx - width * .47, by, .020), .004f, .004f, "5e93af", PAINT, 5);
                }
            }
            TubePath(m, new[] { V(-.130f, .974f, .222f), V(-.160f, .771f, .211f), V(-.174f, .509f, .201f) }, .008f, SHADE);
            Loft(m, 0, .012f, new[] { (.981f, .263f, .223f, .005f), (1.001f, .269f, .23f, .006f), (1.059f, .266f, .225f, .006f),
                (1.069f, .261f, .217f, .007f) }, SHADE, PAINT, 26);
            Oval(m, -.073f, 1.02f, .239f, .062f, .038f, .044f, SEAM, PAINT, 12);
            foreach (int i in new[] { -1, 1 })
            {
                TubePath(m, new[] { V(-.073f, 1.01f, .263f), V(-.067f + .048f * i, .886f, .271f), V(-.057f + .077f * i, .768f + .043f * i, .268f) }, .023f, "8dafc4");
                for (int j = 0; j < 2; j++) m.Tube(V(i * .174f, .76f + j * .019f, .200f), V(i * .244f, .78f + j * .019f, .147f), .009f, .009f, SEAM, PAINT, 6);
            }
            for (int k = 0; k < 12; k++)
            {
                double a = k * TAU / 12 + .16;
                TubePath(m, new[] { V(.29 * Math.Sin(a), .513, .23 * Math.Cos(a)), V(.273 * Math.Sin(a), .60, .228 * Math.Cos(a)) }, .004f, SEAM, PAINT, 4);
            }
        }

        /// <summary>Flat incisal edges and rounded corners follow one shallow dental arch. The lower row lives on the moving mandible.
        /// Owner adjustment: the rows are shorter, narrower, set back behind the lip line and a muted ivory, so they read only
        /// when Don opens his mouth instead of as a bright white bar.</summary>
        static void ToothRow(Batch m, bool upper)
        {
            double[] widths = upper ? new[] { .0180, .0158, .0134 } : new[] { .0150, .0145, .0128 };
            double[] heights = { .0118, .0112, .0100 };
            foreach (int side in new[] { -1, 1 })
            {
                double offset = .00045;
                for (int i = 0; i < widths.Length; i++)
                {
                    double width = widths[i];
                    double x = side * (offset + width / 2); offset += width + .00075;
                    double z = (upper ? .182 : .108) - .006 * Math.Pow(Math.Abs(x) / .052, 1.7);
                    double edge = (upper ? .081 : .039) + (upper ? .0011 * i : -.0006 * i);
                    double height = upper ? heights[i] : -.0072;
                    double root = edge + height;
                    // A shallow shoulder catches light without a dark division between every tooth.
                    var rows = new[] { (edge, width * .35), (edge + height * .09, width * .46), (edge + height * .21, width * .49), (root, width * .46) };
                    for (int r = 0; r + 1 < rows.Length; r++)
                    {
                        var (a, wa) = rows[r]; var (b, wb) = rows[r + 1];
                        m.Quad(V(x - wa, a, z), V(x + wa, a, z), V(x + wb, b, z - .0007), V(x - wb, b, z - .0007),
                               upper ? "cdbd9f" : "b8a78a", PAINT, null, new Vector3(0, 0, 1));
                    }
                }
            }
        }

        static void Face(Batch m)
        {
            // Open front below the nose. A separate mandible moves beneath the upper lip.
            Loft(m, 0, 0, new[] { (.004f, .091f, .094f, -.022f), (.045f, .126f, .123f, -.012f), (.106f, .155f, .143f, 0f),
                (.185f, .171f, .157f, 0f), (.258f, .166f, .149f, -.006f), (.309f, .145f, .134f, -.018f),
                (.34f, .090f, .087f, -.022f) }, SKIN_TONE, SKIN, 28);
            foreach (int s in new[] { -1, 1 })
            {
                Oval(m, s * .157f, .148f, -.004f, .034f, .055f, .029f, SKIN_TONE, SKIN);
                Oval(m, s * .178f, .149f, .012f, .010f, .031f, .015f, "aa8769", SKIN, 12);
                Oval(m, s * .090f, .134f, .101f, .063f, .045f, .029f, "c4a37a", SKIN);
            }
            Oval(m, 0, .167f, .148f, .035f, .064f, .032f, "c7a379", SKIN);
            Oval(m, 0, .138f, .181f, .045f, .026f, .036f, "cfaf80", SKIN);
            foreach (int s in new[] { -1, 1 })
            {
                Oval(m, s * .040f, .133f, .168f, .024f, .017f, .023f, "c1a17a", SKIN);
                Oval(m, s * .034f, .126f, .189f, .012f, .005f, .005f, "785d49", SKIN, 10);
            }
            // Moustache droops at each corner and parts under the nose.
            foreach (int s in new[] { -1, 1 })
            {
                var pts = new[] { V(s * .007f, .113f, .173f), V(s * .045f, .115f, .179f), V(s * .077f, .109f, .161f), V(s * .099f, .086f, .142f) };
                for (int j = 0; j + 1 < pts.Length; j++) m.Tube(pts[j], pts[j + 1], j == 0 ? .012f : .015f, j == 2 ? .007f : .015f, HAIR, PAINT, 10);
                for (int k = 0; k < 4; k++)
                    m.Tube(V(s * (.024f + k * .014f), .120f, .172f - k * .0015f), V(s * (.034f + k * .014f), .103f - k * .0016f, .173f - k * .0024f), .003f, .002f, "443936", PAINT, 5);
            }
            ToothRow(m, true);
            // Hair cap, temple locks and a tied low ponytail.
            Loft(m, 0, -.026f, new[] { (.218f, .165f, .139f, 0f), (.264f, .174f, .151f, 0f), (.307f, .160f, .137f, 0f),
                (.343f, .120f, .096f, 0f), (.352f, .028f, .024f, 0f) }, HAIR, PAINT, 24);
            Oval(m, 0, .175f, -.114f, .150f, .159f, .077f, HAIR);
            foreach (int s in new[] { -1, 1 })
            {
                Oval(m, s * .142f, .203f, -.022f, .035f, .097f, .10f, HAIR);
                TubePath(m, new[] { V(s * .154f, .231f, .050f), V(s * .147f, .171f, .092f), V(s * .148f, .129f, .076f) }, .014f, "31292b");
            }
            Oval(m, 0, .096f, -.183f, .083f, .079f, .066f, HAIR);
            m.Tube(V(0, .080f, -.217f), V(0, .037f, -.222f), .062f, .058f, "914d3d", PAINT, 12);
        }

        static void Hat(Batch m)
        {
            // Fine concentric straw braid and a red grosgrain band.
            Loft(m, 0, 0, new[] { (.294f, .148f, .14f, -.008f), (.307f, .290f, .263f, -.002f), (.317f, .310f, .275f, 0f),
                (.328f, .304f, .272f, 0f), (.339f, .234f, .204f, 0f), (.345f, .172f, .154f, -.005f),
                (.427f, .150f, .13f, -.003f), (.467f, .114f, .101f, 0f), (.473f, .068f, .062f, 0f) }, "e3b253", PAINT, 42);
            m.Tube(V(0, .469f, 0), V(0, .473f, 0), .078f, .075f, "d9a653", PAINT, 28);
            for (int j = 0; j < 4; j++)
            {
                double rr = .193 + j * .030, dd = .168 + j * .029, y = .341 - j * .0034;
                for (int k = 0; k < 36; k++)
                {
                    double a = k * TAU / 36, b = (k + 1) * TAU / 36;
                    m.Tube(V(rr * Math.Sin(a), y, dd * Math.Cos(a)), V(rr * Math.Sin(b), y, dd * Math.Cos(b)), .0027f, .0025f, "d19943", PAINT, 4, false);
                }
            }
            Loft(m, 0, -.005f, new[] { (.344f, .175f, .158f, 0f), (.351f, .177f, .159f, 0f), (.385f, .166f, .148f, 0f), (.39f, .164f, .146f, 0f) }, "b94537", PAINT, 36);
            m.Box(-.164f, .364f, .010f, .033f, .032f, .077f, "9b3c31");
        }

        static void LowerJaw(Batch m)
        {
            Oval(m, 0, 0, .014f, .111f, .044f, .096f, SKIN_TONE, SKIN, 20);
            Oval(m, 0, .021f, .092f, .070f, .016f, .017f, "a0775d", SKIN);
            ToothRow(m, false);
        }

        public static void Bottle(Batch m)
        {
            Loft(m, 0, 0, new[] { (-.145f, .033f, .032f, 0f), (-.140f, .046f, .045f, 0f), (.042f, .046f, .045f, 0f),
                (.069f, .039f, .038f, 0f), (.091f, .022f, .022f, 0f), (.158f, .019f, .019f, 0f),
                (.160f, .024f, .024f, 0f), (.175f, .024f, .024f, 0f) }, "326845", GLASS, 16);
            m.Tube(V(0, .173f, 0), V(0, .176f, 0), .018f, .018f, "284437", PAINT, 12);
            Loft(m, 0, 0, new[] { (-.098f, .0468f, .046f, 0f), (-.037f, .0472f, .0468f, 0f) }, "dcc68a", PAINT, 16);
            Loft(m, 0, 0, new[] { (-.065f, .0474f, .047f, 0f), (-.048f, .0475f, .047f, 0f) }, "9c4c3a", PAINT, 16);
            Loft(m, 0, 0, new[] { (.113f, .020f, .020f, 0f), (.138f, .02f, .02f, 0f) }, "daba72", PAINT, 12);
        }

        static void Eye(Batch m)
        {
            Oval(m, 0, 0, 0, .045f, .025f, .014f, "f3e3cb", PAINT, 16);
            Oval(m, 0, -.001f, .013f, .016f, .020f, .006f, "6b543c", PAINT, 12);
            Oval(m, .001f, -.002f, .017f, .009f, .014f, .004f, "2d2726", PAINT, 12);
            Oval(m, -.003f, .005f, .020f, .003f, .004f, .002f, "fff0ce", PAINT, 8);
        }

        static void Leg(Batch m)
        {
            m.Tube(V(0, .55f, 0), V(0, .089f, 0), .084f, .052f, SKIN_TONE, SKIN, 12);
            Oval(m, 0, .058f, .063f, .080f, .047f, .154f, SKIN_TONE, SKIN);
            Oval(m, 0, .027f, .066f, .087f, .024f, .164f, "a33e3a", RUBBER);
            m.Box(0, .081f, .108f, .161f, .035f, .067f, "cc4b41");
            for (int k = 0; k < 4; k++) Oval(m, (k - 1.5f) * .031f, .064f, .189f - .014f * Mathf.Abs(k - 1), .017f, .018f, .028f, SKIN_TONE, SKIN, 8);
            foreach (float dx in new[] { -.059f, .059f }) m.Tube(V(dx, .078f, .078f), V(dx * .83f, .106f, -.035f), .011f, .012f, "b4443d", PAINT, 6);
        }

        static void Hand(Batch m, int s)
        {
            Oval(m, 0, 0, 0, .050f, .057f, .037f, SKIN_TONE, SKIN, 14);
            for (int k = 0; k < 4; k++)
            {
                float xx = (k - 1.5f) * .019f;
                m.Tube(V(xx, -.032f, .018f), V(xx * 1.05f, -.056f + .005f * Mathf.Abs(k - 1), .042f), .009f, .008f, SKIN_TONE, SKIN, 7);
            }
            m.Tube(V(-s * .033f, -.004f, .027f), V(-s * .054f, -.020f, .047f), .014f, .011f, SKIN_TONE, SKIN, 7);
        }

        public readonly GameObject node, body, head, cavity, jaw, tail, glass;
        readonly List<GameObject> eyes = new List<GameObject>(), brows = new List<GameObject>(), legs = new List<GameObject>();
        readonly List<(GameObject upper, GameObject lower, GameObject palm, GameObject index)> arms = new List<(GameObject, GameObject, GameObject, GameObject)>();
        public float mouthOpen;

        public Don(GameObject parent)
        {
            node = Geo.Node("Don Culo", parent);
            body = Geo.Node("robe and upper body", node);
            Piece(body, "cotton bathrobe", "gown", Gown);
            head = Geo.Node("head", body); head.SetPos(0, 1.435f, .006f);
            Piece(head, "eyesocket, hair and moustache", "face", Face);
            Piece(head, "woven Panama hat", "hat", Hat);
            cavity = Piece(head, "inside of mouth", "cavity", m => Oval(m, 0, 0, 0, .080f, .032f, .013f, "462d2b", SKIN, 20));
            jaw = Piece(head, "moving jaw and lower teeth", "jaw", LowerJaw);
            foreach (int s in new[] { -1, 1 })
            {
                var n = Piece(head, "eye", "eye", Eye); n.SetPos(s * .068f, .205f, .142f); eyes.Add(n);
                n = Piece(head, "brow", "brow" + s, m => m.Tube(V(s * -.035f, 0, .002f), V(s * .043f, .013f, -.008f), .009f, .014f, HAIR, PAINT, 9));
                n.SetPos(s * .070f, .239f, .153f); brows.Add(n);
            }
            tail = Piece(head, "long ponytail", "tail", m => Loft(m, 0, 0, new[] { (-.314f, .016f, .018f, -.043f), (-.26f, .052f, .038f, -.063f),
                (-.16f, .068f, .053f, -.058f), (-.07f, .069f, .053f, -.029f), (0f, .040f, .037f, 0f) }, HAIR, PAINT, 15));
            tail.SetPos(0, .054f, -.212f);
            foreach (int s in new[] { -1, 1 })
            {
                legs.Add(Piece(node, "red shower sandal and leg", "leg", Leg));
                var upper = Piece(body, "loose robe sleeve", "sleeve", m =>
                {
                    m.Tube(V(0, 0, 0), V(0, 0, .96f), .118f, .115f, BLUE, PAINT, 16);
                    m.Tube(V(0, 0, .89f), V(0, 0, 1f), .116f, .119f, SEAM, PAINT, 16);
                });
                var lower = Piece(body, "forearm", "forearm", m => m.Tube(V(0, 0, 0), V(0, 0, 1f), .081f, .045f, SKIN_TONE, SKIN, 14));
                var palm = Piece(body, "hand", "hand" + s, m => Hand(m, s));
                var index = Piece(palm, "pointing index", "index", m => m.Tube(V(-.011f, -.024f, .026f), V(-.011f, -.011f, .153f), .012f, .009f, SKIN_TONE, SKIN, 8));
                index.Hide();
                arms.Add((upper, lower, palm, index));
            }
            glass = Piece(body, "green beer bottle", "bottle", Bottle);
        }

        /// <summary>The posed hand of one arm (0 left, 1 right), for props held outside the shared meshes.</summary>
        public GameObject Palm(int j) => arms[j].palm;

        public void Pose(float t, Vector3 pos, float yaw, float headTurn, Vector3 left, Vector3 right, float level, float step, Vector3? pointTarget, bool held = true,
                         float headPitch = 0)
        {
            node.SetPos(pos); node.SetH(-yaw);
            double pace = Math.Sin(t * 8.9), breathe = Math.Sin(t * 2.48);
            body.SetPos((float)(.016 * Math.Sin(t * 2.95) + step * .022 * pace), (float)(.012 * breathe + step * .026 * Math.Abs(pace)), 0);
            body.SetHpr((float)(2.5 * Math.Sin(t * 2.2)), (float)(-2.2 + 1.8 * breathe + 1.5 * level), (float)(1.1 * Math.Sin(t * 2.6) + step * 1.2 * pace));
            head.SetHpr((float)(-headTurn + 2.2 * Math.Sin(t * 3.1)), (float)(-2.4 + 3.4 * level + 1.7 * breathe + headPitch), (float)(2.4 * Math.Sin(t * 2.36)));
            mouthOpen = level;
            cavity.SetPos(0, .081f - .026f * level, .165f); cavity.SetScale(1, .55f + 1.06f * level, 1);
            jaw.SetPos(0, .064f - .061f * level, .072f - .002f * level); jaw.SetP(4.0f * level);
            tail.SetP((float)(4 * Math.Sin(t * 3.1) + 6 * step)); tail.SetR((float)(3.5 * Math.Sin(t * 2.2)));
            double blink = Math.Max(0, 1 - Math.Abs(Mathx.PyMod(t + .6, 3.63) - .12) / .11);
            for (int j = 0; j < eyes.Count; j++)
            {
                eyes[j].SetScale(1, (float)(1 - .92 * blink), 1);
                brows[j].SetR((float)((j != 0 ? 1 : -1) * (-9 + 6 * level + 4 * breathe)));
            }
            for (int j = 0; j < 2; j++)
            {
                var leg = legs[j]; var (upper, lower, palm, index) = arms[j]; var xyz = j == 0 ? left : right;
                int side = j != 0 ? 1 : -1;
                leg.SetPos(side * .133f, (float)(step * Math.Max(0, pace * side) * .078), (float)(step * side * pace * .165));
                var shoulder = new Vector3(side * .269f, 1.342f, 0);
                var wrist = xyz + new Vector3((float)(side * .015 * breathe), (float)(.016 * Math.Sin(2.1 * t + j) + .013 * level), (float)(.013 * Math.Sin(t * 2.4)));
                var direction = wrist - shoulder; float span = Mathf.Max(.001f, direction.magnitude); direction /= span;
                float reach = Mathf.Min(.658f, span); wrist = shoulder + direction * reach;
                var pole = new Vector3(side * .83f, -.55f, -.68f);
                pole -= direction * Vector3.Dot(direction, pole); pole.Normalize();
                var elbow = shoulder + direction * (reach * .50f) + pole * Mathf.Sqrt(Mathf.Max(.0001f, .338f * .338f - (reach * .5f) * (reach * .5f)));
                foreach (var (limb, a, b) in new[] { (upper, shoulder, elbow), (lower, elbow, wrist) })
                {
                    limb.SetPos(a); limb.LookAt(body.transform, b); limb.SetScale(1, 1, (b - a).magnitude);
                }
                palm.SetPos(wrist);
                if (side == 1 && pointTarget != null)
                {
                    palm.LookAt(node.transform.parent, pointTarget.Value);
                    index.Show();
                }
                else
                {
                    palm.SetHpr(-13 * side, 8, 6 * side); index.Hide();
                }
                if (j == 0 && held)
                {
                    glass.SetPos(wrist + new Vector3(-.012f, .057f, .049f));
                    glass.SetHpr(9, (float)(9 + 8 * Math.Sin(t * 2.4)), (float)(-12 + 8 * breathe));
                }
            }
        }
    }
}
