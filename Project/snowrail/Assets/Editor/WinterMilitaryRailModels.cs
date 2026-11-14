using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Persistent visual remnants of a railway. Never registers a route or modifies the supplied curve.</summary>
    public static class WinterMilitaryRailModels
    {
        const float SampleStep = .25f;
        const float BedShoulder = .12f;
        const float BurialTolerance = .02f;
        const float MaximumFill = 3f;
        const float MaximumBridgeSpan = 80f;

        public static PcgSiteAppearance Build(Vector3[] worldPoints, Vector3 rootOffset, float railTopOffset,
            PcgWorldPresentation world, IMapSurface surface, string folder, Vector2[] bridgeSpans = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态保存遗址轨道外观。");
            if (worldPoints == null || worldPoints.Length < 2 || !Finite(rootOffset) || !Finite(railTopOffset) ||
                worldPoints.Any(p => !Finite(p)) || !world || !world.world || !world.railSurface || surface?.Map == null)
                throw new ArgumentException("遗址轨道需要完整给定曲线、原点、轨顶偏移、现役轨道配方和共同地表。");
            world.railSurface.Validate();
            if (!world.world.mapSource || Vector3.Distance(rootOffset, world.world.mapSource.RootOffset) > .001f)
                throw new InvalidDataException("遗址轨道原点与现役世界不一致。");
            folder = ValidateFolder(folder);
            if (Directory.Exists(folder) || AssetDatabase.IsValidFolder(folder))
                throw new IOException("保留已有遗址轨道输出，请使用独立新目录：" + folder);
            var path = new Path(worldPoints, rootOffset);
            var spans = (bridgeSpans ?? Array.Empty<Vector2>()).ToArray();
            var engineering = world.railEngineering;
            if (spans.Length > 0)
            {
                if (!engineering || engineering.railSurface != world.railSurface) throw new InvalidDataException("桥跨需要与现役钢轨同源的工程配方。");
                engineering.Validate();
            }
            ValidateSpans(path, spans);
            var profile = Object.Instantiate(world.railSurface); profile.name = "MilitaryRailSurface";
            var material = new Material(world.railSurface.material) { name = "MilitaryRailMaterial" };
            profile.material = material; // Train, gauge, geometry and streaming settings retain their exact source references/values.
            profile.steel = Color.Lerp(world.railSurface.steel, new Color(.35f, .30f, .27f, 1), .30f);
            profile.sleepers = Color.Lerp(world.railSurface.sleepers, new Color(.27f, .25f, .23f, 1), .42f);
            profile.Validate();
            var generated = new List<Mesh>(); var root = new GameObject("军事遗址停用轨道");
            PcgSiteAppearance appearance = null;
            try
            {
                float half = profile.HalfWidth + BedShoulder;
                float seatOffset = railTopOffset - profile.railHeight - profile.sleeperHeight;
                var samples = path.Samples(SampleStep).Concat(spans.SelectMany(v => new[] { v.x, v.y })).Distinct().OrderBy(v => v).ToArray();
                var rows = new List<Row>();
                // Every original point is also checked. Sampling never repositions or smooths the given curve.
                foreach (float s in samples)
                {
                    bool bridge = InBridge(spans, s);
                    float rowHalf = bridge ? engineering.deckHalfWidth : half;
                    var row = new Row { arc = s, point = path.Position(s), side = path.Side(s) };
                    row.top = new Vector3[5]; row.bottom = new Vector3[5];
                    for (int k = 0; k < 5; k++)
                    {
                        float lateral = (k - 2) * rowHalf * .5f;
                        var at = row.point + row.side * lateral;
                        float seat = row.point.y + seatOffset;
                        if (!surface.TrySample(at.x, at.z, out float ground) || !Finite(ground))
                            throw Defect(path, s, at, "超出共同地表");
                        var cell = SettlementCompositionBaker.CellAt(surface.Map, at.x, at.z);
                        bool wet = cell.HasWater || cell.IsLake;
                        if (wet && !bridge) throw Defect(path, s, at, "水域格 " + cell.Index + " 未被显式桥跨覆盖");
                        if (wet && bridge)
                        {
                            float water = cell.IsLake ? Mathf.Max(ground, cell.LakeSurface) : ground;
                            float opening = seat - engineering.deckDepth - engineering.girderDepth - water;
                            if (opening < Mathf.Max(.8f, engineering.culvertMinimumOpening) - .005f)
                                throw Defect(path, s, at, FormattableString.Invariant($"桥底水上余量仅 {opening:F3}m；不得抬水面或改线"));
                        }
                        if (ground > seat + BurialTolerance)
                            throw Defect(path, s, at, FormattableString.Invariant($"地面高于枕木底 {ground-seat:F3}m（地面{ground:F3}，轨顶{row.point.y+railTopOffset:F3}）；不改给定曲线"));
                        if (!bridge && seat - ground > MaximumFill)
                            throw Defect(path, s, at, FormattableString.Invariant($"所需填方 {seat-ground:F3}m 超过可见岸坡填筑上限 {MaximumFill:F2}m；需重新规划"));
                        row.top[k] = new Vector3(at.x, seat, at.z);
                        var foot = at;
                        float footGround = ground;
                        if (!bridge && (k == 0 || k == 4))
                        {
                            float spread = Mathf.Min(Mathf.Max(0, seat-ground) * .5f, .8f);
                            foot += row.side * (k == 0 ? -spread : spread);
                            if (!surface.TrySample(foot.x, foot.z, out footGround) || !Finite(footGround)) throw Defect(path,s,foot,"坡脚超出共同地表");
                            var footCell = SettlementCompositionBaker.CellAt(surface.Map,foot.x,foot.z);
                            if (footCell.HasWater || footCell.IsLake) throw Defect(path,s,foot,"岸坡实体填方的坡脚落入水域");
                            if (footGround > seat + BurialTolerance) throw Defect(path,s,foot,"岸坡坡脚地面高于枕木底");
                            if (seat - footGround > MaximumFill) throw Defect(path,s,foot,"岸坡坡脚填筑高度超过3m，需重新规划");
                        }
                        row.bottom[k] = new Vector3(foot.x, bridge ? seat - engineering.deckDepth : Mathf.Min(footGround - .025f, seat - .01f), foot.z);
                    }
                    rows.Add(row);
                }
                // Exact convex footprint also rejects a thin water cell falling between cross-section sample points.
                for (int i = 1; i < rows.Count; i++)
                {
                    var a = rows[i - 1]; var b = rows[i];
                    var ids = PcgRailFootprint.ConvexCells(surface.Map, new[] { a.bottom[0], a.bottom[4], b.bottom[4], b.bottom[0] });
                    int wet = Array.FindIndex(ids, id => surface.Map.Cells[id].HasWater || surface.Map.Cells[id].IsLake);
                    bool bridge = InBridge(spans, (a.arc + b.arc) * .5f);
                    if (wet >= 0 && !bridge) throw Defect(path, a.arc, a.point, "道床轮廓的水域格未落在显式桥跨内：" + ids[wet]);
                    if (bridge)
                    foreach (int id in ids.Where(id => surface.Map.Cells[id].HasWater || surface.Map.Cells[id].IsLake))
                    {
                        var cell = surface.Map.Cells[id];
                        if (!surface.TrySample(cell.X, cell.Z, out float water)) throw Defect(path, a.arc, a.point, "无法读取桥下水面");
                        if (cell.IsLake) water = Mathf.Max(water, cell.LakeSurface);
                        float opening = Mathf.Min(a.point.y, b.point.y) + seatOffset - engineering.deckDepth - engineering.girderDepth - water;
                        if (opening < Mathf.Max(.8f, engineering.culvertMinimumOpening) - .005f)
                            throw Defect(path, a.arc, a.point, FormattableString.Invariant($"桥下水格 {id} 的最低梁底余量仅 {opening:F3}m"));
                    }
                }
                var curve = new RailCurve { pathId = "military-remnant-exterior", group = "dead_ends", index = 0,
                    p = worldPoints.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray(), length = path.Length,
                    step = path.Length / (worldPoints.Length - 1), sourceCellIds = Array.Empty<int>() };
                foreach (var part in PcgRailSurfaceGeometry.Build(curve, rootOffset, railTopOffset, profile))
                using (part)
                {
                    // Check actual rail/sleeper corners as well as the regular ground sections, including sloped ties.
                    foreach (var v in part.near.vertices)
                    {
                        if (!surface.TrySample(v.x, v.z, out float ground) || !Finite(ground))
                            throw Defect(path, path.ClosestArc(v), v, "实际钢轨/枕木角点超出共同地表");
                        if (ground > v.y + BurialTolerance)
                            throw Defect(path, path.ClosestArc(v), v, FormattableString.Invariant($"实际钢轨/枕木角点埋土 {ground-v.y:F3}m；给定曲线保持不变"));
                    }
                    var mesh = Object.Instantiate(part.near); mesh.name = "MilitarySteel" + generated.Count.ToString("D3");
                    generated.Add(mesh); Attach(root.transform, mesh, material);
                }
                BuildBed(rows, profile, spans, generated, root.transform, material);
                var supportZones = new List<PcgSiteZone>();
                if (spans.Length > 0) BuildBridges(path, spans, seatOffset, engineering, surface, generated, root.transform, material, supportZones);
                var zones = Clearance(path, half, seatOffset, railTopOffset, spans, engineering, rows).Concat(supportZones).ToArray();
                var middle = path.Position(path.Length * .5f);
                int center = SettlementCompositionBaker.CellAt(surface.Map, middle.x, middle.z).Index;
                var reserved = PcgFootprintCells.Cover(surface.Map, zones.Select(z => z.bounds), new[] { center });
                if (reserved.Length == 0 || !reserved.Contains(center)) throw new InvalidDataException("遗址轨道没有合法净空格。");
                // No overlap rejection against existing railway: the planned junction's first metres intentionally coincide.
                Directory.CreateDirectory(folder); AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(material, folder + "/RailMaterial.mat");
                AssetDatabase.CreateAsset(profile, folder + "/RailSurface.asset");
                foreach (var mesh in generated) AssetDatabase.CreateAsset(mesh, folder + "/" + mesh.name + ".asset");
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, folder + "/MilitaryRail.prefab");
                if (!prefab) throw new IOException("遗址轨道 prefab 保存失败。");
                appearance = ScriptableObject.CreateInstance<PcgSiteAppearance>(); appearance.name = "MilitaryRailAppearance";
                appearance.prefab = prefab; appearance.position = Vector3.zero; appearance.rotation = Vector3.zero;
                appearance.centerCell = center; appearance.zones = zones; appearance.reservedCells = reserved;
                appearance.treeTransitionWidth = 0;
                AssetDatabase.CreateAsset(appearance, folder + "/Appearance.asset");
                File.WriteAllText(folder + "/GivenCurve.json", JsonUtility.ToJson(curve, true));
                File.WriteAllText(folder + "/BridgeSpans.json", JsonUtility.ToJson(new BridgeReceipt { spans = spans,
                    deckDepth = engineering ? engineering.deckDepth : 0, girderDepth = engineering ? engineering.girderDepth : 0,
                    minimumOpening = engineering ? Mathf.Max(.8f, engineering.culvertMinimumOpening) : 0 }, true));
                File.WriteAllText(folder + "/BuildReceipt.txt", FormattableString.Invariant(
                    $"Visual railway remnants only; not a registered or operable branch.\nInput points={worldPoints.Length}; length={path.Length:F3}m; rootOffset={rootOffset}; railTopOffset={railTopOffset:R}.\nStart rail top={path.Position(0)+Vector3.up*railTopOffset}; end rail top={path.Position(path.Length)+Vector3.up*railTopOffset}.\nMainline rail dimensions and train reference retained in independent profile. Meshes and prefab coordinates are map-local; appearance/root position zero.\nClearance={zones.Length} approximately 2m pieces, land halfWidth={half:F4}m; {spans.Length} explicit bridge spans use engineering deck width and extra dry abutment footprints; no tree-crown expansion.\nSurface checked every <=0.25m plus every source vertex, at five transverse samples and convex footprint (water allowed only in explicit spans). Burial tolerance={BurialTolerance:F3}m, maximum fill={MaximumFill:F3}m. Bridges have deck, girders and dry-bank abutments; land has visible retaining fill. No excavation, water edit, smoothing or route changes.\n"));
                AssetDatabase.ImportAsset(folder + "/GivenCurve.json"); AssetDatabase.ImportAsset(folder + "/BridgeSpans.json"); AssetDatabase.ImportAsset(folder + "/BuildReceipt.txt");
                AssetDatabase.SaveAssets(); return appearance;
            }
            finally
            {
                Object.DestroyImmediate(root);
                foreach (var mesh in generated) if (mesh && !AssetDatabase.Contains(mesh)) Object.DestroyImmediate(mesh);
                if (appearance && !AssetDatabase.Contains(appearance)) Object.DestroyImmediate(appearance);
                if (profile && !AssetDatabase.Contains(profile)) Object.DestroyImmediate(profile);
                if (material && !AssetDatabase.Contains(material)) Object.DestroyImmediate(material);
            }
        }
        [Serializable] sealed class BridgeReceipt
        { public Vector2[] spans; public float deckDepth, girderDepth, minimumOpening; }
        static bool InBridge(Vector2[] spans, float arc) => spans.Any(span => arc >= span.x && arc <= span.y);
        static void ValidateSpans(Path path, Vector2[] spans)
        {
            float prior = -1;
            foreach (var span in spans)
            {
                if (!Finite(span.x) || !Finite(span.y) || span.x < .6f || span.y > path.Length-.6f ||
                    span.y <= span.x || span.y-span.x > MaximumBridgeSpan || span.x <= prior)
                    throw new ArgumentException("桥跨须按3D弧长排序、互不相交、长度<=80m，并在首尾留至少0.6m干岸桥台："+span);
                prior = span.y;
            }
        }
        static void BuildBridges(Path path, Vector2[] spans, float seatOffset, PcgRailEngineeringProfile e,
            IMapSurface surface, List<Mesh> meshes, Transform parent, Material material, List<PcgSiteZone> supportZones)
        {
            int index = 0;
            foreach (var span in spans)
            {
                var builder = new JourneyArtGeometry.Builder();
                var samples = path.Samples(SampleStep).Where(s=>s>span.x && s<span.y).Concat(new[]{span.x,span.y}).Distinct().OrderBy(s=>s).ToArray();
                Vector3[] Foot(float from,float to,float half,float offset)
                {
                    var a=path.Position(from)+Vector3.up*offset;var b=path.Position(to)+Vector3.up*offset;
                    return new[]{a-path.Side(from)*half,a+path.Side(from)*half,b+path.Side(to)*half,b-path.Side(to)*half};
                }
                for(int i=1;i<samples.Length;i++)
                {
                    float a=samples[i-1],b=samples[i];var top=Foot(a,b,e.deckHalfWidth,seatOffset);
                    var deckColor=Color.Lerp(e.deck,new Color(.35f,.34f,.30f),.23f)*(i%3==0?.93f:1);
                    PcgRailSurfaceGeometry.Prism(builder,top[0],top[1],top[2],top[3],e.deckDepth,deckColor);
                    foreach(int side in new[]{-1,1})
                    {
                        float center=side*(e.deckHalfWidth-e.girderWidth*.5f-.015f);
                        var pa=path.Position(a)+Vector3.up*(seatOffset-e.deckDepth);var pb=path.Position(b)+Vector3.up*(seatOffset-e.deckDepth);
                        var aa=pa+path.Side(a)*(center-e.girderWidth*.5f);var ab=pa+path.Side(a)*(center+e.girderWidth*.5f);
                        var ba=pb+path.Side(b)*(center-e.girderWidth*.5f);var bb=pb+path.Side(b)*(center+e.girderWidth*.5f);
                        PcgRailSurfaceGeometry.Prism(builder,aa,ab,bb,ba,e.girderDepth,e.girders);
                    }
                }
                // Regular transverse joists make the old deck's support readable without filling the water opening.
                for(float s=span.x+.3f;s<span.y-.2f;s+=e.maximumPierSpacing)
                {
                    var quad=Foot(Mathf.Max(span.x,s-e.girderWidth*.5f),Mathf.Min(span.y,s+e.girderWidth*.5f),e.deckHalfWidth-.02f,seatOffset-e.deckDepth);
                    PcgRailSurfaceGeometry.Prism(builder,quad[0],quad[1],quad[2],quad[3],e.girderDepth,e.girders);
                }
                foreach(int end in new[]{0,1})
                {
                    float a=end==0?span.x-.6f:span.y,b=end==0?span.x:span.y+.6f;
                    var quad=Foot(a,b,e.deckHalfWidth,seatOffset);
                    int[] ids=PcgRailFootprint.ConvexCells(surface.Map,quad);
                    if(ids.Any(id=>surface.Map.Cells[id].HasWater||surface.Map.Cells[id].IsLake))
                        throw Defect(path,end==0?span.x:span.y,path.Position(end==0?span.x:span.y),"桥台完整足印必须在干岸，需由路由方延伸桥跨");
                    float bottom=float.PositiveInfinity;
                    foreach(var q in quad.Concat(new[]{(quad[0]+quad[2])*.5f}))
                    {
                        if(!surface.TrySample(q.x,q.z,out float ground)||!Finite(ground))throw Defect(path,a,q,"干岸桥台地表采样失败");
                        if(ground>Mathf.Min(quad[0].y,quad[2].y)+BurialTolerance)throw Defect(path,a,q,"干岸桥台上方地面埋轨");
                        bottom=Mathf.Min(bottom,ground-e.surfaceEmbed);
                    }
                    float depth=Mathf.Max(.05f,Mathf.Max(quad[0].y,quad[2].y)-bottom);
                    PcgRailSurfaceGeometry.Prism(builder,quad[0],quad[1],quad[2],quad[3],depth,e.supports);
                    var bounds=new Bounds(quad[0],Vector3.zero);foreach(var q in quad){bounds.Encapsulate(q);bounds.Encapsulate(q+Vector3.down*depth);}
                    supportZones.Add(new PcgSiteZone{purpose="军事遗址短桥干岸桥台",bounds=bounds});
                }
                var mesh=builder.Mesh("MilitaryBridge"+(index++).ToString("D3"));meshes.Add(mesh);Attach(parent,mesh,material);
            }
        }
        sealed class Row { public float arc; public Vector3 point, side; public Vector3[] top, bottom; }
        static void BuildBed(List<Row> rows, PcgRailSurfaceProfile profile, Vector2[] spans, List<Mesh> meshes, Transform parent, Material material)
        {
            var builder = new JourneyArtGeometry.Builder(); int chunk = 0, segments = 0;
            var gravel = Color.Lerp(profile.sleepers, new Color(.34f, .37f, .38f), .70f);
            var snow = new Color(.68f, .73f, .75f);
            for (int i = 1; i < rows.Count; i++)
            {
                var a = rows[i - 1]; var b = rows[i];
                if (InBridge(spans, (a.arc + b.arc) * .5f)) continue;
                for (int k = 0; k < 4; k++)
                {
                    Face(builder, a.top[k], a.top[k + 1], b.top[k + 1], b.top[k], Vector3.up, gravel);
                    Face(builder, a.bottom[k], b.bottom[k], b.bottom[k + 1], a.bottom[k + 1], Vector3.down, gravel * .8f);
                }
                Face(builder, a.top[0], b.top[0], b.bottom[0], a.bottom[0], -a.side, gravel * .8f);
                Face(builder, a.top[4], a.bottom[4], b.bottom[4], b.top[4], a.side, gravel * .8f);
                if (i == 1) Face(builder, a.top[0], a.bottom[0], a.bottom[4], a.top[4], a.point - b.point, gravel);
                if (i == rows.Count - 1) Face(builder, b.top[0], b.top[4], b.bottom[4], b.bottom[0], b.point - a.point, gravel);
                // Small, broken snow bands only on the shoulders, outside sleeper ends and below the rail top.
                if ((Mathf.FloorToInt((a.arc + b.arc) * .5f * 1.7f) % 9) < 5)
                foreach (int side in new[] { -1, 1 })
                {
                    int edge = side < 0 ? 0 : 4;
                    var outerA = a.top[edge] + Vector3.up * .004f; var outerB = b.top[edge] + Vector3.up * .004f;
                    var innerA = outerA - a.side * side * .075f; var innerB = outerB - b.side * side * .075f;
                    Face(builder, innerA, outerA, outerB, innerB, Vector3.up, snow);
                }
                if (++segments >= 128 || i == rows.Count - 1)
                {
                    var mesh = builder.Mesh("MilitaryBallast" + (chunk++).ToString("D3")); meshes.Add(mesh); Attach(parent, mesh, material);
                    builder = new JourneyArtGeometry.Builder(); segments = 0;
                }
            }
            if (segments > 0)
            {
                var mesh = builder.Mesh("MilitaryBallast" + chunk.ToString("D3")); meshes.Add(mesh); Attach(parent, mesh, material);
            }
        }
        static PcgSiteZone[] Clearance(Path path, float half, float bottomOffset, float topOffset, Vector2[] spans, PcgRailEngineeringProfile engineering, List<Row> rows)
        {
            var result = new List<PcgSiteZone>();
            for (float start = 0; start < path.Length; start += 2)
            {
                float end = Mathf.Min(start + 2, path.Length); var bounds = new Bounds(path.Position(start), Vector3.zero);
                // Include intervening original vertices: a curved segment must not be replaced by its endpoint chord.
                foreach (float s in path.arcs.Concat(spans.SelectMany(v => new[] { v.x, v.y })).Where(s => s > start && s < end).Concat(new[] { start, end }))
                {
                    bool bridge = InBridge(spans, s);
                    var p = path.Position(s); var n = path.Side(s) * (bridge ? Mathf.Max(half, engineering.deckHalfWidth) : half);
                    float lowestOffset = bridge ? bottomOffset - engineering.deckDepth - engineering.girderDepth : bottomOffset;
                    foreach (var q in new[] { p - n, p + n })
                    { bounds.Encapsulate(q + Vector3.up * lowestOffset); bounds.Encapsulate(q + Vector3.up * topOffset); }
                }
                foreach (var row in rows.Where(r => r.arc >= start && r.arc <= end))
                    foreach (var q in row.top.Concat(row.bottom)) bounds.Encapsulate(q);
                result.Add(new PcgSiteZone { purpose = "军事遗址停用实轨及路基/短桥净空（不注册行车）", bounds = bounds });
            }
            return result.ToArray();
        }
        sealed class Path
        {
            readonly Vector3[] points, sides;
            public readonly float[] arcs;
            public float Length => arcs[arcs.Length - 1];
            public Path(Vector3[] world, Vector3 offset)
            {
                points = world.Select(p => p - offset).ToArray(); arcs = new float[points.Length]; sides = new Vector3[points.Length];
                for (int i = 1; i < points.Length; i++)
                {
                    if ((points[i] - points[i - 1]).sqrMagnitude < .000001f) throw new ArgumentException("给定曲线含重复点：" + i);
                    arcs[i] = arcs[i - 1] + Vector3.Distance(points[i], points[i - 1]);
                }
                for (int i = 0; i < points.Length; i++)
                {
                    var d = points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(0, i - 1)]; d.y = 0;
                    if (d.sqrMagnitude < .000001f) throw new ArgumentException("给定曲线无有效水平方向：" + i);
                    sides[i] = Vector3.Cross(Vector3.up, d.normalized);
                }
                if (Length <= .01f) throw new ArgumentException("遗址线路过短。");
            }
            public int Segment(float s) { int i = Array.BinarySearch(arcs, Mathf.Clamp(s, 0, Length)); return Mathf.Clamp(i < 0 ? ~i - 1 : i, 0, points.Length - 2); }
            float Fraction(float s, int i) => Mathf.Clamp01((s - arcs[i]) / (arcs[i + 1] - arcs[i]));
            public Vector3 Position(float s) { int i = Segment(s); return Vector3.Lerp(points[i], points[i + 1], Fraction(s, i)); }
            // Interpolate exactly the sides used by the rail mesh; do not manufacture a second smooth curve.
            public Vector3 Side(float s) { int i = Segment(s); return Vector3.Lerp(sides[i], sides[i + 1], Fraction(s, i)); }
            public float ClosestArc(Vector3 point)
            {
                float best = float.PositiveInfinity, arc = 0;
                for (int i = 0; i < points.Length - 1; i++)
                {
                    var a = new Vector2(points[i].x, points[i].z); var delta = new Vector2(points[i+1].x, points[i+1].z) - a;
                    var query = new Vector2(point.x, point.z); float t = delta.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(query-a,delta)/delta.sqrMagnitude) : 0;
                    float distance = (query-a-delta*t).sqrMagnitude;
                    if (distance < best) { best=distance; arc=Mathf.Lerp(arcs[i],arcs[i+1],t); }
                }
                return arc;
            }
            public float[] Samples(float step)
            {
                var samples = new SortedSet<float>(arcs);
                for (float s = step; s < Length; s += step) samples.Add(s);
                return samples.ToArray();
            }
        }
        static void Attach(Transform parent, Mesh mesh, Material material)
        { var go = new GameObject(mesh.name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material; }
        static void Face(JourneyArtGeometry.Builder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color)
        { if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) { var swap = b; b = d; d = swap; } mesh.Triangle(a, b, c, color); mesh.Triangle(a, c, d, color); }
        static InvalidOperationException Defect(Path path, float s, Vector3 p, string reason) =>
            new InvalidOperationException(FormattableString.Invariant($"遗址轨道点 {path.Segment(s)}–{path.Segment(s)+1}，弧长 {s:F3}m，地图坐标 ({p.x:F3},{p.z:F3})：{reason}"));
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static bool Finite(Vector3 p) => Finite(p.x) && Finite(p.y) && Finite(p.z);
        static string ValidateFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("需要独立 Assets 输出目录。");
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal) || folder.Split('/').Any(s => s == ".." || s == "." || s.Length == 0))
                throw new ArgumentException("遗址轨道输出必须在 Assets 内的独立目录。");
            return folder;
        }
    }
}
