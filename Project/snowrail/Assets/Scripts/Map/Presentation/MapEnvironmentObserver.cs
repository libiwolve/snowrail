using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// Adds this camera to the same map presentation layers as the selected sandbox camera.
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class MapEnvironmentObserver : MonoBehaviour
    {
        [SerializeField,Tooltip("同一世界已绑定的沙盘相机。仅观察环境，不控制车窗、天气或探索状态。")]
        Camera sandboxCamera;
        readonly List<MapDetailController> added = new List<MapDetailController>();
        Camera viewer;
        bool started, attached;

        // For cameras created at runtime, call after the map scene is loaded.
        public void Bind(Camera source)
        {
            if(!source || source==GetComponent<Camera>())
                throw new ArgumentException("请选择另一个已接入沙盘的相机。",nameof(source));
            if(source==sandboxCamera && attached)return;
            Detach();
            sandboxCamera=source;
            if(isActiveAndEnabled)Attach();
        }
        void Start(){started=true;if(!attached)Attach();}
        void OnEnable(){if(started)Attach();}
        void OnDisable()=>Detach();

        void Attach()
        {
            viewer=GetComponent<Camera>();
            if(!sandboxCamera || sandboxCamera==viewer || !sandboxCamera.gameObject.scene.isLoaded)
                throw new InvalidOperationException("环境观察相机需要引用已加载的沙盘相机。");
            int matched=0;
            foreach(var root in sandboxCamera.gameObject.scene.GetRootGameObjects())
                foreach(var layer in root.GetComponentsInChildren<MapDetailController>(true)){
                    if(Array.IndexOf(layer.observers,sandboxCamera)<0)continue;
                    matched++;
                    if(Array.IndexOf(layer.observers,viewer)>=0)continue;
                    Array.Resize(ref layer.observers,layer.observers.Length+1);
                    layer.observers[layer.observers.Length-1]=viewer;
                    added.Add(layer);
                }
            if(matched==0)throw new InvalidOperationException("沙盘相机没有已配置的地图细节层，请在地图准备好后绑定。");
            attached=true;
        }
        void Detach()
        {
            foreach(var layer in added)if(layer)layer.RemoveRuntimeObserver(viewer);
            added.Clear();attached=false;
        }
    }
}
