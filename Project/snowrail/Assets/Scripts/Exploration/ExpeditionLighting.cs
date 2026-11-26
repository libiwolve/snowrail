using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Exploration
{
    // Owns only this expedition scene's lights, and restores shared render state on exit.
    public sealed class ExpeditionLighting : MonoBehaviour
    {
        ExpeditionLightingSettings settings;
        readonly List<Light> suns=new List<Light>(),lamps=new List<Light>();
        Color oldAmbient,oldBackground;
        Vector4 oldJourney;
        AmbientMode oldMode;
        Camera view;
        CameraClearFlags oldClear;
        Material bulbMaterial;
        readonly Dictionary<Light, LineRenderer> halos=new Dictionary<Light, LineRenderer>();
        Renderer backdrop;
        MaterialPropertyBlock backdropOriginal,backdropTint;
        readonly Dictionary<Light,GameObject> bulbs=new Dictionary<Light,GameObject>();
        MaterialPropertyBlock lampTint;
        float nextScan;
        public float Daylight { get; private set; }
        public int LampCount => lamps.Count;
        public void Bind(ExpeditionLightingSettings config)
        {
            lampTint=new MaterialPropertyBlock();
            settings=config;oldAmbient=RenderSettings.ambientLight;oldMode=RenderSettings.ambientMode;
            oldJourney=Shader.GetGlobalVector("_JourneyAmbient");
            foreach(var rig in FindObjectsOfType<ExpeditionMapCameraRig>())
                if(rig.gameObject.scene==gameObject.scene){view=rig.GetComponent<Camera>();break;}
            if(view){oldBackground=view.backgroundColor;oldClear=view.clearFlags;view.clearFlags=CameraClearFlags.SolidColor;}
            bulbMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=settings.lampColor};
            Apply();
        }
        void LateUpdate(){if(settings)Apply();}
        void Apply()
        {
            if(!settings || !GameManager.Instance)return;
            if(Time.unscaledTime>=nextScan)
            {
                suns.Clear();lamps.Clear();
                foreach(var light in FindObjectsOfType<Light>())
                {
                    if(light.gameObject.scene!=gameObject.scene)continue;
                    if(light.type==LightType.Directional)suns.Add(light);
                    else if(light.name=="Warm yard light")
                    {
                        lamps.Add(light);
                        if(!bulbs.ContainsKey(light))
                        {
                            var bulb=GameObject.CreatePrimitive(PrimitiveType.Sphere);bulb.name="Lamp glow";
                            bulb.transform.SetParent(light.transform,false);
                            bulb.transform.localScale=Vector3.one*settings.bulbRadius*2;
                            Destroy(bulb.GetComponent<Collider>());
                            bulb.GetComponent<Renderer>().sharedMaterial=bulbMaterial;
                            bulbs.Add(light,bulb);
                            var haloGo=new GameObject("Lamp reveal ring");
                            haloGo.transform.SetParent(light.transform,false);
                            var halo=haloGo.AddComponent<LineRenderer>();
                            halo.sharedMaterial=bulbMaterial;halo.useWorldSpace=false;halo.loop=true;
                            halo.positionCount=40;halo.startWidth=halo.endWidth=.025f;
                            halo.shadowCastingMode=ShadowCastingMode.Off;halo.receiveShadows=false;
                            halos.Add(light,halo);
                        }
                    }
                }
                nextScan=Time.unscaledTime+1;
                // WorldTable uses an unlit material, so changing the scene lights cannot darken it.
                // Generation may finish after Bind; resolve only this expedition's outer plane.
                if(!backdrop)
                    foreach(var renderer in GetComponentsInChildren<Renderer>(true))
                        if(renderer.name=="WorldTable")
                        {
                            backdrop=renderer;
                            backdropOriginal=new MaterialPropertyBlock();backdropTint=new MaterialPropertyBlock();
                            backdrop.GetPropertyBlock(backdropOriginal);backdrop.GetPropertyBlock(backdropTint);
                            break;
                        }
            }
            float minutes=GameManager.Instance.State.World.TotalMinutes%1440;
            Daylight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(settings.sunriseStart,settings.sunriseEnd,minutes)) *
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(settings.sunsetStart,settings.sunsetEnd,minutes)));
            var ambient=Color.Lerp(settings.nightAmbient,settings.dayAmbient,Daylight);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=ambient;
            Shader.SetGlobalVector("_JourneyAmbient",new Vector4(ambient.r,ambient.g,ambient.b,1));
            for(int i=0;i<suns.Count;i++)if(suns[i])
            {
                suns[i].color=Color.Lerp(settings.nightLight,settings.dayLight,Daylight);
                suns[i].intensity=Mathf.Lerp(settings.nightIntensity,settings.dayIntensity,Daylight)*(i==0?1:.35f);
            }
            foreach(var lamp in lamps)if(lamp)
            {
                var marker=lamp.GetComponentInParent<StationLamp>();
                var guide=marker ? marker.Guide : null;
                bool available=!marker || (guide && marker.Lit);
                var color=guide ? (marker.OptionalUnvisited ? guide.OptionalColor : guide.WarmColor) : settings.lampColor;
                lamp.enabled=available && Daylight<.9f;lamp.color=color;
                float pulse=marker ? marker.RevealPulse : 0;
                lamp.intensity=(guide ? guide.Intensity*(marker.OptionalUnvisited?.7f:1) : settings.lampIntensity)*(1-Daylight);
                if(guide)lamp.intensity*=1+pulse*(guide.RevealBoost-1);
                lamp.range=guide ? guide.Range : settings.lampRange;
                lamp.renderMode=LightRenderMode.ForcePixel;
                if(bulbs.TryGetValue(lamp,out var bulb)&&bulb)
                {
                    bulb.SetActive(lamp.enabled);
                    bulb.transform.localScale=Vector3.one*(guide ? guide.BulbRadius : settings.bulbRadius)*2*(1+pulse*.4f);
                    if(halos.TryGetValue(lamp,out var halo))
                    {
                        halo.enabled=lamp.enabled && guide && pulse>0;
                        if(halo.enabled)
                        {
                            float radius=guide.HaloRadius*(1+pulse*.65f);
                            for(int i=0;i<40;i++){float a=i*Mathf.PI*2/40;halo.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius);}
                            if(view)halo.transform.rotation=view.transform.rotation;
                            halo.startWidth=halo.endWidth=.035f+pulse*.04f;
                            lampTint.SetColor("_BaseColor",color*(.45f+pulse*.55f));halo.SetPropertyBlock(lampTint);
                        }
                    }
                    lampTint.SetColor("_BaseColor",color);
                    bulb.GetComponent<Renderer>().SetPropertyBlock(lampTint);
                }
            }
            var background=Color.Lerp(settings.nightBackground,settings.dayBackground,Daylight);
            if(view)view.backgroundColor=background;
            if(backdrop)
            {
                backdropTint.SetColor("_BaseColor",background);
                backdrop.SetPropertyBlock(backdropTint);
            }
        }
        void OnDestroy()
        {
            if(!settings)return;
            RenderSettings.ambientMode=oldMode;RenderSettings.ambientLight=oldAmbient;
            Shader.SetGlobalVector("_JourneyAmbient",oldJourney);
            if(view){view.backgroundColor=oldBackground;view.clearFlags=oldClear;}
            if(backdrop)backdrop.SetPropertyBlock(backdropOriginal);
            foreach(var bulb in bulbs.Values)if(bulb)Destroy(bulb);
            foreach(var halo in halos.Values)if(halo)Destroy(halo.gameObject);
            if(bulbMaterial)Destroy(bulbMaterial);
        }
    }
}
