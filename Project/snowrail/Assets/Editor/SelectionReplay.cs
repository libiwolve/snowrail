using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Snowrail.ArtTools;
using Object=UnityEngine.Object;

public static class SelectionReplay
{
    [Serializable] sealed class Document { public Curve[] curves; }
    [Serializable] sealed class Curve { public float[] p; public float step; }
    sealed class NoIO : IMapMeshSource
    {
        readonly Task<MapMeshFile> pending=new TaskCompletionSource<MapMeshFile>().Task;
        public Task<MapMeshFile> Load(string path,long maxBytes)=>pending;
    }
    static readonly BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    static string Signature(MapStreamController s)
    {
        var b=new StringBuilder();
        foreach(var p in s.detail.patches)b.Append(!p?'x':p.IsNear?'n':p.IsVisible?'v':'-');
        var wanted=(IEnumerable)typeof(MapStreamController).GetField("wanted",Fields).GetValue(s);
        var selected=(HashSet<MapStreamChunk>)typeof(MapStreamController).GetField("selected",Fields).GetValue(s);
        foreach(var candidate in wanted)
        {
            var t=candidate.GetType();var c=(MapStreamChunk)t.GetField("chunk").GetValue(candidate);
            b.Append('|').Append(c.relativeFile).Append(':').Append(t.GetField("rank").GetValue(candidate)).Append(selected.Contains(c)?'+':'-');
        }
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-","");
    }
    public static void Run()
    {
        string output=Environment.GetEnvironmentVariable("P1_REPLAY_OUT");
        EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
        var layers=Object.FindObjectsOfType<MapStreamController>().OrderBy(s=>s.name,StringComparer.Ordinal).ToArray();
        if(layers.Length!=4)throw new Exception("Expected four saved stream layers.");
        var rig=Object.FindObjectOfType<PcgTrainJourneyCamera>();var main=rig.observer;var profile=rig.journey.profile;
        var focus=rig.journey.detailFocus;var aux=new GameObject("replay secondary").AddComponent<Camera>();
        var rt=new RenderTexture(1280,720,0);main.targetTexture=rt;aux.targetTexture=rt;
        foreach(var s in layers)s.Source=new NoIO();
        var doc=JsonUtility.FromJson<Document>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"long_rail_curve_p1.json")));
        var curve=doc.curves[0];var pts=new Vector3[curve.p.Length/3];
        for(int i=0;i<pts.Length;i++)pts[i]=new Vector3(curve.p[3*i],curve.p[3*i+1]+RailCurveContract.RailTopOffset,curve.p[3*i+2]);
        var spline=new TrainRailSpline(pts,curve.step,1,0,0,0);
        var samples=new List<string>{"pass,window,arc,detailMs,selectionMs"};
        var semantics=new List<string>{"window,frame,layer,patches,chunks,signature"};
        var arcs=new[]{92.9457f,421.9671f,663.8602f,2400.8259f,663.8602f,663.8602f};
        var zooms=new[]{0f,1f,.4f,0f,.4f,1f};
        for(int pass=-1;pass<8;pass++)
        for(int w=0;w<arcs.Length;w++)
        {
            bool dual=w>=4;
            foreach(var s in layers){s.detail.observers=dual?new[]{main,aux}:new[]{main};s.detail.detailFoci=w==5?Array.Empty<Transform>():new[]{focus};}
            for(int frame=0;frame<8;frame++)
            {
                float arc=arcs[w]+(frame-3)*.25f;
                float bogie=profile.cars.bogieHalf;
                var p=(spline.PositionAt(arc+bogie)+spline.PositionAt(arc-bogie))*.5f;
                focus.position=p;
                main.orthographic=true;main.orthographicSize=Mathf.Lerp(profile.nearSize,profile.farSize,zooms[w]);
                main.transform.position=p+profile.viewDirection.normalized*main.orthographicSize*2.6f;main.transform.LookAt(p);
                aux.enabled=w!=5||frame<4;aux.orthographic=false;aux.transform.position=p+new Vector3(34,10,12);aux.transform.LookAt(p);
                if(w==5&&frame>=6)main.enabled=false;else main.enabled=true;
                double d=0,q=0;
                for(int j=0;j<layers.Length;j++)
                {
                    var s=layers[j];s.Tick();d+=s.LastDetailMilliseconds;q+=s.LastSelectionMilliseconds;
                    if(pass==0)semantics.Add($"{w},{frame},{j},{s.detail.patches.Length},{s.chunks.Length},{Signature(s)}");
                }
                if(pass>0)samples.Add(FormattableString.Invariant($"{pass},{w},{arc:F4},{d:F5},{q:F5}"));
            }
        }
        if(layers.Any(s=>s.Errors!=0||s.Loads!=0)||semantics.Count!=193)throw new Exception("Invalid replay");
        File.WriteAllLines(output+"-timing.csv",samples);
        File.WriteAllLines(output+"-semantics.csv",semantics);
        Debug.Log("SelectionReplay complete. "+samples.Count);
    }
}
