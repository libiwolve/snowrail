using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    // Birch keeps a winter branch silhouette; residual leaves are thin folded blades.
    public static class WinterBirchTwigs
    {
        public static Mesh Build(int variant, PcgTreeSnowStyle style)
        {
            var b = new JourneyArtGeometry.Builder();
            var bark = new Color(.60f, .64f, .62f);
            var twig = new Color(.31f, .32f, .27f);
            var snow = style.snow;
            Vector3 Trunk(float y) => new Vector3(Mathf.Sin(y * 1.5f + 2) * .035f, y - .07f, Mathf.Sin(y * .7f) * .04f);
            for (int i = 0; i < 8; i++) b.Beam(Trunk(i * .49f), Trunk((i + 1) * .49f), Mathf.Lerp(.085f, .025f, i / 8f), bark);
            for (int i = 1; i < 7; i++)
            {
                var p = Trunk(i * .49f);
                b.Beam(p + Vector3.right * .061f, p + Vector3.right * .063f + Vector3.up * .055f, .021f, twig);
            }
            for (int i = 0; i < 8; i++)
            {
                float y = .9f + i * .31f, a = i * 2.399f + .7f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = Vector3.Cross(dir, Vector3.up);
                var root = Trunk(y);
                var fork = root + dir * (.35f + (i % 3) * .11f) + Vector3.up * .42f;
                var tip = fork + dir * .23f + Vector3.up * (.55f - i * .035f);
                var other = tip + side * .3f - Vector3.up * .12f;
                b.Beam(root, fork, .032f, bark); b.Beam(fork, tip, .018f, bark);
                b.Beam(fork, other, .012f, twig);
                b.Beam(tip, tip + dir * .16f + Vector3.up * .26f, .008f, twig);
                for (int j = 0; j < 3; j++)
                {
                    var start = Vector3.Lerp(fork, j == 1 ? other : tip, .42f + j * .18f);
                    var end = start + dir * (.10f + .025f * j) + side * ((j % 2 == 0 ? -1 : 1) * .13f) + Vector3.up * .10f;
                    b.Beam(start, end, .006f, twig);
                    // Most branches are bare; retained leaves sit along twigs, never as a solid lump.
                    if (variant != 2 && (i + j + variant) % 3 == 0)
                        for (int leaf = 0; leaf < 3; leaf++)
                        {
                            var anchor = Vector3.Lerp(start, end, .35f + leaf * .28f);
                            var axis = (side * (leaf % 2 == 0 ? 1 : -1) * .6f + dir * .25f - Vector3.up * .6f).normalized;
                            var color = Color.Lerp(new Color(.32f, .23f, .12f), new Color(.49f, .36f, .18f), ((i * 3 + j + leaf) % 5) / 4f);
                            Leaf(b, anchor, axis, dir, .085f + .012f * leaf, color);
                        }
                }
                // Snow rests on the upward branch, not on pyramid-shaped foliage.
                if (variant == 1 || (variant == 0 && i % 3 == 0))
                {
                    SnowStrip(b, Vector3.Lerp(root, fork, .22f), Vector3.Lerp(root, fork, .86f), .025f, snow);
                    if (i % 2 == 0) SnowStrip(b, fork, Vector3.Lerp(fork, tip, .65f), .014f, snow);
                }
            }
            return b.Mesh("WinterBirchTwigs" + variant);
        }
        static void Leaf(JourneyArtGeometry.Builder b, Vector3 root, Vector3 axis, Vector3 side, float length, Color color)
        {
            var tip = root + axis * length;
            var mid = Vector3.Lerp(root, tip, .45f);
            var left = mid + side * length * .25f;
            var right = mid - side * length * .25f;
            var fold = mid + Vector3.up * .008f;
            Face(root, left, fold); Face(left, tip, fold); Face(tip, right, fold); Face(right, root, fold);
            void Face(Vector3 a, Vector3 c, Vector3 d) { b.Triangle(a, c, d, color); b.Triangle(d, c, a, color * .9f); }
        }
        static void SnowStrip(JourneyArtGeometry.Builder b, Vector3 a, Vector3 c, float width, Color snow)
        {
            var side = Vector3.Cross(c - a, Vector3.up).normalized * width;
            a += Vector3.up * .028f; c += Vector3.up * .020f;
            var mid = Vector3.Lerp(a, c, .5f) + Vector3.up * .014f;
            b.Triangle(a - side, mid, c - side * .6f, snow);
            b.Triangle(a + side, c + side * .6f, mid, snow);
            b.Triangle(a - side, a + side, mid, snow);
            b.Triangle(c - side * .6f, mid, c + side * .6f, snow);
        }
    }
}
