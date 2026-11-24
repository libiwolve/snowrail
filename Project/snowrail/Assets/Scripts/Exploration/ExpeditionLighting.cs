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
        readonly Dictionary<Light,GameObject> bulbs=new Dictionary<Light,GameObject>();
        float nextScan;
        public float Daylight { get; private set; }
        public int LampCount => lamps.Count;
        public void Bind(ExpeditionLightingSettings config)
        {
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
                        }
                    }
                }
                nextScan=Time.unscaledTime+1;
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
                lamp.enabled=Daylight<.9f;lamp.color=settings.lampColor;
                lamp.intensity=settings.lampIntensity*(1-Daylight);lamp.range=settings.lampRange;
                lamp.renderMode=LightRenderMode.ForcePixel;
                if(bulbs.TryGetValue(lamp,out var bulb)&&bulb)bulb.SetActive(lamp.enabled);
            }
            if(view)view.backgroundColor=Color.Lerp(settings.nightBackground,oldBackground,Daylight);
        }
        void OnDestroy()
        {
            if(!settings)return;
            RenderSettings.ambientMode=oldMode;RenderSettings.ambientLight=oldAmbient;
            Shader.SetGlobalVector("_JourneyAmbient",oldJourney);
            if(view){view.backgroundColor=oldBackground;view.clearFlags=oldClear;}
            foreach(var bulb in bulbs.Values)if(bulb)Destroy(bulb);
            if(bulbMaterial)Destroy(bulbMaterial);
        }
    }
}
