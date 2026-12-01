using System;
using System.Linq;
using Snowrail.Map.Regions;
using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    [DefaultExecutionOrder(-9500)]
    public sealed class ExpeditionStationEntry : MonoBehaviour
    {
        [Tooltip("场景 UiRoot 下手动放置的 ContextCardsView；留空则自动查找。")]
        [SerializeField] ContextCardsView contextCardsView;
        [Tooltip("场景中手动放置的 TaskListView；留空则自动查找。")]
        [SerializeField] TaskListView taskListView;
        [Tooltip("场景 UiRoot 下手动放置的 GuideView；留空则自动查找。")]
        [SerializeField] GuideView guideView;
        TaskListService taskService;
        TaskListView taskView;
        [Tooltip("直接打开探险场景时预览湖畔第一站；默认从工业区开局。已有下车上下文优先。")]
        public bool previewLakeside;
        [Tooltip("地图验收用登车按钮；正式 UI 接 Board() 后可关闭。")]
        public bool showBoardingPreview = true;
        [Tooltip("选择靠近画面边缘的已知地点时，轻移镜头保持地点和名称可读；手动平移/缩放优先。")]
        public bool frameSelectedDestination = true;
        ExplorationSystem explorationSystem;
        ExpeditionMapCameraRig mapCamera;
        ExplorationDebugPanel debugPanel;
        bool restoreDebugPanel;
        Snowrail.UI.SceneSwitchButtonView sceneSwitch;
        Snowrail.UI.HudInteractView boardingButton;

        void Start()
        {
            if (!string.IsNullOrEmpty(ExpeditionContextSlot.ActiveProfile?.boardingActionCardId) && !GetComponent<ExpeditionBoardingCards>())
                gameObject.AddComponent<ExpeditionBoardingCards>();
            if (!GetComponent<ResidenceStorageAccess>()) gameObject.AddComponent<ResidenceStorageAccess>();
            if (!GetComponent<StreetLampGuide>()) gameObject.AddComponent<StreetLampGuide>();
            if (!GetComponent<ExpeditionRoomBackdrop>()) gameObject.AddComponent<ExpeditionRoomBackdrop>();
            if (!GetComponent<ExpeditionDialogue>()) gameObject.AddComponent<ExpeditionDialogue>();
            var lighting=ExpeditionContextSlot.ActiveProfile?.lighting;
            if(lighting && !GetComponent<ExpeditionLighting>())
                gameObject.AddComponent<ExpeditionLighting>().Bind(lighting);
            if (RepairOpeningSession.Active && !GetComponent<RepairOpeningController>())
                gameObject.AddComponent<RepairOpeningController>();
            var contextCards=ExpeditionContextSlot.ActiveProfile?.contextCards;
            if(contextCards && !GetComponent<ExpeditionContextCards>())
                gameObject.AddComponent<ExpeditionContextCards>().Bind(GetComponent<ExplorationSystem>(),contextCards,contextCardsView);
            var taskDefinition=ExpeditionContextSlot.Station?.Profile.taskList;
            if(taskDefinition){
                taskView=taskListView!=null?taskListView:FindObjectOfType<TaskListView>(true);
                if(taskView){
                    taskService=new TaskListService(taskDefinition);
                    taskView.Bind(taskService);
                }else Debug.LogWarning("[任务] 当前场景没有放置 TaskListView。",this);
            }
            var guideSet=ExpeditionContextSlot.Station?.Profile.guideSet;
            if(guideSet){
                guideView=guideView!=null?guideView:FindObjectOfType<GuideView>(true);
                if(guideView && !GetComponent<GameGuideDirector>())
                    gameObject.AddComponent<GameGuideDirector>().Bind(guideSet,guideView);
                else if(!guideView) Debug.LogWarning("[Guide] 当前场景没有放置 GuideView。",this);
                if(guideSet && !GetComponent<ExpeditionEventGuide>())
                    gameObject.AddComponent<ExpeditionEventGuide>();
                if(guideSet && !GetComponent<ExpeditionRewardGuide>())
                    gameObject.AddComponent<ExpeditionRewardGuide>();
                if(guideSet && !GetComponent<ExpeditionDutyBagGuide>())
                    gameObject.AddComponent<ExpeditionDutyBagGuide>();
                if(guideSet && !GetComponent<ExpeditionHandFanGuide>())
                    gameObject.AddComponent<ExpeditionHandFanGuide>();
            }
            var ambience=ExpeditionContextSlot.ActiveProfile?.ambience;
            if(ambience && !GetComponent<ExpeditionAmbience>())
                gameObject.AddComponent<ExpeditionAmbience>().Bind(GetComponent<ExplorationSystem>(),ambience);
            var weather=ExpeditionContextSlot.ActiveProfile?.weather;
            if(weather && !GetComponent<ExpeditionWeather>())
                gameObject.AddComponent<ExpeditionWeather>().Bind(GetComponent<ExplorationSystem>(),weather);
            var guidance=ExpeditionContextSlot.Station?.Profile.guidance;
            var rewards=ExpeditionContextSlot.ActiveProfile?.rewardPresentation;
            if(rewards && (!guidance || guidance.showRewardFeedback) && !GetComponent<ExpeditionRewardFeedback>())
                gameObject.AddComponent<ExpeditionRewardFeedback>().Bind(GetComponent<ExplorationSystem>(),rewards);
            if(guidance && !GetComponent<ExpeditionGuidance>())
                gameObject.AddComponent<ExpeditionGuidance>().Bind(GetComponent<ExplorationSystem>(),guidance);
            // The authored card UI supplies the event controls; the old escape
            // panel would cover the status bar and bypass the tutorial choices.
            if (FindObjectOfType<Snowrail.UI.CardDragLayer>(true) != null)
            {
                debugPanel = FindObjectOfType<ExplorationDebugPanel>();
                if (debugPanel != null) { restoreDebugPanel = debugPanel.enabled; debugPanel.enabled = false; }
                sceneSwitch = FindObjectOfType<Snowrail.UI.SceneSwitchButtonView>(true);
                if (sceneSwitch != null && sceneSwitch.GetComponent<Snowrail.UI.ExpeditionBoardButtonView>() == null)
                {
                    boardingButton = sceneSwitch.GetComponent<Snowrail.UI.HudInteractView>();
                    if (boardingButton != null)
                    {
                        sceneSwitch.enabled = false;
                        boardingButton.Clicked += OnBoardClicked;
                        var label = sceneSwitch.GetComponentInChildren<TMPro.TMP_Text>(true);
                        if (label != null) label.text = "登车";
                        Update();
                    }
                }
            }
            if (ExpeditionContextSlot.Station == null || !frameSelectedDestination) return;
            explorationSystem = GetComponent<ExplorationSystem>();
            mapCamera = Camera.main ? Camera.main.GetComponent<ExpeditionMapCameraRig>() : null;
            if (explorationSystem != null) explorationSystem.NodeMoved += FrameDestination;
        }

        void OnDestroy()
        {
            if (explorationSystem != null) explorationSystem.NodeMoved -= FrameDestination;
            if (debugPanel != null && restoreDebugPanel) debugPanel.enabled = true;
            if (boardingButton != null) boardingButton.Clicked -= OnBoardClicked;
            taskService?.Dispose();
            if (taskView != null) taskView.Unbind();
            taskView = null;
            taskService = null;
        }

        void OnBoardClicked(Snowrail.UI.HudInteractView _) => Board();

        void Update()
        {
            if (boardingButton == null) return;
            var exploration = Services.Exploration as ExplorationSystem;
            bool canBoard = exploration != null && exploration.CanBoardNow &&
                Services.Director != null && !Services.Director.IsTransitioning;
            boardingButton.Interactable = canBoard;
            boardingButton.Hint = canBoard ? "登车 · 返回沙盘" : exploration != null ? exploration.BoardingBlockReason : "等待探险准备完成";
        }

        void FrameDestination(string from, string to)
        {
            if (!frameSelectedDestination || mapCamera == null ||
                !explorationSystem.TryGetNodePosition(to, out var position)) return;
            var bounds = new Bounds(position + Vector3.up * .3f, new Vector3(1.4f, .8f, 1.4f));
            var label = transform.Find("[PCG Generated]/NodeMarkers/PoiLabel_" + to);
            if (label != null)
                foreach (var renderer in label.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
            mapCamera.BringIntoView(bounds);
        }

        // Frame only the start and its initially known neighbours, never the whole station.
        public bool FrameOpening(ExpeditionMapCameraRig cameraRig)
        {
            var station = ExpeditionContextSlot.Station;
            var graph = GetComponent<ExplorationGraph>();
            if (!frameSelectedDestination || station == null || cameraRig == null || graph == null ||
                !graph.TryGetNode(graph.StartNodeId, out var start)) return false;
            var bounds = new Bounds(start.Position + Vector3.up * .5f, new Vector3(1.4f, 1.4f, 1.4f));
            var generated = transform.Find("[PCG Generated]");
            foreach (var node in graph.Nodes)
            {
                if (node.Id != start.Id && !start.Neighbours.Contains(node.Id)) continue;
                bounds.Encapsulate(new Bounds(node.Position + Vector3.up * .3f, new Vector3(1.4f, .8f, 1.4f)));
                if (generated == null) continue;
                var profile = station.Profile.nodes.FirstOrDefault(n => n.id == node.Id);
                foreach (var child in new[] { generated.Find("NodeMarkers/PoiLabel_" + node.Id),
                    profile == null ? null : generated.Find(profile.anchorId + " · 同源展开") })
                {
                    if (child == null) continue;
                    foreach (var renderer in child.GetComponentsInChildren<Renderer>())
                        if (renderer.enabled && !renderer.forceRenderingOff) bounds.Encapsulate(renderer.bounds);
                }
            }
            cameraRig.FrameOpening(bounds);
            return true;
        }

        public void Board()
        {
            var director = Services.Director;
            var exploration = Services.Exploration as ExplorationSystem;
            if (director == null || director.IsTransitioning || exploration == null || !exploration.CanBoardNow) return;
            if (ExpeditionContextSlot.ActiveProfile?.unloadPortableCargoOnBoarding == true &&
                !ExpeditionCargoTransfer.TryUnload(out string reason))
            { ExpeditionDialogue.Current?.Replace(reason,null,6); return; }
            if (exploration.TryExitExpedition())
            {
                taskService?.CompleteByKey("board");
                SandboxSceneEntry.RequestCabinOnNextSandbox();
                director.RequestSwitch(GameSceneId.MainMap, Color.black);
            }
        }

        void OnGUI()
        {
            if (!string.IsNullOrEmpty(ExpeditionContextSlot.ActiveProfile?.boardingActionCardId)) return;
            if (!showBoardingPreview || boardingButton != null || FindObjectOfType<Snowrail.UI.ExpeditionBoardButtonView>(true) != null) return;
            var exploration = Services.Exploration as ExplorationSystem;
            if (exploration == null || !exploration.CanBoardNow) return;
            if (GUI.Button(new Rect(Screen.width - 180, 18, 160, 36), "登车 · 返回沙盘")) Board();
        }

        void Awake()
        {
            if (RepairOpeningSession.Pending)
            {
                Prepare(false);
                ExpeditionContextSlot.Station.UseOpeningSpawn();
                RepairOpeningSession.Begin();
                return;
            }
            if (ExpeditionContextSlot.HasContext) return;
            Prepare(previewLakeside);
        }

        public static void Prepare(bool lakeside)
        {
            var prefab = SandboxDefaultContent.Load();
            if (!prefab) throw new InvalidOperationException("请先准备工业区沙盘内容，再打开两站探险。");
            var source = prefab.GetComponentInChildren<RegionAtlasWorld>(true);
            // Read facts without instantiating the sandbox visuals or initializing a prefab asset.
            var holder = new GameObject("开局地区数据读取");
            holder.SetActive(false);
            try
            {
                var reader = holder.AddComponent<RegionAtlasWorld>();
                reader.profile = source.profile;
                reader.document = source.document;
                reader.initialRegions = source.initialRegions;
                reader.persist = false;
                reader.useLocalVisibility = true;
                reader.Initialize();
                var opening = reader.Plan.opening;
                string siteId = lakeside ? opening.residentialSiteId : opening.industrialSiteId;
                var landing = reader.Plan.sites.Single(s => s.id == siteId).railPosition;
                if (!ExpeditionStationMap.TryCapture(reader, landing, 0, out var station))
                    throw new InvalidOperationException("保存世界没有对应的开局地区。");
                ExpeditionContextSlot.SetStation(station, landing);
            }
            finally
            {
                if (Application.isPlaying) Destroy(holder);
                else DestroyImmediate(holder);
            }
        }
    }
}
