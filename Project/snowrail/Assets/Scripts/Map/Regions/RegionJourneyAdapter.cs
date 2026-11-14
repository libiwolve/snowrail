using System;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    // Selects precomputed routes and hands motion to the existing TrainConvoy unchanged.
    public sealed class RegionJourneyAdapter : MonoBehaviour
    {
        public RegionExpeditionWorld world;
        public Transform[] cars;
        public bool classroom;
        public bool north=true,returning;
        public float spacing=1.8f,bogieHalf=.6f;
        public TrainConvoy Convoy{get;private set;}
        public float RouteLength=>Convoy?Convoy.track.Length:0;
        public bool Paused{get;private set;}=true;
        float saveAt;
        public string RouteId=>(north?"north":"south")+(returning?"-return":"-out");
        public bool CanChoose=>Convoy&&!returning&&Convoy.Progress<world.Plan.edges[0].points[world.Plan.edges[0].points.Length-1].x-world.Plan.edges[0].points[0].x-8;
        void Start()
        {
            if(world.Memory==null)world.LoadMemory();
            var m=world.Memory;if(m.hasJourney){north=m.north;returning=m.returning;if(returning)Array.Reverse(cars);}
            Install(m.hasJourney?m.progress:spacing*(cars.Length-1)+bogieHalf+1);
        }
        void Install(float progress)
        {
            if(Convoy){Convoy.gameObject.SetActive(false);Destroy(Convoy.gameObject);}
            var root=new GameObject("地区列车运动 · "+RouteId);root.SetActive(false);root.transform.SetParent(transform,false);
            var track=root.AddComponent<TrainRailTrack>();track.showLine=false;track.debugCurve=false;track.strictSignature=false;
            track.curveFileName=world.curveFile;track.curvePathId=RouteId;
            // Reject missing/corrupt route files instead of accepting TrainRailTrack's legacy fallback.
            var source=RailCurveSource.Load(null,world.curveFile);
            if(!source.IsValid||source.Find(RouteId)==null||source.File.pHash!=RailCurveContract.HashPackage(source.File.curves))
                throw new InvalidOperationException("地区线路文件损坏或缺失："+source.Reject);
            var expected=world.Plan.Route(north);if(returning)Array.Reverse(expected);var actual=source.Find(RouteId).p;
            if(actual.Length!=expected.Length*3)throw new InvalidOperationException("地区线路不属于当前地图计划。");
            for(int i=0;i<expected.Length;i++)if(Vector3.Distance(expected[i],new Vector3(actual[i*3],actual[i*3+1],actual[i*3+2]))>.0001f)
                throw new InvalidOperationException("列车线路与地图铺轨不一致。");
            track.Rebuild();
            var station=new GameObject("终点停靠").AddComponent<TrainStation>();station.transform.SetParent(root.transform,false);
            station.transform.position=track.Spline.PositionAt(track.Length-2);station.terminal=true;station.dwell=0;
            Convoy=root.AddComponent<TrainConvoy>();Convoy.track=track;Convoy.cars=cars;Convoy.carSpacing=spacing;Convoy.bogieHalf=bogieHalf;
            Convoy.speed=classroom?track.Length/world.profile.classroomSeconds:world.profile.normalSpeed;
            Convoy.accel=1;Convoy.decel=1;Convoy.startOffset=Mathf.Clamp(progress,spacing*(cars.Length-1)+bogieHalf,track.Length-2);
            Convoy.stations=new[]{station};root.SetActive(true);Convoy.enabled=!Paused;Convoy.Place();Remember();
        }
        public void Choose(bool useNorth)
        {
            if(!CanChoose||north==useNorth)return;
            float progress=Convoy.Progress;north=useNorth;Install(progress);
        }
        public void TogglePause(){Paused=!Paused;if(Convoy)Convoy.enabled=!Paused;}
        public void SetClassroom(bool value)
        {classroom=value;if(Convoy)Convoy.speed=value?RouteLength/world.profile.classroomSeconds:world.profile.normalSpeed;}
        public void ReverseAtTerminal()
        {
            if(!Convoy||!Convoy.Stopped)return;
            float progress=RouteLength-Convoy.Progress+spacing*(cars.Length-1);
            returning=!returning;Array.Reverse(cars);Paused=true;Install(progress);
        }
        void Update()
        {
            if(!Convoy)return;
            world.Visit(cars[0].position);Remember();
            if(Time.unscaledTime>saveAt){world.Save();saveAt=Time.unscaledTime+10;}
        }
        void Remember()
        {
            if(!Convoy||world.Memory==null)return;
            var m=world.Memory;m.hasJourney=true;m.north=north;m.returning=returning;m.progress=Convoy.Progress;
        }
        void OnApplicationQuit(){Remember();world.Save();}
    }
}
