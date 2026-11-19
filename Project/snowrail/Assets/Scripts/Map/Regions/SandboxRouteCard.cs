using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Temporary route presentation only. No StoryLibrary, RollEvent, rewards or event runtime.
    // Replace this presenter with the team's card UI; retain Journey.Choose as the navigation command.
    public sealed class SandboxRouteCard
    {
        int decision=-1;
        string key,answeredKey;
        bool requested;
        float slide;
        Vector2 scroll;
        public bool Visible=>slide>.001f;
        public void Open(){requested=true;answeredKey=null;}
        public void Tick(RegionAtlasJourney journey,float noticeSeconds)
        {
            int next=journey.FindDecision(out float left);
            string nextKey=next<0?null:journey.NetworkMode?
                next+":"+journey.NetworkRoute.decisions[next].nodeId+":"+journey.NetworkRoute.decisions[next].incomingEdgeId:next.ToString();
            if(key!=nextKey){key=nextKey;requested=false;answeredKey=null;scroll=Vector2.zero;}
            decision=next;
            bool near=next>=0&&(journey.Convoy.Stopped||noticeSeconds>0&&left<=Mathf.Max(journey.Convoy.CurrentSpeed,journey.NormalSpeed)*noticeSeconds);
            bool show=next>=0&&(requested||near&&answeredKey!=key);
            slide=Mathf.MoveTowards(slide,show?1:0,Time.unscaledDeltaTime*3.5f);
        }
        Rect Bounds(){float w=Mathf.Min(450,Screen.width-24),h=Mathf.Min(340,Screen.height-200);return new Rect((Screen.width-w)*.5f,Mathf.Lerp(-h-8,16,Mathf.SmoothStep(0,1,slide)),w,h);}
        public bool Contains(Vector2 screenPoint)=>Visible&&Bounds().Contains(new Vector2(screenPoint.x,Screen.height-screenPoint.y));
        public void Draw(RegionAtlasJourney journey,GUIStyle panel,GUIStyle label,GUIStyle button,GUIStyle small)
        {
            if(!Visible||decision<0)return;
            GUILayout.BeginArea(Bounds(),panel);
            GUILayout.Label("前方岔路",label);
            journey.FindDecision(out float remaining);
            GUILayout.Label("行驶中可更改去向；错过选择窗口就沿当前道岔方向继续。",small);
            GUILayout.Label("距锁定约 "+Mathf.Max(0,remaining).ToString("0")+" m",small);
            scroll=GUILayout.BeginScrollView(scroll);
            for(int i=0;i<journey.ChoiceCount(decision);i++){
                string text=(journey.ChoiceSelected(decision,i)?"当前方向 · ":"")+journey.ChoiceName(decision,i)+"\n"+journey.ChoiceStatus(decision,i);
                if(GUILayout.Button(text,button,GUILayout.MinHeight(58))&&journey.Choose(decision,i)){
                    answeredKey=key;requested=false;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.Label("选路卡 · 占位",small);
            GUILayout.EndArea();
        }
    }
}
