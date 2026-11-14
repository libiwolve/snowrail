using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    static class WinterExplorationProof
    {
        static readonly string dir=Environment.GetEnvironmentVariable("SNOWRAIL_FOG_PROOF");
        static int firstCount,firstId,zoomFrame,zoomRevision;
        static double start;
        static WinterExplorationProof()
        {
            if(SessionState.GetString(Current,"")!=""){
                EditorApplication.update+=CurrentTick;
                EditorApplication.playModeStateChanged+=CurrentChanged;
                return;
            }
            if(!Application.isBatchMode||string.IsNullOrEmpty(dir))return;
            start=EditorApplication.timeSinceStartup;
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("fog-reopen",false))EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();};
        }
        const string Current="Snowrail.CurrentFogReview";
        const string CurrentScene="Assets/LocalWinterFoodWorldV01/G1cExplorationJourney.unity";
        static int currentFirst=-1,currentCount;
        static bool priorBackground;
        static double currentStart;
        [MenuItem("Snowrail/开发诊断/核对现役探索存档重进")]
        static void BeginCurrent()
        {
            var scene=UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||UnityEngine.SceneManagement.SceneManager.sceneCount!=1||string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请先保存当前场景并停止运行。");
            if(!File.Exists(CurrentScene))throw new FileNotFoundException("请先建立探索旅程。");
            var output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/exploration-current/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(output);
            SessionState.SetString(Current,output);SessionState.SetString(Current+".return",scene.path);
            SessionState.SetString(Current+".prior-env",Environment.GetEnvironmentVariable("SNOWRAIL_FOG_PROOF")??"");
            SessionState.SetInt(Current+".phase",0);
            Environment.SetEnvironmentVariable("SNOWRAIL_FOG_PROOF",output);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(CurrentScene);
            EditorApplication.update-=CurrentTick;EditorApplication.update+=CurrentTick;
            EditorApplication.playModeStateChanged-=CurrentChanged;EditorApplication.playModeStateChanged+=CurrentChanged;
            EditorApplication.EnterPlaymode();
        }
        static void CurrentChanged(PlayModeStateChange mode)
        {
            if(mode==PlayModeStateChange.EnteredPlayMode){priorBackground=Application.runInBackground;Application.runInBackground=true;currentStart=EditorApplication.timeSinceStartup;}
            if(mode==PlayModeStateChange.ExitingPlayMode)Application.runInBackground=priorBackground;
        }
        static void CurrentTick()
        {
            var output=SessionState.GetString(Current,"");if(output=="")return;
            int phase=SessionState.GetInt(Current+".phase",0);
            if(!EditorApplication.isPlayingOrWillChangePlaymode){
                if(phase==1){SessionState.SetInt(Current+".phase",2);EditorApplication.EnterPlaymode();return;}
                if(phase==3){
                    Environment.SetEnvironmentVariable("SNOWRAIL_FOG_PROOF",SessionState.GetString(Current+".prior-env",""));
                    var original=SessionState.GetString(Current+".return","");SessionState.EraseString(Current);
                    EditorApplication.update-=CurrentTick;EditorApplication.playModeStateChanged-=CurrentChanged;
                    if(File.Exists(original))UnityEditor.SceneManagement.EditorSceneManager.OpenScene(original);
                    File.WriteAllText(Path.Combine(output,"restored.txt"),"Original saved scene restored; isolated exploration save retained as evidence.");
                }
                return;
            }
            if(!Application.isPlaying||!EditorApplication.isPlayingOrWillChangePlaymode||Time.frameCount<5)return;
            try{
                if(currentStart>0&&EditorApplication.timeSinceStartup-currentStart>150)throw new TimeoutException("探索存档检查超过时限。");
                var fog=UnityEngine.Object.FindObjectOfType<PcgExplorationJourney>();if(!fog)return;
                Require(string.IsNullOrEmpty(fog.Failure),fog.Failure);
                if(fog.LastHeadCell<0)return;
                Require(fog.SavePath.StartsWith(output+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"未使用隔离存档目录。");
                var map=fog.world.mapSystem;
                if(phase==2){
                    var bytes=PcgExplorationFile.Read(fog.SavePath,fog.WorldKey,map.Cols*map.Rows);
                    Require(bytes!=null&&map.ExploredCount>=SessionState.GetInt(Current+".count",0),"重进丢失探索数量。");
                    for(int i=0;i<bytes.Length;i++)if(bytes[i]!=0)Require(map.IsExplored(map.HexOf(i)),"重进丢失已知格："+i);
                    Require(map.IsExplored(map.HexOf(SessionState.GetInt(Current+".tail",-1))),"重进丢失上一趟行驶末端。");
                    File.AppendAllText(Path.Combine(output,"proof.txt"),"PASS: stopped Play, entered same saved exploration scene again, all saved known cells restored; three-car start and map queries available.\n");
                    SessionState.SetInt(Current+".phase",3);EditorApplication.ExitPlaymode();return;
                }
                if(currentFirst<0){currentFirst=fog.LastHeadCell;currentCount=map.ExploredCount;return;}
                if(fog.LastHeadCell==currentFirst||map.ExploredCount<=currentCount)return;
                var convoy=fog.mapView.journey.Convoy;
                if(convoy.Progress<90)return;
                Require(convoy.cars.Length==3,"编组不是三节。");
                fog.Checkpoint();
                var saved=PcgExplorationFile.Read(fog.SavePath,fog.WorldKey,map.Cols*map.Rows);
                Require(saved!=null&&saved.Count(b=>b!=0)==map.ExploredCount,"保存未包含当前已知格。");
                File.WriteAllText(Path.Combine(output,"proof.txt"),$"Current main-project exploration: three cars, arc {convoy.Progress:F2}, head cells {currentFirst}->{fog.LastHeadCell}, explored {currentCount}->{map.ExploredCount}, save {fog.SavePath}. No manual reveal or train reposition.\n");
                SessionState.SetInt(Current+".count",map.ExploredCount);SessionState.SetInt(Current+".tail",fog.LastHeadCell);
                SessionState.SetInt(Current+".phase",1);EditorApplication.ExitPlaymode();
            }
            catch(Exception error){
                File.WriteAllText(Path.Combine(output,"error.txt"),error.ToString());Debug.LogException(error);
                SessionState.SetInt(Current+".phase",3);EditorApplication.ExitPlaymode();
            }
        }
        static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        static void Tick()
        {
            try{
                if(EditorApplication.timeSinceStartup-start>180)throw new TimeoutException("没有收到探索实车证据。");
                if(!Application.isPlaying||Time.frameCount<5)return;
                var fog=UnityEngine.Object.FindObjectOfType<PcgExplorationJourney>();if(!fog||fog.LastHeadCell<0)return;
                var map=fog.world.mapSystem;
                if(SessionState.GetBool("fog-reopen",false))
                {
                    int old=SessionState.GetInt("fog-old-cell",-1);
                    Require(old>=0&&map.IsExplored(map.HexOf(old))&&map.IsExplored(map.HexOf(SessionState.GetInt("fog-route-tail",-1)))&&map.ExploredCount>=SessionState.GetInt("fog-old-count",0),"重进旅程丢失记录。");
                    File.AppendAllText(Path.Combine(dir,"proof.txt"),"Reloaded saved test cell and route after entering Play again.\n");
                    SessionState.EraseBool("fog-reopen");EditorApplication.update-=Tick;EditorApplication.Exit(0);return;
                }
                if(firstCount==0){firstCount=map.ExploredCount;firstId=fog.LastHeadCell;return;}
                var delta=map.HexOf(fog.LastHeadCell);var origin=map.HexOf(firstId);
                if(Math.Abs(delta.Q-origin.Q)+Math.Abs(delta.R-origin.R)<8||map.ExploredCount<=firstCount)return;
                if(zoomFrame==0){Time.timeScale=0;fog.mapView.allowInput=false;fog.mapView.zoom=1;zoomRevision=map.ExplorationRevision;zoomFrame=Time.frameCount;return;}
                if(Time.frameCount<zoomFrame+4)return;
                Require(map.ExplorationRevision==zoomRevision&&Mathf.Abs(fog.mapView.observer.orthographicSize-fog.mapView.journey.profile.farSize)<.05f,"停车实际缩远后开图或镜头未缩远。");
                var center=map.HexOf(map.Cols*(map.Rows/2)+map.Cols/2);
                Require(!map.IsExplored(center),"测试格已经过。");
                int count=map.ExploredCount;map.RevealAround(center,2);
                Require(map.ExploredCount==count+19,"半径2没有完整19格。");
                foreach(var d in Snowrail.Core.HexCoord.Directions)Require(map.IsExplored(center+d+d),"六向覆盖不足。");
                int rev=map.ExplorationRevision;map.RevealAround(center,2);Require(map.ExplorationRevision==rev,"重复揭开改变记录。");
                int cornerCount=map.ExploredCount;map.RevealAround(map.HexOf(0),2);
                Require(map.ExploredCount>cornerCount&&map.ExploredCount<cornerCount+19&&!map.IsExplored(map.HexOf(map.Cols-1)),"边界回卷或越界。");
                var view=fog.mapView;var camera=view.observer;
                var convoy=view.journey.Convoy;
                var head=convoy.cars[0];
                Require(convoy.cars.Length==3&&fog.world.Locations.AtWorldPosition(head.position).Explored,"下车查询没有读取头车的探索记录。");
                rev=map.ExplorationRevision;
                var actual=CameraAt(camera); // Independent view of the exact same pose for baseline.
                camera.orthographicSize=74;camera.transform.position=head.position+new Vector3(0,130,-100);
                camera.transform.LookAt(head.position);CopyPose(camera,actual);
                fog.enabled=false;var plain=Capture(camera,"map-clear");fog.enabled=true;var masked=Capture(camera,"map-fog");
                int changed=Difference(plain,masked);
                File.WriteAllText(Path.Combine(dir,"render-diagnostics.txt"),"Pipeline "+UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline+"; draws "+fog.MapRenders+"; head "+head.position+"; root "+map.Root.position+"; origin "+map.Data.Cells[0].X+","+map.Data.Cells[0].Z+"; step "+map.Data.CellW+"; changed "+changed+"; mask "+camera.cullingMask+"; depth "+camera.depthTextureMode);
                int ci=180*640+320;
                Require(changed>plain.Length/6,"远处未知地带没有明显遮挡。变化像素 "+changed);
                Require(Distance(plain[ci],masked[ci])<9,"头车中心已探地带被遮挡。");
                actual.orthographic=false;actual.fieldOfView=65;actual.transform.position=head.position+Vector3.up*2+head.right*1.4f;
                actual.transform.LookAt(actual.transform.position+(head.right+.25f*head.forward).normalized);
                actual.enabled=true;
                var layers=UnityEngine.Object.FindObjectsOfType<MapStreamController>();
                Require(layers.Length==6,"车窗验证缺少地图表现层。");
                foreach(var layer in layers){layer.detail.observers=new[]{camera,actual};layer.detail.Refresh();}
                var window=Capture(actual,"window-fog-active");
                fog.enabled=false;
                var bare=Capture(actual,"window-reference");
                Require(window.SequenceEqual(bare),"车窗受沙盘遮罩影响。");
                Require(window.Distinct().Count()>64,"车窗无实际世界图像。");
                fog.enabled=true;
                Require(map.ExplorationRevision==rev,"观察相机改变了探索记录。");
                var first=map.Data.Cells[0];var last=map.Data.Cells[map.Cols*map.Rows-1];
                var mid=map.Root.TransformPoint(new Vector3((first.X+last.X)*.5f,0,(first.Z+last.Z)*.5f));
                camera.aspect=16f/9;camera.orthographicSize=Mathf.Max((last.Z-first.Z)*.5f,(last.X-first.X)*.5f/camera.aspect)*1.08f;
                camera.transform.SetPositionAndRotation(mid+Vector3.up*1500,Quaternion.Euler(90,0,0));
                foreach(var layer in layers)layer.detail.Refresh();
                fog.enabled=false;var wholePlain=Capture(camera,"whole-clear");fog.enabled=true;var wholeFog=Capture(camera,"whole-fog");
                int wholeDiff=Difference(wholePlain,wholeFog);
                Require(wholeDiff>wholePlain.Length/2&&map.ExplorationRevision==rev,"整幅俯视沙盘没有遮住足够未知地表，或观察时开了图。");
                File.WriteAllText(Path.Combine(dir,"whole-world.txt"),"1200 x 700 cells, orthographic half-height "+camera.orthographicSize+", same camera, "+wholeDiff+" changed pixels of "+wholePlain.Length+"; revision unchanged.");
                // Aim obliquely at a real elevated cell. Uncovering a patch there must
                // change its projected centre even though the stopped train is elsewhere.
                var surface=(MapProtectedSurface)map.Surface;
                Vector3 peak=Vector3.zero;int peakId=-1;
                for(int row=10;row<map.Rows-10;row+=3)for(int col=10;col<map.Cols-10;col+=3)
                {
                    int id=row*map.Cols+col;var point=surface.Centre(id);
                    if(point.y<=peak.y||map.IsExplored(map.HexOf(id)))continue;
                    peak=point;peakId=id;
                }
                peak=map.Root.TransformPoint(peak);
                Require(peakId>=0&&peak.y>head.position.y+10,"测试山地高度差不足。");
                camera.orthographicSize=40;camera.transform.position=peak+new Vector3(0,70,-90);camera.transform.LookAt(peak);
                var mountainUnknown=Capture(camera,"mountain-unknown");
                map.RevealAround(map.HexOf(peakId),3);
                var mountainKnown=Capture(camera,"mountain-known");
                Require(Distance(mountainUnknown[ci],mountainKnown[ci])>10&&Difference(mountainUnknown,mountainKnown)>100,"山地揭开区域没有投影到真实高处。");
                fog.Checkpoint();
                var saved=PcgExplorationFile.Read(fog.SavePath,fog.WorldKey,map.Cols*map.Rows);
                Require(saved.Count(b=>b!=0)==map.ExploredCount,"存盘与世界格数不符。");
                try{PcgExplorationFile.Read(fog.SavePath,"wrong world",saved.Length);throw new Exception("接受了错版。");}catch(InvalidDataException){}
                var bytes=File.ReadAllBytes(fog.SavePath);bytes[bytes.Length/2]^=1;var bad=Path.Combine(dir,"corrupt-test.bin");File.WriteAllBytes(bad,bytes);
                try{PcgExplorationFile.Read(bad,fog.WorldKey,saved.Length);throw new Exception("接受了损坏的存档。");}catch(InvalidDataException){}
                File.WriteAllText(Path.Combine(dir,"proof.txt"),"3 cars; first count "+firstCount+"; driven count "+count+"; cells "+firstId+" -> "+fog.LastHeadCell+
                    "; radius two: 19, six directions; border clipped; zoom/read-only cameras: revision unchanged; changed map pixels "+changed+"/"+plain.Length+
                    "; window changed pixels 0; stopped far zoom over 4 frames; mountain Y "+peak.y+" train Y "+head.position.y+"; packed save bytes "+bytes.Length+"; checksum and version refusal passed.\n");
                SessionState.SetInt("fog-old-cell",map.IndexOf(center));SessionState.SetInt("fog-route-tail",fog.LastHeadCell);SessionState.SetInt("fog-old-count",map.ExploredCount);
                SessionState.SetBool("fog-reopen",true);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();
            }
            catch(Exception e){File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static Camera CameraAt(Camera source){var c=new GameObject("独立验收镜头").AddComponent<Camera>();c.CopyFrom(source);c.enabled=false;return c;}
        static void CopyPose(Camera a,Camera b){b.orthographicSize=a.orthographicSize;b.transform.SetPositionAndRotation(a.transform.position,a.transform.rotation);}
        static int Distance(Color32 a,Color32 b)=>Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
        static int Difference(Color32[] a,Color32[] b){int n=0;for(int i=0;i<a.Length;i++)if(Distance(a[i],b[i])>6)n++;return n;}
        static Color32[] Capture(Camera c,string file)
        {
            var target=new RenderTexture(640,360,24);target.Create();var previous=c.targetTexture;var active=RenderTexture.active;
            var tex=new Texture2D(640,360,TextureFormat.RGB24,false);
            try{c.targetTexture=target;c.Render();RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(dir,file+".png"),tex.EncodeToPNG());return tex.GetPixels32();}
            finally{c.targetTexture=previous;RenderTexture.active=active;target.Release();UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(target);}
        }
    }
}
