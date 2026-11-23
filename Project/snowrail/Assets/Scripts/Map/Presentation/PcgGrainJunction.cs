using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train.Runtime;

namespace Snowrail.Map.Presentation
{
    // Read-only local geography for profession, trade or exploration information consumers.
    // This marker grants no knowledge to the player; consumers decide what they disclose.
    public sealed class PcgGrainJunction : MonoBehaviour
    {
        [Serializable] sealed class Graph { public string schemaVersion; public Edge[] edges; public Turnout[] turnouts; public Node[] nodes; }
        [Serializable] sealed class Edge { public string id,curveSha256,from,to; public float lengthM; }
        [Serializable] sealed class Node { public string id;public float[] world; }
        [Serializable] sealed class Turnout { public string id,node,allowedDirection,entryFromPort,exitToPort;public float commitLeadM,lockHalfM; }
        public TextAsset graph;
        public string expectedGraphHash;
        public string destinationPlaceId;
        public PcgBranchExteriorLayer exterior;
        public GrainBranchTrainDriver train;
        [Tooltip("独立粮运场景：1 保持干线，2 选择粮运支线。其他交互可调用 TrySelect。")]
        public bool enableNumberKeys=true;
        [Tooltip("基础沙盘选路提示；正式界面接入后可关闭，不透露目的地信息。")]
        public bool showRouteControls=true;
        string selectionFeedback;
        float feedbackUntil;
        public string TurnoutId {get;private set;}
        public Vector3 JunctionWorld {get;private set;}
        public float BranchMetres {get;private set;}
        public float CommitLeadMetres {get;private set;}
        public bool Ready {get;private set;}
        public void Verify()
        {
            Ready=false;
            if(!graph||PcgPlaceSource.Hash(graph.bytes)!=expectedGraphHash||!train||!train.Route||!exterior||string.IsNullOrWhiteSpace(destinationPlaceId))
                throw new InvalidOperationException("粮运岔口缺少已签名的路网、列车、外观或目的地。");
            var g=JsonUtility.FromJson<Graph>(graph.text);
            if(g.schemaVersion!="grain-branch-graph-v2.1")throw new InvalidOperationException("未识别的粮运路网格式。");
            var t=g.turnouts.Single();var e=g.edges.Single(x=>x.id=="grain-branch");var n=g.nodes.Single(x=>x.id==t.node);
            var branch=JsonUtility.FromJson<PcgBranchDocument>(exterior.configuration.curveDocument.text);
            if(e.curveSha256!=train.Route.branchSha256||e.curveSha256!=exterior.curveSha256||e.to!=n.id||e.from!="basin-terminal"||
                t.allowedDirection!=branch.allowedEntry||t.entryFromPort!="trunk-east"||t.exitToPort!="branch"||Mathf.Abs(e.lengthM-branch.lengthM)>.1f||
                n.world==null||n.world.Length!=3||t.commitLeadM<=0||t.lockHalfM<=0)throw new InvalidOperationException("岔口方向、路长或线路与实际沙盘不符。");
            JunctionWorld=new Vector3(n.world[0],n.world[1],n.world[2]);var xyz=branch.junction.world;
            if(Vector3.Distance(JunctionWorld,new Vector3(xyz[0],xyz[1],xyz[2]))>.1f)throw new InvalidOperationException("岔口地图坐标与轨道不同。");
            TurnoutId=t.id;CommitLeadMetres=t.commitLeadM;BranchMetres=e.lengthM;Ready=true;
        }
        void Awake(){Verify();}
        public bool TrySelect(bool takeBranch){
            bool accepted=Ready&&train&&train.Ready&&!train.Arrived&&train.RequestRoute(takeBranch);
            selectionFeedback=accepted?(takeBranch?"已选支线":"已选继续干线"):
                !Ready||!train||!train.Ready?"线路尚未准备好":train.Arrived?"已到达本段终点":"已过改选点，本趟线路已锁定";
            feedbackUntil=Time.unscaledTime+4;
            return accepted;
        }
        void OnGUI(){
            if(!showRouteControls||!Ready||!train||!train.Ready)return;
            bool canSelect=!train.Arrived&&!train.Locked&&train.HeadS>train.LastSwitchHeadS;
            var old=GUI.enabled;
            GUILayout.BeginArea(new Rect(12,12,240,152),GUI.skin.box);
            GUILayout.Label(train.Arrived?"已到达本段终点":train.RouteToBranch?"当前选择：支线":"当前选择：干线");
            if(Time.unscaledTime<feedbackUntil)GUILayout.Label(selectionFeedback);
            else GUILayout.Label(canSelect?"前方岔口：现在可以改选":"本趟线路已锁定");
            GUI.enabled=old&&canSelect;
            if(GUILayout.Button(enableNumberKeys?"1 · 继续干线":"继续干线"))TrySelect(false);
            if(GUILayout.Button(enableNumberKeys?"2 · 选择支线":"选择支线"))TrySelect(true);
            GUI.enabled=old;
            GUILayout.EndArea();
        }
        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(!enableNumberKeys||keyboard==null)return;
            if(keyboard.digit1Key.wasPressedThisFrame)TrySelect(false);
            else if(keyboard.digit2Key.wasPressedThisFrame)TrySelect(true);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if(!enableNumberKeys)return;
            if(Input.GetKeyDown(KeyCode.Alpha1))TrySelect(false);
            else if(Input.GetKeyDown(KeyCode.Alpha2))TrySelect(true);
#endif
        }
    }
}
