using System;
using System.Linq;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.Map.Presentation
{
    /// <summary>Connects verified world/station data to the shared train components; never implements movement.</summary>
    public sealed class PcgTrainJourney : MonoBehaviour
    {
        public PcgWorldBootstrap world;
        public PcgTrainJourneyProfile profile;
        public Transform detailFocus;
        public TrainConvoy Convoy {get;private set;}
        public PcgWorldStation Departure {get;private set;}
        public PcgWorldStation Arrival {get;private set;}
        public string Failure {get;private set;}

        void Awake()
        {
            GameObject train=null;
            try
            {
                if(!world || !world.IsReady || !profile || !detailFocus)throw new InvalidOperationException("列车必须由已完成来源校验的世界启动。");
                profile.Validate();
                Departure=profile.departureStop?profile.departureStop.Resolve(world,false):world.Stations.Stations.Single(s=>s.StationId==profile.departureStationId);
                Arrival=profile.arrivalStop?profile.arrivalStop.Resolve(world,true):world.Stations.Stations.Single(s=>s.StationId==profile.arrivalStationId);
                if(Departure.PathId!=Arrival.PathId || Departure.Direction!=1 || Arrival.Direction!=1 ||
                    Arrival.StopS<=Departure.StopS || !Arrival.Terminal)
                    throw new InvalidOperationException("当前独立旅程需要同线路、正向且明确终点的一段站间行驶。");
                var cars=profile.cars;
                if(Departure.StopS-(cars.carCount-1)*cars.carSpacing-cars.bogieHalf<0)
                    throw new InvalidOperationException("出发点无法容纳完整编组。");
                train=new GameObject("P1 实车 · 共享 TrainConvoy");train.SetActive(false);train.transform.SetParent(transform,false);
                var track=train.AddComponent<TrainRailTrack>();track.curveFileName=world.world.curveFile;
                track.curvePathId=Departure.PathId;track.strictSignature=true;track.showLine=false;
                track.liftY=RailCurveContract.RailTopOffset;
                // Editor OnValidate can cache an empty spline during AddComponent,
                // before the curve fields above are assigned. Rebuild once configured.
                track.Rebuild();
                var spline=track.Spline;
                if(spline==null || !spline.IsUsable || Arrival.StopS+cars.bogieHalf>spline.Length+.001f)
                    throw new InvalidOperationException("权威轨道未加载或终点无法容纳转向架。");
                profile.ResolveMotion(Arrival.StopS-Departure.StopS,out float cruise,out float accel,out float decel);
                Convoy=train.AddComponent<TrainConvoy>();Convoy.track=track;Convoy.speed=cruise;
                Convoy.accel=accel;Convoy.decel=decel;Convoy.stopSnap=profile.stopSnap;
                Convoy.carSpacing=cars.carSpacing;Convoy.bogieHalf=cars.bogieHalf;Convoy.startOffset=Departure.StopS;
                Convoy.followSlope=true;Convoy.logStops=true;Convoy.cars=new Transform[cars.carCount];
                for(int i=0;i<cars.carCount;i++)
                {
                    var car=new GameObject("Car "+i).transform;car.SetParent(train.transform,false);Convoy.cars[i]=car;
                    var body=cars.carPrefab?Instantiate(cars.carPrefab):GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.name="Body";body.transform.SetParent(car,false);
                    if(cars.carPrefab)body.transform.localPosition=Vector3.up*(cars.floorClearance+cars.height*.5f);
                    else{
                        profile.FitPlaceholder(body.transform,0); // The movement root already rides at rail top.
                        body.GetComponent<Renderer>().sharedMaterial=profile.placeholderMaterial;
                    }
                    new GameObject("Bogie_F").transform.SetParent(car,false);
                    new GameObject("Bogie_R").transform.SetParent(car,false);
                }
                CreateStation(Departure,train.transform,spline);
                // Departure is the initial pose, not another stop to brake for on the first frame.
                Convoy.stations=new[]{CreateStation(Arrival,train.transform,spline)};
                train.SetActive(true);UpdateFocus();
            }
            catch(Exception error)
            {
                if(train)train.SetActive(false);Failure=error.Message;Debug.LogError("[PcgTrainJourney] "+error);
            }
        }
        static TrainStation CreateStation(PcgWorldStation source,Transform parent,TrainRailSpline spline)
        {
            var marker=new GameObject(source.StationId).AddComponent<TrainStation>();marker.transform.SetParent(parent,false);
            marker.transform.position=spline.PositionAt(source.StopS);marker.stationName=source.Name;marker.terminal=source.Terminal;
            marker.stopAhead=source.StopS-spline.Project(marker.transform.position);return marker;
        }
        void LateUpdate(){UpdateFocus();}
        void UpdateFocus(){if(Convoy && Convoy.cars.Length>0)detailFocus.position=Convoy.cars[0].position;}
    }
}

