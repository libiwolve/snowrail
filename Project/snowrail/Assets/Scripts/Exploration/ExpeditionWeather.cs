using Snowrail.Core;
using Snowrail.Map.Regions;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Exploration
{
    // Reuse sandbox particles with expedition framing and the board's current daylight.
    [DisallowMultipleComponent]
    public sealed class ExpeditionWeather : MonoBehaviour
    {
        ExpeditionWeatherSettings settings;
        ExplorationSystem exploration;
        Camera view;
        ExpeditionLighting lighting;
        SandboxAtmosphereProfile local, distant;
        SandboxLocalSnow.Volume terrain, foreground, background;
        static readonly Matrix4x4[] NoDrySpaces = new Matrix4x4[0];
        public int LiveParticles => (terrain?.LiveParticles ?? 0) + (foreground?.LiveParticles ?? 0) + (background?.LiveParticles ?? 0);

        public void Bind(ExplorationSystem system, ExpeditionWeatherSettings config)
        {
            Release(); exploration = system; settings = config;
            if (!settings || !settings.source || !settings.source.particleShader || settings.source.snowfall == null || settings.source.snowfall.Length != 8)
            {
                Debug.LogWarning("[探险天气] 缺少共享雪配置，降雪未启用。", this);
                enabled = false; return;
            }
            // Runtime copies adapt scale without modifying the sandbox source asset.
            local = Instantiate(settings.source);
            local.mapSnowPadding = settings.edgePadding;
            local.mapSnowFlakeScale *= settings.flakeScale;
            local.windowSnowFlakeScale = settings.flakeScale;
            local.mapSnowSpeed *= settings.speed;
            local.blizzardSpeed *= settings.speed;
            local.snowstormSpeed *= settings.speed;
            distant = Instantiate(local);
            distant.mapSnowFlakeScale *= .55f;
            distant.windowSnowFlakeScale *= .55f;
            int budget = Mathf.Clamp(Mathf.RoundToInt(settings.particleBudget * settings.density), 128, 2400);
            int nearBudget = Mathf.Max(8, Mathf.RoundToInt(budget * Mathf.Clamp(local.mapForegroundShare, .03f, .2f)));
            int farBudget = Mathf.RoundToInt(budget * .25f);
            terrain = new SandboxLocalSnow.Volume(transform, local, budget-nearBudget-farBudget, "棋盘中景雪 · 沙盘同源");
            background = new SandboxLocalSnow.Volume(transform, distant, farBudget, "棋盘远景细雪 · 沙盘同源");
            foreground = new SandboxLocalSnow.Volume(transform, local, nearBudget, "棋盘近镜掠雪 · 沙盘同源", false, true);
        }
        void OnEnable() => RenderPipelineManager.beginCameraRendering += Prepare;
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Prepare;
            Suspend();
        }
        void Suspend(){terrain?.Suspend();foreground?.Suspend();background?.Suspend();}
        void Update()
        {
            if (!view) view = Camera.main;
            if (!exploration || !exploration.IsExploring || !view || !view.isActiveAndEnabled) Suspend();
        }
        void Prepare(ScriptableRenderContext context, Camera camera)
        {
            if (!local || camera != view || !exploration || !exploration.IsExploring) return;
            var state = GameManager.Instance?.State.World;
            var walk = exploration.BoardWalk;
            if (state == null) return;
            Vector3 ground;
            if (walk != null)
            {
                if (!walk.Grid.Cells.TryGetValue(walk.CurrentCell, out ground)) return;
            }
            else if (!exploration.TryGetNodePosition(exploration.CurrentNodeId, out ground)) return;
            float low = ground.y - .1f, high = low + settings.height;
            if (!GroundBounds(camera, low, high, 0, .72f, out var middle) ||
                !GroundBounds(camera, low, high, .6f, 1, out var far)) return;
            var ray = camera.ViewportPointToRay(new Vector3(.5f,.5f));
            float depth = Mathf.Max(4, (ground.y-ray.origin.y) / Mathf.Min(-.01f,ray.direction.y));
            var near = new Bounds(camera.ViewportToWorldPoint(new Vector3(.5f,.5f,depth*.4f)),Vector3.zero);
            for(int i=0;i<8;i++) near.Encapsulate(camera.ViewportToWorldPoint(new Vector3(i&1,(i>>1)&1,depth*(i<4?.23f:.55f))));
            near.Expand(settings.edgePadding);
            if (!lighting) lighting = GetComponent<ExpeditionLighting>();
            var boardTint = Color.Lerp(settings.nightSnowTint, settings.boardSnowTint, lighting ? lighting.Daylight : 1);
            var tint = Color.Lerp(boardTint, local.SnowColor(state.HourOfDay,state.Weather), settings.sourceTintStrength);
            terrain.Update(middle,state.Weather,tint,camera,Vector3.zero,NoDrySpaces,0);
            var farTint=tint;farTint.a=.45f;
            background.Update(far,state.Weather,farTint,camera,Vector3.zero,NoDrySpaces,0);
            var nearTint=tint;nearTint.a=.65f;
            foreground.Update(near,state.Weather,nearTint,camera,Vector3.zero,NoDrySpaces,0);
        }
        bool GroundBounds(Camera camera,float low,float high,float minY,float maxY,out Bounds bounds)
        {
            bounds=default;bool first=true;
            for(int i=0;i<8;i++)
            {
                var ray=camera.ViewportPointToRay(new Vector3(i&1,(i&2)==0?minY:maxY));
                if(Mathf.Abs(ray.direction.y)<.001f)continue;
                float distance=((i<4?low:high)-ray.origin.y)/ray.direction.y;
                if(distance<0)continue;
                var point=ray.GetPoint(distance);
                if(first){bounds=new Bounds(point,Vector3.zero);first=false;}else bounds.Encapsulate(point);
            }
            bounds.Expand(new Vector3(settings.edgePadding*2,0,settings.edgePadding*2));
            return !first;
        }
        void Release()
        {
            terrain?.Dispose();foreground?.Dispose();background?.Dispose();
            terrain=foreground=background=null;
            if(local)Destroy(local);if(distant)Destroy(distant);
        }
        void OnDestroy()=>Release();
    }
}
