using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class SettlementGenerationPreview
    {
        public const string Root="Assets/Art/SettlementGeneration";
        public const string ScenePath="Assets/Scenes/SettlementGenerationReview.unity";
        public static string Output
        {
            get { var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,"-terraceOutput");return i<0 ? Path.GetFullPath(Path.Combine(Application.dataPath,"../../../美术/城镇生成-v01")) : a[i+1]; }
        }

        public static void Build()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Output);Directory.CreateDirectory(Root);AssetDatabase.Refresh();
            var requests=SettlementGenerationAssets.Install();
            var requestPaths=requests.Select(AssetDatabase.GetAssetPath).ToArray();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
            requests=requestPaths.Select(AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>).ToArray();
            var light=Object.FindObjectOfType<Light>();light.transform.rotation=Quaternion.Euler(48,-32,0);light.intensity=1.1f;light.shadowStrength=.55f;
            RenderSettings.ambientLight=new Color(.65f,.7f,.74f);
            var gallery=new GameObject("Three procedural towns");
            for(int i=0;i<requests.Length;i++)
            {
                var map=PreviewMap(i==1 ? .045f : 0);
                var request=Object.Instantiate(requests[i]);request.siteId=528;
                var recipe=SettlementRecipeGenerator.Generate(request);
                SettlementCompositionBaker.Result baked=null;
                try
                {
                    baked=SettlementCompositionBaker.Build(recipe,map);
                    SettlementGenerationChecks.Geometry(recipe,baked,map);
                    var origin=baked.root.transform.position;
                    baked.root.transform.position=Vector3.zero;
                    SaveAsset(recipe,Root+"/"+requests[i].name+"_Recipe.asset");
                    var prefab=PrefabUtility.SaveAsPrefabAsset(baked.root,Root+"/"+requests[i].name+".prefab");
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,gallery.transform);
                    instance.name=recipe.displayName;instance.transform.localPosition=new Vector3(i*32,0,0);
                    var ground=Ground(map,origin,i);
                    ground.transform.SetParent(gallery.transform,false);ground.transform.localPosition=instance.transform.localPosition;
                    File.WriteAllLines(Path.Combine(Output,"layout-"+i+".txt"),baked.notes);
                }
                finally { if(baked!=null)Object.DestroyImmediate(baked.root);if(!AssetDatabase.Contains(recipe))Object.DestroyImmediate(recipe);Object.DestroyImmediate(request); }
            }
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            EditorSceneManager.OpenScene(ScenePath);
            requests=requestPaths.Select(AssetDatabase.LoadAssetAtPath<SettlementGenerationRequest>).ToArray();
            gallery=GameObject.Find("Three procedural towns");
            for(int i=0;i<3;i++) TerraceTownReview.Capture(gallery.transform,new Vector3(i*32,1,-4),12,"town-"+i+".png",25);
            TerraceTownReview.Capture(gallery.transform,new Vector3(32,1,-4),35,"towns-overview.png",-30);
            SettlementGenerationChecks.Run(requests);
            Debug.Log("SETTLEMENT_GENERATION_VERIFIED");
        }
        public static MapData PreviewMap(float slope)
        {
            const int size=32;float width=Mathf.Sqrt(3);var cells=new MapCellDto[size*size];
            for(int r=0;r<size;r++) for(int c=0;c<size;c++)
            {
                var nb=new List<int>();
                for(int dr=-1;dr<=1;dr++)for(int dc=-1;dc<=1;dc++)
                {
                    int nr=r+dr,nc=c+dc;if(nr<0||nc<0||nr>=size||nc>=size||(dr==0&&dc==0))continue;
                    float dx=(nc+(nr&1)*.5f-c-(r&1)*.5f)*width,dz=dr*1.5f;
                    if(dx*dx+dz*dz<3.1f) nb.Add(nr*size+nc);
                }
                int id=r*size+c;cells[id]=new MapCellDto{i=id,x=(c+(r&1)*.5f)*width,z=r*1.5f,h=(16-r)*1.5f*slope,nb=nb.ToArray(),dn=-1,terr=2};
            }
            var map=new MapData(new MapDataDto{cols=size,rows=size,cellW=width,relief=1,cells=cells});
            var settings=ScriptableObject.CreateInstance<PcgSettings>();
            settings.layoutSource=ScriptableObject.CreateInstance<SettlementPreviewSource>();
            settings.clearance=ScriptableObject.CreateInstance<PcgClearanceSettings>();
            try{PcgLayoutPreparation.Apply(map,settings);}
            finally{Object.DestroyImmediate(settings.layoutSource);Object.DestroyImmediate(settings.clearance);Object.DestroyImmediate(settings);}
            return map;
        }
        static GameObject Ground(MapData map,Vector3 origin,int index)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            foreach(var cell in map.Cells)
            {
                var center=new Vector3(cell.X,cell.Height,cell.Z)-origin;
                if(Mathf.Abs(center.x)>10 || center.z< -15 || center.z>6) continue;
                int start=vertices.Count;vertices.Add(center);
                for(int k=0;k<6;k++) {float a=(30+k*60)*Mathf.Deg2Rad;vertices.Add(center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.992f);}
                for(int k=0;k<6;k++){triangles.Add(start);triangles.Add(start+1+(k+1)%6);triangles.Add(start+1+k);}
            }
            var mesh=new Mesh{name="PreviewGround"+index};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var path=Root+"/"+mesh.name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;EditorUtility.SetDirty(mesh);}else AssetDatabase.CreateAsset(mesh,path);
            var go=new GameObject("Preview terrain (not world map)");go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/Snow.mat");return go;
        }
        public static void SaveAsset(ScriptableObject source,string path)
        {
            source.name=Path.GetFileNameWithoutExtension(path);
            var old=AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if(old){EditorUtility.CopySerialized(source,old);EditorUtility.SetDirty(old);}else AssetDatabase.CreateAsset(source,path);
        }
    }

    public sealed class SettlementPreviewSource : PcgLayoutSource
    {
        public override PcgWorldLayout Read(MapData map)
        {
            var levels=new int[map.Cells.Length];levels[528]=2;
            return new PcgWorldLayout(map,new SettlementLayer.SettlementDto{level=levels,centers=new[]{new SettlementLayer.CenterDto{i=528,lv=2,name="Preview town"}}},new RailLayer.RailDto());
        }
    }
}
