using UnityEngine;

namespace Snowrail.Map.PCG
{
    public abstract class PcgRailAppearance : ScriptableObject
    {
        public abstract GameObject Build(PcgContext context);
    }
}
