using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Exploration
{
    // Read-only map feedback, not a second reward or survival settlement system.
    public sealed class ExpeditionStepFeedback : MonoBehaviour
    {
        [Header("反馈色：损失冷色，恢复暖色，时间中性")]
        public Color lossColor = new Color(.50f,.72f,.95f);
        public Color gainColor = new Color(1f,.78f,.40f);
        public Color timeColor = new Color(.82f,.84f,.85f);
        struct Notice { public string text; public float born; public Color color; public int walkingMinutes; }
        readonly List<Notice> notices=new List<Notice>();
        ExplorationSystem system;
        ExplorationPawnView pawn;
        CharacterState character;
        readonly float[] previous=new float[4];
        readonly float[] pending=new float[4];
        readonly float[] values=new float[4];
        static readonly string[] Names={"生命","饱食","水分","体温"};
        float nextReport;
        float visibleTime;
        GUIStyle textStyle;
        GUIStyle routeStyle;
        void Start()
        {
            system=GetComponent<ExplorationSystem>(); system.CellStepSettled+=Step;
            pawn=FindObjectOfType<ExplorationPawnView>();
        }
        void Step(Vector3 position,int minutes)
        {
            if (minutes<=0) return;
            float now=visibleTime;
            // One time notice for consecutive steps; state changes keep their own rows.
            for (int i=notices.Count-1;i>=0;i--)
            {
                if (notices[i].walkingMinutes<=0) continue;
                if (now-notices[i].born<=.8f) minutes+=notices[i].walkingMinutes;
                notices.RemoveAt(i);
            }
            notices.Add(new Notice {text="行走时间 +"+minutes+" 分钟",born=now,
                color=timeColor,walkingMinutes=minutes});
            if (notices.Count>4) notices.RemoveAt(0);
        }
        void Add(string text,Color color)
        {
            notices.Add(new Notice {text=text,color=color,born=visibleTime});
            if (notices.Count>4) notices.RemoveAt(0);
        }
        void Update()
        {
            // Preserve already-created notices through the table and reward presentation.
            // Time spent reading cards must not consume their map display lifetime.
            if(system && system.IsExploring &&
                (system.BoardWalk==null || !system.BoardWalk.InputBlocked))
                visibleTime+=Time.unscaledDeltaTime;
            var current=GameManager.Instance!=null ? GameManager.Instance.State.ControlledCharacter : null;
            if (current==null) return;
            values[0]=current.Health; values[1]=current.Satiety;
            values[2]=current.Hydration; values[3]=current.BodyTemperature;
            if (!ReferenceEquals(character,current))
            { character=current; for(int i=0;i<4;i++) { previous[i]=values[i]; pending[i]=0; } return; }
            for(int i=0;i<4;i++) { pending[i]+=values[i]-previous[i]; previous[i]=values[i]; }
            // A card choice can change stats while the player is still reading the table.
            // Keep the actual net changes until the map can show them, instead of expiring unseen.
            if(system && !system.IsExploring)
            { System.Array.Clear(pending,0,pending.Length);notices.Clear();return; }
            if(system && system.BoardWalk!=null && system.BoardWalk.InputBlocked)return;
            if (Time.unscaledTime<nextReport) return;
            for(int i=0;i<4;i++) if (Mathf.Abs(pending[i])>=.005f)
            {
                Add(Names[i]+" "+pending[i].ToString("+0.##;-0.##")+(i==3?"℃":""),pending[i]>0 ? gainColor : lossColor);
                pending[i]=0;
            }
            nextReport=Time.unscaledTime+.65f;
        }
        void OnGUI()
        {
            if (!pawn || !Camera.main) return;
            if (textStyle==null) textStyle=new GUIStyle(GUI.skin.label) {fontSize=18,fontStyle=FontStyle.Bold};
            if (routeStyle==null)
            {
                routeStyle=new GUIStyle(GUI.skin.label) {fontSize=17,alignment=TextAnchor.MiddleCenter};
                routeStyle.normal.textColor=new Color(.94f,.94f,.88f);
            }
            var walk=system.BoardWalk;
            if (system.IsExploring && walk!=null && !walk.InputBlocked &&
                (walk.PreviewSteps>0 || walk.RemainingSteps>0))
            {
                string hint=walk.RouteDestination+"\n"+(walk.RemainingSteps>0 ? "剩余 "+walk.RemainingSteps+" 格 · "+
                    (walk.RemainingSteps*walk.MinutesPerCell)+" 分钟\n左键改道 · 右键停在下一格" :
                    walk.PreviewSteps+" 格 · "+(walk.PreviewSteps*walk.MinutesPerCell)+" 分钟");
                var at=walk.RemainingSteps>0 ? Camera.main.WorldToScreenPoint(pawn.FeedbackAnchorWorldPosition) : Input.mousePosition;
                float height=walk.RemainingSteps>0 ? 76 : 56;
                float offsetY=walk.RemainingSteps>0 ? -118 : 20;
                var rect=new Rect(Mathf.Clamp(at.x+18,12,Mathf.Max(12,Screen.width-312)),Mathf.Clamp(Screen.height-at.y+offsetY,12,Mathf.Max(12,Screen.height-height-12)),300,height);
                var oldColor=GUI.color;GUI.color=new Color(.08f,.12f,.15f,.94f);
                GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=oldColor;
                GUI.Label(rect,hint,routeStyle);
            }
            var point=Camera.main.WorldToScreenPoint(pawn.FeedbackAnchorWorldPosition);
            if(!system.IsExploring || (walk!=null && walk.InputBlocked))return;
            if(point.z<=0) return;
            for(int i=notices.Count-1;i>=0;i--)
            {
                float age=visibleTime-notices[i].born;
                if(age>2.2f) { notices.RemoveAt(i); continue; }
                var color=notices[i].color; color.a=Mathf.Clamp01((2.2f-age)/.5f);
                var rect=new Rect(point.x+24,Screen.height-point.y-20-(notices.Count-1-i)*24-age*10,240,28);
                textStyle.normal.textColor=new Color(.06f,.10f,.13f,color.a); GUI.Label(new Rect(rect.x+1,rect.y+1,rect.width,rect.height),notices[i].text,textStyle);
                textStyle.normal.textColor=color; GUI.Label(rect,notices[i].text,textStyle);
            }
        }
        void OnDestroy() { if(system) system.CellStepSettled-=Step; }
    }
}
