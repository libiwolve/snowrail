using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Independently sampled connecting curves can place two nearly identical timbers
    // at a common port. Share those supports; retain angled crossings and other levels.
    internal sealed class AtlasSleeperSpacing
    {
        const float CellSize=.25f,PositionTolerance=.12f,HeightTolerance=.025f;
        static readonly float ParallelDot=Mathf.Cos(12*Mathf.Deg2Rad);
        struct Support {public Vector3 position,direction;}
        readonly Dictionary<Vector2Int,List<Support>> cells=new Dictionary<Vector2Int,List<Support>>();
        public bool Add(Vector3 position,Vector3 tangent)
        {
            tangent.y=0;tangent.Normalize();
            var key=new Vector2Int(Mathf.FloorToInt(position.x/CellSize),Mathf.FloorToInt(position.z/CellSize));
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                if(cells.TryGetValue(key+new Vector2Int(x,z),out var near))foreach(var prior in near){
                    var delta=position-prior.position;
                    if(Mathf.Abs(delta.y)<=HeightTolerance&&delta.x*delta.x+delta.z*delta.z<=PositionTolerance*PositionTolerance&&
                        Mathf.Abs(Vector3.Dot(tangent,prior.direction))>=ParallelDot)return false;
                }
            if(!cells.TryGetValue(key,out var group)){group=new List<Support>();cells.Add(key,group);}
            group.Add(new Support{position=position,direction=tangent});return true;
        }
    }
}
