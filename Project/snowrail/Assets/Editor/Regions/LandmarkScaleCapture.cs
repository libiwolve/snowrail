using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class LandmarkScaleCapture
    {
        public static bool OnlyLandmarks{get;private set;}
        public static void Build(){OnlyLandmarks=true;try{RegionAtlasScene.Build();}finally{OnlyLandmarks=false;}}
        public static void Latest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-地标尺度/"+plan.worldId;Directory.CreateDirectory(folder);
            foreach(var ps in world.GetComponentsInChildren<ParticleSystem>()){ps.Simulate(5,false,true);ps.Pause();}
            var spring=plan.springs.Single();
            RegionSceneCapture.Frame(camera,spring.position,23);RegionSceneCapture.Capture(camera,folder+"/大温泉.png");
            RegionSceneCapture.Frame(camera,spring.position,10);RegionSceneCapture.Capture(camera,folder+"/温泉近处.png");
            var view=camera.GetComponent<RegionAtlasView>();var win=view.windowCamera;
            RegionAtlasView.WindowPose(spring.railPoint,Quaternion.LookRotation(spring.railForward),out var eye,out var look);
            win.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));RegionSceneCapture.Capture(win,folder+"/温泉车窗.png");
            var sanctuary=plan.sanctuaries.Single();RegionSceneCapture.Frame(camera,sanctuary.position,23);RegionSceneCapture.Capture(camera,folder+"/桃花源.png");
            var impact=plan.impacts.Single();var preview=new GameObject("军事遗址尺度预览");
            try{
                var field=new RegionAtlasField(plan,world.profile);var task=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(impact.regionIndex),field,preview.transform);
                while(task.MoveNext()){}
                RegionSceneCapture.Frame(camera,impact.position,23);RegionSceneCapture.Capture(camera,folder+"/军事遗址.png");
            }finally{Object.DestroyImmediate(preview);}
            var particles=world.GetComponentsInChildren<ParticleSystem>().Where(ps=>ps.name.StartsWith("大温泉")).ToArray();
            if(particles.Any(ps=>ps.particleCount==0))throw new System.IO.InvalidDataException("温泉气未绘制");
            File.WriteAllText(folder+"/result.txt",plan.worldId+" orthoSize=23; steamSystems="+particles.Length+" particles="+particles.Sum(ps=>ps.particleCount)+
                "; static render, simulated vapour at 5s; original rail window pose; no journey movement.");
        }
    }
}
