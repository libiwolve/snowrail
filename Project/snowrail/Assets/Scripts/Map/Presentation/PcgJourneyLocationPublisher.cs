using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Map.PCG;
using Snowrail.Train.Runtime;

namespace Snowrail.Map.Presentation
{
    // Read the completed motion from this scene's train and publish only its location.
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class PcgJourneyLocationPublisher : MonoBehaviour
    {
        PcgMapSystem map;
        PcgTrainJourney journey;
        GrainBranchTrainDriver branch;

        internal static void Bind(PcgWorldBootstrap boot)
        {
            if(boot.mapSystem.Surface==null)throw new InvalidOperationException("列车位置发布需要已准备的沙盘地表。");
            var normal=boot.consumers.GetComponent<PcgTrainJourney>();
            var junction=boot.consumers.GetComponent<PcgGrainJunction>();
            var alternate=junction?junction.train:null;
            if((normal!=null)==(alternate!=null))throw new InvalidOperationException("位置发布需要唯一的实际旅程列车。");
            var pub=boot.consumers.AddComponent<PcgJourneyLocationPublisher>();
            pub.map=boot.mapSystem;pub.journey=normal;pub.branch=alternate;
        }

        // Map registration and train placement finish before this Start. Publish the
        // departure location before the world's first clock tick can query events.
        void Start() => PublishLocation();
        void Update() => PublishLocation();

        void PublishLocation()
        {
            // A parked additive map must never overwrite the active world's state.
            if(!map||!map.isActiveAndEnabled||SceneManager.GetActiveScene()!=gameObject.scene||
               !ReferenceEquals(Services.Map,map))return;
            var world=GameManager.Instance?.State?.World;if(world==null)return;
            Vector3 position;
            if(journey&&journey.isActiveAndEnabled&&journey.Convoy&&journey.Convoy.cars.Length>0&&journey.Convoy.cars[0])
                position=journey.Convoy.cars[0].position;
            else if(branch&&branch.isActiveAndEnabled&&branch.Ready&&branch.CarCount>0)
                position=(branch.BogieOf(0,true)+branch.BogieOf(0,false))*.5f;
            else return;
            var local=map.Root.InverseTransformPoint(position);
            if(!map.TryGetSurfaceCell(local.x,local.z,out var id))return;
            var hex=map.HexOf(id);var region=map.GetRegion(hex);
            world.CurrentHex=hex;world.CurrentRegion=region;
        }
    }
}
