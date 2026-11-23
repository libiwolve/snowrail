using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Explicit, backed-up replacement of one settlement in the saved main scene.</summary>
    public static class RiverbendSandboxTools
    {
        const string ScenePath="Assets/Scenes/SandboxMap.unity";
        const string PilotScene="Assets/Scenes/RiverbendMapPilot12941.unity";
        const string PilotRoot="Assets/Art/RiverbendTown/MapPilot12941";
        const string Output="Assets/Art/RiverbendTown/Sandbox12941";
        const string TownName="[Town12941] 河湾暖站";
        static string ArtDir
        {
            get
            {
                var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-riverbendOutput");
                return i>=0&&i+1<args.Length?Path.GetFullPath(args[i+1]):Path.GetFullPath(Path.Combine(Application.dataPath,"../../../美术/河湾暖站-v01"));
            }
        }
        [Serializable] class Plan { public int centerCell,stationCell,waterCell; public int[] reservedCells; public Vector3 prefabRoot,origin,station,dock;public float yaw; }
        [Serializable] class Settlement { public int[] level;public SettlementLayer.CenterDto[] centers; }
        [Serializable] class Report
        {
            public string backup,scene=ScenePath;
            public Vector3 mapOffset,townWorld;
            public int oldTownCells,clearanceCells,modifiedMeshes,removedTriangles,retainedTriangles;
            public string[] edits;
        }
        class Edit { public MeshFilter filter;public Mesh oldMesh,newMesh;public int removed,kept;public string group; }
        static MapDataDto map;
        static HashSet<int> clear;
        static Transform mapRoot;

        [InitializeOnLoadMethod]
        static void Pending()
        {
            string request=Path.Combine(ArtDir,"replace-sandbox12941.request");
            if(Application.isBatchMode || !File.Exists(request)) return;
            EditorApplication.delayCall+=()=>
            {
                if(!File.Exists(request))return;
                File.Delete(request);
                try {Replace();}
                catch(Exception e){File.WriteAllText(Path.Combine(ArtDir,"sandbox12941-status.txt"),"FAILED\n"+e);Debug.LogException(e);}
            };
        }

        [MenuItem("Snowrail/Art/定位 Sandbox 中的河湾暖站")]
        public static void Focus()
        {
            var scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.IsValid()||!scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var town=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t=>t.name==TownName);
            if(!town)throw new InvalidOperationException("Town 12941 has not been installed in SandboxMap.");
            Selection.activeGameObject=town.gameObject;
            var view=SceneView.lastActiveSceneView;
            if(view) {view.LookAt(town.position+new Vector3(3,1,3),Quaternion.Euler(48,25,0),13,false,true);view.Repaint();}
        }

        [MenuItem("Snowrail/Art/替换 Sandbox 的 12941 号聚落（备份后保存）")]
        public static void Replace()
        {
            string status=Path.Combine(ArtDir,"sandbox12941-status.txt");
            File.WriteAllText(status,"RUNNING - loading SandboxMap");
            var scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.IsValid()||!scene.isLoaded) scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            mapRoot=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
            if(mapRoot.Find(TownName)) {Focus();File.WriteAllText(status,"SUCCESS - already installed");return;}
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(PilotRoot+"/placement.json"));
            map=JsonUtility.FromJson<MapDataDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,plan.centerCell==12941?"map_winter304x216.json":"INVALID")));
            var settlements=JsonUtility.FromJson<Settlement>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"settlement_winter304x216.json")));
            if(!settlements.centers.Any(c=>c.i==12941 && c.lv==2 && !c.lost))throw new InvalidOperationException("Source settlement changed; resurvey required.");
            var oldTown=ConnectedTown(settlements.level,12941);
            clear=new HashSet<int>(plan.reservedCells);clear.UnionWith(oldTown);
            var settlementGroup=mapRoot.Find("[PCG聚落]");
            if(!settlementGroup)throw new InvalidOperationException("Original settlement layer not found.");
            // Include contiguous old settlement ground touching the target, while protecting all other centers.
            var oldGround=settlementGroup.Find("地面");
            if(oldGround)
            {
                var occupied=new HashSet<int>();
                foreach(var f in oldGround.GetComponentsInChildren<MeshFilter>())
                {
                    var v=f.sharedMesh.vertices;var tri=f.sharedMesh.triangles;
                    var matrix=mapRoot.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    for(int i=0;i<tri.Length;i+=3)occupied.Add(Cell(matrix.MultiplyPoint3x4((v[tri[i]]+v[tri[i+1]]+v[tri[i+2]])/3)));
                }
                var queue=new Queue<int>(oldTown.Where(occupied.Contains));var found=new HashSet<int>(queue);
                while(queue.Count>0)
                {
                    int id=queue.Dequeue();
                    foreach(int n in map.cells[id].nb)if(occupied.Contains(n)&&found.Add(n))queue.Enqueue(n);
                }
                if(settlements.centers.Any(c=>c.i!=12941&&found.Contains(c.i)))throw new InvalidOperationException("Old ground connects another named settlement; refusing broad removal.");
                if(found.Count>350)throw new InvalidOperationException("Old settlement ground is too broad for a single-town replacement.");
                oldTown.UnionWith(found);clear.UnionWith(found);
            }
            if(settlements.centers.Any(c=>c.i!=12941&&clear.Contains(c.i)))throw new InvalidOperationException("Clearance intersects another settlement center.");
            CheckTerrain(plan.station);
            string backupDir=Path.Combine(ArtDir,"Sandbox备份");Directory.CreateDirectory(backupDir);
            string backup=Path.Combine(backupDir,"SandboxMap-before12941-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity");
            if(scene.isDirty)
            {
                if(!EditorSceneManager.SaveScene(scene,backup,true))throw new IOException("Could not preserve unsaved scene state in backup.");
            }
            else File.Copy(ScenePath,backup,false);
            if(new FileInfo(backup).Length<1000000)throw new IOException("Backup is unexpectedly small.");
            File.WriteAllText(status,"RUNNING - backup saved; preparing local mesh replacement\n"+backup);
            var edits=new List<Edit>();
            var groups=new[]{"[PCG聚落]","[PCG树]","[PCG灌木]","[PCG土斑]","[PCG石头]"};
            Bounds area=new Bounds(mapRoot.TransformPoint(plan.prefabRoot),Vector3.zero);
            foreach(int id in clear) area.Encapsulate(mapRoot.TransformPoint(new Vector3(map.cells[id].x,0,map.cells[id].z)));
            area.Expand(new Vector3(5,400,5));
            try
            {
                for(int g=0;g<groups.Length;g++)
                {
                    EditorUtility.DisplayProgressBar("河湾暖站接入",groups[g]+"：保留范围外几何",g/(float)groups.Length);
                    var group=mapRoot.Find(groups[g]);if(!group)continue;
                    foreach(var f in group.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var renderer=f.GetComponent<Renderer>();
                        if(!renderer || !renderer.bounds.Intersects(area))continue;
                        var edit=Prepare(f,groups[g]);if(edit!=null)edits.Add(edit);
                    }
                }
            }
            finally {EditorUtility.ClearProgressBar();}
            if(!edits.Any(e=>e.group=="[PCG聚落]"&&e.filter.name=="建筑"&&e.removed>0))throw new InvalidOperationException("No old buildings removed at the target. Scene has not been changed.");
            Directory.CreateDirectory(Output+"/Meshes");AssetDatabase.Refresh();
            int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Replace town 12941 with Riverbend");
            GameObject installed=null;
            var report=new Report {backup=backup,mapOffset=mapRoot.position,townWorld=mapRoot.TransformPoint(plan.prefabRoot),oldTownCells=oldTown.Count,clearanceCells=clear.Count};
            try
            {
                int index=0;
                foreach(var e in edits)
                {
                    string path=Output+"/Meshes/Replacement"+(index++).ToString("D3")+".asset";
                    path=AssetDatabase.GenerateUniqueAssetPath(path);
                    AssetDatabase.CreateAsset(e.newMesh,path);
                    Undo.RecordObject(e.filter,"Local town clearance");e.filter.sharedMesh=e.newMesh;
                    var collider=e.filter.GetComponent<MeshCollider>();
                    if(collider&&collider.sharedMesh==e.oldMesh) {Undo.RecordObject(collider,"Local collision clearance");collider.sharedMesh=e.newMesh;}
                    report.removedTriangles+=e.removed;report.retainedTriangles+=e.kept;
                }
                installed=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PilotRoot+"/Town12941Placement.prefab"),scene);
                installed.name=TownName;
                installed.transform.SetParent(mapRoot,false);
                installed.transform.localPosition=plan.prefabRoot;
                installed.transform.localRotation=Quaternion.identity;installed.transform.localScale=Vector3.one;
                Undo.RegisterCreatedObjectUndo(installed,"Place real town");
                var reference=installed.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.StartsWith("SCALE REFERENCE ONLY"));
                if(reference)Undo.DestroyObjectImmediate(reference.gameObject);
                // The detailed branch is an overlay; the existing graph and route components stay intact.
                var pilot=SceneManager.GetSceneByPath(PilotScene);bool opened=!pilot.IsValid()||!pilot.isLoaded;
                if(opened)pilot=EditorSceneManager.OpenScene(PilotScene,OpenSceneMode.Additive);
                try
                {
                    var rail=pilot.GetRootGameObjects().Single(g=>g.name=="Existing railway - original branch coordinates");
                    var clone=Object.Instantiate(rail);clone.name="Station branch detail - existing route preserved";
                    SceneManager.MoveGameObjectToScene(clone,scene);clone.transform.SetParent(mapRoot,false);
                    clone.transform.localPosition=Vector3.zero;clone.transform.localRotation=Quaternion.identity;
                    Undo.RegisterCreatedObjectUndo(clone,"Station branch detail");
                    clone.transform.SetParent(installed.transform,true);
                }
                finally {if(opened)EditorSceneManager.CloseScene(pilot,true);SceneManager.SetActiveScene(scene);}
                var stop=installed.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Station stop anchor - cell 13244");
                float stopError=Vector3.Distance(stop.position,mapRoot.TransformPoint(plan.station+Vector3.up*.09f));
                if(stopError>.01f)throw new InvalidOperationException("Station position mismatch: "+stopError);
                if(installed.GetComponentsInChildren<MeshRenderer>().Any(r=>r.sharedMaterials.Any(m=>!m)))throw new InvalidOperationException("Missing town material.");
                report.modifiedMeshes=edits.Count;
                report.edits=edits.Select(e=>e.group+"/"+e.filter.name+": removed "+e.removed+", retained "+e.kept+" triangles").ToArray();
                File.WriteAllText(Output+"/replacement-report.json",JsonUtility.ToJson(report,true));
                AssetDatabase.SaveAssets();
                Capture(scene,plan);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("Failed to save SandboxMap.");
                Undo.CollapseUndoOperations(undo);
                Focus();
                File.WriteAllText(status,"SUCCESS\nSandboxMap saved.\nBackup: "+backup+"\nWorld: "+installed.transform.position+"\n"+string.Join("\n",report.edits));
                Debug.Log("SANDBOX_RIVERBEND_REPLACED\n"+JsonUtility.ToJson(report,true));
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        static HashSet<int> ConnectedTown(int[] levels,int seed)
        {
            var result=new HashSet<int>{seed};var queue=new Queue<int>();queue.Enqueue(seed);
            while(queue.Count>0)
            {
                int c=queue.Dequeue();foreach(int n in map.cells[c].nb)if(levels[n]==2&&result.Add(n))queue.Enqueue(n);
            }
            return result;
        }
        static int Cell(Vector3 p)
        {
            int row=Mathf.Clamp(Mathf.RoundToInt(p.z/1.5f),0,map.rows-1);
            int col=Mathf.Clamp(Mathf.RoundToInt(p.x/map.cellW-(row%2)*.5f),0,map.cols-1);
            int best=row*map.cols+col;float dist=Distance(p,map.cells[best]);
            foreach(int n in map.cells[best].nb) {float d=Distance(p,map.cells[n]);if(d<dist){best=n;dist=d;}}
            return best;
        }
        static float Distance(Vector3 p,MapCellDto c) {return (p.x-c.x)*(p.x-c.x)+(p.z-c.z)*(p.z-c.z);}
        static void CheckTerrain(Vector3 point)
        {
            var root=mapRoot.Find("[PCG地形]");if(!root)throw new InvalidOperationException("Terrain layer missing.");
            float best=float.MaxValue,height=0;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var r=f.GetComponent<Renderer>();var world=mapRoot.TransformPoint(point);
                if(world.x<r.bounds.min.x-2||world.x>r.bounds.max.x+2||world.z<r.bounds.min.z-2||world.z>r.bounds.max.z+2)continue;
                var matrix=mapRoot.worldToLocalMatrix*f.transform.localToWorldMatrix;
                foreach(var v in f.sharedMesh.vertices)
                {
                    var p=matrix.MultiplyPoint3x4(v);float d=(p.x-point.x)*(p.x-point.x)+(p.z-point.z)*(p.z-point.z);
                    if(d<best-.00001f || (Mathf.Abs(d-best)<.00001f&&p.y>height)){best=d;height=p.y;}
                }
            }
            if(best>.02f || Mathf.Abs(height-point.y)>.08f)throw new InvalidOperationException("Saved map height does not match surveyed station: "+height+" vs "+point.y);
        }
        static int Find(int[] parent,int i) {while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
        static void Union(int[] parent,int a,int b) {a=Find(parent,a);b=Find(parent,b);if(a!=b)parent[b]=a;}
        static Edit Prepare(MeshFilter filter,string group)
        {
            Mesh mesh=filter.sharedMesh;if(!mesh)return null;
            Vector3[] vertices=mesh.vertices;int count=vertices.Length;var parent=new int[count];
            var weld=new Dictionary<Vector3,int>(count);
            for(int i=0;i<count;i++){parent[i]=i;if(weld.TryGetValue(vertices[i],out int same))Union(parent,i,same);else weld.Add(vertices[i],i);}
            var indices=new int[mesh.subMeshCount][];
            for(int s=0;s<indices.Length;s++)
            {
                if(mesh.GetTopology(s)!=MeshTopology.Triangles)throw new InvalidOperationException("Nontriangle scenery mesh: "+filter.name);
                var tr=indices[s]=mesh.GetTriangles(s);
                for(int i=0;i<tr.Length;i+=3){Union(parent,tr[i],tr[i+1]);Union(parent,tr[i],tr[i+2]);}
            }
            var matrix=mapRoot.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var bounds=new Dictionary<int,Bounds>();
            for(int i=0;i<count;i++)
            {
                int k=Find(parent,i);Vector3 p=matrix.MultiplyPoint3x4(vertices[i]);
                if(bounds.TryGetValue(k,out Bounds b)){b.Encapsulate(p);bounds[k]=b;}else bounds[k]=new Bounds(p,Vector3.zero);
            }
            var remove=new HashSet<int>();
            foreach(var pair in bounds)
            {
                var b=pair.Value;
                if(clear.Contains(Cell(b.center)))remove.Add(pair.Key);
            }
            int removed=0,kept=0;var filtered=new List<int>[indices.Length];
            for(int s=0;s<indices.Length;s++)
            {
                var tr=indices[s];var keep=filtered[s]=new List<int>(tr.Length);
                for(int i=0;i<tr.Length;i+=3)
                {if(remove.Contains(Find(parent,tr[i])))removed++;else {keep.Add(tr[i]);keep.Add(tr[i+1]);keep.Add(tr[i+2]);kept++;}}
            }
            if(removed==0)return null;
            var copy=Object.Instantiate(mesh);copy.name=mesh.name+"_without12941";
            for(int s=0;s<indices.Length;s++)copy.SetTriangles(filtered[s],s,false);
            copy.RecalculateBounds();
            // Every retained triangle keeps its exact vertex indices, attributes and material slot.
            if(kept+removed!=indices.Sum(a=>a.Length/3))throw new InvalidOperationException("Triangle accounting failed.");
            return new Edit {filter=filter,oldMesh=mesh,newMesh=copy,removed=removed,kept=kept,group=group};
        }
        static void Capture(Scene scene,Plan plan)
        {
            var cam=new GameObject("Temporary town verification camera").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(cam.gameObject,scene);cam.scene=scene;
            cam.orthographic=true;cam.orthographicSize=11;cam.nearClipPlane=.1f;cam.farClipPlane=180;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.18f,.22f,.26f);
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var q=Quaternion.Euler(0,plan.yaw,0);
            var target=mapRoot.TransformPoint(plan.origin+q*new Vector3(-.6f,1,1.2f));
            var offset=mapRoot.TransformVector(q*new Vector3(16,27,-22));
            cam.transform.position=target+offset;cam.transform.LookAt(target);
            var rt=new RenderTexture(1600,1100,24);rt.Create();var previous=RenderTexture.active;
            try
            {
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                var tex=new Texture2D(1600,1100,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1100),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(ArtDir,"09-sandbox-town.png"),tex.EncodeToPNG());Object.DestroyImmediate(tex);
            }
            finally{cam.targetTexture=null;RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(cam.gameObject);}
        }

        public static void VerifySaved()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            mapRoot=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
            var town=mapRoot.Find(TownName);
            if(!town)throw new InvalidOperationException("Saved town is missing.");
            var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(PilotRoot+"/placement.json"));
            var report=JsonUtility.FromJson<Report>(File.ReadAllText(Output+"/replacement-report.json"));
            if(Vector3.Distance(town.position,report.townWorld)>.001f || Vector3.Distance(mapRoot.position,report.mapOffset)>.001f)
                throw new InvalidOperationException("Saved map/town transform changed.");
            if(town.GetComponentsInChildren<Transform>(true).Any(t=>t.name.StartsWith("SCALE REFERENCE ONLY")&&t.gameObject.activeInHierarchy))
                throw new InvalidOperationException("Scale reference is still visible in production scene.");
            foreach(var r in town.GetComponentsInChildren<MeshRenderer>(true))
                if(r.sharedMaterials.Any(m=>!m)||!r.GetComponent<MeshFilter>().sharedMesh)throw new InvalidOperationException("Missing saved town mesh or material.");
            var replacements=mapRoot.GetComponentsInChildren<MeshFilter>(true).Where(f=>AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(Output+"/Meshes/")).ToArray();
            int retained=replacements.Sum(f=>Enumerable.Range(0,f.sharedMesh.subMeshCount).Sum(s=>(int)f.sharedMesh.GetIndexCount(s)/3));
            if(replacements.Length!=report.modifiedMeshes||retained!=report.retainedTriangles)throw new InvalidOperationException("Saved clearance mesh accounting failed.");
            Capture(scene,plan);
            File.WriteAllText(Path.Combine(ArtDir,"sandbox12941-verified.txt"),"PASS - saved SandboxMap reopened\nTown world: "+town.position+"\nModified meshes: "+replacements.Length+"\nRetained triangles in edited meshes: "+retained+"\nRemoved triangles: "+report.removedTriangles);
            Debug.Log("SANDBOX_RIVERBEND_SAVED_VERIFIED");
        }
    }
}
