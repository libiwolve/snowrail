using Snowrail.Map.PCG;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    /// <summary>Read-only local terrain surface; consumers share the same prepared map.</summary>
    public interface IMapSurface
    {
        MapData Map {get;}
        bool TrySample(float x,float z,out float height);
    }

    /// <summary>Exact upward faces for local ground-conforming presentation geometry.</summary>
    public interface IMapSurfaceGeometry : IMapSurface
    {
        void GetTriangles(Rect bounds,List<MapContinuousSurface.Triangle> output);
    }
}
