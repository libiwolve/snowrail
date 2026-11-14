using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;

namespace Snowrail.ArtTools {
    public static class WinterMapEdgeStudy {
        const string ScenePath="Assets/LocalWinterHighlands/G1cSnowJourney.unity";
        static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
        const int W=1280,H=720;
        struct Coverage {public int pixels,bottom,maxBottom; }
        static Coverage ReadGround(Camera camera) {
            // Unambiguous background colour for this temporary render only. Baseline scene is not saved.
            var before=camera.backgroundColor;var flags=camera.clearFlags;var target=camera.targetTexture;var prev=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(W,H,24);var rgb=new Texture2D(W,H,TextureFormat.RGB24,false);
            try{
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.magenta;camera.targetTexture=rt;
                camera.Render();RenderTexture.active=rt;rgb.ReadPixels(new Rect(0,0,W,H),0,0);rgb.Apply();
                var data=rgb.GetPixels32();var result=new Coverage();
                bool Sky(Color32 p)=>p.r>200&&p.b>200&&p.g<45;
                for(int x=0;x<W;x++){
                    int bottom=0;while(bottom<H&&Sky(data[bottom*W+x]))bottom++;
                    result.bottom+=bottom;result.maxBottom=Math.Max(result.maxBottom,bottom);
                    for(int y=0;y<H;y++)if(Sky(data[y*W+x]))result.pixels++;
                }
                return result;
            }finally{camera.backgroundColor=before;camera.clearFlags=flags;camera.targetTexture=target;RenderTexture.active=prev;UnityEngine.Object.DestroyImmediate(rgb);RenderTexture.ReleaseTemporary(rt);}
        }
        public static void Run(){try{
            var hash=PcgGenerationFingerprint.HashFile(ScenePath);PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
            var j=UnityEngine.Object.FindObjectOfType<PcgTrainJourney>(true);var cam=Camera.main;
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterHighlands/Presentation.asset").world;
            var curve=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,recipe.curveFile))).curves.Single();
            var points=Enumerable.Range(0,curve.p.Length/3).Select(i=>new Vector3(curve.p[i*3],curve.p[i*3+1],curve.p[i*3+2])).ToArray();
            var track=new TrainRailSpline(points,Mathf.Max(.2f,curve.step),1,0,0,0);var dir=j.profile.viewDirection;
            using(var log=new StreamWriter(Path.Combine(Output,"coverage.csv"))){
                log.WriteLine("arc,oldSky,oldBottom,oldMaxBottomRows,zShift,newSky,newBottom,trainU,trainV,scope");
                foreach(float s in new[]{895.5f,1289.8f,1470f,1762f}){
                    var focus=track.PositionAt(s)+Vector3.up*.06f;cam.aspect=(float)W/H;cam.orthographic=true;cam.orthographicSize=j.profile.farSize;
                    cam.transform.SetPositionAndRotation(focus+dir.normalized*j.profile.farSize*2.6f,Quaternion.LookRotation(-dir));
                    var old=ReadGround(cam);
                    // Only solve the lower art-board edge here: leave lateral/top edges explicit in the report.
                    float shift=old.maxBottom==0?0:(old.maxBottom+2f)/H*2*cam.orthographicSize/cam.transform.up.z;
                    cam.transform.position+=Vector3.forward*shift;
                    var revised=ReadGround(cam);var uv=cam.WorldToViewportPoint(focus);
                    if(s==1289.8f||s==1470f)WinterTeamViews.Save(cam,"minimum-"+s.ToString("F0"),1600,900);
                    log.WriteLine(FormattableString.Invariant($"{s:F1},{old.pixels},{old.bottom},{old.maxBottom},{shift:F4},{revised.pixels},{revised.bottom},{uv.x:F5},{uv.y:F5},static-render-only"));
                }
            }
            if(hash!=PcgGenerationFingerprint.HashFile(ScenePath))throw new Exception("原场景改变");
            File.WriteAllText(Path.Combine(Output,"complete.txt"),"1280x720 tagged background readback; separate static map camera only; exact original scene SHA "+hash);EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
    }
}