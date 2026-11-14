using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Snowrail.Map.Regions
{
    public sealed class RegionJourneyView : MonoBehaviour
    {
        public RegionJourneyAdapter journey;
        public Camera mapCamera,windowCamera;
        public bool overview=true,follow=true;
        public float nearSize=20;
        Vector3 focus;
        GUIStyle text,button,toggle;
        void LateUpdate()
        {
            if(!journey||!journey.world||!mapCamera)return;
#if ENABLE_INPUT_SYSTEM
            if(Mouse.current!=null){float wheel=Mouse.current.scroll.ReadValue().y;
                if(Mathf.Abs(wheel)>.1f){overview=false;nearSize=Mathf.Clamp(nearSize-wheel*.03f,8,120);}}
            if(Keyboard.current!=null){if(Keyboard.current.oKey.wasPressedThisFrame)overview=!overview;
                if(Keyboard.current.homeKey.wasPressedThisFrame){overview=false;follow=true;}
                var k=Keyboard.current;var move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                if(move.sqrMagnitude>0){overview=false;follow=false;focus+=move*nearSize*Time.unscaledDeltaTime;}}
#endif
            var p=journey.world.profile;
            if(overview){focus=new Vector3(p.Width,3,p.Depth*.5f);mapCamera.orthographicSize=Mathf.Max(p.Depth*.56f,p.Width/mapCamera.aspect)*1.08f;}
            else{if(follow&&journey.cars.Length>0)focus=journey.cars[0].position;mapCamera.orthographicSize=nearSize;}
            mapCamera.transform.position=focus+new Vector3(0,1.5f,-1).normalized*mapCamera.orthographicSize*3;
            mapCamera.transform.LookAt(focus);
            if(windowCamera&&journey.cars.Length>0){var car=journey.cars[0];windowCamera.transform.position=car.position+Vector3.up*.85f+car.right*.3f;
                windowCamera.transform.rotation=Quaternion.LookRotation((car.forward+car.right*.65f+Vector3.down*.04f).normalized,Vector3.up);}
        }
        void OnGUI()
        {
            if(!journey||!journey.world)return;
            if(text==null){var font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",18);text=new GUIStyle(GUI.skin.label){font=font,fontSize=18,wordWrap=true};button=new GUIStyle(GUI.skin.button){font=font,fontSize=18};toggle=new GUIStyle(GUI.skin.toggle){font=font,fontSize=17};}
            GUI.Box(new Rect(12,12,395,220),GUIContent.none);
            GUILayout.BeginArea(new Rect(24,20,370,205));
            GUILayout.Label("地区远征 · 林地丘陵 → 冻原矿区",text);
            GUILayout.Label((journey.north?"北线：经过林间锅炉镇":"南线：经过煤村")+(journey.returning?"  / 返程":""),text);
            GUILayout.BeginHorizontal();GUI.enabled=journey.CanChoose;
            if(GUILayout.Button("走北线",button))journey.Choose(true);
            if(GUILayout.Button("走南线",button))journey.Choose(false);
            GUI.enabled=true;GUILayout.EndHorizontal();GUILayout.BeginHorizontal();
            if(GUILayout.Button(journey.Paused?"出发 / 继续":"暂停",button))journey.TogglePause();
            if(GUILayout.Button(overview?"跟随列车":"全图",button)){overview=!overview;follow=true;}
            GUILayout.EndHorizontal();
            if(journey.Convoy&&journey.Convoy.Stopped){if(GUILayout.Button("原路返回",button))journey.ReverseAtTerminal();}
            else GUILayout.Label("滚轮缩放 · WASD 浏览 · Home 跟车 · O 全图",text);
            bool demo=GUILayout.Toggle(journey.classroom,"课堂行车（全程约 "+journey.world.profile.classroomSeconds+" 秒）",toggle);if(demo!=journey.classroom)journey.SetClassroom(demo);
            GUILayout.EndArea();
        }
    }
}
