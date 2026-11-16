using UnityEngine;

namespace Snowrail.Map.Regions
{
    [DefaultExecutionOrder(-500),DisallowMultipleComponent]
    public sealed class SandboxPlaySession : MonoBehaviour
    {
        public RegionAtlasJourney journey;
        public SandboxTrainSetup setup;
        void Awake()
        {
            if(!journey)journey=GetComponent<RegionAtlasJourney>();
            if(!setup)setup=Resources.Load<SandboxTrainSetup>(SandboxTrainSetup.ResourcePath);
            if(!journey||!journey.world||!setup)throw new System.InvalidOperationException("沙盘试玩缺少列车、世界或 TrainSetup 配置。");
            if(setup.spacing<=0||setup.bogieHalf<=0||setup.acceleration<=0||setup.braking<=0)
                throw new System.InvalidOperationException("沙盘列车间距、转向架距离和加减速度必须大于零。");
            if(setup.freshJourney){
                // Runs before RegionAtlasWorld.Awake: old journeys and geography files stay intact.
                journey.world.persist=false;journey.world.saveNamespace="-SandboxPlay";
            }
            journey.spacing=setup.spacing;journey.bogieHalf=setup.bogieHalf;
            journey.acceleration=setup.acceleration;journey.braking=setup.braking;
            for(int i=0;i<journey.cars.Length;i++){
                var car=journey.cars[i];if(!car)continue;
                var visual=car.GetComponent<AtlasCarVisual>();if(!visual)visual=car.gameObject.AddComponent<AtlasCarVisual>();
                if(setup.cars!=null&&i<setup.cars.Length)visual.Apply(setup.cars[i]);
            }
        }
    }
}
