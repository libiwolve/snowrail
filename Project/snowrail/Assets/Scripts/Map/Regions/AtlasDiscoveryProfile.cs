using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/未知地区画面遮挡")]
    public sealed class AtlasDiscoveryProfile:ScriptableObject
    {
        public Shader overlayShader;
        public Color unknownColor=new Color(.58f,.66f,.72f,1);
        public void Validate(){if(!overlayShader)throw new InvalidOperationException("未知地区遮挡缺少着色器。");}
    }
}
