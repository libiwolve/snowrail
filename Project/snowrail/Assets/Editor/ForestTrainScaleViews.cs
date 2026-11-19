using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Editor-only observation of a normal drive. No seek, scene save or changes to the train setup.
    [InitializeOnLoad]
    internal static class ForestTrainScaleViews
    {
        const string Key="Snowrail.ForestTrainScale";
        const string Shore="Snowrail.ShoreReadability";
        const string Ice="Snowrail.OpenLakeReview";
        const string Pan="Snowrail.PanReview";
        const string Overview="Snowrail.OverviewReview";
        const string Trip="Snowrail.MainJourneyViews";
        const string SourceReturn="Snowrail.SourceJourneyReturn";
        const string SourceScene="Assets/LocalWinterFoodRebuildV01/G1cSnowJourney.unity";
        static float sourceArc;
        static Vector3[] sourceCars;
        [MenuItem("Snowrail/开发诊断/运行源复现地图起步段")]
        static void SourceViews(){
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||SceneManager.sceneCount!=1||string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("请先保存当前场景并退出运行。");
            if(!File.Exists(SourceScene))throw new FileNotFoundException("请先完成源复现地图生成。");
            string original=scene.path;
            try{
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(SourceScene);
                PcgSavedWorldScene.Verify(SceneManager.GetActiveScene());
                SessionState.SetString(SourceReturn,original);Start();
            }catch{SessionState.EraseString(SourceReturn);UnityEditor.SceneManagement.EditorSceneManager.OpenScene(original);throw;}
        }
        static int tripStep;
        [MenuItem("Snowrail/聚落与沿线/记录正常旅程与到站")]
        static void TripViews(){Start();SessionState.SetBool(Trip,true);}
        static int overviewStep,overviewFrame;
        static Vector3 originalView;
        static float overviewArc;
        [MenuItem("Snowrail/查看完整沙盘总览",false,11)]
        static void OverviewViews(){Start();SessionState.SetBool(Overview,true);}
        static int panStep,panFrame;static Vector3 parkedCamera,panHighTarget;static float parkedArc;
        [MenuItem("Snowrail/查看沙盘拖动与跟车",false,10)]
        static void PanViews(){Start();SessionState.SetBool(Pan,true);}
        static int shoreStep,settleFrame;static Vector3 shoreTarget;static readonly float[] Sizes={24,65,160};
        [MenuItem("Snowrail/查看六边湖岸视距",false,9)]
        static void ShoreViews(){Start();SessionState.SetBool(Shore,true);}
        [MenuItem("Snowrail/水岸/实车查看冰口缩放")]
        static void IceViews(){Start();SessionState.SetBool(Shore,true);SessionState.SetBool(Ice,true);}
        static Camera window;static RenderTexture windowTarget;static double began;
        static ForestTrainScaleViews(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
        [MenuItem("Snowrail/查看穿林列车比例",false,7)]
        static void Start(){
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||
                (scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity"&&scene.path!=SourceScene))throw new InvalidOperationException("请在已保存的正常旅程编辑模式查看。");
            var dir=Path.GetFullPath("../../美术/主项目集成-2026-11-12/train-scale/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(dir);
            SessionState.SetBool(Trip,false);SessionState.SetBool(Overview,false);SessionState.SetBool(Pan,false);SessionState.SetBool(Shore,false);SessionState.SetBool(Ice,false);SessionState.SetString(Key,dir);EditorApplication.EnterPlaymode();
        }
        static bool priorBackground,backgroundHeld;
        static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode){
                began=EditorApplication.timeSinceStartup;
                if(!string.IsNullOrEmpty(SessionState.GetString(Key,""))){
                    priorBackground=Application.runInBackground;backgroundHeld=true;Application.runInBackground=true;
                }
            }
            if(state==PlayModeStateChange.ExitingPlayMode||state==PlayModeStateChange.EnteredEditMode){
                if(backgroundHeld){Application.runInBackground=priorBackground;backgroundHeld=false;}
                SessionState.EraseString(Key);if(windowTarget){if(window)window.targetTexture=null;windowTarget.Release();Object.DestroyImmediate(windowTarget);windowTarget=null;}}}
        static void Tick(){
            string returnScene=SessionState.GetString(SourceReturn,"");
            if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isPlaying&&!string.IsNullOrEmpty(returnScene)){
                // Restore on a settled editor update, not a domain-reload delay callback.
                if(SceneManager.GetActiveScene().isDirty)return;
                SessionState.EraseString(SourceReturn);
                if(SceneManager.GetActiveScene().path==SourceScene&&File.Exists(returnScene))
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(returnScene);
                return;
            }
            if(!EditorApplication.isPlaying||!EditorApplication.isPlayingOrWillChangePlaymode)return;
            string dir=SessionState.GetString(Key,"");if(string.IsNullOrEmpty(dir))return;
            try{
                bool trip=SessionState.GetBool(Trip,false);
                if(began>0&&EditorApplication.timeSinceStartup-began>(trip?1200:120))throw new TimeoutException("未在观察时限内抵达目标。");
                var j=Object.FindObjectOfType<PcgTrainJourney>();if(!j||!j.Convoy)return;
                bool sourceReview=!string.IsNullOrEmpty(returnScene);
                if(sourceReview&&sourceCars==null){
                    if(!j.world.IsReady||j.profile.useDemoTiming||j.Convoy.cars.Length!=3||!string.IsNullOrEmpty(j.Failure))
                        throw new InvalidOperationException("源复现场景未按正常三节车初始化。");
                    sourceArc=j.Convoy.Progress;sourceCars=j.Convoy.cars.Select(c=>c.position).ToArray();
                    File.WriteAllText(Path.Combine(dir,"source-drive.txt"),$"Fresh source scene: {SceneManager.GetActiveScene().path}\nWorld ready, cars=3, normal speed={j.Convoy.speed}; first arc={sourceArc:F3}, frame={Time.frameCount}.\n");
                }
                var car=j.Convoy.cars[1];var main=Camera.main;
                if(!window){var go=new GameObject("临时车窗高度观察");window=go.AddComponent<Camera>();window.CopyFrom(main);window.tag="Untagged";window.orthographic=false;window.fieldOfView=65;window.nearClipPlane=.06f;
                    windowTarget=new RenderTexture(1280,720,24);window.targetTexture=windowTarget;window.aspect=16f/9;
                    go.AddComponent<MapEnvironmentObserver>().Bind(main);}
                window.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(.56f,1.16f,-.3f)),Quaternion.LookRotation(car.right*.74f+car.forward*.68f));
                EditorApplication.QueuePlayerLoopUpdate();
                if(trip){
                    var train=j.Convoy;float arc=train.Progress;
                    if(tripStep==0){
                        if(j.profile.useDemoTiming||train.cars.Length!=3)throw new InvalidOperationException("需要正常旅程三节编组。");
                        File.WriteAllText(Path.Combine(dir,"journey.txt"),$"Normal drive. {j.Departure.StationId} ({j.Departure.StopS}) -> {j.Arrival.StationId} ({j.Arrival.StopS}); speed {train.speed}; cars {train.cars.Length}.\n");
                        tripStep=1;
                    }
                    float[] targets=TripArcs;
                    if(tripStep<=targets.Length&&arc>=targets[tripStep-1]){
                        var head=train.cars[0].position;var map=j.world.mapSystem;
                        var local=map.Root.InverseTransformPoint(head);var cell=PcgWorldTerrainGeometry.SampleCell(map.Data,local.x,local.z);
                        string name=TripNames[tripStep-1];
                        Shot(main,dir,name+"-map");Shot(window,dir,name+"-window");
                        File.AppendAllText(Path.Combine(dir,"journey.txt"),$"{name}: arc={arc:F2}, cell={cell.Index}, HasWater={cell.HasWater}, head={head}, frame={Time.frameCount}\n");
                        tripStep++;
                    }
                    if(!train.Stopped)return;
                    if(tripStep<=targets.Length||Mathf.Abs(arc-j.Arrival.StopS)>j.profile.stopSnap+.01f)throw new InvalidOperationException("未经过全部取景点或未在指定终点停稳。");
                    Shot(main,dir,"arrival");
                    File.AppendAllText(Path.Combine(dir,"journey.txt"),$"ARRIVED: actual={arc:F2}, expected={j.Arrival.StopS:F2}; unchanged clock/speed; elapsed editor seconds={EditorApplication.timeSinceStartup-began:F1} (includes captures).\n");
                    tripStep=0;Finish();return;
                }
                if(j.Convoy.Progress<94)return;
                if(sourceReview){
                    if(j.Convoy.Progress<sourceArc+10||j.Convoy.cars.Where((c,i)=>Vector3.Distance(c.position,sourceCars[i])<5).Any())
                        throw new InvalidOperationException("未观察到三节车实际前进。");
                    var freshChunks=Object.FindObjectsOfType<MapStreamChunk>();
                    if(freshChunks.Length!=1686||freshChunks.Any(c=>c.Failed||!c.relativeFile.StartsWith("WinterFoodRebuildV01/",StringComparison.Ordinal)))
                        throw new InvalidOperationException("源复现分块缺失、加载失败或仍依赖旧地图目录。");
                    int residentForest=freshChunks.Count(c=>c.forestInstances&&c.Resident);
                    if(residentForest==0)throw new InvalidOperationException("起步段尚未加载任何近处树林。");
                    Shot(main,dir,"source-map");Shot(window,dir,"source-window");
                    File.AppendAllText(Path.Combine(dir,"source-drive.txt"),$"PASS: actual arc={j.Convoy.Progress:F3}, frame={Time.frameCount}; all cars moved; resident forest chunks={residentForest}; all 1686 chunks use fresh output, no failed chunks. Same-frame map/window captures. No seek, speed, clock or scene edits; startup segment only, not full arrival or performance.\n");
                    sourceCars=null;Finish();return;
                }
                if(SessionState.GetBool(Overview,false)){
                    var view=main.GetComponent<PcgTrainJourneyCamera>();
                    if(overviewStep==0){
                        view.PanBy(new Vector3(24,0,16));overviewFrame=Time.frameCount+3;overviewStep=1;return;
                    }
                    if(Time.frameCount<overviewFrame)return;
                    if(overviewStep==1){
                        originalView=main.transform.position;overviewArc=j.Convoy.Progress;
                        if(!view.ToggleOverview())throw new InvalidOperationException("无法打开全图总览");
                        overviewFrame=Time.frameCount+35;overviewStep=2;return;
                    }
                    if(overviewStep==2){
                        int count=0;
                        foreach(var chunk in Object.FindObjectsOfType<MapStreamChunk>()){
                            if(!chunk.relativeFile.Contains("/Terrain/"))continue;
                            var bounds=chunk.WorldBounds;
                            for(int i=0;i<8;i++){
                                var p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                                var screen=main.WorldToViewportPoint(p);
                                if(screen.x<0||screen.x>1||screen.y<0||screen.y>1||screen.z<main.nearClipPlane||screen.z>main.farClipPlane)
                                    throw new InvalidOperationException("总览未包住地形分块："+chunk.name);
                            }
                            count++;
                        }
                        if(count==0||j.Convoy.Progress<=overviewArc)throw new InvalidOperationException("没有地形或列车停止推进");
                        foreach(var support in Object.FindObjectsOfType<PcgSandtableBase>().Where(b=>b.Visible)){
                            var b=support.WorldBounds;
                            for(int i=0;i<8;i++){
                                var p=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                                var screen=main.WorldToViewportPoint(p);
                                if(screen.x<0||screen.x>1||screen.y<0||screen.y>1||screen.z<main.nearClipPlane||screen.z>main.farClipPlane)
                                    throw new InvalidOperationException("总览裁掉了沙盘托板。");
                            }
                            File.WriteAllText(Path.Combine(dir,"base.txt"),"All eight support corners fit live overview; no colliders="+(support.GetComponentsInChildren<Collider>().Length==0));
                        }
                        Shot(main,dir,"world-overview");
                        var planes=GeometryUtility.CalculateFrustumPlanes(window);
                        var sharedForest=Object.FindObjectsOfType<MapStreamChunk>().Where(c=>c.forestInstances&&c.Resident&&
                            GeometryUtility.TestPlanesAABB(planes,c.WorldBounds)&&c.LastForestNearWeight<.15f).ToArray();
                        Shot(window,dir,"window-during-overview");
                        int nearInWindow=sharedForest.Count(c=>c.LastForestNearWeight>.65f);
                        if(nearInWindow==0)throw new InvalidOperationException("未观察到同一林块在全图为远景、车窗为近景。");
                        var binding=window.GetComponent<MapEnvironmentObserver>();
                        var layers=Object.FindObjectsOfType<MapDetailController>().Where(l=>Array.IndexOf(l.observers,main)>=0).ToArray();
                        binding.Bind(main);
                        if(layers.Any(l=>l.observers.Count(c=>c==window)!=1))throw new InvalidOperationException("重复绑定观察镜头");
                        binding.enabled=false;
                        if(layers.Any(l=>Array.IndexOf(l.observers,window)>=0))throw new InvalidOperationException("观察镜头未解除");
                        binding.enabled=true;
                        if(layers.Any(l=>l.observers.Count(c=>c==window)!=1))throw new InvalidOperationException("观察镜头未恢复");
                        File.WriteAllText(Path.Combine(dir,"observers.txt"),$"Same frame {Time.frameCount}, arc {j.Convoy.Progress:F2}: {nearInWindow} resident forest chunks rendered far in the full map and near in the car-height camera. Rebind/disable/enable checked on {layers.Length} layers.");
                        File.WriteAllText(Path.Combine(dir,"overview.txt"),"All "+count+" terrain bounds fit actual camera viewport and clip planes. Train kept moving. Size="+main.orthographicSize+"; aspect="+main.aspect+".\n");
                        view.ToggleOverview();overviewFrame=Time.frameCount+3;overviewStep=3;return;
                    }
                    if(overviewStep==3){
                        if(view.ViewingOverview||view.FollowingTrain||Vector3.Distance(originalView,main.transform.position)>.001f)
                            throw new InvalidOperationException("返回后没有保留原自由查看位置");
                        view.FollowTrain();overviewFrame=Time.frameCount+3;overviewStep=4;return;
                    }
                    var expected=j.Convoy.cars[0].position+j.profile.viewDirection.normalized*main.orthographicSize*2.6f;
                    if(!view.FollowingTrain||Vector3.Distance(expected,main.transform.position)>.01f)throw new InvalidOperationException("总览返回后跟车失效");
                    Shot(main,dir,"overview-return");File.AppendAllText(Path.Combine(dir,"overview.txt"),"PASS: returned to exact parked view, then followed current real head. API check; physical O key not exercised.\n");
                    overviewStep=0;Finish();return;
                }
                if(SessionState.GetBool(Pan,false)){
                    var view=main.GetComponent<PcgTrainJourneyCamera>();
                    if(panStep==0){
                        Shot(main,dir,"follow-before");view.PanBy(new Vector3(24,0,16));
                        panFrame=Time.frameCount+3;panStep=1;return;
                    }
                    if(Time.frameCount<panFrame)return;
                    if(panStep==1){
                        if(view.FollowingTrain)throw new InvalidOperationException("拖动没有退出跟车");
                        parkedCamera=main.transform.position;parkedArc=j.Convoy.Progress;
                        panFrame=Time.frameCount+25;panStep=2;return;
                    }
                    if(panStep==2){
                        if(Vector3.Distance(parkedCamera,main.transform.position)>.001f||j.Convoy.Progress<=parkedArc)
                            throw new InvalidOperationException("自由查看时镜头仍漂移，或列车未继续运行");
                        Shot(main,dir,"pan-parked");
                        var map=j.world.mapSystem;
                        var high=map.Data.Cells.OrderByDescending(c=>c.Height).First();
                        if(!map.TryGetLocalSurfaceHeight(high.X,high.Z,out float height))
                            throw new InvalidOperationException("最高地表格缺少共同地表采样。");
                        panHighTarget=map.Root.TransformPoint(new Vector3(high.X,height,high.Z));
                        var focus=main.transform.position+main.transform.forward*main.orthographicSize*2.6f;
                        var oldFocus=new Vector3(panHighTarget.x,focus.y,panHighTarget.z);
                        // Retain the actual old framing as an image, without moving world objects.
                        var savedPosition=main.transform.position;
                        main.transform.position=oldFocus-main.transform.forward*main.orthographicSize*2.6f;
                        var oldViewport=main.WorldToViewportPoint(panHighTarget);
                        Shot(main,dir,"mountain-old-height");main.transform.position=savedPosition;
                        int explored=map.ExploredCount,revision=map.ExplorationRevision;
                        var cars=j.Convoy.cars.Select(c=>c.position).ToArray();
                        view.PanBy(panHighTarget-focus);
                        if(map.ExploredCount!=explored||map.ExplorationRevision!=revision||
                            j.Convoy.cars.Where((c,i)=>c.position!=cars[i]).Any())
                            throw new InvalidOperationException("拖动改变了列车位置或探索记录。");
                        File.WriteAllText(Path.Combine(dir,"mountain-pan.txt"),$"Actual high cell {high.Index}, shared surface {panHighTarget}; old target viewport {oldViewport}. No train/exploration writes.\n");
                        panFrame=Time.frameCount+35;panStep=3;return;
                    }
                    if(panStep==3){
                        var projected=main.WorldToViewportPoint(panHighTarget);
                        if(Mathf.Abs(projected.x-.5f)>.001f||Mathf.Abs(projected.y-.5f)>.001f||projected.z<main.nearClipPlane)
                            throw new InvalidOperationException("高地表没有保持在自由观察中心。");
                        Shot(main,dir,"mountain-surface-height");
                        File.AppendAllText(Path.Combine(dir,"mountain-pan.txt"),$"PASS: current high target viewport {projected}; camera uses shared surface height.\n");
                        view.FollowTrain();panFrame=Time.frameCount+3;panStep=4;return;
                    }
                    var expected=j.Convoy.cars[0].position+j.profile.viewDirection.normalized*main.orthographicSize*2.6f;
                    if(!view.FollowingTrain||Vector3.Distance(expected,main.transform.position)>.01f)
                        throw new InvalidOperationException("返回跟车后镜头没有对准实际头车");
                    Shot(main,dir,"follow-return");File.WriteAllText(Path.Combine(dir,"pan.txt"),"Real three-car drive; parked camera remained fixed for 25 frames while train moved; FollowTrain restored actual head position. Input bindings: right drag, Home. Core, route and motion unchanged. Arc "+j.Convoy.Progress);
                    panStep=0;Finish();return;
                }
                if(SessionState.GetBool(Shore,false)){
                    if(shoreStep==0){
                        Shot(main,dir,"train-default");Shot(window,dir,"window");
                        var map=j.world.mapSystem;var at=car.position-map.Root.position;
                        bool ice=SessionState.GetBool(Ice,false);
                        var wet=map.Data.Cells.Where(c=>c.IsLake&&(!ice||c.Ice==0&&c.Neighbours.Any(n=>map.Data.Cells[n].IsLake&&map.Data.Cells[n].Ice>0))).OrderBy(c=>(c.X-at.x)*(c.X-at.x)+(c.Z-at.z)*(c.Z-at.z)).First();
                        if(ice){
                            var layer=GameObject.Find(PcgFrozenLakeBuilder.RootName);
                            var renderer=layer?layer.GetComponent<MeshRenderer>():null;
                            if(!renderer||!renderer.enabled||!renderer.sharedMaterial||!layer.GetComponent<MeshFilter>().sharedMesh||layer.GetComponentInChildren<Collider>())throw new InvalidDataException("保存场景没有可见的纯表现冰缘。");
                            File.WriteAllText(Path.Combine(dir,"ice.txt"),$"Live normal drive, three cars={j.Convoy.cars.Length}; actual open cell={wet.Index}, Ice={wet.Ice}; mesh vertices={layer.GetComponent<MeshFilter>().sharedMesh.vertexCount}; view sizes=24,65,160. No rail, climate or camera pose saved.\n");
                        }
                        if(!map.Surface.TrySample(wet.X,wet.Z,out float y))throw new InvalidDataException("岸边缺少共同地表");
                        shoreTarget=map.Root.position+new Vector3(wet.X,y,wet.Z);
                        main.GetComponent<PcgTrainJourneyCamera>().enabled=false;
                        File.WriteAllText(Path.Combine(dir,"shore.txt"),"Same mapped shore "+wet.Index+" "+shoreTarget+"; default train view at arc "+j.Convoy.Progress+"; separate live car-height view.\n");
                        shoreStep=1;
                    }
                    float size=Sizes[shoreStep-1];
                    main.orthographicSize=size;main.transform.position=shoreTarget-main.transform.forward*size*2.6f;
                    if(settleFrame==0)settleFrame=Time.frameCount+35;
                    if(Time.frameCount<settleFrame)return;
                    Shot(main,dir,"shore-"+size);if(SessionState.GetBool(Ice,false)){
                        Shot(window,dir,"window-"+size);File.AppendAllText(Path.Combine(dir,"ice.txt"),$"size={size}: both actual views on frame {Time.frameCount}, head arc {j.Convoy.Progress:F2}.\n");
                    }settleFrame=0;
                    if(++shoreStep>Sizes.Length){shoreStep=0;Finish();}
                    return;
                }
                var pose=car.position;var renders=j.Convoy.cars.Select(t=>t.Find("Body").GetComponent<Renderer>()).ToArray();var original=renders.Select(r=>r.sharedMaterial).ToArray();
                Shot(main,dir,"sandtable");Shot(window,dir,"window");
                var paint=new Material(Shader.Find("Universal Render Pipeline/Lit"));paint.SetColor("_BaseColor",new Color(.36f,.40f,.41f));paint.SetFloat("_Smoothness",.15f);
                try{foreach(var r in renders)r.sharedMaterial=paint;Shot(main,dir,"sandtable-grey-preview");}
                finally{for(int i=0;i<renders.Length;i++)renders[i].sharedMaterial=original[i];Object.DestroyImmediate(paint);}
                File.WriteAllText(Path.Combine(dir,"capture.txt"),FormattableString.Invariant($"Actual normal journey; frame {Time.frameCount}; arc {j.Convoy.Progress:F2}; middle car {pose}; body bounds {renders[1].bounds}; ortho size {main.orthographicSize:F2}; window height 1.16, FOV 65; cameras registered on same world. Same-frame grey material study restored; no car, rail, scene or zoom edits saved."));
                Debug.Log("穿林列车实景已保存："+dir);Finish();
            }catch(Exception e){File.WriteAllText(Path.Combine(dir,"error.txt"),e.ToString());Debug.LogException(e);Finish();}
        }
        static void Finish(){SessionState.EraseString(Key);EditorApplication.ExitPlaymode();}
        static readonly float[] TripArcs={94,790,2200};
        static readonly string[] TripNames={"forest","western-opening","eastern-plain"};
        static void Shot(Camera camera,string dir,string name){
            var rt=RenderTexture.GetTemporary(1600,900,24);var original=camera.targetTexture;var prev=RenderTexture.active;float aspect=camera.aspect;
            var image=new Texture2D(1600,900,TextureFormat.RGB24,false);try{camera.targetTexture=rt;camera.aspect=16f/9;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());}
            finally{camera.targetTexture=original;camera.aspect=aspect;RenderTexture.active=prev;Object.DestroyImmediate(image);RenderTexture.ReleaseTemporary(rt);}
        }
    }
}
