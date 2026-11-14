using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Saved-scene art replacement only. Routing JSON and train components are not rewritten.
    public static class RiverbendRailNetworkTools
    {
        const string ScenePath="Assets/Scenes/SandboxMap.unity";
        const string RootName="[PCG铁轨-河湾样式]";
        const string AssetsRoot="Assets/Art/Railway/RiverbendStyle";
        const string Palette="Assets/Art/RiverbendTown/MapPilot12941/Materials/";
        static MapDataDto map;
        static Transform pcg;
        static float[] ground;
        static HashSet<int> bridges;
        static Dictionary<int,SortedSet<int>> graph;
        static Dictionary<Vector2Int,List<Vector3>> corridor;
        static string ArtDir
        {
            get {var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,"-riverbendOutput");return i<0?Path.GetFullPath(Path.Combine(Application.dataPath,"../../../美术/河湾暖站-v01")):a[i+1];}
        }
        [Serializable] class Report
        {
            public string backup,sourceRailHash;
            public int uniqueEdges,coveredEdges,chains,sleepers,meshes,triangles,bridgeCells,tunnelCells,junctionCell;
            public int clearanceMeshes,clearanceRemovedTriangles,clearanceRetainedTriangles;
            public float gauge=.68f,sleeperSpacing=.45f;
        }
        sealed class Geometry
        {
            public readonly List<Vector3> vertices=new List<Vector3>();
            public readonly List<int> indices=new List<int>();
            public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
            {
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var tmp=b;b=d;d=tmp;}
                int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            public void Box(Vector3 center,Vector3 along,Vector3 side,float depth,float width,float height)
            {
                var f=along*depth*.5f;var s=side*width*.5f;var u=Vector3.up*height*.5f;
                var a=center-f-s;var b=center+f-s;var c=center+f+s;var d=center-f+s;
                Face(a+u,b+u,c+u,d+u,Vector3.up);Face(a-u,d-u,c-u,b-u,Vector3.down);
                Face(a-u,b-u,b+u,a+u,-side);Face(b-u,c-u,c+u,b+u,along);
                Face(c-u,d-u,d+u,c+u,side);Face(d-u,a-u,a+u,d+u,-along);
            }
            public Mesh Mesh(string name)
            {
                var m=new Mesh {name=name,indexFormat=IndexFormat.UInt32};m.SetVertices(vertices);m.SetTriangles(indices,0);m.RecalculateNormals();m.RecalculateBounds();return m;
            }
        }
        static ulong Edge(int a,int b){return ((ulong)(uint)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);}
        static Vector3 Position(int id){var c=map.cells[id];return new Vector3(c.x,ground[id],c.z);}
        static int Cell(Vector3 p)
        {
            int row=Mathf.Clamp(Mathf.RoundToInt(p.z/1.5f),0,map.rows-1);
            int col=Mathf.Clamp(Mathf.RoundToInt(p.x/map.cellW-(row%2)*.5f),0,map.cols-1);
            int id=row*map.cols+col;float best=Distance(p,map.cells[id]);
            foreach(int n in map.cells[id].nb){float d=Distance(p,map.cells[n]);if(d<best){id=n;best=d;}}
            return id;
        }
        static float Distance(Vector3 p,MapCellDto c){return (p.x-c.x)*(p.x-c.x)+(p.z-c.z)*(p.z-c.z);}
        static float Surface(Vector3 p){int i=Cell(p);return ground[i]+(bridges.Contains(i)?.10f:0);}
        static Vector3 Side(Vector3[] p,int i)
        {
            var d=p[Math.Min(i+1,p.Length-1)]-p[Math.Max(0,i-1)];d.y=0;return new Vector3(-d.z,0,d.x).normalized;
        }
        static void Load(Scene scene)
        {
            pcg=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
            map=JsonUtility.FromJson<MapDataDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"map_winter304x216.json")));
            ground=map.cells.Select(c=>c.h).ToArray();
            // Read actual saved terrain centers, so this never silently regenerates the world.
            var seen=new HashSet<int>();
            foreach(var f in pcg.Find("[PCG地形]").GetComponentsInChildren<MeshFilter>())
            {
                var matrix=pcg.worldToLocalMatrix*f.transform.localToWorldMatrix;
                foreach(var v in f.sharedMesh.vertices)
                {
                    var p=matrix.MultiplyPoint3x4(v);int id=Cell(p);
                    if(Distance(p,map.cells[id])>.0001f)continue;
                    ground[id]=seen.Add(id)?p.y:Math.Max(ground[id],p.y);
                }
            }
            if(seen.Count<map.cells.Length*.95f)throw new InvalidOperationException("Could not survey saved terrain centers.");
        }
        [MenuItem("Snowrail/Art/定位 Sandbox 河湾样式铁轨")]
        public static void Focus()
        {
            var s=SceneManager.GetSceneByPath(ScenePath);if(!s.IsValid()||!s.isLoaded)s=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            var t=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(x=>x.name==RootName);
            Selection.activeGameObject=t.gameObject;
            var v=SceneView.lastActiveSceneView;if(v)v.LookAt(t.parent.TransformPoint(new Vector3(299,5,65)),Quaternion.Euler(48,25,0),16,false,true);
        }
        [MenuItem("Snowrail/Art/替换 Sandbox 全图铁轨外观（备份后保存）")]
        public static void Replace()
        {
            var scene=SceneManager.GetSceneByPath(ScenePath);if(!scene.IsValid()||!scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);Load(scene);
            if(pcg.Find(RootName))throw new InvalidOperationException("Rail style already installed; restore a backup before rebuilding.");
            var old=pcg.Find("[PCG铁轨]");if(!old)throw new InvalidOperationException("Original rail layer missing.");
            var json=File.ReadAllText(Path.Combine(Application.streamingAssetsPath,RailLayer.FileName));
            var dto=JsonUtility.FromJson<RailLayer.RailDto>(json);bridges=new HashSet<int>(dto.bridges??new int[0]);
            graph=new Dictionary<int,SortedSet<int>>();var edges=new HashSet<ulong>();
            foreach(var path in dto.trunk.Concat(dto.branches).Concat(dto.loops).Concat(dto.dead_ends))
            for(int i=1;i<path.p.Length;i++)
            {
                int a=path.p[i-1],b=path.p[i];if(a==b)continue;
                if(a<0||b<0||a>=ground.Length||b>=ground.Length)throw new InvalidDataException("Invalid rail cell.");
                if(!edges.Add(Edge(a,b)))continue;
                if(!graph.ContainsKey(a))graph[a]=new SortedSet<int>();if(!graph.ContainsKey(b))graph[b]=new SortedSet<int>();
                graph[a].Add(b);graph[b].Add(a);
            }
            var visited=new HashSet<ulong>();var chains=new List<List<int>>();
            foreach(int a in graph.Keys.OrderBy(x=>x).Where(x=>graph[x].Count!=2).Concat(graph.Keys.OrderBy(x=>x)).ToArray())
            foreach(int b in graph[a])
            {
                if(visited.Contains(Edge(a,b)))continue;
                var chain=new List<int>{a};int prev=a,current=b;
                while(true)
                {
                    if(!visited.Add(Edge(prev,current)))break;chain.Add(current);
                    if(graph[current].Count!=2||current==a)break;
                    int next=graph[current].First(x=>x!=prev);prev=current;current=next;
                }
                chains.Add(chain);
            }
            if(!visited.SetEquals(edges))throw new InvalidOperationException("Rail graph coverage mismatch.");
            string backup=Path.Combine(ArtDir,"Sandbox备份/SandboxMap-beforeRailStyle-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if(scene.isDirty){if(!EditorSceneManager.SaveScene(scene,backup,true))throw new IOException("Backup failed.");}else File.Copy(ScenePath,backup);
            Directory.CreateDirectory(AssetsRoot+"/Meshes");AssetDatabase.Refresh();
            var root=new GameObject(RootName);SceneManager.MoveGameObjectToScene(root,scene);root.transform.SetParent(pcg,false);
            var report=new Report {backup=backup,uniqueEdges=edges.Count,coveredEdges=visited.Count,chains=chains.Count,bridgeCells=bridges.Count,tunnelCells=dto.tunnels.Length,
                sourceRailHash=Hash(Path.Combine(Application.streamingAssetsPath,RailLayer.FileName))};
            var junctions=graph.Keys.Where(x=>graph[x].Count>2).OrderBy(x=>(Position(x)-Position(12941)).sqrMagnitude).ToArray();
            report.junctionCell=junctions.First();
            var bedMat=AssetDatabase.LoadAssetAtPath<Material>(Palette+"Foundation.mat");var steelMat=AssetDatabase.LoadAssetAtPath<Material>(Palette+"RailIron.mat");var woodMat=AssetDatabase.LoadAssetAtPath<Material>(Palette+"PierTimber.mat");
            var sleeperSites=new HashSet<Vector2Int>();
            corridor=new Dictionary<Vector2Int,List<Vector3>>();
            foreach(var chain in chains)
            {
                var temporary=new List<HexTile>();
                foreach(int id in chain){var go=new GameObject("Temporary rail sample"){hideFlags=HideFlags.HideAndDontSave};go.transform.position=Position(id);temporary.Add(go.AddComponent<HexTile>());}
                var pts=RailPath.SmoothWorld(temporary,.15f,.8f,.025f);foreach(var t in temporary)Object.DestroyImmediate(t.gameObject);
                for(int i=0;i<pts.Length;i++)
                {
                    var side=Side(pts,i);float floor=Math.Max(Surface(pts[i]),Math.Max(Surface(pts[i]+side*.48f),Surface(pts[i]-side*.48f)));
                    pts[i].y=Math.Max(pts[i].y,floor+.025f);
                }
                // Short ramp envelope across hex steps; terrain itself remains untouched.
                for(int i=1;i<pts.Length;i++)pts[i].y=Math.Max(pts[i].y,pts[i-1].y-FlatDistance(pts[i],pts[i-1])*3f);
                for(int i=pts.Length-2;i>=0;i--)pts[i].y=Math.Max(pts[i].y,pts[i+1].y-FlatDistance(pts[i],pts[i+1])*3f);
                foreach(var p in pts)
                {
                    var key=new Vector2Int(Mathf.FloorToInt(p.x/2),Mathf.FloorToInt(p.z/2));
                    if(!corridor.ContainsKey(key))corridor[key]=new List<Vector3>();corridor[key].Add(p);
                }
                var bed=new Geometry();var steel=new Geometry();var wood=new Geometry();
                for(int i=1;i<pts.Length;i++)
                {
                    var a=pts[i-1];var b=pts[i];var sa=Side(pts,i-1);var sb=Side(pts,i);
                    Strip(bed,a,b,sa,sb,.46f,0,0,true);
                    Strip(steel,a+sa*.34f,b+sb*.34f,sa,sb,.0375f,.098f,.058f,false);
                    Strip(steel,a-sa*.34f,b-sb*.34f,sa,sb,.0375f,.098f,.058f,false);
                }
                float walked=0,next=.12f;
                for(int i=1;i<pts.Length;i++)
                {
                    var a=pts[i-1];var b=pts[i];float len=Vector3.Distance(a,b);
                    while(next<=walked+len)
                    {
                        float t=(next-walked)/Math.Max(len,.00001f);var p=Vector3.Lerp(a,b,t);var side=Vector3.Lerp(Side(pts,i-1),Side(pts,i),t).normalized;
                        if(sleeperSites.Add(new Vector2Int(Mathf.RoundToInt(p.x*8),Mathf.RoundToInt(p.z*8))))
                        {wood.Box(p+Vector3.up*.029f,new Vector3(side.z,0,-side.x),side,.14f,.88f,.06f);report.sleepers++;}
                        next+=.45f;
                    }
                    walked+=len;
                }
                string label="Route "+chains.IndexOf(chain).ToString("D2")+" cells "+chain[0]+"-"+chain.Last();
                var group=new GameObject(label);group.transform.SetParent(root.transform,false);
                Emit(group.transform,"Ballast",bed.Mesh(label+" bed"),bedMat,report);
                Emit(group.transform,"Steel",steel.Mesh(label+" rails"),steelMat,report);
                Emit(group.transform,"Sleepers",wood.Mesh(label+" sleepers"),woodMat,report);
            }
            // Keep existing bridge/tunnel markers exactly; filter only their original triangles.
            foreach(var f in old.GetComponentsInChildren<MeshFilter>(true))
            {
                var m=f.sharedMesh;var colors=m.colors32;var kept=new List<int>();var tr=m.triangles;
                for(int i=0;i<tr.Length;i+=3)
                {
                    var c=colors[tr[i]];if((c.r==150&&c.g==144&&c.b==136)||(c.r==38&&c.g==36&&c.b==40))kept.AddRange(new[]{tr[i],tr[i+1],tr[i+2]});
                }
                if(kept.Count==0)continue;
                var mesh=Object.Instantiate(m);mesh.name="Original bridge and tunnel markers";mesh.SetTriangles(kept,0);mesh.RecalculateBounds();
                var go=Emit(root.transform,"Original bridge and tunnel markers",mesh,f.GetComponent<MeshRenderer>().sharedMaterial,report);
                go.transform.SetPositionAndRotation(f.transform.position,f.transform.rotation);go.transform.localScale=f.transform.localScale;
            }
            old.gameObject.SetActive(false);
            var town=pcg.Find("[Town12941] 河湾暖站");if(!town)throw new InvalidOperationException("Town missing.");
            var overlay=town.Find("Station branch detail - existing route preserved");
            if(overlay)foreach(var r in overlay.GetComponentsInChildren<Renderer>(true))if(r.name!="Terminal buffer beam")r.enabled=false;
            ClearVegetation(report);
            AssetDatabase.SaveAssets();File.WriteAllText(AssetsRoot+"/replacement-report.json",JsonUtility.ToJson(report,true));
            EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Scene save failed.");
            Debug.Log("RIVERBEND_NETWORK_REPLACED "+JsonUtility.ToJson(report));
        }
        static float FlatDistance(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
        static int Find(int[] parent,int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
        static void Union(int[] parent,int a,int b){a=Find(parent,a);b=Find(parent,b);if(a!=b)parent[b]=a;}
        static bool InCorridor(Vector3 p,float radius)
        {
            int x=Mathf.FloorToInt(p.x/2),z=Mathf.FloorToInt(p.z/2);
            for(int a=x-1;a<=x+1;a++)for(int b=z-1;b<=z+1;b++)
                if(corridor.TryGetValue(new Vector2Int(a,b),out var points))
                    foreach(var q in points)if((p.x-q.x)*(p.x-q.x)+(p.z-q.z)*(p.z-q.z)<radius*radius)return true;
            return false;
        }
        static void ClearVegetation(Report report)
        {
            foreach(string groupName in new[]{"[PCG树]","[PCG灌木]","[PCG石头]"})
            {
                var group=pcg.Find(groupName);if(!group)continue;
                foreach(var f in group.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m=f.sharedMesh;if(!m)continue;
                    var bounds=f.GetComponent<Renderer>().bounds;
                    bool nearby=corridor.Values.Any(points=>points.Any(p=>bounds.SqrDistance(pcg.TransformPoint(p))<9));
                    if(!nearby)continue;
                    var verts=m.vertices;var parent=new int[verts.Length];var weld=new Dictionary<Vector3,int>(verts.Length);
                    for(int i=0;i<verts.Length;i++){parent[i]=i;if(weld.TryGetValue(verts[i],out int j))Union(parent,i,j);else weld[verts[i]]=i;}
                    var triangles=new int[m.subMeshCount][];
                    for(int s=0;s<triangles.Length;s++)
                    {
                        var t=triangles[s]=m.GetTriangles(s);for(int i=0;i<t.Length;i+=3){Union(parent,t[i],t[i+1]);Union(parent,t[i],t[i+2]);}
                    }
                    var matrix=pcg.worldToLocalMatrix*f.transform.localToWorldMatrix;var componentBounds=new Dictionary<int,Bounds>();
                    for(int i=0;i<verts.Length;i++)
                    {
                        int id=Find(parent,i);var p=matrix.MultiplyPoint3x4(verts[i]);
                        if(componentBounds.TryGetValue(id,out var b)){b.Encapsulate(p);componentBounds[id]=b;}else componentBounds[id]=new Bounds(p,Vector3.zero);
                    }
                    float radius=groupName=="[PCG树]"?1.05f:.78f;
                    var remove=new HashSet<int>(componentBounds.Where(kv=>InCorridor(kv.Value.center,radius)).Select(kv=>kv.Key));
                    var filtered=new List<int>[triangles.Length];int removed=0,retained=0;
                    for(int s=0;s<triangles.Length;s++)
                    {
                        var t=triangles[s];filtered[s]=new List<int>(t.Length);
                        for(int i=0;i<t.Length;i+=3)
                        {
                            if(remove.Contains(Find(parent,t[i])))removed++;
                            else {filtered[s].Add(t[i]);filtered[s].Add(t[i+1]);filtered[s].Add(t[i+2]);retained++;}
                        }
                    }
                    if(removed==0)continue;
                    if(removed+retained!=triangles.Sum(t=>t.Length/3))throw new Exception("Clearance accounting failed.");
                    var copy=Object.Instantiate(m);copy.name=m.name+"_rail_clearance";
                    for(int s=0;s<filtered.Length;s++)copy.SetTriangles(filtered[s],s,false);copy.RecalculateBounds();
                    string path=AssetsRoot+"/Meshes/Clearance"+report.clearanceMeshes.ToString("D3")+".asset";
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing){EditorUtility.CopySerialized(copy,existing);Object.DestroyImmediate(copy);copy=existing;EditorUtility.SetDirty(copy);}else AssetDatabase.CreateAsset(copy,path);
                    f.sharedMesh=copy;var collider=f.GetComponent<MeshCollider>();if(collider&&collider.sharedMesh==m)collider.sharedMesh=copy;
                    report.clearanceMeshes++;report.clearanceRemovedTriangles+=removed;report.clearanceRetainedTriangles+=retained;
                }
            }
        }
        static void Strip(Geometry g,Vector3 a,Vector3 b,Vector3 sa,Vector3 sb,float half,float top,float bottom,bool bed)
        {
            var al=a-sa*half+Vector3.up*top;var ar=a+sa*half+Vector3.up*top;
            var bl=b-sb*half+Vector3.up*top;var br=b+sb*half+Vector3.up*top;
            g.Face(al,bl,br,ar,Vector3.up);
            var abl=al;var abr=ar;var bbl=bl;var bbr=br;
            abl.y=bed?Math.Min(a.y-.04f,Surface(al)-.025f):a.y+bottom;
            abr.y=bed?Math.Min(a.y-.04f,Surface(ar)-.025f):a.y+bottom;
            bbl.y=bed?Math.Min(b.y-.04f,Surface(bl)-.025f):b.y+bottom;
            bbr.y=bed?Math.Min(b.y-.04f,Surface(br)-.025f):b.y+bottom;
            g.Face(al,abl,bbl,bl,-sa);g.Face(ar,br,bbr,abr,sa);
        }
        static GameObject Emit(Transform parent,string name,Mesh mesh,Material mat,Report report)
        {
            if(!mat)throw new InvalidOperationException("Missing rail material.");
            string path=AssetsRoot+"/Meshes/Rail"+report.meshes.ToString("D3")+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(mesh);}
            else AssetDatabase.CreateAsset(mesh,path);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
            report.meshes++;report.triangles+=mesh.triangles.Length/3;return go;
        }
        static string Hash(string file){using(var sha=System.Security.Cryptography.SHA256.Create())using(var f=File.OpenRead(file))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");}
        public static void VerifySaved()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Load(scene);
            var report=JsonUtility.FromJson<Report>(File.ReadAllText(AssetsRoot+"/replacement-report.json"));
            if(Hash(Path.Combine(Application.streamingAssetsPath,RailLayer.FileName))!=report.sourceRailHash)throw new Exception("Rail source changed.");
            var root=pcg.Find(RootName);if(!root||pcg.Find("[PCG铁轨]").gameObject.activeSelf)throw new Exception("Rail replacement not active.");
            var filters=root.GetComponentsInChildren<MeshFilter>();
            if(filters.Length!=report.meshes||filters.Sum(f=>f.sharedMesh.triangles.Length/3)!=report.triangles)throw new Exception("Rail mesh totals changed.");
            foreach(var f in filters)
            {
                if(!f.sharedMesh||!AssetDatabase.Contains(f.sharedMesh)||f.GetComponent<Renderer>().sharedMaterials.Any(m=>!m||!m.shader.isSupported))throw new Exception("Invalid saved rail asset.");
                if(f.sharedMesh.vertices.Any(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)))throw new Exception("Invalid rail geometry.");
            }
            var town=pcg.Find("[Town12941] 河湾暖站");if(!town||!town.gameObject.activeSelf)throw new Exception("Town lost.");
            var overlay=town.Find("Station branch detail - existing route preserved");
            if(overlay.GetComponentsInChildren<Renderer>().Any(r=>r.name!="Terminal buffer beam"&&r.enabled))throw new Exception("Duplicate station rail.");
            var cleared=pcg.GetComponentsInChildren<MeshFilter>(true).Where(f=>AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(AssetsRoot+"/Meshes/Clearance")).ToArray();
            if(cleared.Length!=report.clearanceMeshes||cleared.Sum(f=>f.sharedMesh.triangles.Length/3)!=report.clearanceRetainedTriangles)throw new Exception("Saved vegetation clearance mismatch.");
            Capture(scene,new Vector3(304.25f,5.73f,65.23f),11,"10-sandbox-rail-town.png",Quaternion.Euler(0,60,0)*new Vector3(16,27,-22));
            Capture(scene,Position(report.junctionCell),9,"11-sandbox-rail-junction.png",new Vector3(16,27,-22));
            Capture(scene,new Vector3(263,10,162),190,"12-sandbox-rail-network.png",new Vector3(0,70,-32));
            File.WriteAllText(Path.Combine(ArtDir,"rail-network-verified.txt"),"PASS - saved SandboxMap reopened\n"+JsonUtility.ToJson(report,true));
            Debug.Log("RIVERBEND_NETWORK_SAVED_VERIFIED");
        }
        static void Capture(Scene scene,Vector3 local,float size,string filename,Vector3 offset)
        {
            var camera=new GameObject("Temporary rail review camera").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;
            camera.orthographic=true;camera.orthographicSize=size;camera.nearClipPlane=.1f;camera.farClipPlane=1200;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.18f,.22f,.26f);camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var target=pcg.TransformPoint(local);camera.transform.position=target+offset.normalized*(size*3+50);camera.transform.LookAt(target);
            var rt=new RenderTexture(1600,1100,24);rt.Create();var previous=RenderTexture.active;
            try {camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(1600,1100,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1100),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(ArtDir,filename),tex.EncodeToPNG());Object.DestroyImmediate(tex);}
            finally{camera.targetTexture=null;RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(camera.gameObject);}
        }
    }
}
