using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Installs exterior places into the existing authoritative intake. Scene delivery is a separate step.
    public static class WinterRegionalPlacePublish
    {
        const string Root = "Assets/Art/WinterRegionalCities/";
        public const string SourcePath = "Assets/Art/WinterFoodWorldSourceV01/Places.asset";
        public const string DocumentPath = "Assets/Art/WinterFoodWorldSourceV01/Inputs/places.json";
        static readonly string[] Keys = { "Transport", "Mining" };
        public sealed class Selection
        {
            public string Key;
            public PcgSiteAppearance Appearance;
            public SettlementDefinition Definition;
        }
        public sealed class Result
        {
            public PcgPlaceSource Source;
            public string BeforeFingerprint, AfterFingerprint;
            public string[] PlaceIds;
            // Requested appearances, including on an idempotent rerun; map-local coordinates.
            public PcgSiteAppearance[] AddedAppearances;
            public bool Changed;
        }
        [MenuItem("Snowrail/聚落/登记区域运输城与矿业城")]
        public static void Apply()
        {
            var r = Publish();
            Debug.Log((r.Changed ? "已登记区域城市：" : "区域城市已登记：") + string.Join(", ",r.PlaceIds) + "；地点指纹 " + r.AfterFingerprint);
        }
        public static Result Publish()
        {
            var selections=Keys.Select(key=>new Selection {Key=key,
                Appearance=Required<PcgSiteAppearance>(Root+key+"/Site/Appearance.asset"),
                Definition=Required<SettlementDefinition>(Root+key+"/Definition.asset")}).ToArray();
            foreach(var selection in selections)
                if(selection.Definition.scale!=SettlementScale.City || selection.Definition.status!=SettlementDesignStatus.Proposed || selection.Definition.livelihood.ToString()!=selection.Key)
                    throw new InvalidDataException(selection.Key+" 城市模板的规模、生计或状态不符。");
            return Publish(selections,"regional-cities");
        }
        public static Result Publish(Selection[] selections,string backupCategory)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑状态发布聚落。");
            if(selections==null || selections.Length==0 || selections.Any(s=>s==null||!s.Appearance||!s.Definition||string.IsNullOrWhiteSpace(s.Key)))
                throw new InvalidDataException("至少需要一处完整的已落位聚落。");
            if(string.IsNullOrEmpty(backupCategory)||backupCategory.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'))
                throw new ArgumentException("发布备份目录名无效。");
            var p = Required<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var source = Required<PcgPlaceSource>(SourcePath);
            if (!p.world || !p.landscape || p.places != source || AssetDatabase.GetAssetPath(source.document) != DocumentPath)
                throw new InvalidDataException("活动世界未引用预期的 Places.asset 和 places.json。");
            if (EditorUtility.IsDirty(source)) throw new InvalidOperationException("请先保存 Places.asset 中未提交的编辑。");
            string raw = File.ReadAllText(DocumentPath);
            if (raw.Replace("\r\n","\n") != source.document.text.TrimStart('\uFEFF').Replace("\r\n","\n")) throw new IOException("地点文档在磁盘与 Unity 中不一致；请先完成导入。");
            var doc = JObject.Parse(raw, new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
            var places = doc["places"] as JArray;
            var version = doc["terrainSource"] as JObject;
            if ((string)doc["schema"] != "p1-places-v2" || places == null || version == null || source.bindings == null)
                throw new InvalidDataException("正式地点文档结构不符。");
            var apps = selections.Select(s=>s.Appearance).ToArray();
            var ids = selections.Select(s=>"p1-"+Kind(s.Definition.scale)+"-"+s.Appearance.centerCell.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (ids.Distinct().Count()!=apps.Length || apps.Select(a=>a.centerCell).Distinct().Count()!=apps.Length) throw new InvalidDataException("待发布聚落中心格重复。");
            var result = new Result { Source=source, BeforeFingerprint=source.ContentFingerprint, PlaceIds=ids, AddedAppearances=apps };
            var bindings = source.bindings.ToList();
            for (int i=0;i<apps.Length;i++)
            {
                var a=apps[i];string id=ids[i], key=selections[i].Key;
                var definition=selections[i].Definition;definition.Validate();
                if(!a.prefab||a.centerCell<0||a.reservedCells==null||!a.reservedCells.Contains(a.centerCell)||a.zones==null||a.zones.Length==0||
                    a.zones.Any(z=>!Finite(z.bounds.center)||!Finite(z.bounds.size)||z.bounds.size.x<=0||z.bounds.size.z<=0)||!Finite(a.position)||!Finite(a.rotation))
                    throw new InvalidDataException(key+" 的已落位外观或净空有缺失。");
                string appearancePath=AssetDatabase.GetAssetPath(a), prefabPath=AssetDatabase.GetAssetPath(a.prefab);
                var binding=new PcgPlaceBinding {placeId=id,appearanceGuid=AssetDatabase.AssetPathToGUID(appearancePath),prefabGuid=AssetDatabase.AssetPathToGUID(prefabPath),appearance=a};
                if(string.IsNullOrEmpty(binding.appearanceGuid)||string.IsNullOrEmpty(binding.prefabGuid))throw new InvalidDataException(key+" 缺少已保存 GUID。");
                var entry = Entry(id, a, definition, appearancePath, binding.appearanceGuid, version);
                var old = places.OfType<JObject>().Where(v=>(string)v["id"]==id).ToArray();
                var prior=bindings.Where(b=>b!=null && b.placeId==id).ToArray();
                if (old.Length!=prior.Length||old.Length>1)throw new InvalidDataException("地点记录与绑定重复或数量不一致："+id);
                if(old.Length==1)
                {
                    // A later railway connection or additional data fields belong to the existing publication.
                    // Rerunning exterior publication must neither remove them nor require a disconnected route.
                    entry.Remove("route");
                    if(prior[0].appearance!=a||prior[0].appearanceGuid!=binding.appearanceGuid||prior[0].prefabGuid!=binding.prefabGuid||
                        !ContainsFields(old[0],entry))throw new InvalidDataException("保留既有城市记录，检测到不一致："+id);
                    continue;
                }
                if(bindings.Any(b=>b!=null && (b.appearance==a || (b.appearance&&b.appearance.centerCell==a.centerCell) || b.appearanceGuid==binding.appearanceGuid)))
                    throw new InvalidDataException("现有地点已使用该区域城市中心或外观："+id);
                places.Add(entry);bindings.Add(binding);result.Changed=true;
            }
            // Preserve untouched optional fields, station references and resource evidence as JSON tokens.
            string next = result.Changed ? doc.ToString(Formatting.Indented)+Environment.NewLine : raw;
            var staged = ScriptableObject.CreateInstance<PcgPlaceSource>();var data = new TextAsset(next);
            try
            {
                staged.document=data;staged.bindings=bindings.ToArray();
                ValidateWorld(p,staged,selections,ids);
                if(!result.Changed){result.AfterFingerprint=result.BeforeFingerprint;return result;}
                string expected = staged.ContentFingerprint;
                var originalBindings=source.bindings;byte[] originalDoc=File.ReadAllBytes(DocumentPath),originalSource=File.ReadAllBytes(SourcePath);
                string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/"+backupCategory+"/publication/"+result.BeforeFingerprint);
                Directory.CreateDirectory(folder);Backup(DocumentPath,folder);Backup(SourcePath,folder);
                try
                {
                    // Validate before publication; include both writes in the same rollback scope.
                    File.WriteAllText(DocumentPath,next,new UTF8Encoding(false));
                    AssetDatabase.ImportAsset(DocumentPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    source.document=Required<TextAsset>(DocumentPath);source.bindings=bindings.ToArray();
                    EditorUtility.SetDirty(source);AssetDatabase.SaveAssetIfDirty(source);
                    result.AfterFingerprint=source.ContentFingerprint;
                    if(result.AfterFingerprint!=expected)throw new IOException("导入后地点指纹与预检不一致。");
                    File.WriteAllLines(Path.Combine(folder,"published.txt"),new[]{"before="+result.BeforeFingerprint,"after="+result.AfterFingerprint,"ids="+string.Join(",",ids)});
                }
                catch
                {
                    source.bindings=originalBindings;
                    File.WriteAllBytes(DocumentPath,originalDoc);File.WriteAllBytes(SourcePath,originalSource);
                    AssetDatabase.ImportAsset(DocumentPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    AssetDatabase.ImportAsset(SourcePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    throw;
                }
                return result;
            }
            finally { Object.DestroyImmediate(staged);Object.DestroyImmediate(data); }
        }
        static JObject Entry(string id,PcgSiteAppearance a,SettlementDefinition d,string path,string guid,JObject version)
        {
            var food=new JArray();foreach(SettlementFood v in Enum.GetValues(typeof(SettlementFood)))if(v!=SettlementFood.Unknown && (d.food&v)==v)food.Add(v.ToString());
            return new JObject {
                ["id"]=id,["kind"]=Kind(d.scale),["scale"]=d.scale.ToString(),["status"]=d.status.ToString(),["centerCell"]=a.centerCell,
                ["appearancePosition"]=Vector(a.position),["appearanceRotation"]=Vector(a.rotation),
                ["appearance"]=new JObject{["path"]=path,["guid"]=guid},
                ["footprint"]=new JObject{["reservedCells"]=a.reservedCells.Length},
                ["version"]=new JObject{["revision"]=(string)version["revision"],["deltaHash"]=(string)version["deltaHash"]},
                ["proposed"]=new JObject{["livelihood"]=d.livelihood.ToString(),["heat"]=d.heating.ToString(),["water"]=d.water.ToString(),["power"]=d.power.ToString(),["food"]=food},
                ["route"]=new JObject{["connected"]=false,["note"]="Exterior settlement; no new railway, station, or stop."}
            };
        }
        static void ValidateWorld(PcgWorldPresentation p,PcgPlaceSource staged,Selection[] selections,string[] ids)
        {
            var map=p.world.LoadMapData();var rail=p.world.LoadFinalRail(map);var stations=p.world.LoadStations(map,rail);
            var landscape=p.landscape.Read(map,p.world.mapSource.Revision,rail.File.pHash,stations.SourceHash);
            var ground=new MapProtectedSurface(map,p.sharedSurface,landscape.Delta);
            PcgPlacePreparation.Apply(staged,p.world,map,ground,rail.File.pHash,stations.SourceHash,p.landscape);
            PcgBranchPreparation.Apply(p.branches,p.world,map,rail,p.landscape);
            var branchCells=new HashSet<int>(map.Branches.SelectMany(b=>b.ReservedCells));
            for(int i=0;i<selections.Length;i++)
            {
                var a=selections[i].Appearance;
                if(a.reservedCells.Any(branchCells.Contains))throw new InvalidDataException(a.name+" 占地碰到现役支线。");
                if(!map.Layout.TryGetPlaceAtCell(a.centerCell,out var place)||place.PlaceId!=ids[i] || place.Scale!=selections[i].Definition.scale)
                    throw new InvalidDataException(a.name+" 的统一地点登记结果不符。");
            }
        }
        static string Kind(SettlementScale scale)
        {
            switch(scale){case SettlementScale.City:return "city";case SettlementScale.Town:return "town";case SettlementScale.Village:return "village";case SettlementScale.Dwelling:return "dwelling";
                default:throw new InvalidDataException("不支持本批发布的聚落规模："+scale);}
        }
        static bool ContainsFields(JToken actual,JToken expected)
        {
            if(expected is JObject obj)return actual is JObject existing && obj.Properties().All(p=>existing.TryGetValue(p.Name,out var value)&&ContainsFields(value,p.Value));
            if(expected is JArray arr)return actual is JArray other && arr.Count==other.Count && arr.Select((t,i)=>ContainsFields(other[i],t)).All(v=>v);
            if(expected.Type==JTokenType.Float && (actual.Type==JTokenType.Float || actual.Type==JTokenType.Integer))return Math.Abs((double)actual-(double)expected)<.0001;
            return JToken.DeepEquals(actual,expected);
        }
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
        // Preserve float round-trip precision through JObject's parser (avoid float formatting drift).
        static JArray Vector(Vector3 v)=>new JArray((double)v.x,(double)v.y,(double)v.z);
        static T Required<T>(string path) where T:Object {var a=AssetDatabase.LoadAssetAtPath<T>(path);if(!a)throw new FileNotFoundException("缺少已保存资产："+path);return a;}
        static void Backup(string path,string folder)
        {
            string target=Path.Combine(folder,Path.GetFileName(path));if(!File.Exists(target))File.Copy(path,target);
            if(File.Exists(path+".meta") && !File.Exists(target+".meta"))File.Copy(path+".meta",target+".meta");
        }
    }
}
