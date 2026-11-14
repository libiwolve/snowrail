using System;
using System.IO;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    public sealed class RegionAtlasJourney : MonoBehaviour
    {
        public RegionAtlasWorld world;public Transform[] cars;public bool classroom;
        public float spacing=1.8f,bogieHalf=.6f;
        public TrainConvoy Convoy{get;private set;}
        public bool Paused{get;private set;}=true;
        public bool WaitingForRegion{get;private set;}
        public bool Returning=>world.Memory.returning;
        public float RouteLength=>Convoy?Convoy.track.Length:0;
        public float NormalSpeed=>world.Plan.ReferenceTravelDistance/world.profile.typicalStopSeconds;
        float saveAt;
        public int NextDecision
        {
            get{if(!Convoy||Returning)return -1;var arcs=world.Plan.DecisionArcs(world.Memory.choices);
                for(int i=0;i<arcs.Length;i++)if(Convoy.Progress<arcs[i]-8)return i;return -1;}
        }
        void Start()
        {
            world.Initialize();var m=world.Memory;if(m.returning)Array.Reverse(cars);
            Install(m.hasJourney?m.progress:spacing*(cars.Length-1)+bogieHalf+1);
            world.Observe(cars[0].position);
        }
        void Install(float progress)
        {
            var points=world.Plan.Route(world.Memory.choices);if(Returning)Array.Reverse(points);
            var prepared=new TrainRailSpline(points,1,1,0,0,0);var flat=new float[points.Length*3];var tangents=new float[points.Length*2];
            for(int i=0;i<points.Length;i++){flat[i*3]=points[i].x;flat[i*3+1]=points[i].y;flat[i*3+2]=points[i].z;
                var t=(points[Mathf.Min(points.Length-1,i+1)]-points[Mathf.Max(0,i-1)]).normalized;tangents[2*i]=t.x;tangents[2*i+1]=t.z;}
            var curve=new RailCurve{pathId="planned-route",p=flat,t=tangents,length=prepared.Length,step=prepared.Length/(points.Length-1)};
            var curves=new[]{curve};var file=new RailCurveFile{schemaVersion=2,map=world.Plan.worldId,cols=world.Plan.cellColumns*world.Plan.regionColumns,rows=world.Plan.cellRows*world.Plan.regionRows,rootOffset=new float[3],railTopOffset=RailCurveContract.RailTopOffset,curves=curves,pHash=RailCurveContract.HashPackage(curves)};
            string path=Path.Combine(world.SaveDirectory,"planned-route.json");RegionAtlasWorld.WriteAtomic(path,JsonUtility.ToJson(file));
            if(Convoy){Convoy.gameObject.SetActive(false);Destroy(Convoy.gameObject);}
            var go=new GameObject("远征列车 · 既有运动组件");go.SetActive(false);go.transform.SetParent(transform,false);
            var track=go.AddComponent<TrainRailTrack>();track.showLine=false;track.debugCurve=false;track.strictSignature=false;track.curveFileName=path;track.curvePathId=curve.pathId;track.Rebuild();
            if(track.Spline.Points.Length!=points.Length)throw new InvalidOperationException("远征列车轨道被重新采样。");
            var station=new GameObject("远征终点停车").AddComponent<TrainStation>();station.transform.SetParent(go.transform,false);station.terminal=true;station.dwell=0;
            station.transform.position=track.Spline.PositionAt(track.Length-2);
            Convoy=go.AddComponent<TrainConvoy>();Convoy.track=track;Convoy.cars=cars;Convoy.stations=new[]{station};Convoy.carSpacing=spacing;Convoy.bogieHalf=bogieHalf;
            Convoy.startOffset=Mathf.Clamp(progress,spacing*(cars.Length-1)+bogieHalf,track.Length-2);Convoy.speed=Speed();Convoy.accel=1;Convoy.decel=1;go.SetActive(true);Convoy.enabled=false;Convoy.Place();Remember();
        }
        float Speed()
        {
            if(!classroom)return NormalSpeed;
            var leg=world.Plan.legs[0];
            return (RegionAtlasPlan.Length(leg.approach)+RegionAtlasPlan.Length(leg.north)+RegionAtlasPlan.Length(leg.departure))/world.profile.landscape.classroomSeconds;
        }
        public bool Choose(int leg,bool north)
        {
            if(!Convoy||Returning||leg<0||leg>=world.Plan.legs.Length||Convoy.Progress>=world.Plan.DecisionArcs(world.Memory.choices)[leg]-8)return false;
            if(world.Memory.choices[leg]==north)return true;float progress=Convoy.Progress;world.Memory.choices[leg]=north;Install(progress);world.Save();return true;
        }
        public void TogglePause(){Paused=!Paused;}
        public void SetClassroom(bool value){classroom=value;if(Convoy)Convoy.speed=Speed();}
        public void ReverseAtTerminal()
        {
            if(!Convoy||!Convoy.Stopped)return;float progress=RouteLength-Convoy.Progress+spacing*(cars.Length-1);
            world.Memory.returning=!Returning;Array.Reverse(cars);Paused=true;Install(progress);world.Save();
        }
        void Update()
        {
            if(!Convoy)return;
            world.Observe(cars[0].position);var ahead=Convoy.Spline.PositionAt(Mathf.Min(RouteLength,Convoy.Progress+Mathf.Max(world.profile.entryDistance,Convoy.speed*2)));
            WaitingForRegion=!world.ReadyAt(ahead)||!world.ReadyAt(cars[0].position)||world.Failure!=null;
            Convoy.enabled=!Paused&&!WaitingForRegion;Remember();
            if(Time.unscaledTime>=saveAt){world.Save();saveAt=Time.unscaledTime+10;}
        }
        public void Remember(){if(!Convoy)return;world.Memory.hasJourney=true;world.Memory.progress=Convoy.Progress;}
        void OnApplicationQuit(){Remember();world.Save();}
    }
}
