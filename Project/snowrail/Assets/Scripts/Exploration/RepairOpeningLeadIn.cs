using UnityEngine;

namespace Snowrail.Exploration
{
    // A short sound bridge across the existing scene transition; no second scene director.
    public sealed class RepairOpeningLeadIn : MonoBehaviour
    {
        static RepairOpeningLeadIn current;
        float remaining=30;
        AudioSource sound;
        public static void Begin()
        {
            Stop();
            var settings=Resources.Load<RepairOpeningSettings>("Expedition/RepairOpening");
            if(!settings)return;
            if(Snowrail.Core.Services.Director is Snowrail.Core.SceneFlowManager flow)
                flow.SetLoadingBackground(settings.loadingBackground,settings.loadingReadingSeconds,
                    settings.loadingComic,settings.loadingPanelInterval,
                    settings.loadingComicCaptions,settings.loadingComicRevealSeconds);
            foreach(var beat in settings.beats)if(beat.voice)beat.voice.LoadAudioData();
            if(!settings.repairLeadSound)return;
            var go=new GameObject("开场 · 修理声过渡");DontDestroyOnLoad(go);
            current=go.AddComponent<RepairOpeningLeadIn>();
            var sound=current.sound=go.AddComponent<AudioSource>();sound.playOnAwake=false;sound.spatialBlend=0;
            sound.clip=settings.repairLeadSound;sound.volume=settings.repairLeadVolume;
            sound.loop=true;sound.Play();
        }
        public static void Stop(){if(current){Destroy(current.gameObject);current=null;}}
        void Update(){
            remaining-=Time.unscaledDeltaTime;
            if(remaining<=0||(!RepairOpeningSession.Pending&&!RepairOpeningSession.Active))Stop();
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
