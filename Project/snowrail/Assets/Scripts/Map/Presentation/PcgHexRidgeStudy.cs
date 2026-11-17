using UnityEngine;
namespace Snowrail.Map.Presentation
{
    // The three stored meshes correspond one-to-one to the persisted recipes.
    [ExecuteAlways]
    public sealed class PcgHexRidgeStudy:MonoBehaviour
    {
        public PcgTerrainSurfaceProfile[] recipes;public GameObject[] terrain;
        [Range(0,2)]public int visible=1;
        int last=-1;
        public void Show(int index){visible=index;last=-1;Apply();}
        void OnEnable()=>Apply();
        void OnValidate(){last=-1;}
        void Update(){if(last!=visible)Apply();}
        void Apply(){if(terrain==null||recipes==null||terrain.Length!=3||recipes.Length!=3)return;
            for(int i=0;i<3;i++)if(terrain[i])terrain[i].SetActive(i==visible);last=visible;}
    }
}
