using UnityEngine;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Snowrail.Map.Regions
{
    public sealed class RegionAtlasView : MonoBehaviour
    {
        public RegionAtlasJourney journey;public Camera mapCamera,windowCamera;
        [HideInInspector] public bool drivePlaceholderWindow=true;
        public bool WindowInputFocused{get;private set;}
        public bool MapInputActive{get;private set;}=true;
        public void SetMapInputActive(bool active){MapInputActive=active;WindowInputFocused=!active;dragging=false;}
        public bool EventTableOpen{get;set;}
        [Tooltip("启用后以四区总览开场；默认在车旁看清六边形。")]
        public bool startInOverview;
        public bool follow=true,atlasOpen;public float nearSize=23;
        [Header("沙盘边缘取景，不改变列车或地图坐标")]
        public bool keepMapInFrame=true;
        [Range(0,.2f)] public float trainEdgeMargin=.08f;
        [Header("沿途选路提示")]
        [Tooltip("按当前运行车速，在不能再改线前多少秒自动打开路线表；设为零则只手动打开。")]
        [Min(0)] public float routeNoticeSeconds=18;
        [Header("旧调试 UI（新「火车操控」已接管，默认关闭）")]
        [Tooltip("仅供开发调节时间、天气与视角；正式试玩默认隐藏。")]
        public bool showDebugPanel;
        [Tooltip("旧的 IMGUI 列车控制面板（开车/停车）。正式 UI 是 UiRoot 下的 TrainControl 模块。")]
        public bool showLegacyDrivingUi;
        [Tooltip("旧的 IMGUI 选路卡（SandboxRouteCard 占位）。正式 UI 是 UiRoot 下的 TrainControl 模块。")]
        public bool showLegacyRouteCard;
        [Tooltip("行驶至路况记录的可读范围内时，轻提示可以停车查阅；不揭示线路通断。")]
        public bool showNearbyRecordHint=true;
        int manualLeg=-1;
        bool routeNotesOpen;
        bool holdPreviewTime,timePreviewHeld;
        int timeSliderControl;
        const string TimePreviewReason="sandbox-time-preview";
        Vector2 notesScroll;
        AtlasMapFraming framing;RegionAtlasPlan framedPlan;
        SandboxArrivalFraming arrivalFraming;
        bool overview;float renderedSize;SandboxAtmosphereProfile chartWeather;
        internal void SetWeatherProfile(SandboxAtmosphereProfile profile)=>chartWeather=profile;
        public bool weatherVisibility;
        public Bounds tabletopBounds;
        public float closeSize=3.2f,zoomPerNotch=.18f;
        public event System.Action Zoomed;
        public float MaximumSize=>tabletopBounds.size.sqrMagnitude>1?Mathf.Max(tabletopBounds.extents.x/mapCamera.aspect,tabletopBounds.extents.z)*1.15f:120;
        public void Zoom(float notches)
        {
            if(overview)BeginPan(PanPlane);
            float previous=nearSize;
            nearSize=Mathf.Clamp(nearSize*Mathf.Exp(-notches*zoomPerNotch),closeSize,MaximumSize);
            if(!Mathf.Approximately(previous,nearSize))Zoomed?.Invoke();
        }
        public void FollowTrain(){overview=false;follow=true;if(weatherVisibility)nearSize=Mathf.Max(closeSize,3.5f);}
        public void ShowTable(){nearSize=MaximumSize;overview=false;follow=true;}
        readonly SandboxRouteCard routeCard=new SandboxRouteCard();
        AtlasDiscoveryOverlay discovery;
        public SandboxChartView Chart{get;private set;}
        readonly HashSet<string> confirmedPlaces=new HashSet<string>(System.StringComparer.Ordinal);
        public System.Collections.Generic.IReadOnlyCollection<string> ConfirmedPlaces=>confirmedPlaces;
        // The caller owns confirmation persistence and passes the same full IDs to AtlasEventCandidates.
        public void SetConfirmedPlaces(ISet<string> fullPlaceIds){
            confirmedPlaces.Clear();if(fullPlaceIds!=null)confirmedPlaces.UnionWith(fullPlaceIds);
            Chart?.Data.SetConfirmedPlaces(confirmedPlaces);
        }
        GUIStyle panel,timeToggle,weatherButton;Texture2D panelBackground;
        static readonly Snowrail.Core.WeatherType[] previewWeathers=(Snowrail.Core.WeatherType[])System.Enum.GetValues(typeof(Snowrail.Core.WeatherType));
        static readonly string[] previewWeatherLabels=System.Array.ConvertAll(previewWeathers,SandboxAtmosphereProfile.WeatherLabel);
        Vector3 focus;GUIStyle label,button,small;
        bool dragging;Vector2 dragPointer;Rect controlsBounds;
        Plane PanPlane=>new Plane(Vector3.up,new Vector3(0,Chart!=null?Chart.PlaneHeight:journey.cars[0].position.y,0));
        void BeginPan(Plane plane){
            if(follow||overview){var middle=mapCamera.ViewportPointToRay(new Vector3(.5f,.5f));if(plane.Raycast(middle,out float dm))focus=middle.GetPoint(dm);}
            // Overview has its own rendered scale. Carry it into manual browsing instead of restoring the old close-up size.
            if(overview){nearSize=mapCamera.orthographicSize;renderedSize=nearSize;}
            overview=false;follow=false;
        }
        void PanWithKeys(Vector3 move){
            if(move.sqrMagnitude<=0||!drivePlaceholderWindow&&WindowInputFocused)return;
            BeginPan(PanPlane);focus+=move*nearSize*Time.unscaledDeltaTime;
        }
        public void PanBetween(Vector2 previous,Vector2 current){
            if(previous==current)return;
            var plane=PanPlane;
            var a=mapCamera.ScreenPointToRay(previous);var b=mapCamera.ScreenPointToRay(current);
            if(!plane.Raycast(a,out float da)||!plane.Raycast(b,out float db))return;
            BeginPan(plane);focus+=a.GetPoint(da)-b.GetPoint(db);
        }
        void DragPointer(Vector2 position,bool pressed,bool held){
            if(pressed){WindowInputFocused=!drivePlaceholderWindow&&windowCamera&&windowCamera.enabled&&windowCamera.pixelRect.Contains(position);dragging=mapCamera.pixelRect.Contains(position)&&!OverMapUI(position);}
            // Include the release frame: a quick drag can move and release between two Updates.
            if(dragging&&!pressed)PanBetween(dragPointer,position);
            if(!held)dragging=false;dragPointer=position;
        }
        bool OverMapUI(Vector2 position){
            var gui=new Vector2(position.x,Screen.height-position.y);
            return OverNotes(position)||(showDebugPanel&&controlsBounds.Contains(gui))||new Rect(12,Screen.height-172,Mathf.Min(360,Screen.width-24),160).Contains(gui)||
                atlasOpen&&new Rect(Screen.width-360,24,340,400).Contains(gui)||
                windowCamera&&windowCamera.enabled&&windowCamera.pixelRect.Contains(position)||
                UnityEngine.EventSystems.EventSystem.current&&UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        }
        void Awake(){
            overview=startInOverview;
            var arrivalProfile=Resources.Load<SandboxArrivalFrameProfile>(SandboxArrivalFrameProfile.ResourcePath);
            if(arrivalProfile)arrivalFraming=new SandboxArrivalFraming(arrivalProfile);
            else Debug.LogWarning("沙盘缺少到站取景配置，保留原列车居中视角。",this);
        }
        public void PrepareDiscoveryOverlay(){
            if(!weatherVisibility&&discovery==null&&journey&&journey.world.Plan!=null&&journey.world.profile.discoveryFog&&journey.world.profile.discoveryOverlay)
                discovery=new AtlasDiscoveryOverlay(journey.world,mapCamera,journey.world.profile.discoveryOverlay);
        }
        void OnDisable(){HoldTimePreview(false);holdPreviewTime=false;discovery?.Dispose();discovery=null;if(journey&&journey.world)journey.world.RevisitKnownCell(null,null);}
        public void ReleaseCartography(){Chart?.Dispose();Chart=null;}
        void OnDestroy(){ReleaseCartography();if(panelBackground)Destroy(panelBackground);}
        void LateUpdate()
        {
            if(!journey||journey.world.Plan==null)return;
            PrepareDiscoveryOverlay();
            if(journey.Convoy)routeCard.Tick(journey,routeNoticeSeconds);
#if ENABLE_INPUT_SYSTEM
            if(MapInputActive){
            if(Mouse.current!=null&&Mathf.Abs(Mouse.current.scroll.ReadValue().y)>.1f&&!OverMapUI(Mouse.current.position.ReadValue())){Zoom(Mouse.current.scroll.ReadValue().y/120f);}
            if(Keyboard.current!=null){var k=Keyboard.current;if(k.oKey.wasPressedThisFrame)overview=!overview;if(k.mKey.wasPressedThisFrame)ToggleAtlas();if(k.nKey.wasPressedThisFrame)ToggleNotes();
                if(k.homeKey.wasPressedThisFrame)FollowTrain();
                var move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                PanWithKeys(move);}
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if(MapInputActive){
            if(Mathf.Abs(Input.mouseScrollDelta.y)>.01f&&!OverMapUI(Input.mousePosition))Zoom(Input.mouseScrollDelta.y);
            if(Input.GetKeyDown(KeyCode.Home))FollowTrain();
            if(Input.GetKeyDown(KeyCode.O))overview=!overview;
            if(Input.GetKeyDown(KeyCode.M))ToggleAtlas();if(Input.GetKeyDown(KeyCode.N))ToggleNotes();
            var move=new Vector3((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),0,(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            PanWithKeys(move);
            }
#endif
            var plan=journey.world.Plan;
            float size=nearSize;
            if(overview){var region=plan.regions[journey.world.CurrentRegion];int x=region.x/2*2,z=region.z/2*2;
                focus=new Vector3((x+1)*plan.Width,4,(z+1)*plan.Depth);size=Mathf.Max(plan.Width/mapCamera.aspect,plan.Depth*.87f)*1.08f;}
            else if(follow)focus=journey.cars[0].position;
            if(renderedSize<=0)renderedSize=size;
            renderedSize=Mathf.Lerp(renderedSize,size,1-Mathf.Exp(-Time.unscaledDeltaTime*10));
            size=renderedSize;
            if(arrivalFraming!=null){
                var arrivalOffset=arrivalFraming.Step(journey,size,follow&&!overview,Time.unscaledDeltaTime);
                if(follow&&!overview)focus+=arrivalOffset;
            }
            float tableBlend=weatherVisibility&&follow?Mathf.SmoothStep(0,1,Mathf.InverseLerp(MaximumSize*.5f,MaximumSize,size)):0;
            var framed=FrameSandbox(plan,journey.world.Field,Vector3.Lerp(focus,tabletopBounds.center,tableBlend),size,follow&&!overview);
            if(weatherVisibility){if(size>MaximumSize*.4f)mapCamera.cullingMask|=1<<30;else mapCamera.cullingMask&=~(1<<30);float pitch=Mathf.Lerp(42,76,Mathf.InverseLerp(closeSize,MaximumSize,size));var rotation=Quaternion.Euler(pitch,0,0);mapCamera.transform.SetPositionAndRotation(framed-rotation*Vector3.forward*Mathf.Max(30,size*3),rotation);mapCamera.farClipPlane=Mathf.Max(1000,size*8);}
            if(!follow&&!overview)focus=framed;
            if(drivePlaceholderWindow&&windowCamera){var car=journey.cars[0];WindowPose(car.position,car.rotation,out var eye,out var look);
                windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));}
            if(weatherVisibility){
                UpdateCartography();
                // Hold the same map coordinate under the camera as relief gives way to flat paper.
                float transfer=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.65f,Chart.Blend));
                mapCamera.transform.position+=Vector3.up*((Chart.PlaneHeight-framed.y)*transfer);
                journey.world.RevisitKnownCell(!follow&&!overview&&Chart.CanBrowseModels?(Vector3?)framed:null,Chart.Data);
            }
        }
        public void UpdateCartography(){
            if(!journey||journey.world.Plan==null)return;
            if(Chart==null){Chart=new SandboxChartView(mapCamera,journey.world,Resources.Load<SandboxChartProfile>(SandboxChartProfile.ResourcePath));Chart.Data.SetConfirmedPlaces(confirmedPlaces);}
            if(!chartWeather)chartWeather=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
            var first=journey.cars[0];var last=journey.cars[journey.cars.Length-1];
            var centre=(first.position+last.position)*.5f;
            Chart.Update(centre,chartWeather.visibilityCells*Mathf.Sqrt(3)*journey.world.Plan.hexRadius,
                tabletopBounds.size.sqrMagnitude>1?tabletopBounds.center.y+.05f:centre.y-14,mapCamera.orthographicSize>MaximumSize*.4f);
        }
        public Vector3 FrameSandbox(RegionAtlasPlan plan,RegionAtlasField field,Vector3 center,float size,bool keepTrain){
            if(keepMapInFrame){
                if(framing==null||framedPlan!=plan){framing=new AtlasMapFraming(plan,field);framedPlan=plan;}
                center=framing.Constrain(center,size,mapCamera.aspect,keepTrain,trainEdgeMargin);
            }
            FrameMap(mapCamera,center,size);return center;
        }
        public static void FrameMap(Camera camera,Vector3 center,float size){
            camera.orthographicSize=size;
            camera.transform.position=center+new Vector3(0,1.5f,-1).normalized*size*3;
            camera.transform.LookAt(center);
        }
        public static void WindowPose(Vector3 rail,Quaternion rotation,out Vector3 eye,out Vector3 look){
            var right=rotation*Vector3.right;eye=rail+Vector3.up*.88f+right*.75f+rotation*Vector3.forward*.92f;
            look=(rotation*Vector3.forward+right*.28f+Vector3.down*.35f).normalized;
        }
        void OnGUI()
        {
            if(!showDebugPanel){HoldTimePreview(false);holdPreviewTime=false;timeSliderControl=0;controlsBounds=default;}
            if(!journey||journey.world.Memory==null)return;
            // Read each pointer event's own position. Frame polling loses the press origin when a quick drag lands in one frame.
            var pointer=Event.current;
            if(MapInputActive&&pointer.button==0&&(pointer.type==EventType.MouseDown||pointer.type==EventType.MouseDrag||pointer.type==EventType.MouseUp)){
                bool captured=dragging;
                DragPointer(new Vector2(pointer.mousePosition.x,Screen.height-pointer.mousePosition.y),pointer.type==EventType.MouseDown,pointer.type!=EventType.MouseUp);
                if(captured||dragging)pointer.Use();
            }
            if(label==null){var f=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",18);label=new GUIStyle(GUI.skin.label){font=f,fontSize=18,wordWrap=true};button=new GUIStyle(GUI.skin.button){font=f,fontSize=18};small=new GUIStyle(label){fontSize=15};}
            if(panel==null){
                panelBackground=new Texture2D(1,1){name="路线面板背景"};panelBackground.SetPixel(0,0,new Color(.12f,.16f,.18f,.96f));panelBackground.Apply();
                panel=new GUIStyle(GUI.skin.box);panel.normal.background=panelBackground;
            }
            if(!MapInputActive){DrawDriving();if(!EventTableOpen)routeCard.Draw(journey,panel,label,button,small);return;}
            var world=journey.world;
            button.wordWrap=true;
            if(EventTableOpen){HoldTimePreview(holdPreviewTime);DrawDriving();return;}
            if(showDebugPanel)
            {
                GUILayout.BeginArea(new Rect(12,12,Mathf.Min(330,Screen.width-24),Mathf.Max(100,Screen.height-200)));
                GUILayout.BeginVertical(panel);
                GUILayout.Label("沙盘 · "+world.Plan.regions[world.CurrentRegion].name,label);
                var weatherState=Snowrail.Core.GameManager.Instance?.State.World;
                if(weatherState!=null)GUILayout.Label(SandboxAtmosphereProfile.WeatherLabel(weatherState.Weather)+"  ·  "+(weatherState.TotalMinutes%1440/60).ToString("00")+":"+(weatherState.TotalMinutes%60).ToString("00"),small);
                if(weatherState!=null){DrawTimePreview(weatherState);DrawWeatherPreview(weatherState);}
                if(journey.NearMineTurnout&&!journey.Paused)GUILayout.Label("附近有矿场装车线，停车可驶入",small);
                if(journey.MayVisitMine&&GUILayout.Button("驶入矿场装车线",button))journey.VisitMine();
                if(journey.MinePhase!=MineVisitPhase.Main)
                    GUILayout.Label(journey.AtMineLoader?"矿场 · 装车台":journey.MinePhase==MineVisitPhase.ClearSwitch?"矿场支线 · 正在越过道岔":
                        journey.MinePhase==MineVisitPhase.IntoMine?"矿场支线 · 前往煤仓":"矿场支线 · 返回原线路",small);
                int decision=journey.FindDecision(out float left);
                if(manualLeg!=decision)manualLeg=-1;
                bool approaching=ShowApproach(decision,left,journey.Convoy?journey.Convoy.speed:0);
                if(decision>=0&&showLegacyRouteCard&&GUILayout.Button("查看 / 更改前方去向",button)){manualLeg=decision;routeCard.Open();}
                if(journey.Returning)GUILayout.Label("沿已选择的路线返回",small);
                GUILayout.BeginHorizontal();
                if(journey.AtMineLoader){if(GUILayout.Button("从装车台返回主线",button))journey.LeaveMine();}
                if(GUILayout.Button(overview?"跟车":"地区俯视",button)){overview=!overview;follow=true;}
                if(weatherVisibility&&GUILayout.Button("整桌",button))ShowTable();
                if(GUILayout.Button("地区总览",button))ToggleAtlas();
                if(GUILayout.Button("路况笔记",button))ToggleNotes();GUILayout.EndHorizontal();
                var visible=journey.VisibleRouteRecord;
                var nearby=journey.IsStationary?visible:null;
                if(showNearbyRecordHint&&!journey.Paused&&visible!=null)GUILayout.Label("路旁有"+visible.ObjectName+" · 可暂停查阅",small);
                if(nearby!=null&&GUILayout.Button(nearby.dispatchCabinet?"翻看电话箱里的抄件":nearby.departureBoard?"翻看巡道交接簿":"查阅附近养路记录亭",button))journey.ReadLocalReport();
                if(!string.IsNullOrEmpty(journey.LastRouteRecord)&&(nearby!=null||manualLeg>=0||approaching)&&journey.RecordMatchesDecision(decision,nearby))GUILayout.Label(journey.LastRouteRecord,small);
                if(journey.Convoy&&journey.Convoy.Stopped&&journey.MinePhase==MineVisitPhase.Main){GUILayout.Label(journey.TerminalMessage,small);
                    if(GUILayout.Button(journey.Returning&&journey.RetreatDecision>=0?"切回前进，重新选路":"沿原轨返回",button))journey.ReverseAtTerminal();}
                GUILayout.Label("左键拖图 · 滚轮缩放 · Home 跟车 · M 总览 · N 路况",small);
                if(journey.cruiseSpeedOverride>0)GUILayout.Label("两站演示行程",small);
                else{bool fast=GUILayout.Toggle(journey.classroom,"课堂时长（参考站间约 "+world.profile.landscape.classroomSeconds+" 秒）",small);if(fast!=journey.classroom)journey.SetClassroom(fast);}
                if(world.Failure!=null)GUILayout.Label("地区准备失败："+world.Failure,small);else if(journey.WaitingForRegion)GUILayout.Label("前方地区准备中，列车暂候",small);
                else if(world.PreparingRevisit)GUILayout.Label("正在展开已走过的路段…",small);
                GUILayout.EndVertical();if(Event.current.type==EventType.Repaint){var bounds=GUILayoutUtility.GetLastRect();controlsBounds=new Rect(bounds.x+12,bounds.y+12,bounds.width,bounds.height);}GUILayout.EndArea();
            }
            if(atlasOpen)DrawAtlas(world);if(routeNotesOpen)DrawNotes(world);
            if(showLegacyDrivingUi)DrawDriving();
            if(showLegacyRouteCard)routeCard.Draw(journey,panel,label,button,small);
        }
        void DrawTimePreview(Snowrail.Core.WorldState world){
            GUILayout.Label("时间预览 · 当天 00:00—23:59",small);
            int previousControl=GUIUtility.hotControl;
            GUI.SetNextControlName("SandboxTimeSlider");
            GUIStyle slider=GUI.skin.horizontalSlider,thumb=GUI.skin.horizontalSliderThumb;
            bool changed=GUI.changed;GUI.changed=false;
            float minute=GUILayout.HorizontalSlider(world.TotalMinutes%1440,0,1439,slider,thumb,GUILayout.Height(22));
            if(GUI.changed)SetTimeOfDay(Mathf.RoundToInt(minute));
            GUI.changed|=changed;
            if(GUIUtility.hotControl!=0&&GUIUtility.hotControl!=previousControl)timeSliderControl=GUIUtility.hotControl;
            bool draggingTime=timeSliderControl!=0&&GUIUtility.hotControl==timeSliderControl;
            if(!draggingTime)timeSliderControl=0;
            if(timeToggle==null)timeToggle=new GUIStyle(GUI.skin.toggle){font=small.font,fontSize=small.fontSize};
            holdPreviewTime=GUILayout.Toggle(holdPreviewTime,"暂停时钟（方便观察光影）",timeToggle);
            HoldTimePreview(holdPreviewTime||draggingTime);
        }
        void DrawWeatherPreview(Snowrail.Core.WorldState world){
            GUILayout.Label("天气预览",small);
            if(weatherButton==null)weatherButton=new GUIStyle(GUI.skin.button){font=small.font,fontSize=small.fontSize,wordWrap=false};
            int current=System.Array.IndexOf(previewWeathers,world.Weather);
            int selected=GUILayout.SelectionGrid(current,previewWeatherLabels,4,weatherButton,GUILayout.Height(60));
            if(selected!=current&&selected>=0&&selected<previewWeathers.Length)SetPreviewWeather(previewWeathers[selected]);
        }
        // Use the existing world-weather authority so the map, cabin and weather instrument agree.
        public void SetPreviewWeather(Snowrail.Core.WeatherType weather){
            var manager=Snowrail.Core.GameManager.Instance;
            if(manager!=null&&System.Array.IndexOf(previewWeathers,weather)>=0)manager.SetWeather(weather);
        }
        // Sandbox preview seeks within the current day. It is not elapsed travel or survival simulation.
        public void SetTimeOfDay(int minute){
            var world=Snowrail.Core.GameManager.Instance?.State.World;if(world==null)return;
            int next=world.TotalMinutes-world.TotalMinutes%1440+Mathf.Clamp(minute,0,1439);
            if(next==world.TotalMinutes)return;
            world.TotalMinutes=next;
            Snowrail.Core.GameEvents.RaiseTimeAdvanced(world.DayCount,world.HourOfDay);
        }
        void HoldTimePreview(bool held){
            if(timePreviewHeld==held)return;
            Snowrail.Core.GameManager.Instance?.SetTimePause(held,TimePreviewReason);timePreviewHeld=held;
        }
        void DrawDriving(){
            GUILayout.BeginArea(new Rect(12,Screen.height-172,Mathf.Min(360,Screen.width-24),160),panel);
            string state=journey.WaitingForRegion?"等待前方地区":journey.IsStationary?"已停稳":journey.Paused?"正在减速停车":"行驶中";
            GUILayout.Label(state,label);
            if(journey.Convoy)GUILayout.Label("速度 "+journey.Convoy.CurrentSpeed.ToString("0.00")+" / "+journey.CruiseSpeed.ToString("0.00"),small);
            GUILayout.BeginHorizontal();
            GUI.enabled=journey.Convoy&&!journey.AtMineLoader&&!journey.Convoy.Stopped;
            if(GUILayout.Button("开车",button,GUILayout.Height(48)))journey.SetDriving(true);
            GUI.enabled=journey.Convoy&&!journey.IsStationary;
            if(GUILayout.Button("停车",button,GUILayout.Height(48)))journey.SetDriving(false);
            GUI.enabled=true;GUILayout.EndHorizontal();
            GUILayout.Label("停车会滑行减速；错过选路沿原定方向继续。",small);
            GUILayout.EndArea();
        }
        void ToggleAtlas(){atlasOpen=!atlasOpen;if(atlasOpen)routeNotesOpen=false;}
        void ToggleNotes(){routeNotesOpen=!routeNotesOpen;if(routeNotesOpen)atlasOpen=false;}
        Rect NotesRect(){float width=Mathf.Min(390,Screen.width-24);return new Rect(Screen.width-width-12,24,width,Mathf.Min(460,Screen.height-48));}
        bool OverNotes(Vector2 position)=>routeCard.Contains(position)||routeNotesOpen&&NotesRect().Contains(new Vector2(position.x,Screen.height-position.y));
        void DrawNotes(RegionAtlasWorld world){
            GUILayout.BeginArea(NotesRect(),panel);
            GUILayout.BeginHorizontal();GUILayout.Label("路况笔记",label);
            if(GUILayout.Button("收起",button,GUILayout.Width(66)))routeNotesOpen=false;GUILayout.EndHorizontal();
            GUILayout.Label("只收录已获得的路况；其他方向仍待核实。",small);
            if(journey.NetworkMode){
                notesScroll=GUILayout.BeginScrollView(notesScroll);
                var networkNotes=AtlasNetworkNotes.Read(world.Plan,world.Memory);
                if(networkNotes.Count==0)GUILayout.Label("尚未核实任何线路。",small);
                foreach(string note in networkNotes){GUILayout.Label(note,small);GUILayout.Space(5);}
                GUILayout.EndScrollView();GUILayout.EndArea();return;
            }
            var notes=AtlasRouteNotes.Read(world.Plan,world.Memory);
            notesScroll=GUILayout.BeginScrollView(notesScroll);
            if(notes.Count==0)GUILayout.Label("还没有路况记录。沿途发现交接牌、记录亭或电话箱时，可暂停查阅。",small);
            int last=-1;foreach(var note in notes){
                if(note.leg!=last){GUILayout.Space(10);GUILayout.Label("第 "+(note.leg+1)+" 段",label);last=note.leg;}
                GUILayout.Label(note.title,small);GUILayout.Label(note.status,small);GUILayout.Space(5);
            }
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
        public bool ShowApproach(int decision,float remaining,float speed)=>decision>=0&&remaining>0&&speed>0&&routeNoticeSeconds>0&&remaining<=speed*routeNoticeSeconds;
        void DrawAtlas(RegionAtlasWorld world)
        {
            float w=340,h=340,x=Screen.width-w-20,y=24;GUI.Box(new Rect(x,y,w,h+60),GUIContent.none);GUI.Label(new Rect(x+12,y+8,w-24,25),"地区总览 · 未知地区待探索",label);
            int cols=world.Plan.regionColumns,rows=world.Plan.regionRows;float cw=(w-24)/cols,ch=(h-48)/rows;
            foreach(var r in world.Plan.regions){var box=new Rect(x+12+r.x*cw,y+40+(rows-1-r.z)*ch,cw-3,ch-3);bool known=world.Memory.visited[r.index];
                GUI.color=known?new Color(.4f,.63f,.63f):new Color(.22f,.28f,.32f);GUI.Box(box,GUIContent.none);GUI.color=Color.white;
                GUI.Label(new Rect(box.x+5,box.y+5,box.width-10,box.height-10),known?r.name:"未知",small);
                if(r.index==world.CurrentRegion)GUI.Label(new Rect(box.x+5,box.yMax-25,box.width-10,23),"● 列车",small);}
            var end=world.Plan.legs[world.Plan.legs.Length-1].exit;world.Plan.Coordinates(end,out int index,out _,out _);var terminal=world.Plan.regions[index];
            GUI.color=new Color(1,.8f,.28f);GUI.Label(new Rect(x+12+terminal.x*cw,y+44+(rows-1-terminal.z)*ch,cw,25),"★ 终点",label);GUI.color=Color.white;
            GUI.Label(new Rect(x+12,y+h+8,w-24,45),"终点位置已知；沿途地点与路线信息随探索揭示。",small);
        }
    }
}
