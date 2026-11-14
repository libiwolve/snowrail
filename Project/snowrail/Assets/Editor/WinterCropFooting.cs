using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    internal static class WinterCropFooting
    {
        public static void Bind(GameObject module,string folder){
            string path=folder.TrimEnd('/')+"/HexFooting.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){
                var b=new JourneyArtGeometry.Builder();var ring=new[]{new Vector3(.5f,.5f,0),new Vector3(.25f,.5f,.5f),new Vector3(-.25f,.5f,.5f),new Vector3(-.5f,.5f,0),new Vector3(-.25f,.5f,-.5f),new Vector3(.25f,.5f,-.5f)};
                for(int k=0;k<6;k++){
                    var a=ring[k];var z=ring[(k+1)%6];var low=a-Vector3.up;var end=z-Vector3.up;
                    b.Triangle(Vector3.up*.5f,z,a,Color.white);b.Triangle(Vector3.down*.5f,low,end,Color.white);
                    b.Triangle(a,z,end,Color.white);b.Triangle(a,end,low,Color.white);
                }
                mesh=b.Mesh("HexFooting");AssetDatabase.CreateAsset(mesh,path);
            }
            var shape=module.GetComponent<PcgFootingShape>();if(!shape)shape=module.AddComponent<PcgFootingShape>();shape.mesh=mesh;
        }
    }
}
