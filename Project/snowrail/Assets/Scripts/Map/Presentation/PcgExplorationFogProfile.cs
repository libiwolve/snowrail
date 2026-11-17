using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/探索旅程/沙盘迷雾")]
    public sealed class PcgExplorationFogProfile : ScriptableObject
    {
        [Min(1),Tooltip("头车附近可辨认的六边格半径。")] public int revealRadius=18;
        public Color unknownColor=new Color(.78f,.84f,.88f,1);
        public Shader overlayShader;
        public bool persistent=true;
        public string saveSlot="food-expedition";
        [Min(1)] public float checkpointSeconds=15;
        public void Validate()
        {
            if(!overlayShader || !overlayShader.isSupported || revealRadius<1 || checkpointSeconds<1 ||
               !System.Text.RegularExpressions.Regex.IsMatch(saveSlot??"", @"\A[a-zA-Z0-9_-]{1,64}\z"))
                throw new InvalidOperationException("沙盘迷雾缺少有效的着色器、半径、保存间隔或槽名。");
        }
    }
}
