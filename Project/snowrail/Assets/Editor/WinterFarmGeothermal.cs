using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterFarmGeothermal
    {
        const string Folder="Assets/Art/WinterGrainDepotV02/Geothermal";
        const string Prefab="Assets/Art/WinterGrainDepotV02/FarmWithGrainLoading.prefab";
        const string PlacePath=WinterFoodWorldSource.Folder+"/Places.asset";
        const string MainScene="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
        internal static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/farm-geothermal");

        [MenuItem("Snowrail/聚落/接入桃花源天然地热井")]
        static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!=MainScene||EditorSceneManager.sceneCount!=1)
                throw new InvalidOperationException("请在已保存的正常长途沙盘编辑状态操作。");
            var places=AssetDatabase.LoadAssetAtPath<PcgPlaceSource>(PlacePath);
            var binding=places.bindings.Single(b=>b.placeId=="p1-farm-433343");
            if(binding.geothermal)throw new InvalidOperationException("天然地热已经接入；请编辑现有来源和预制体。");
            if(Directory.Exists(Folder))throw new IOException("保留已有地热资产，请先检查上次操作。");
            string beforeFingerprint=places.ContentFingerprint;
            var scenes=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}
                .Where(Directory.Exists).SelectMany(d=>Directory.GetFiles(d,"*.unity")).ToArray();
            string token="expectedPlaceFingerprint: "+beforeFingerprint;
            var originals=scenes.ToDictionary(p=>p,p=>File.ReadAllText(p));
            if(originals.Count<4||originals.Any(p=>p.Value.Split(new[]{token},StringSplitOptions.None).Length!=2))
                throw new InvalidDataException("保存场景不全或地点版本已改变，停止更新。");
            Directory.CreateDirectory(Output);
            Backup(Prefab,Output+"/before-prefab.prefab");Backup(PlacePath,Output+"/before-places.asset");
            foreach(var p in originals){string name=p.Key.Replace('/','_').Replace('\\','_');Backup(p.Key,Path.Combine(Output,name));}
            Photos("before");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var appearance=binding.appearance;
                var pump=root.GetComponentsInChildren<Transform>().Single(t=>t.name=="water/0");
                var before=MeshBounds(root);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                var source=ScriptableObject.CreateInstance<PcgLocalGeothermalSource>();
                source.sourceId="p1-farm-433343-natural-geothermal";source.placeId=binding.placeId;source.centerCell=appearance.centerCell;
                source.localWell=root.transform.InverseTransformPoint(pump.TransformPoint(new Vector3(.91f,.04f,-.82f)));
                source.strength=.8f;source.Validate(binding.placeId,appearance);
                var at=appearance.position+Quaternion.Euler(appearance.rotation)*source.localWell;
                int row=Mathf.RoundToInt(at.z/1.5f),col=Mathf.RoundToInt(at.x/Mathf.Sqrt(3)-.5f*(row&1));
                if(!appearance.reservedCells.Contains(row*1200+col))throw new InvalidDataException("井口超出农区既有预留格。");
                AssetDatabase.CreateAsset(source,Folder+"/NaturalHeat.asset");
                var steam=ScriptableObject.CreateInstance<PcgSteamSettings>();
                steam.steamMaterial=AssetDatabase.LoadAssetAtPath<PcgSteamSettings>("Assets/Art/WinterSettledStations/WarmSpring/WaterSteam.asset").steamMaterial;
                steam.steamRate=2.4f;steam.steamSize=1.5f;steam.steamRise=.45f;steam.steamLife=4;steam.steamRadius=.08f;
                AssetDatabase.CreateAsset(steam,Folder+"/WellSteam.asset");
                var mesh=Hex();AssetDatabase.CreateAsset(mesh,Folder+"/HexCollar.asset");
                var marker=new GameObject("天然地热取热井").AddComponent<PcgGeothermalWellExterior>();
                marker.transform.SetParent(root.transform,false);marker.transform.localPosition=source.localWell;
                marker.source=source;marker.steam=steam;marker.sourceFingerprint=source.ContentFingerprint;
                Dress(marker,mesh);
                var after=MeshBounds(root);
                if(after.min.x<before.min.x-.002f||after.min.z<before.min.z-.002f||after.max.x>before.max.x+.002f||after.max.z>before.max.z+.002f)
                    throw new InvalidDataException("井口实体超出原农区外接范围。");
                if(!PrefabUtility.SaveAsPrefabAsset(root,Prefab))throw new IOException("地热井预制体保存失败。");
                binding.geothermal=source;EditorUtility.SetDirty(places);AssetDatabase.SaveAssets();
                string afterFingerprint=places.ContentFingerprint;
                foreach(var p in originals)
                    File.WriteAllText(p.Key,p.Value.Replace(token,"expectedPlaceFingerprint: "+afterFingerprint),new System.Text.UTF8Encoding(false));
                AssetDatabase.Refresh();
                EditorSceneManager.OpenScene(MainScene);
                File.WriteAllText(Output+"/applied.txt",$"Natural source {source.sourceId}; local well {source.localWell}; strength {source.strength}.\n"+
                    $"Existing place footprint, terrain, rail and station inputs preserved. {originals.Count} saved scenes updated only at expectedPlaceFingerprint.\n"+
                    $"Before {beforeFingerprint}\nAfter {afterFingerprint}\n{PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene())}\n"+
                    "Resource declares local natural underground heat; regional GEO, air temperature, hydrology and crop-yield simulation are not altered. Boiler remains auxiliary distribution equipment.\n");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            Photos("after");
            Debug.Log("桃花源天然地热井已保存并接入地点来源："+Output);
        }

        static void Dress(PcgGeothermalWellExterior marker,Mesh hex)
        {
            Material Mat(string n)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCityVariedV03/Modules/"+n+".mat");
            var dark=Mat("暗铁");var stone=Mat("旧混凝土");
            if(!dark||!stone||!marker.steam.steamMaterial)throw new InvalidDataException("井口材质缺失。");
            var collar=new GameObject("六角井口石圈",typeof(MeshFilter),typeof(MeshRenderer));collar.transform.SetParent(marker.transform,false);
            collar.transform.localScale=new Vector3(.23f,.16f,.23f);collar.GetComponent<MeshFilter>().sharedMesh=hex;collar.GetComponent<Renderer>().sharedMaterial=stone;
            void Box(string name,Vector3 p,Vector3 size,Material mat){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;Object.DestroyImmediate(g.GetComponent<Collider>());g.transform.SetParent(marker.transform,false);g.transform.localPosition=p;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;}
            Box("取热立管",new Vector3(0,.45f,0),new Vector3(.12f,.8f,.12f),dark);
            Box("回到储热柜的换热管",new Vector3(-.21f,.81f,0),new Vector3(.50f,.12f,.12f),dark);
            Box("井口保温护套",new Vector3(0,.28f,0),new Vector3(.18f,.34f,.18f),stone);
            Box("检修阀",new Vector3(.08f,.62f,-.04f),new Vector3(.18f,.06f,.22f),dark);
            var plume=new GameObject("井口泄压白汽");plume.transform.SetParent(marker.transform,false);plume.transform.localPosition=new Vector3(.08f,.72f,0);plume.transform.localRotation=Quaternion.Euler(-90,0,0);
            var ps=plume.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings=marker.steam;var main=ps.main;main.loop=true;main.duration=5;main.prewarm=true;main.playOnAwake=true;
            main.startLifetime=settings.steamLife;main.startSpeed=settings.steamRise;main.startSize=new ParticleSystem.MinMaxCurve(settings.steamSize*.55f,settings.steamSize);main.maxParticles=40;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            var emission=ps.emission;emission.rateOverTime=settings.steamRate;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=settings.steamRadius;shape.angle=14;
            var fade=new Gradient();fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.42f,.18f),new GradientAlphaKey(0,1)});
            var color=ps.colorOverLifetime;color.enabled=true;color.color=fade;
            var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.25f,1,1));
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=settings.steamMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        static Mesh Hex()
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            void Tri(Vector3 a,Vector3 b,Vector3 c){int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);triangles.AddRange(new[]{i,i+1,i+2});}
            for(int i=0;i<6;i++){
                float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;var p=new Vector3(Mathf.Cos(a),1,Mathf.Sin(a));var q=new Vector3(Mathf.Cos(b),1,Mathf.Sin(b));
                Tri(Vector3.up,q,p);var lowP=new Vector3(p.x,0,p.z);var lowQ=new Vector3(q.x,0,q.z);Tri(p,q,lowQ);Tri(p,lowQ,lowP);
            }
            var mesh=new Mesh{name="六角地热井圈"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        static Bounds MeshBounds(GameObject root)
        {
            var renderers=root.GetComponentsInChildren<MeshRenderer>();var bounds=renderers[0].bounds;
            foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);return bounds;
        }
        static void Backup(string source,string target)
        {
            if(!File.Exists(target)){File.Copy(source,target);return;}
            if(!File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(target)))throw new IOException("现有文件与首次备份不一致，停止操作："+source);
        }

        [MenuItem("Snowrail/聚落/查看桃花源天然地热井")]
        static void View()=>Photos("after");
        static void Photos(string phase)
        {
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var appearance=boot.places.bindings.Single(b=>b.placeId.Contains("farm")).appearance;
            var site=Object.FindObjectsOfType<Transform>().Single(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject)==appearance.prefab);
            var pump=site.GetComponentsInChildren<Transform>().Single(t=>t.name=="water/0");var particles=site.GetComponentsInChildren<PcgGeothermalWellExterior>().SelectMany(w=>w.GetComponentsInChildren<ParticleSystem>()).ToArray();
            var go=new GameObject("临时地热井取景"){hideFlags=HideFlags.HideAndDontSave};string old=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try{
                Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                foreach(var ps in particles){ps.Simulate(4,true,true);ps.Pause();}
                var chunks=Object.FindObjectsOfType<MapStreamChunk>();var at=pump.position+Vector3.up;
                WinterTeamViews.Close(cam,chunks,"well-"+phase,at+new Vector3(4,3,-6),at,50);
                WinterTeamViews.Close(cam,chunks,"farm-"+phase,site.position+new Vector3(48,38,-50),site.position,58);
            }finally{foreach(var ps in particles)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",old);Object.DestroyImmediate(go);}
        }
    }
}
