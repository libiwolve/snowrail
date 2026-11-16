using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions
{
    public static class WindCedarCapture
    {
        public static void CaptureLatest(){
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();
            Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            string folder="../../美术/地区远征-迎风林缘/"+plan.worldId;Directory.CreateDirectory(folder);
            var trees=new List<Vector3>();int flags=0,broken=0,total=0;
            foreach(var d in world.initialRegions.Select(r=>world.LoadFacts(r.index))){
                foreach(var cell in d.cells){
                    if(!cell.tree)continue;total++;int form=AtlasWindEdge.Form(plan,d.index,cell,out float yaw);if(form==0)continue;
                    if(cell.water||cell.biome!=plan.windEdge.forestBiome||Mathf.Abs(Mathf.DeltaAngle(yaw,90-plan.windEdgeBearing))>plan.windEdge.yawVariation+.01f)
                        throw new InvalidDataException("迎风树与已保存的自然格不一致。");
                    if(form==1)flags++;else broken++;
                    trees.Add(plan.CellPosition(d.index,cell.column,cell.row,cell.height));
                }
            }
            if(trees.Count==0)throw new InvalidDataException("初始地区没有实际迎风林缘。");
            var cluster=trees.Select(p=>new{p,n=trees.Count(q=>(p-q).sqrMagnitude<100)}).OrderByDescending(v=>v.n).First();
            var focus=cluster.p+Vector3.up*1.65f;camera.orthographic=true;camera.orthographicSize=5.5f;
            camera.transform.position=focus+new Vector3(.42f,.36f,-1)*14;camera.transform.LookAt(focus);
            RegionSceneCapture.Capture(camera,folder+"/01-迎风坡近景.png");
            float best=float.NegativeInfinity;Vector3 eye=default,look=default,track=default,subject=default;
            // Use an actual forward line and the same offset/lens direction as the train window.
            foreach(var line in plan.RailLines())for(int i=2;i<line.Length;i+=2)foreach(int direction in new[]{1,-1}){
                var pos=line[i];if(!plan.Coordinates(pos,out int owner,out _,out _)||!world.initialRegions.Any(r=>r.index==owner)||plan.InRailGap(pos))continue;
                var tangent=direction*(line[i]-line[i-2]).normalized;
                RegionAtlasView.WindowPose(pos,Quaternion.LookRotation(tangent),out var e,out var l);
                foreach(var tree in trees){
                    var crown=tree+Vector3.up*1.9f;var ray=crown-e;float dist=ray.magnitude;if(dist<4||dist>45)continue;
                    float dot=Vector3.Dot(l,ray/dist);if(dot<.87f)continue;
                    float score=dot*12-Mathf.Abs(dist-9)*.37f+trees.Count(t=>(t-tree).sqrMagnitude<60)*.45f;
                    if(score<=best)continue;bool clear=true;
                    for(float d=1;d<dist-.9f;d+=.7f){
                        var q=e+ray*(d/dist);if(!plan.Coordinates(q,out int r,out int c,out int z)||world.Field.Sample(r,c,z).height+.12f>q.y){clear=false;break;}
                    }
                    if(clear){best=score;eye=e;look=l;track=pos;subject=tree;}
                }
            }
            if(float.IsNegativeInfinity(best))throw new InvalidDataException("驻留地区轨道没有实际可见的迎风雪松。");
            camera.orthographic=false;camera.fieldOfView=camera.GetComponent<RegionAtlasView>().windowCamera.fieldOfView;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));RegionSceneCapture.Capture(camera,folder+"/02-轨上车窗.png");
            File.WriteAllText(folder+"/result.txt",$"{plan.worldId} initialTrees={total} flag={flags} broken={broken}\ncluster={cluster.p} rail={track} windowSubject={subject}");
            Debug.Log("WIND_CEDAR_PASS "+File.ReadAllText(folder+"/result.txt"));
        }
    }
}
