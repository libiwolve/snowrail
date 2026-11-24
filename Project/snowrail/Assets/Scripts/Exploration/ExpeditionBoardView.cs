using System.Collections.Generic;
using Snowrail.Map.PCG;
using Snowrail.Map.Regions;
using UnityEngine;

namespace Snowrail.Exploration
{
    // A visual board over Harry's unchanged terrain facts and graph.
    public sealed class ExpeditionBoardView : MonoBehaviour
    {
        readonly List<Material> materials = new List<Material>();
        Vector4 gridRect;
        public ExpeditionBoardStyle Style { get; private set; }

        public void Build(MapData data, ExpeditionBoardStyle style)
        {
            Style = style;
            float rowStep = data.CellW * .8660254f;
            gridRect = new Vector4(-(data.Cols - 1) * data.CellW * .5f, -(data.Rows - 1) * rowStep * .5f, data.CellW, rowStep);
            var caps = new[] { new AtlasMesh(), new AtlasMesh(), new AtlasMesh() };
            var rim = new AtlasMesh();
            float radius = data.CellW / Mathf.Sqrt(3) * style.tileInset;
            foreach (var cell in data.Cells)
            {
                int kind = cell.IsLake || cell.IsRiver ? 2 : cell.Forest > .35f ? 1 : 0;
                Vector3 centre = new Vector3(cell.X, cell.Height, cell.Z);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 a = Corner(centre, radius, i), b = Corner(centre, radius, i + 1);
                    Vector3 innerA = Vector3.Lerp(centre, a, 1 - style.bevel), innerB = Vector3.Lerp(centre, b, 1 - style.bevel);
                    caps[kind].Triangle(centre, innerB, innerA);
                    var lowA = a - Vector3.up * .045f; var lowB = b - Vector3.up * .045f;
                    rim.Quad(innerA, innerB, lowB, lowA);
                    var bottomA = lowA; var bottomB = lowB; bottomA.y = bottomB.y = -.26f;
                    rim.Quad(lowA, lowB, bottomB, bottomA);
                }
                if (kind == 2 || cell.Forest < .18f || data.Placement != null && data.Placement.Blocks(cell.X, cell.Z, true, .7f)) continue;
                uint hash = unchecked((uint)(cell.Index + 73) * 2654435761u);
                if ((hash % 1000) / 1000f > style.treeChance || style.trees == null || style.trees.Length == 0) continue;
                var prefab = style.trees[hash % (uint)style.trees.Length];
                if (!prefab) continue;
                var tree = Instantiate(prefab, transform); tree.name = "沙盘同源树棋子";
                tree.transform.localPosition = centre;
                tree.transform.localRotation = Quaternion.Euler(0, hash % 360, 0) * prefab.transform.localRotation;
                var rr = tree.GetComponentsInChildren<Renderer>(); if (rr.Length == 0) continue;
                var bounds = rr[0].bounds; foreach (var renderer in rr) bounds.Encapsulate(renderer.bounds);
                tree.transform.localScale *= Mathf.Lerp(style.treeHeight.x, style.treeHeight.y, (hash % 137) / 137f) / Mathf.Max(.01f, bounds.size.y);
                bounds = rr[0].bounds; foreach (var renderer in rr) bounds.Encapsulate(renderer.bounds);
                tree.transform.position += Vector3.up * (transform.TransformPoint(centre).y - bounds.min.y);
            }
            for (int i = 0; i < caps.Length; i++) caps[i].Build("棋盘格面 " + i, transform, Material(i == 0 ? style.snow : i == 1 ? style.forestSnow : style.ice));
            rim.Build("棋盘格倒角与侧面", transform, Material(style.rim));
            var frame = new AtlasMesh();
            frame.Box(new Vector3(0, -.49f, 0), new Vector3((data.Cols + .6f) * data.CellW, .40f, (data.Rows + .6f) * data.CellW * .8660254f), Quaternion.identity);
            frame.Build("冬日棋盘底座", transform, Material(style.frame));
        }

        static Vector3 Corner(Vector3 centre, float radius, int index)
        { float angle = (30 + index * 60) * Mathf.Deg2Rad; return centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius; }

        Material Material(Color color)
        {
            var m = new Material(Style.surfaceShader); m.SetColor("_BaseColor", color);
            materials.Add(m); return m;
        }

        public void BindKnowledge(Transform generated, Texture coverage, Vector4 mapRect)
        {
            var copies = new Dictionary<(Material, bool, bool), Material>();
            foreach (var renderer in generated.GetComponentsInChildren<MeshRenderer>())
            {
                bool terrain = renderer.name.StartsWith("棋盘格");
                if (renderer.name == "冬日棋盘底座" || renderer.name == "WorldTable") continue;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                bool vertex = renderer.GetComponent<TextMesh>() || mesh != null && mesh.colors32.Length > 0;
                var original = renderer.sharedMaterials; var assigned = new Material[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    var source = original[i]; if (!source) continue;
                    var key = (source, terrain, vertex);
                    if (!copies.TryGetValue(key, out var material))
                    {
                        material = new Material(Style.surfaceShader) { name = source.name + " · 冬日棋盘" };
                        material.SetColor("_BaseColor", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.HasProperty("_Color") ? source.color : Color.white);
                        var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                        if (texture) material.SetTexture("_BaseMap", texture);
                        material.SetFloat("_VertexColor", vertex ? 1 : 0);
                        material.SetFloat("_Piece", terrain ? 0 : renderer.name == "LinkMesh" ? 2 : 1);
                        material.SetTexture("_FogTex", coverage);
                        material.SetVector("_MapRect", mapRect);
                        material.SetVector("_GridRect", new Vector4(gridRect.x, gridRect.y + mapRect.y + mapRect.w * .5f, gridRect.z, gridRect.w));
                        material.SetColor("_Unknown", Style.unknown);
                        material.SetFloat("_HasFog", 1);
                        materials.Add(material); copies[key] = material;
                    }
                    assigned[i] = material;
                }
                renderer.sharedMaterials = assigned;
                var point = renderer.bounds.center;
                var station = ExpeditionContextSlot.Station;
                for (var t = renderer.transform; t != null && t != generated; t = t.parent)
                {
                    int separator = t.name.IndexOf(" · 同源展开", System.StringComparison.Ordinal);
                    if (separator < 0 || station == null || !station.TryGetAnchorNode(t.name.Substring(0, separator), out var paper)) continue;
                    point = new Vector3(paper.x, 0, paper.y + mapRect.y + mapRect.w * .5f); break;
                }
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetVector("_RevealPoint", new Vector4(point.x, point.z, 0, 0));
                renderer.SetPropertyBlock(block);
            }
        }

        void OnDestroy() { foreach (var m in materials) if (m) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); } }
    }
}
