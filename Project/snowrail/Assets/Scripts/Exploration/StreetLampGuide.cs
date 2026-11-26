using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;
namespace Snowrail.Exploration
{
    public sealed class StreetLampGuide : MonoBehaviour
    {
        sealed class Lamp { public StreetLampGuideSettings.Entry config; public StationLamp marker; }
        readonly List<Lamp> lamps=new List<Lamp>();
        StreetLampGuideSettings settings; ExplorationSystem exploration;
        string next; float nextAt, bindDeadline; bool built, reported;
        const string Prefix="industrial.lamp.";
        List<string> Marks=>GameManager.Instance?.State?.Progress?.StoryMilestones;
        public bool IsLit(string id)=>Marks?.Contains(Prefix+id)==true;
        public bool IsVisited(string id)=>Marks?.Contains(Prefix+id+".visited")==true;
        void Start()
        {
            settings=ExpeditionContextSlot.Station?.Profile.lampGuide;
            exploration=GetComponent<ExplorationSystem>();
            bindDeadline=Time.unscaledTime+30;
            if(settings && exploration)exploration.NodeArrived+=Arrived;
        }
        void Update()
        {
            if(!settings || !exploration || exploration.Graph==null)return;
            if(!built)
            {
                foreach(var rule in settings.Lamps)if(!exploration.TryGetNodePosition(rule.LocationId,out _))return;
                if(!BindExisting())
                {
                    if(!reported && Time.unscaledTime>bindDeadline)
                    { Debug.LogError("地点路灯未绑定：请检查站点 props 的 lampLocationId 与路灯模型。不会额外生成路灯。",this);reported=true; }
                    return;
                }
                built=true;
                if(RepairOpeningSession.Active || !exploration.BoardingVisitsComplete) LightUp("A2");
                // Complete a pending A2 cue on return, but do not light A3 merely because it is the spawn.
                if(IsVisited("A2")&&!IsLit("A1")){next="A1";nextAt=Time.unscaledTime+settings.NextDelay;}
            }
            if(next!=null && Time.unscaledTime>=nextAt){LightUp(next);next=null;}
            foreach(var lamp in lamps)
            {
                if (!lamp.marker) { built=false; return; }
                lamp.marker.Lit=IsLit(lamp.config.LocationId);
                lamp.marker.OptionalUnvisited=lamp.config.Optional&&!IsVisited(lamp.config.LocationId);
            }
        }
        bool BindExisting()
        {
            var existing=GetComponentsInChildren<StationLamp>(true);
            lamps.Clear();
            foreach(var rule in settings.Lamps)
            {
                StationLamp found=null;
                foreach(var marker in existing)
                    if(marker.LocationId==rule.LocationId)
                    {
                        if(found) { Debug.LogError("同一地点绑定了多盏引导路灯："+rule.LocationId,this);return false; }
                        found=marker;
                    }
                if(!found || !found.GetComponentInChildren<Light>(true))return false;
                lamps.Add(new Lamp{config=rule,marker=found});
            }
            foreach(var lamp in lamps)lamp.marker.Guide=settings;
            return true;
        }
        void Arrived(string from,string id)=>NotifyVisited(id);
        public void NotifyVisited(string id)
        {
            if(!settings || string.IsNullOrEmpty(id)||Marks==null)return;
            foreach(var rule in settings.Lamps)if(rule.LocationId==id)
            {
                bool first=!IsVisited(id);if(first)Marks.Add(Prefix+id+".visited");LightUp(id);
                if(first&&!string.IsNullOrEmpty(rule.Next))
                {if(id=="A2"){next=rule.Next;nextAt=Time.unscaledTime+settings.NextDelay;}else LightUp(rule.Next);}
                break;
            }
        }
        void LightUp(string id)
        {
            if(Marks==null || IsLit(id))return;Marks.Add(Prefix+id);
            if(settings.SwitchSound)foreach(var lamp in lamps)if(lamp.config.LocationId==id)AudioSource.PlayClipAtPoint(settings.SwitchSound,lamp.marker.transform.position,.08f);
        }
        void OnDestroy(){if(exploration)exploration.NodeArrived-=Arrived;}
    }
}
