using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Optional controls for this review scene, not the game's cabin or map UI.</summary>
    public sealed class JourneyReviewControls : MonoBehaviour
    {
        public JourneyArtPreview preview;
        public bool visible = true;

        void OnGUI()
        {
            if (!preview) return;
            if (!visible)
            {
                if (GUI.Button(new Rect(12,12,110,32),"显示预览操作")) visible=true;
                return;
            }
            float width=Mathf.Min(560,Screen.width-24);
            GUILayout.BeginArea(new Rect(12,12,width,158),GUI.skin.box);
            GUILayout.Label("雪原远行 · 美术样段");
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(preview.paused?"继续":"暂停",GUILayout.Height(28)))preview.paused=!preview.paused;
            if(GUILayout.Button("地面",GUILayout.Height(28)))SetView(JourneyArtView.Ground);
            if(GUILayout.Button("沙盘",GUILayout.Height(28)))SetView(JourneyArtView.Map);
            if(GUILayout.Button("总览",GUILayout.Height(28)))SetView(JourneyArtView.Overview);
            if(GUILayout.Button("重看",GUILayout.Height(28))){preview.Seek(0);preview.paused=false;}
            if(GUILayout.Button("隐藏",GUILayout.Height(28)))visible=false;
            GUILayout.EndHorizontal();
            float progress=preview.Length>0?preview.Distance/preview.Length:0;
            float next=GUILayout.HorizontalSlider(progress,0,1);
            if(Mathf.Abs(next-progress)>.0001f)preview.Seek(next);
            GUILayout.BeginHorizontal();
            GUILayout.Label("原速约 "+System.TimeSpan.FromSeconds(preview.NominalSeconds).ToString(@"m\:ss")+"  ·  "+Mathf.RoundToInt(progress*100)+"%");
            if(GUILayout.Button("1倍"))preview.previewMultiplier=1;
            if(GUILayout.Button("4倍"))preview.previewMultiplier=4;
            GUILayout.EndHorizontal();
            if(preview.view==JourneyArtView.Map)
            {
                GUILayout.BeginHorizontal();GUILayout.Label("远近",GUILayout.Width(36));
                preview.mapZoom=GUILayout.HorizontalSlider(preview.mapZoom,12,200);GUILayout.EndHorizontal();
            }
            else GUILayout.Label("巡视路径用于观看环境；正式铁路与行车尚未接入。");
            GUILayout.EndArea();
        }

        void SetView(JourneyArtView view){preview.view=view;preview.ApplyView();}
    }
}
