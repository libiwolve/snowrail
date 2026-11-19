using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

// A local camera/heightfield comparison, deliberately separate from the world generator.
public static class PcgCorridorWindowReview
{
    [Serializable] class Pose { public float arc; public Vector3 eye,side; }
    [Serializable] class Input { public Vector3 designTarget,localCrest; public Pose[] views; }
    [Serializable] class Sight
    {
        public Vector3 target,viewport;
        public float targetZone12mMaxExcess,restMaxExcess,firstHitDistanceToTarget;
        public bool blockedBeforeTarget;
    }
    [Serializable] class Shot { public float arc,eyeClearance; public Sight designPoint,crest; }
    [Serializable] class Report { public Shot[] shots; public float horizontalFov=86; public string surface="Candidate heights only, triangulated actual hex centres."; }
    internal static Mesh MakeMesh(string path)
    {
        using(var b=new BinaryReader(File.OpenRead(path))){
            int w=b.ReadInt32(),h=b.ReadInt32(),row=b.ReadInt32();
            if(w<2||h<2||b.BaseStream.Length!=12L+w*h*12L)throw new Exception("Invalid slice");
            var points=new Vector3[w*h];for(int i=0;i<points.Length;i++)points[i]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            var idx=new int[(w-1)*(h-1)*6];int n=0;
            for(int z=0;z<h-1;z++)for(int x=0;x<w-1;x++){
                int a=z*w+x,c=a+w;
                if(((row+z)&1)==0){idx[n++]=a;idx[n++]=c;idx[n++]=a+1;idx[n++]=a+1;idx[n++]=c;idx[n++]=c+1;}
                else{idx[n++]=a;idx[n++]=c+1;idx[n++]=a+1;idx[n++]=a;idx[n++]=c;idx[n++]=c+1;}
            }
            var m=new Mesh{indexFormat=IndexFormat.UInt32};m.vertices=points;m.triangles=idx;m.RecalculateNormals();m.RecalculateBounds();return m;
        }
    }
    static float Ground(MeshCollider col,Vector3 p)
    {
        if(!col.Raycast(new Ray(new Vector3(p.x,500,p.z),Vector3.down),out var hit,1000))throw new Exception("Outside terrain: "+p);
        return hit.point.y;
    }
    static Sight Check(Camera camera,MeshCollider col,Vector3 p)
    {
        p.y=Ground(col,p);var origin=camera.transform.position;var d=p-origin;float distance=d.magnitude;
        var sight=new Sight{target=p,viewport=camera.WorldToViewportPoint(p),targetZone12mMaxExcess=-1000,restMaxExcess=-1000,firstHitDistanceToTarget=-1};
        // Ignore only the final 2cm of the query so a hit on the target itself isn't called an obstruction.
        sight.blockedBeforeTarget=col.Raycast(new Ray(origin,d.normalized),out var hit,distance-.02f);
        if(sight.blockedBeforeTarget)sight.firstHitDistanceToTarget=Vector3.Distance(hit.point,p);
        int count=Mathf.CeilToInt(distance/.25f);
        for(int i=1;i<count;i++){
            var v=origin+d*((float)i/count);float excess=Ground(col,v)-v.y;
            if(Vector2.Distance(new Vector2(v.x,v.z),new Vector2(p.x,p.z))<12)sight.targetZone12mMaxExcess=Mathf.Max(sight.targetZone12mMaxExcess,excess);
            else sight.restMaxExcess=Mathf.Max(sight.restMaxExcess,excess);
        }
        return sight;
    }
    public static void Run()
    {
        try{
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                throw new Exception("Requires independent graphics Editor.");
            string folder=Environment.GetEnvironmentVariable("P1_WINDOW_REVIEW");
            var input=JsonUtility.FromJson<Input>(File.ReadAllText(Path.Combine(folder,"input.json")));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var land=new GameObject("Candidate crop");var mesh=MakeMesh(Path.Combine(folder,"crop.bin"));
            land.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor",new Color(.55f,.55f,.55f));material.SetFloat("_Smoothness",0);
            land.AddComponent<MeshRenderer>().sharedMaterial=material;var col=land.AddComponent<MeshCollider>();col.sharedMesh=mesh;
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.3f;sun.transform.rotation=Quaternion.Euler(38,-45,0);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.36f,.36f,.36f);
            var camera=new GameObject("Fixed side window").AddComponent<Camera>();
            var target=new RenderTexture(1280,720,24);target.Create();camera.targetTexture=target;
            camera.aspect=1280f/720;camera.fieldOfView=Camera.HorizontalToVerticalFieldOfView(86,camera.aspect);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.43f,.52f,.61f);camera.nearClipPlane=.06f;camera.farClipPlane=950;
            var report=new Report{shots=new Shot[input.views.Length]};
            for(int i=0;i<input.views.Length;i++){
                var p=input.views[i];camera.transform.SetPositionAndRotation(p.eye,Quaternion.LookRotation(p.side,Vector3.up));
                var shot=new Shot{arc=p.arc,eyeClearance=p.eye.y-Ground(col,p.eye),designPoint=Check(camera,col,input.designTarget),crest=Check(camera,col,input.localCrest)};
                if(shot.eyeClearance<=0||shot.crest.viewport.z<=0||shot.crest.viewport.x<0||shot.crest.viewport.x>1)throw new Exception("Invalid camera pose "+p.arc);
                report.shots[i]=shot;camera.Render();camera.Render();
                var prev=RenderTexture.active;RenderTexture.active=target;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(folder,"side-"+(i+1)+".png"),tex.EncodeToPNG());
                Object.DestroyImmediate(tex);RenderTexture.active=prev;
            }
            File.WriteAllText(Path.Combine(folder,"sightlines.json"),JsonUtility.ToJson(report,true));EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
