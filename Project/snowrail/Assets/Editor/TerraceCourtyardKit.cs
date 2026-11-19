using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Small reusable household props, independent of settlement layout.</summary>
    public static class TerraceCourtyardKit
    {
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/" + name + ".mat");
        public static GameObject Fence()
        {
            var root = new GameObject("Short yard fence");
            foreach(float x in new[]{-.6f,.6f}) Box(root,"Timber post",new Vector3(x,.27f,0),new Vector3(.08f,.54f,.08f),"PierTimber");
            foreach(float y in new[]{.2f,.43f}) Box(root,"Split rail",new Vector3(0,y,0),new Vector3(1.3f,.065f,.055f),"PierTimber");
            var brace=Box(root,"Diagonal brace",new Vector3(0,.31f,.04f),new Vector3(1.15f,.045f,.035f),"PierTimber");
            brace.transform.localRotation=Quaternion.Euler(0,0,11);
            Box(root,"Snow on upper rail",new Vector3(-.13f,.47f,0),new Vector3(.83f,.025f,.07f),"Snow");
            return Save(root,"YardFence");
        }
        public static GameObject Woodshed()
        {
            var root=new GameObject("Household firewood shelter");
            foreach(float x in new[]{-.5f,.5f}) foreach(float z in new[]{-.31f,.31f})
                Box(root,"Raised roof post",new Vector3(x,.44f,z),new Vector3(.07f,.88f,.07f),"PierTimber");
            foreach(float z in new[]{-.22f,.22f}) Box(root,"Timber skid",new Vector3(0,.075f,z),new Vector3(1.04f,.15f,.09f),"Foundation");
            for(int row=0;row<3;row++) for(int col=0;col<5-row%2;col++)
            {
                float x=-.39f+col*.19f+row%2*.075f;
                var log=Box(root,"Split firewood",new Vector3(x,.19f+row*.15f,.02f),new Vector3(.15f,.12f,.46f+(col%2)*.07f),"PierTimber");
                log.transform.localRotation=Quaternion.Euler(0,(col%3-1)*4,(row+col)%2*8-4);
            }
            var roof=Box(root,"Sloping sheet roof",new Vector3(0,.91f,0),new Vector3(1.23f,.055f,.87f),"RailIron");
            roof.transform.localRotation=Quaternion.Euler(-9,0,0);
            var snow=Box(root,"Broken snow cap",new Vector3(-.04f,.95f,.035f),new Vector3(1.12f,.035f,.68f),"Snow");
            snow.transform.localRotation=roof.transform.localRotation;
            return Save(root,"FirewoodShelter");
        }
        static GameObject Box(GameObject root,string name,Vector3 p,Vector3 size,string material)
            => SettlementCompositionBaker.Box(root.transform,name,p,size,Mat(material));
        static GameObject Save(GameObject root,string name)
        {
            string path=TerraceTownReview.Root+"/Modules/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            try { return existing ? existing : PrefabUtility.SaveAsPrefabAsset(root,path); }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
