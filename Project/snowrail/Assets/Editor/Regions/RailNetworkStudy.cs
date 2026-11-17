using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RailNetworkStudy
    {
        public const string Settings="Assets/Art/RegionAtlasV02/WatershedStudy/TransportNetwork.asset";
        public const string Output="../../美术/地区远征-运输网络";
        [MenuItem("Snowrail/沙盘/制作工具/生成全图运输网络草案")]
        public static void Run(){
            if(Application.isPlaying)throw new InvalidOperationException("请退出运行再生成运输网络草案。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasRailNetworkProfile>(Settings);
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasRailNetworkProfile>();AssetDatabase.CreateAsset(cfg,Settings);}
            cfg.Validate();EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();
            var network=AtlasRailNetworkPlanner.Build(plan,world.profile.routeRules,cfg);
            string folder=Output+"/"+plan.worldId;Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/network.json",JsonUtility.ToJson(network,true));
            Check(network,plan);
            Capture(plan,network,folder);
            File.WriteAllText(folder+"/result.txt",$"RAIL_NETWORK_DRAFT_PASS\nsource={plan.worldId}\nnodes={network.nodes.Length} edges={network.edges.Length} demands={network.demands.Length}\nwestHub={network.westHubId} eastHub={network.eastHubId}\ntrunk={network.demands.Count(d=>d.role==AtlasRailRole.Trunk)} links={network.demands.Count(d=>d.role==AtlasRailRole.Link)} unserved={network.unservedSiteIds.Length} nuclearGapIntervals={network.hazards.Length}\nTransport graph candidate; daily scene, terrain and settlements untouched. Saved terrain A*, shared corridors merged. Nuclear gap preserves the full edge and far-side destination. Post-strike start-goal reachability passed. Landslides, fatal bridge/cliff branches, signals, journey navigation and landmark clearance migration pending; not a playable replacement.\n");
            Debug.Log("RAIL_NETWORK_DRAFT_PASS "+folder);
        }
        public static void CaptureSaved(){
            if(!Application.isBatchMode)throw new InvalidOperationException("保存的网络草案取景仅供后台制作。");
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasRailNetworkProfile>(Settings);cfg.Validate();EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();
            string folder=Output+"/"+plan.worldId;var network=JsonUtility.FromJson<AtlasRailNetwork>(File.ReadAllText(folder+"/network.json"));
            if(network.sourceWorldId!=plan.worldId)throw new InvalidDataException("保存草案与当前自然底图不一致。");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);Capture(plan,network,folder);Debug.Log("NETWORK_CAPTURE_SAVED");
        }
        static void Check(AtlasRailNetwork n,RegionAtlasPlan p){
            var nodes=n.nodes.ToDictionary(v=>v.id);var reached=new HashSet<string>{n.nodes.First(v=>v.siteId==n.startSiteId).id};
            var queue=new Queue<string>(reached);while(queue.Count>0){string at=queue.Dequeue();foreach(var e in n.edges){string next=e.fromNodeId==at?e.toNodeId:e.toNodeId==at?e.fromNodeId:null;if(next!=null&&reached.Add(next))queue.Enqueue(next);}}
            if(reached.Count!=nodes.Count)throw new InvalidDataException("运输网络不连通。");
            foreach(var e in n.edges){
                if(Vector3.Distance(nodes[e.fromNodeId].position,e.points[0])>.001f||Vector3.Distance(nodes[e.toNodeId].position,e.points.Last())>.001f)throw new InvalidDataException("网络端点不一致。");
                if(e.fromNodeId==e.toNodeId)throw new InvalidDataException("网络生成了自接环。");
            }
            if(n.startSiteId!=p.legs[0].startSiteId||n.endSiteId!=p.legs.Last().endSiteId)throw new InvalidDataException("远征起终点改变。");
            reached.Clear();reached.Add(n.nodes.First(v=>v.siteId==n.startSiteId).id);queue=new Queue<string>(reached);
            while(queue.Count>0){string at=queue.Dequeue();foreach(var e in n.edges.Where(e=>!n.hazards.Any(h=>h.edgeId==e.id))){string next=e.fromNodeId==at?e.toNodeId:e.toNodeId==at?e.fromNodeId:null;if(next!=null&&reached.Add(next))queue.Enqueue(next);}}
            if(!reached.Contains(n.nodes.First(v=>v.siteId==n.endSiteId).id))throw new InvalidDataException("核爆切断所有起终路线。");
            foreach(var impact in p.impacts){
                if(!n.hazards.Any(h=>h.sourceId==impact.id))throw new InvalidDataException("军事运输线没有被核坑实际切断。");
                var demand=n.demands.First(d=>d.id.Contains(impact.id));var destination=p.sites.First(s=>s.id==demand.toSiteId);
                if(AtlasTracePlanner.Horizontal(destination.position,impact.position)<impact.radius+20)throw new InvalidDataException("核坑后方没有真实运输目的地。");
                if(!demand.edgeIds.Select(id=>n.edges.First(e=>e.id==id)).Any(e=>AtlasRailNetworkDamage.SurvivingSegments(e,n.hazards).Count()>=2))throw new InvalidDataException("核坑断线没有保留两侧残轨。");
            }
        }
        static void Capture(RegionAtlasPlan p,AtlasRailNetwork network,string folder){
            var root=new GameObject("运输网络草案 · 同源自然底图");root.layer=30;
            var resources=new List<Object>();
            try{
                Material Material(Color color){var m=new Material(Shader.Find("Unlit/Color")){color=color};resources.Add(m);return m;}
                var snow=Material(new Color(.79f,.82f,.79f));var water=Material(new Color(.47f,.66f,.70f));var mountain=Material(new Color(.62f,.66f,.64f));
                void Mesh(string name,List<Vector3> vertices,List<int> triangles,Material mat){var go=new GameObject(name);go.layer=30;go.transform.SetParent(root.transform,false);var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();resources.Add(mesh);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;}
                var ground=new[]{new List<Vector3>(),new List<Vector3>(),new List<Vector3>()};var faces=new[]{new List<int>(),new List<int>(),new List<int>()};
                float high=p.nature.cells.Select(c=>c.position.y).OrderBy(h=>h).ElementAt(p.nature.cells.Length*3/4);
                foreach(var c in p.nature.cells){int type=c.Wet?1:c.position.y>high?2:0;int offset=ground[type].Count;
                    var center=new Vector3(c.position.x,0,c.position.z);ground[type].Add(center);
                    for(int i=0;i<6;i++){float angle=(30+i*60)*Mathf.Deg2Rad;ground[type].Add(center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*p.nature.radius);}
                    for(int i=0;i<6;i++){faces[type].Add(offset);faces[type].Add(offset+1+(i+1)%6);faces[type].Add(offset+1+i);}}
                for(int i=0;i<3;i++)Mesh("同源自然底图"+i,ground[i],faces[i],new[]{snow,water,mountain}[i]);
                var roles=new[]{Material(new Color(.65f,.19f,.08f)),Material(new Color(.17f,.25f,.29f)),Material(new Color(.54f,.35f,.08f)),Material(new Color(.28f,.32f,.6f))};
                var old=Material(new Color(.28f,.3f,.31f));
                GameObject Lines(string title,IEnumerable<(Vector3[],Material,float)> lines){var group=new GameObject(title);group.transform.SetParent(root.transform,false);foreach(var item in lines){var go=new GameObject("铁路走向");go.layer=30;go.transform.SetParent(group.transform,false);var line=go.AddComponent<LineRenderer>();line.sharedMaterial=item.Item2;line.useWorldSpace=true;line.positionCount=item.Item1.Length;line.SetPositions(item.Item1.Select(v=>new Vector3(v.x,2,v.z)).ToArray());line.widthMultiplier=item.Item3;line.alignment=LineAlignment.View;line.numCornerVertices=2;}return group;}
                var original=Lines("原路网",p.RailLines().Select(line=>(line,old,1.8f)));
                var candidate=Lines("运输网络候选",network.edges.Select(e=>(e.points,roles[(int)e.role],e.role==AtlasRailRole.Trunk?3.3f:1.8f)));candidate.SetActive(false);
                var damaged=Lines("战后残存线路",network.edges.SelectMany(e=>AtlasRailNetworkDamage.SurvivingSegments(e,network.hazards).Select(line=>(line,roles[(int)e.role],e.role==AtlasRailRole.Trunk?3.3f:1.8f))));damaged.SetActive(false);
                var nuclear=Lines("原址核坑",p.impacts.Select(impact=>(Enumerable.Range(0,49).Select(i=>impact.position+new Vector3(Mathf.Cos(i*Mathf.PI/24),0,Mathf.Sin(i*Mathf.PI/24))*impact.radius).ToArray(),roles[0],1.6f)));nuclear.SetActive(false);
                var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                void Label(string text,Vector3 position,float size,Color color){var go=new GameObject(text);go.layer=30;go.transform.SetParent(root.transform,false);go.transform.position=position;go.transform.rotation=Quaternion.Euler(90,0,0);var label=go.AddComponent<TextMesh>();label.font=font;label.text=text;label.fontSize=48;label.characterSize=size;label.anchor=TextAnchor.MiddleCenter;label.color=color;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;}
                foreach(var s in p.sites){
                    float r=s.scale=="City"?6:s.scale=="Town"?4:2;var v=new List<Vector3>();var f=new List<int>();
                    for(int i=0;i<6;i++){float a=i*Mathf.PI/3;v.Add(new Vector3(s.position.x+Mathf.Cos(a)*r,4,s.position.z+Mathf.Sin(a)*r));}
                    for(int i=1;i<5;i++){f.Add(0);f.Add(i+1);f.Add(i);}Mesh(s.id,v,f,old);
                    Label(s.id.Replace("site-n","").Replace("site-extra-n","+")+" "+(s.scale=="City"?"C":s.scale=="Town"?"T":"v"),new Vector3(s.position.x,6,s.position.z+11),2.3f,new Color(.15f,.15f,.15f));
                }
                float width=p.Width*p.regionColumns,depth=p.Depth*p.regionRows;
                Label("START",new Vector3(p.sites.First(s=>s.id==network.startSiteId).position.x,6,40),3.5f,Color.black);
                Label("GOAL",new Vector3(p.sites.First(s=>s.id==network.endSiteId).position.x,6,40),3.5f,Color.black);
                var cameraObject=new GameObject("路网俯视取景");cameraObject.transform.SetParent(root.transform);var camera=cameraObject.AddComponent<Camera>();camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=Mathf.Max(depth*.5f,width*.5f/camera.aspect)*1.08f;camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.91f,.92f,.89f);camera.farClipPlane=2000;camera.transform.SetPositionAndRotation(new Vector3(width*.5f,1000,depth*.5f),Quaternion.Euler(90,0,0));
                RegionSceneCapture.Capture(camera,folder+"/01-原路网.png");original.SetActive(false);candidate.SetActive(true);RegionSceneCapture.Capture(camera,folder+"/02-运输网络草案.png");
                candidate.SetActive(false);damaged.SetActive(true);nuclear.SetActive(true);RegionSceneCapture.Capture(camera,folder+"/03-核爆切断后.png");
            }finally{Object.DestroyImmediate(root);foreach(var resource in resources)Object.DestroyImmediate(resource);}
        }
    }
}
