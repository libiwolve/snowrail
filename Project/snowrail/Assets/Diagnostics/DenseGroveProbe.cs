#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using Snowrail.Map.Presentation;
[DefaultExecutionOrder(12000)]
public sealed class DenseGroveProbe : MonoBehaviour
{
    [Serializable]sealed class Stats{public string chunk,peakUploadStage;public int trees,updates,peakChunks,loadCount,releases,zoomPairs,errors;public long nearBlockBytes,peakBytes;public double firstNearSeconds,peakForestUploadMs,p95FrameMs,maxFrameMs;}
    string output;Stats stats=new Stats();MapStreamController forest;MapStreamChunk heavy;Camera wide,close;Transform focus;Vector3 centre;
    double start,last,leave=-1;bool done;List<double> frames=new List<double>();
    bool paired;MapStreamController[] layers;int arm=-1,armFrames;Renderer[] woodlandDraws;
    readonly List<double> duringLoad=new List<double>(),visible=new List<double>(),hidden=new List<double>(),draining=new List<double>();
    [Serializable]sealed class Sample{public int frames;public double median,p95,max;}
    [Serializable]sealed class Paired{public Sample busy,showForest,hideForest,drain;public int pairedBlocks;}
    static Sample Measure(List<double> raw){raw.Sort();int n=raw.Count;return n==0?new Sample():new Sample{frames=n,median=raw[(n-1)/2],p95=raw[(int)(.95*(n-1))],max=raw[n-1]};}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested(){
        if(Application.isBatchMode&&SceneManager.GetActiveScene().name=="SnowGroveJourney"&&!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P1_DENSE_PROBE")))new GameObject("Dense woodland camera probe").AddComponent<DenseGroveProbe>();
    }
    void Start(){
        output=Environment.GetEnvironmentVariable("P1_DENSE_PROBE");
        try{
            var rig=FindObjectOfType<PcgTrainJourneyCamera>();if(!rig||!rig.journey.world.IsReady)throw new Exception("World did not start");
            rig.enabled=false;wide=rig.observer;close=new GameObject("Dense grove close camera").AddComponent<Camera>();close.CopyFrom(wide);
            foreach(var cam in new[]{wide,close}){cam.targetTexture=new RenderTexture(960,540,24);cam.targetTexture.Create();cam.aspect=16f/9;cam.enabled=true;}
            paired=Environment.GetEnvironmentVariable("P1_DENSE_PAIRED")=="1";layers=FindObjectsOfType<MapStreamController>();forest=layers.Single(s=>s.chunks.All(c=>c.relativeFile.StartsWith("P1SnowGroveForest/")));
            heavy=forest.chunks.OrderByDescending(c=>c.meshBytes).First();centre=heavy.WorldBounds.center;focus=new GameObject("Density test focus").transform;focus.position=centre;
            foreach(var l in layers){l.detail.detailFoci=new[]{focus};l.detail.observers=new[]{wide,close};}
            wide.orthographic=true;wide.orthographicSize=190;wide.transform.position=centre+new Vector3(35,230,-60);wide.transform.LookAt(centre);
            close.orthographic=false;close.fieldOfView=65;close.transform.position=centre+new Vector3(2,6,-10);close.transform.LookAt(centre);
            stats.chunk=heavy.relativeFile;stats.trees=heavy.overview.GetComponent<MeshFilter>().sharedMesh.vertexCount/4;stats.nearBlockBytes=heavy.meshBytes;
            stats.firstNearSeconds=-1;start=last=Time.realtimeSinceStartupAsDouble;
        }catch(Exception e){Fail(e);}
    }
    void LateUpdate(){
        if(done)return;
        try{
            double now=Time.realtimeSinceStartupAsDouble,sec=now-start;
            double dt=(now-last)*1000;frames.Add(dt);last=now;stats.updates++;
            if(paired&&arm<0)duringLoad.Add(dt);
            if(paired&&leave>=0)draining.Add(dt);
            stats.peakBytes=Math.Max(stats.peakBytes,forest.AccountedBytes);stats.peakChunks=Math.Max(stats.peakChunks,forest.AccountedCount);
            if(layers.Any(l=>l.Errors>0)||stats.peakBytes>forest.profile.maxMeshMiB*1048576L||stats.peakChunks>forest.profile.maxResidentChunks||sec>(paired?180:70))throw new Exception($"Stream failed/timeout: resident {heavy.Resident} loads {forest.Loads} leave {leave} at {sec}");
            if(leave<0&&heavy.Resident){
                if(stats.firstNearSeconds<0)stats.firstNearSeconds=sec;
                if(stats.zoomPairs<2){wide.Render();bool far=heavy.overview.enabled&&!heavy.NearVisible;close.Render();if(far&&heavy.NearVisible)stats.zoomPairs++;}
                if(paired&&sec>stats.firstNearSeconds+5&&stats.zoomPairs==2&&arm<8){
                    if(arm<0){
                        if(layers.Any(l=>l.Loading))return;
                        arm=0;woodlandDraws=forest.GetComponentsInChildren<Renderer>(true);
                    }else{
                        if(armFrames>=3)(arm%4==1||arm%4==2?hidden:visible).Add(dt);
                        if(++armFrames>=22){
                            arm++;armFrames=0;
                            bool hide=arm<8&&(arm%4==1||arm%4==2);
                            foreach(var r in woodlandDraws)if(r)r.forceRenderingOff=hide;
                        }
                    }
                }
                if(sec>stats.firstNearSeconds+7&&stats.zoomPairs>=2&&(!paired||arm==8)){
                    leave=sec;var off=centre+new Vector3(6000,0,6000);focus.position=off;
                    wide.transform.position+=off-centre;close.transform.position+=off-centre;
                }
            }
            if(leave>=0&&sec-leave>forest.profile.releaseDelay+1&&forest.AccountedCount==0&&!forest.Loading){
                done=true;stats.releases=forest.Releases;stats.loadCount=forest.Loads;stats.errors=forest.Errors;stats.peakForestUploadMs=forest.PeakUploadStepMilliseconds;stats.peakUploadStage=forest.PeakUploadStepDescription;
                frames.Sort();stats.maxFrameMs=frames.Last();stats.p95FrameMs=frames[(int)(.95*(frames.Count-1))];
                File.WriteAllText(Path.Combine(output,"dense.json"),JsonUtility.ToJson(stats,true));
                if(paired)File.WriteAllText(Path.Combine(output,"paired.json"),JsonUtility.ToJson(new Paired{busy=Measure(duringLoad),showForest=Measure(visible),hideForest=Measure(hidden),drain=Measure(draining),pairedBlocks=arm},true));
                EditorApplication.Exit(0);
            }
        }catch(Exception e){Fail(e);}
    }
    void Fail(Exception e){done=true;Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
}
#endif
