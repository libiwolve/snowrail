using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExpeditionBoardWalk : MonoBehaviour
    {
        public ExpeditionWalkGrid Grid { get; private set; }
        public ExpeditionWalkSurface Surface => surface;
        public Vector2Int CurrentCell { get; private set; }
        public IReadOnlyCollection<Vector2Int> KnownCells => known;
        public event Action<Vector2Int> CellSettled;
        readonly HashSet<Vector2Int> known = new HashSet<Vector2Int>();
        readonly HashSet<string> seenNodes = new HashSet<string>();
        ExpeditionAreaProfile profile;
        bool roadside;
        Transform scenery;
        ExplorationSystem system;
        ExplorationPawnView pawn;
        ExpeditionWalkSurface surface;
        Snowrail.UI.EventTableWindowView eventTable;
        ExpeditionRewardFeedback rewardFeedback;
        ExpeditionGuidance guidance;
        Coroutine routine;
        bool stop, pressed;
        Vector3 pressPosition;
        Vector2Int hover;
        bool hasHover;
        List<Vector2Int> activePath;
        Vector2Int stepTarget;
        Vector2Int? nextDestination;
        int completedSteps;
        public event Action<int> RouteChanged;
        public event Action<IReadOnlyList<string>> LandmarksRevealed;
        public int RemainingSteps { get; private set; }
        public int PreviewSteps { get; private set; }
        public string RouteDestination => activePath!=null && activePath.Count>0
            ? DescribeDestination(activePath[activePath.Count-1])
            : hasHover ? DescribeDestination(hover) : "";
        public int MinutesPerCell => profile != null ? profile.minutesPerCell : 0;
        public string DescribeDestination(Vector2Int cell)
        {
            if(Grid==null || !known.Contains(cell))return "";
            if(!Grid.Nodes.TryGetValue(cell,out var id))return Grid.Streets.Contains(cell)?"铺装路":"沿途探索";
            if(roadside && !seenNodes.Contains(id))return "沿途探索";
            var graph=GetComponent<ExplorationGraph>();
            graph.TryGetNode(id,out var node);
            var cue=profile.contextCards ? profile.contextCards.places.FirstOrDefault(p=>p.nodeId==id) : null;
            if(!guidance)guidance=GetComponent<ExpeditionGuidance>();
            var finished=guidance ? guidance.CompletedVisitHint(id) : "";
            // A station platform must continue to advertise the way back to the train.
            if(id!=graph.BoardingNodeId && !string.IsNullOrEmpty(finished))
                return (node!=null?node.DisplayName:id)+" · "+finished;
            return (node!=null?node.DisplayName:id)+(cue!=null && !string.IsNullOrEmpty(cue.routeHint)?" · "+cue.routeHint:"");
        }
        public bool InputBlocked
        {
            get
            {
                if (Snowrail.UI.CardReadingWindow.IsOpen || Snowrail.UI.InteractWindowHost.IsOpen ||
                    Snowrail.UI.CardContainerWindow.IsOpen) return true;
                if (RepairOpeningSession.Active) return true;
                if (Services.Events!=null && Services.Events.InChain) return true;
                if (!rewardFeedback) rewardFeedback=GetComponent<ExpeditionRewardFeedback>();
                if (rewardFeedback && rewardFeedback.IsPresenting) return true;
                if (!eventTable) eventTable=FindObjectOfType<Snowrail.UI.EventTableWindowView>(true);
                return eventTable && eventTable.isActiveAndEnabled;
            }
        }

        public void Build(ExpeditionStationMap station, ExpeditionMapPlan plan,
            Func<float,float,float> ground, float centreZ, Transform root)
        {
            roadside=false; profile=station.Profile;
            Grid=new ExpeditionWalkGrid(station,plan,ground,centreZ);
            Grid.ExcludeScenery(root);
            FinishBuild(station.Profile.nodes.Single(n=>n.id==station.Profile.spawnNodeId).streetCell, ground, centreZ, root);
        }
        public void BuildRoadside(ExpeditionRoadsideProfile config, ExpeditionWalkGrid grid,
            Func<float,float,float> ground, float centreZ, Transform root)
        {
            roadside=true; profile=config; Grid=grid;
            ExpeditionRoadsideLayout.PrepareWalking(grid,ground,centreZ,root);
            FinishBuild(Vector2Int.zero,ground,centreZ,root);
        }
        void FinishBuild(Vector2Int start,Func<float,float,float> ground,float centreZ,Transform root)
        {
            scenery=root; system=GetComponent<ExplorationSystem>();
            system.BindBoardWalk(this);
            system.ExpeditionEntered-=Enter; system.ExpeditionEntered+=Enter;
            system.ExpeditionExited-=Exit; system.ExpeditionExited+=Exit;
            CurrentCell=start;
            known.Clear(); seenNodes.Clear(); Reveal();
            var go=new GameObject("Walkable hexes"); go.transform.SetParent(root,false);
            surface=go.AddComponent<ExpeditionWalkSurface>();
            surface.Build(Grid,profile.streetRadius,ground,centreZ); surface.ShowKnown(known);
            if (!GetComponent<ExpeditionStepFeedback>()) gameObject.AddComponent<ExpeditionStepFeedback>();
            if (profile.footsteps != null)
            {
                var audio = new GameObject("棋子落脚声音");
                audio.transform.SetParent(root, false);
                audio.AddComponent<ExpeditionFootsteps>().Bind(this, system, profile.footsteps);
            }
            var stationProfile=profile as ExpeditionStationProfile;
            if (stationProfile && stationProfile.wayside != null)
            {
                var wayside = new GameObject("Wayside interactions");
                wayside.transform.SetParent(root, false);
                wayside.AddComponent<ExpeditionWayside>().Build(this, system, stationProfile, ground, centreZ);
            }
        }
        void Enter(string id)
        {
            if (routine!=null) StopCoroutine(routine); routine=null;
            ClearRoute();
            CurrentCell=Grid.Nodes.Single(n=>n.Value==id).Key;
            known.Clear(); seenNodes.Clear(); Reveal(); surface.ShowKnown(known);
            AttachCamera();
        }
        public void AttachCamera()
        {
            pawn=FindObjectOfType<ExplorationPawnView>();
            var rig=FindObjectOfType<ExpeditionMapCameraRig>();
            if (pawn && rig) rig.FollowPawn(pawn.transform,profile.followViewHalfHeight);
        }
        public bool HasSeenNode(string id) => seenNodes.Contains(id);
        bool Reveal(bool announce=false)
        {
            int before=seenNodes.Count;
            foreach (var c in Grid.Cells.Keys)
                if (roadside || ExpeditionWalkGrid.Distance(c,CurrentCell)<=profile.sightCells) known.Add(c);
            List<string> discovered=null;
            foreach (var n in Grid.Nodes)
                if ((!roadside ? known.Contains(n.Key) : ExpeditionWalkGrid.Distance(n.Key,CurrentCell)<=profile.sightCells) && seenNodes.Add(n.Value) && announce)
                {
                    if(discovered==null)discovered=new List<string>();
                    discovered.Add(n.Value);
                }
            if(roadside && scenery)
                foreach(var node in Grid.Nodes)
                {
                    bool visible=node.Key==Vector2Int.zero || seenNodes.Contains(node.Value);
                    var anchor=scenery.Find("Nodes/BP_N_"+node.Value+"_Top");
                    if(anchor)anchor.gameObject.SetActive(visible);
                    var markers=scenery.Find("NodeMarkers");
                    if(markers)foreach(Transform marker in markers)
                        if((marker.name.StartsWith("Marker_") || marker.name.StartsWith("PoiLabel_")) &&
                            marker.name.EndsWith("_"+node.Value,StringComparison.Ordinal)) marker.gameObject.SetActive(visible);
                }
            if(discovered!=null)LandmarksRevealed?.Invoke(discovered);
            return seenNodes.Count>before;
        }
        public bool RequestNode(string id)
        {
            foreach(var node in Grid.Nodes)
                if(node.Value==id)return RequestCell(node.Key);
            return false;
        }

        public bool TryGetNodeCell(string id, out Vector2Int cell)
        {
            cell = default;
            if (string.IsNullOrEmpty(id) || Grid == null) return false;
            foreach (var node in Grid.Nodes)
            {
                if (node.Value != id) continue;
                cell = node.Key;
                return true;
            }
            return false;
        }
        public bool RequestCell(Vector2Int cell)
        {
            if (!isActiveAndEnabled || !system.IsExploring || InputBlocked) return false;
            var path=Grid.Path(routine!=null ? stepTarget : CurrentCell,cell,known.Contains);
            if (path==null) return false;
            if (routine!=null)
            {
                // The current crossing is committed. Only replace what follows its landing.
                nextDestination=cell; stop=false;
                path.Insert(0,stepTarget); SetRoute(path);
                return true;
            }
            if (system.IsMoving || path.Count==0) return false;
            if (!pawn) AttachCamera();
            if (!pawn) return false;
            stop=false; routine=StartCoroutine(Walk(path)); return true;
        }
        public void StopAfterStep()
        {
            stop=true; nextDestination=null;
            if (routine!=null) SetRoute(new List<Vector2Int> {stepTarget});
        }
        void SetRoute(List<Vector2Int> path)
        {
            activePath=path; completedSteps=0; PreviewSteps=0;
            RemainingSteps=path.Count; RouteChanged?.Invoke(RemainingSteps);
        }
        IEnumerator Walk(List<Vector2Int> path)
        {
            SetRoute(path);
            while (completedSteps<activePath.Count)
            {
                if (stop || InputBlocked || !system.BeginCellStep()) break;
                var cell=activePath[completedSteps]; stepTarget=cell;
                var start=pawn.transform.position; var end=Grid.Cells[cell]+pawn.GroundOffset;
                const float duration=.32f; float elapsed=0;
                while (elapsed<duration)
                {
                    elapsed+=Time.deltaTime; float t=Mathf.Clamp01(elapsed/duration);
                    pawn.transform.position=Vector3.Lerp(start,end,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.16f);
                    yield return null;
                }
                pawn.transform.position=end; CurrentCell=cell;
                CellSettled?.Invoke(cell);
                bool discovery=Reveal(true); surface.ShowKnown(known);
                Grid.Nodes.TryGetValue(cell,out var node);
                system.SettleCellStep(node,Grid.Cells[cell],profile.minutesPerCell);
                completedSteps++;
                RemainingSteps--; RouteChanged?.Invoke(RemainingSteps);
                // New landmarks deserve a decision; an active story always owns input.
                if (stop || discovery || InputBlocked || !system.IsExploring) break;
                if (nextDestination.HasValue)
                {
                    var redirected=Grid.Path(CurrentCell,nextDestination.Value,known.Contains);
                    nextDestination=null;
                    if (redirected==null || redirected.Count==0) break;
                    SetRoute(redirected);
                }
            }
            ClearRoute(); routine=null;
        }
        void ClearRoute()
        {
            activePath=null; nextDestination=null; completedSteps=0; RemainingSteps=0; PreviewSteps=0;
            if (surface) surface.Preview(null,CurrentCell);
            RouteChanged?.Invoke(0);
        }
        static bool OverUI() => UnityEngine.EventSystems.EventSystem.current!=null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        void Update()
        {
            if (Grid==null || !system.IsExploring) return;
            if (InputBlocked)
            {
                pressed=false; hasHover=false; PreviewSteps=0;
                if (routine!=null && !stop) StopAfterStep();
                surface.Preview(null,CurrentCell);
                return;
            }
            if ((Input.GetMouseButtonDown(1) && !OverUI()) || Input.GetKeyDown(KeyCode.Escape)) StopAfterStep();
            var camera=Camera.main;
            hasHover=camera && !OverUI() && surface.TryHit(camera.ScreenPointToRay(Input.mousePosition),out hover);
            if (hasHover && !known.Contains(hover)) hasHover=false;
            var path=hasHover && routine==null ? Grid.Path(CurrentCell,hover,known.Contains) : null;
            PreviewSteps=path != null ? path.Count : 0;
            if (activePath!=null) surface.Preview(activePath,CurrentCell,completedSteps);
            else surface.Preview(path,CurrentCell);
            if (Input.GetMouseButtonDown(0)) { pressed=!OverUI(); pressPosition=Input.mousePosition; }
            if (pressed && (Input.mousePosition-pressPosition).sqrMagnitude>=36) pressed=false;
            if (Input.GetMouseButtonUp(0)) { if (pressed && hasHover) RequestCell(hover); pressed=false; }
        }
        void OnApplicationFocus(bool focus) { if (!focus) pressed=false; }
        void Exit()
        {
            if (routine!=null) StopCoroutine(routine); routine=null; pressed=false;
            ClearRoute();
        }
        void OnDisable()
        {
            if (routine!=null) StopCoroutine(routine);
            routine=null; pressed=false; ClearRoute();
            if (pawn && Grid!=null) pawn.transform.position=Grid.Cells[CurrentCell]+pawn.GroundOffset;
            if (system) system.CancelCellStep();
        }
        void OnDestroy()
        {
            if (system) { system.ExpeditionEntered-=Enter; system.ExpeditionExited-=Exit; system.BindBoardWalk(null); }
        }
    }
}
