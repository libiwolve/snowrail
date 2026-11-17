using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class TerraceTownAssets
    {
        const string Root = TerraceTownReview.Root;
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/" + name + ".mat");
        static T Asset<T>(string name) where T : ScriptableObject
        {
            var path = Root + "/" + name + ".asset"; var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!a) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); } return a;
        }
        public static PcgSiteAppearance Build(MapData data)
        {
            Directory.CreateDirectory(Root + "/Modules"); Directory.CreateDirectory(Root + "/Meshes"); AssetDatabase.Refresh();
            var existingRecipe = AssetDatabase.LoadAssetAtPath<SettlementComposition>(Root + "/TerraceComposition9445.asset");
            if (existingRecipe && existingRecipe.modules.Length > 0) return Bake(existingRecipe, data);
            var models = ExtractModules();
            var recipe = Asset<SettlementComposition>("TerraceComposition9445");
            recipe.centerCell = 9445; recipe.displayName = "坡台暖院";
            recipe.designNotes = "既有 9445 号有人城镇的美术组合。低处站区、中央公共院、两组错落住宅；无水运设施。公共供暖和少量发电装置仅为待玩法确认的外观提案，不新增资源产量。";
            recipe.foundationMaterial = Mat("Foundation"); recipe.pathMaterial = Mat("PackedGround"); recipe.edgeClearance = .45f;
            var placements = new List<SettlementModulePlacement>();
            void Add(string key, string name, string group, float x, float z, float yaw = 0, float scale = .6f, bool foundation = true)
            {
                placements.Add(new SettlementModulePlacement { prefab = models[key], name = name, group = group,
                    offset = new Vector3(x, 0, z), yaw = yaw, scale = Vector3.one * scale, foundation = foundation });
            }
            // The station lies outside the west side of the existing curve, behind its platform.
            Add("station", "Small station hall", "01 Lower station court", -4.0f, 1.4f, 60, .48f);
            Add("platform", "Trackside covered platform", "01 Lower station court", -2.6f, 2.2f, 60, .5f);
            Add("warehouse", "Goods depot", "01 Lower station court", -6.5f, .2f, 60, .48f);
            Add("shelter", "Unloading shelter", "01 Lower station court", -5.6f, 3.1f, 60, .85f);
            Add("crate", "Incoming provisions", "01 Lower station court", -6.5f, 2.4f, 5, 1, false);
            Add("crate", "Supply boxes", "01 Lower station court", -6.1f, 2.6f, 0, 1, false);
            // Open central court with the service building on one edge, rather than at the center of a grid.
            Add("boiler", "Shared boiler and maintenance room", "02 Common court", -2.8f, -2.0f, 90, .62f);
            Add("chimney", "Brick heat chimney", "02 Common court", -4.1f, -2.3f, 0, 1);
            Add("generator", "Small generator shed - proposed", "02 Common court", -5.3f, -2.0f, 10, 1);
            Add("timber", "Fuel reserve", "02 Common court", -4.5f, -.8f, 80, 1, false);
            Add("dwelling0", "North court house A", "03 Upper household court", -6.3f, -5.1f, 98, .59f);
            Add("dwelling2", "North court house B", "03 Upper household court", -3.6f, -7.0f, 0, .57f);
            Add("dwelling5", "North court house C", "03 Upper household court", -.6f, -6.9f, -12, .62f);
            Add("dwelling3", "North court house D", "03 Upper household court", 1.5f, -5.0f, -92, .55f);
            Add("workshop", "Household repair lean-to", "03 Upper household court", -7.1f, -6.8f, 90, .64f);
            Add("timber", "Household firewood", "03 Upper household court", -5.8f, -6.7f, 5, .85f, false);
            // Lower group turns towards its own lane; different heights and an open gap between courts.
            Add("dwelling1", "East lane tall house", "04 East household court", 3.9f, -1.8f, -95, .64f);
            Add("dwelling6", "East lane small house", "04 East household court", 4.5f, -5.0f, -80, .53f);
            Add("dwelling8", "East lane end house", "04 East household court", 5.0f, -7.6f, 5, .56f);
            Add("workshop", "Household store", "04 East household court", 6.4f, -4.1f, 0, .65f);
            Add("timber", "Split firewood stack", "04 East household court", 6.2f, -6.5f, 80, .9f, false);
            // Small communal objects give purpose to the deliberate central opening.
            Add("notice", "Station notices", "02 Common court", -.9f, -.7f, -20, 1, false);
            Add("bench", "Court bench", "02 Common court", .9f, -2.0f, 10, 1, false);
            Add("water", "Covered water store - delivery supplied", "02 Common court", .2f, -3.9f, 0, 1);
            recipe.modules = placements.ToArray();
            recipe.openCourts = new[]
            {
                new Bounds(new Vector3(-1.2f,0,-2.8f),new Vector3(6.2f,1,5.6f)),
                new Bounds(new Vector3(-2.5f,0,-5.8f),new Vector3(8.6f,1,4.7f)),
                new Bounds(new Vector3(4.2f,0,-5.3f),new Vector3(5.8f,1,7.8f)),
                new Bounds(new Vector3(-5.1f,0,1.8f),new Vector3(6.3f,1,4.6f))
            };
            recipe.lanes = new[]
            {
                Lane("Station to common court", .8f, -2.3f,1.7f, -1.1f,.3f, -.7f,-2.2f, -1.1f,-4.7f),
                Lane("Upper court lane", .65f, -1.1f,-4.7f, -3.5f,-4.8f, -5.0f,-4.0f),
                Lane("East stepped lane", .65f, -.7f,-2.2f, 2.2f,-2.5f, 2.8f,-5.4f, 3.4f,-7.5f),
                Lane("Depot approach", .8f, -2.3f,1.7f, -4.4f,1.7f, -5.4f,2.1f)
            };
            EditorUtility.SetDirty(recipe);
            return Bake(recipe, data);
        }
        static PcgSiteAppearance Bake(SettlementComposition recipe, MapData data)
        {
            var result = SettlementCompositionBaker.Build(recipe, data);
            var center = data.Layout.Cells[recipe.centerCell]; var origin = new Vector3(center.X, center.Height, center.Z);
            foreach (var court in recipe.openCourts) result.footprints.Add(new Bounds(origin + court.center, court.size));
            var site = Asset<PcgSiteAppearance>(recipe.displayName); site.centerCell = recipe.centerCell; site.position = origin; site.rotation = Vector3.zero;
            site.zones = result.footprints.Select((b, i) => new PcgSiteZone { purpose = "建筑与通行净空 " + i, bounds = b }).ToArray();
            site.reservedCells = data.Layout.Footprint(recipe.centerCell).ToArray();
            result.root.transform.position = Vector3.zero;
            site.prefab = PrefabUtility.SaveAsPrefabAsset(result.root, Root + "/TerraceTown9445.prefab"); Object.DestroyImmediate(result.root);
            File.WriteAllLines(Path.Combine(TerraceTownReview.ReviewOutput, "placement-checks.txt"), result.notes);
            EditorUtility.SetDirty(site); AssetDatabase.SaveAssets(); return site;
        }
        static SettlementLane Lane(string name, float width, params float[] coordinates)
        {
            return new SettlementLane { name = name, width = width, points = Enumerable.Range(0, coordinates.Length / 2).Select(i => new Vector2(coordinates[2 * i], coordinates[2 * i + 1])).ToArray() };
        }
        static Dictionary<string, GameObject> ExtractModules()
        {
            var output = new Dictionary<string, GameObject>();
            var original = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/RiverbendTown/RiverbendTown.prefab"));
            var renderers = original.GetComponentsInChildren<MeshRenderer>();
            var prefixes = new Dictionary<string, string> { { "station", "10_STATION" }, { "platform", "10b_" }, { "warehouse", "11_WAREHOUSE" },
                { "boiler", "30_BOILER" }, { "workshop", "21.00" } };
            for (int i = 0; i < 9; i++) prefixes.Add("dwelling" + i, "20.0" + i);
            foreach (var pair in prefixes)
            {
                var renderer = renderers.Single(r => r.name.StartsWith(pair.Value));
                var root = new GameObject(pair.Key); var child = Object.Instantiate(renderer.gameObject);
                child.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                child.transform.localScale = renderer.transform.lossyScale; child.transform.SetParent(root.transform, true);
                var b = child.GetComponent<Renderer>().bounds;
                child.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                output[pair.Key] = Save(root, pair.Key);
            }
            Object.DestroyImmediate(original);
            foreach (var pair in new[] { ("crate", "CargoCrate"), ("timber", "TimberStack"), ("shelter", "LoadingShelter") })
                output[pair.Item1] = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/MapPhaseOne/" + pair.Item2 + ".prefab");
            var wood = Mat("PierTimber"); var iron = Mat("RailIron"); var snow = Mat("Snow"); var stone = Mat("Foundation");
            var chimney = new GameObject("chimney");
            B(chimney,"Square brick base",0,.3f,0,.7f,.6f,.7f,stone); B(chimney,"Brick chimney",0,1.7f,0,.42f,2.8f,.42f,stone);
            B(chimney,"Cap",0,3.12f,0,.57f,.13f,.57f,iron); B(chimney,"Snow lip",-.03f,3.2f,0,.5f,.04f,.5f,snow); output["chimney"] = Save(chimney,"chimney");
            var generator = new GameObject("generator");
            B(generator,"Metal housing",0,.48f,0,1.25f,.96f,1.35f,iron); B(generator,"Snow roof",0,1.02f,0,1.4f,.09f,1.5f,snow);
            B(generator,"Door",0,.42f,-.69f,.46f,.8f,.035f,wood);
            for(int i=0;i<4;i++) B(generator,"Air louver",.64f,.35f+i*.12f,0,.035f,.035f,.65f,stone);
            B(generator,"Exhaust",-.38f,1.35f,.36f,.11f,.65f,.11f,iron); output["generator"]=Save(generator,"generator");
            var notice = new GameObject("notice"); B(notice,"Board",0,.85f,0,.7f,.6f,.06f,wood);
            foreach(float x in new[]{-.27f,.27f}) B(notice,"Post",x,.5f,0,.055f,1,.055f,wood);
            B(notice,"Notice",-.1f,.87f,-.035f,.25f,.3f,.015f,snow); output["notice"]=Save(notice,"notice");
            var bench=new GameObject("bench");B(bench,"Seat",0,.35f,0,1,.08f,.32f,wood);
            foreach(float x in new[]{-.34f,.34f}) B(bench,"Leg",x,.17f,0,.07f,.34f,.24f,iron); output["bench"]=Save(bench,"bench");
            var water=new GameObject("water"); B(water,"Insulated container",0,.4f,0,.7f,.8f,.75f,wood);B(water,"Covered lid",0,.83f,0,.8f,.08f,.85f,snow);
            B(water,"Handle",.38f,.6f,0,.09f,.22f,.09f,iron);output["water"]=Save(water,"water"); return output;
        }
        static void B(GameObject root,string name,float x,float y,float z,float sx,float sy,float sz,Material mat)
            => SettlementCompositionBaker.Box(root.transform,name,new Vector3(x,y,z),new Vector3(sx,sy,sz),mat);
        static GameObject Save(GameObject root,string name)
        {
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Root+"/Modules/"+name+".prefab");Object.DestroyImmediate(root);return prefab;
        }
    }
}
