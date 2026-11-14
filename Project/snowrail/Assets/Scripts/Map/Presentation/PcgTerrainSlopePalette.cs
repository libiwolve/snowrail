using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/坡面积雪与裸岩")]
    public sealed class PcgTerrainSlopePalette : ScriptableObject
    {
        [Range(0,89),Tooltip("实际坡面开始露岩的角度；低于此角保持原雪地/林下色。")]
        public float rockStartDegrees=28;
        [Range(1,90),Tooltip("达到最大露岩比例的坡度角。")]
        public float rockFullDegrees=58;
        [Range(0,1),Tooltip("最陡坡的裸岩混色比例，保留少量覆雪。")]
        public float maximumRock=.86f;
        public Color rock=new Color(.36f,.40f,.43f,1);
        [Min(.1f),Tooltip("固定世界坐标下的雪斑尺度（米）；近远景共用。")]
        public float patchSize=19;
        [Range(0,15),Tooltip("雪斑对露岩角度的轻微扰动；0关闭。不是气候或植被数据。")]
        public float patchDegrees=5;

        public void Validate()
        {
            if(!Finite(rockStartDegrees)||!Finite(rockFullDegrees)||rockStartDegrees<0||rockFullDegrees>90||rockFullDegrees<=rockStartDegrees||
                !Finite(maximumRock)||maximumRock<0||maximumRock>1||!Finite(patchSize)||patchSize<.1f||
                !Finite(patchDegrees)||patchDegrees<0||patchDegrees>15||!Finite(rock.r)||!Finite(rock.g)||!Finite(rock.b)||!Finite(rock.a))
                throw new InvalidOperationException("坡面积雪配置需要有效露岩角度、颜色、比例和雪斑尺度。");
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
