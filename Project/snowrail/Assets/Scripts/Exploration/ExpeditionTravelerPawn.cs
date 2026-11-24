using UnityEngine;

namespace Snowrail.Exploration
{
    // Foot pivot and a separate visual child keep a future authored prefab replaceable.
    public sealed class ExpeditionTravelerPawn : MonoBehaviour
    {
        Material coat, trim, face;
        public static GameObject Create()
        {
            var root = new GameObject("TravelerPawn");
            root.AddComponent<ExpeditionTravelerPawn>().Build();
            return root;
        }
        void Build()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            coat = new Material(shader) { color = new Color(.19f,.29f,.34f) };
            trim = new Material(shader) { color = new Color(.55f,.49f,.36f) };
            face = new Material(shader) { color = new Color(.64f,.67f,.64f) };
            Part("Round base",PrimitiveType.Cylinder,new Vector3(0,.07f,0),new Vector3(.74f,.07f,.74f),trim);
            Part("Winter coat",PrimitiveType.Capsule,new Vector3(0,.49f,0),new Vector3(.47f,.36f,.38f),coat);
            Part("Hood",PrimitiveType.Sphere,new Vector3(0,.94f,0),new Vector3(.47f,.46f,.43f),coat);
            Part("Face",PrimitiveType.Sphere,new Vector3(0,.94f,-.17f),new Vector3(.24f,.24f,.12f),face);
            Part("Scarf",PrimitiveType.Cube,new Vector3(0,.75f,-.08f),new Vector3(.38f,.13f,.31f),trim);
            Part("Pack",PrimitiveType.Cube,new Vector3(0,.52f,.22f),new Vector3(.33f,.4f,.17f),trim);
        }
        void Part(string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var p=GameObject.CreatePrimitive(type); p.name=name; p.transform.SetParent(transform,false);
            p.transform.localPosition=position; p.transform.localScale=scale;
            p.GetComponent<Renderer>().sharedMaterial=material;
            var collider=p.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
        }
        void OnDestroy() { Destroy(coat); Destroy(trim); Destroy(face); }
    }
}
