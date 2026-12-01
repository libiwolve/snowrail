using System;
using System.IO;
using System.Linq;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.Events;
using Snowrail.Exploration;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Snowrail.EditorChecks
{
    public static class SurvivalInteractionChecks
    {
        static bool Near(float a, float b) => Mathf.Abs(a-b)<.0002f;
        public static void Verify(Action<bool,string> check)
        {
            var gm=GameManager.Instance; var p=gm.State.ControlledCharacter; var owner=p.Id;
            var hand=Services.Hand; var held=hand.GetHandList(owner);
            var service=Services.Survival;
            var catalog=Resources.Load<CardCatalog>(CardCatalog.DefaultResourcePath);
            var profile=Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            check(Near(profile.weatherRates.First(r=>r.weather==WeatherType.Hail).healthLossPerMinute,.2f) &&
                Near(profile.weatherRates.First(r=>r.weather==WeatherType.Aurora).satiety,.75f), "authored hail damage and aurora bonus imported");
            var opening=Resources.Load<RepairOpeningSettings>("Expedition/RepairOpening");
            check(opening.map && opening.map.Id=="ITM-map-fragment" && opening.water && opening.cannedFood && opening.wrench,
                "opening has four wired starting item definitions: map="+(opening.map?opening.map.Id:"null")+
                ", wrench="+(bool)opening.wrench+", water="+(bool)opening.water+", food="+(bool)opening.cannedFood);
            check(EventSystem.Instance.Library.Errors.Count==0,"all story JSON and card references validate");
            held.Clear(); p.Cards.Backpack.Clear(); p.SurvivalModifiers.Clear();
            p.Health=100;p.Satiety=80;p.Hydration=80;p.BodyTemperature=37;
            gm.SetWeather(WeatherType.LightSnow);
            var walk=new SurvivalAction(owner,"interaction check",SurvivalActivity.Walk,SurvivalExposure.Outdoor);
            var bare=service.Preview(walk,1);
            var heater=hand.Create(catalog.Find("ITM-pocket-heater"),held,CardZone.Hand);
            check(heater?.Data.ModelPrefab && Near(service.Preview(walk,1).BodyTemperature,bare.BodyTemperature*.5f),
                "real heater card has artwork and halves cooling in hand");
            float before=p.BodyTemperature;service.AdvanceAction(walk,1);
            check(Near(before-p.BodyTemperature,.015f),"heater halves real settled loss, not just preview");
            var second=hand.Create(heater.Data,held,CardZone.Hand);
            check(Near(service.Preview(walk,1).BodyTemperature,.015f),"duplicate heaters do not stack");
            hand.Discard(second,held);
            var bag=hand.Create(catalog.Find("ITM-duty-bag"),held,CardZone.Hand);
            check(CardContainerTransfer.Store(bag.Contents,bag,owner,heater)==null && Near(service.Preview(walk,1).BodyTemperature,.015f),
                "heater inside carried duty bag remains effective");
            var warehouse=new WarehouseState {Capacity=12};
            check(hand.Move(bag,held,warehouse.Cards,CardZone.Storage) && Near(service.Preview(walk,1).BodyTemperature,.03f),
                "whole bag left in warehouse stops passive effect");
            check(hand.Move(bag,warehouse.Cards,held,CardZone.Hand) && Near(service.Preview(walk,1).BodyTemperature,.015f),
                "retrieving bag immediately restores passive effect");
            CardContainerTransfer.Take(bag.Contents,bag,owner,heater); hand.Discard(heater,held);
            check(Near(service.Preview(walk,1).BodyTemperature,.03f),"discarded heater leaves no permanent buff");

            foreach(var rate in profile.weatherRates)
            {
                gm.SetWeather(rate.weather);var cost=service.Preview(walk,1);
                check(Near(cost.Satiety,.25f*rate.satiety) && Near(cost.Hydration,.35f*rate.hydration) &&
                    Near(cost.BodyTemperature,.03f*rate.cooling) && Near(cost.Health,rate.healthLossPerMinute),
                    "weather actual four-dimensional preview: "+rate.weather);
                string description=SurvivalDescription.Weather(profile,rate.weather);
                check(Resources.Load<ExpeditionContextCardSettings>("Expedition/ContextCards").weather.First(w=>w.type==rate.weather).description==description,
                    "card copy agrees with live weather rules: "+rate.weather);
                check(description.Contains("饱食消耗")==!Near(rate.satiety,1) &&
                    description.Contains("水分消耗")==!Near(rate.hydration,1) &&
                    description.Contains("降温")==!Near(rate.cooling,1) &&
                    description.Contains("生命")== (rate.healthLossPerMinute>0),"weather description only includes changed stats: "+rate.weather);
            }
            gm.SetWeather(WeatherType.Hail);float hp=p.Health;service.AdvanceAction(walk,1);
            check(Near(p.Health,hp-.2f),"hail actually reduces health: "+hp+" -> "+p.Health+", preview="+service.Preview(walk,1).Health);
            p.Health=1.1f;service.AdvanceAction(walk,1);
            check(p.Health==1,"weather damage respects health floor");
            var sheltered=new SurvivalAction(owner,"indoor",SurvivalActivity.Walk,SurvivalExposure.Sheltered);
            check(service.Preview(sheltered,1).Health==0 && service.Preview(sheltered,1).BodyTemperature==0,
                "sheltered action excludes weather damage and cooling");
            gm.SetWeather(WeatherType.LightSnow);p.Health=100;

            var food=hand.Create(catalog.Find("ITM-opened-canned-food"),held,CardZone.Hand);
            p.Satiety=80;food.StackCount=2;
            check(hand.TryPlayInstance(owner,food) && p.Satiety==100 && food.StackCount==1,"eating opened can restores 25 capped at100 and consumes one");
            check(!hand.TryPlayInstance(owner,food) && held.Contains(food),"full player does not waste food");
            p.Satiety=50;check(hand.TryPlayInstance(owner,food) && p.Satiety==75 && !held.Contains(food),"last food portion consumed exactly once");
            var water=hand.Create(catalog.Find("ITM-water"),held,CardZone.Hand);p.Hydration=40;
            check(hand.TryPlayInstance(owner,water) && p.Hydration==75 && !held.Contains(water),"existing water restores35 and still consumes one");

            var events=EventSystem.Instance;
            string id=events.Publish("EVS-a2-storeroom","survival-gift-check",0);
            check(events.Focus(id),"Lao Zhou event can focus");
            for(int n=0;n<4;n++) check(events.Respond(id,owner,Array.Empty<CardInstance>()),"Lao Zhou dialogue advance "+n);
            check(events.GetView(id).ModuleId=="STL-a2-heater","normal story reaches optional heater gift");
            check(events.ClaimReward(id,"ITM-pocket-heater",owner) &&
                gm.State.Progress.ClaimedEventRewards.Contains("act1_a2_heater") && held.Any(c=>c.Id=="ITM-pocket-heater"),
                "story reward creates real heater and records receipt");
            int count=held.Count(c=>c.Id=="ITM-pocket-heater");
            check(!events.ClaimReward(id,"ITM-pocket-heater",owner) && held.Count(c=>c.Id=="ITM-pocket-heater")==count,
                "same reward cannot be claimed twice");
            food=hand.Create(catalog.Find("ITM-opened-canned-food"),held,CardZone.Hand);p.Satiety=45;
            hand.MoveToTable(food,CardZone.Pickable);
            check(events.Respond(id,owner,new[]{food}) && p.Satiety==45 && !held.Contains(food) && food.Zone==CardZone.Table,
                "giving opened can to Lao Zhou does not feed player or return gift");
            events.Respond(id,owner,Array.Empty<CardInstance>());
            var leave=hand.GetTemporaryList(owner).First(c=>c.Id=="ACT-a2-leave");
            events.Respond(id,owner,new[]{leave});events.Respond(id,owner,Array.Empty<CardInstance>());
            id=events.Publish("EVS-a2-storeroom","survival-revisit-check",0);events.Focus(id);
            for(int n=0;n<3;n++)events.Respond(id,owner,Array.Empty<CardInstance>());
            check(events.GetView(id).ModuleId=="DMD-a2-prepare","revisit skips already claimed gift");
            leave=hand.GetTemporaryList(owner).First(c=>c.Id=="ACT-a2-leave");events.Respond(id,owner,new[]{leave});
        }

        // Render the actual UI prefab and its dynamic readout in an isolated canvas; no saved scene edits.
        public static void Capture(Action done)
        {
            var camera=new GameObject("Survival UI capture").AddComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.18f,.20f);
            camera.orthographic=true;camera.cullingMask=1<<5;
            var target=new RenderTexture(1920,1080,24);camera.targetTexture=target;
            var go=new GameObject("Survival UI canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.layer=5;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Expedition/ContextCardsView.prefab");
            var view=Object.Instantiate(prefab,go.transform).GetComponent<ContextCardsView>();
            var settings=Resources.Load<ExpeditionContextCardSettings>("Expedition/ContextCards");view.Initialize(settings);
            var profile=Resources.Load<SurvivalProfile>(SurvivalProfile.ResourcePath);
            var gm=GameManager.Instance;gm.SetWeather(WeatherType.Blizzard);
            var p=gm.State.ControlledCharacter;
            var weather=settings.weather.First(w=>w.type==WeatherType.Blizzard);
            view.SetWeather(weather.modelPrefab,weather.title);
            view.SetWeatherDetails(weather.title+"\n"+SurvivalDescription.Weather(profile,weather.type)+"\n\n"+
                SurvivalDescription.Carried(p));view.SetVisible(true);
            foreach(var t in go.GetComponentsInChildren<Transform>(true))t.gameObject.layer=5;
            int frames=0;
            void Tick()
            {
                if(++frames<30)return;
                EditorApplication.update-=Tick;
                try
                {
                    // CardStageRenderer uses Overlay pixel coordinates. Place and render its cards in that space.
                    canvas.renderMode=RenderMode.ScreenSpaceOverlay;
                    Canvas.ForceUpdateCanvases();
                    typeof(ContextCardsView).GetMethod("LateUpdate",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(view,null);
                    foreach(var stage in Object.FindObjectsOfType<CardStageRenderer>())stage.Cam.Render();
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                    Canvas.ForceUpdateCanvases();camera.Render();
                    var previous=RenderTexture.active;RenderTexture.active=target;
                    var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
                    image.ReadPixels(new Rect(0,0,1920,1080),0,0);image.Apply();RenderTexture.active=previous;
                    Directory.CreateDirectory("../../tmp/survival-weather-20261130");
                    File.WriteAllBytes("../../tmp/survival-weather-20261130/runtime-weather.png",image.EncodeToPNG());
                    Object.Destroy(image);done();
                }
                catch(Exception error){ Debug.LogException(error);EditorApplication.Exit(2); }
            }
            EditorApplication.update+=Tick;
        }
    }
}
