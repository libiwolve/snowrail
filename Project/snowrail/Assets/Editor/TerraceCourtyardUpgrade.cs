using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>Explicit first-time sample upgrade; subsequent builds use the artist's saved recipe.</summary>
    public static class TerraceCourtyardUpgrade
    {
        [MenuItem("Snowrail/Art/为坡台暖院安装入户与院落样例（一次）")]
        public static void Build()
        {
            var recipe=AssetDatabase.LoadAssetAtPath<SettlementComposition>(TerraceTownReview.Root+"/TerraceComposition9445.asset");
            if (!recipe) throw new InvalidOperationException("先建立坡台暖院组合配方。");
            if (recipe.entrances == null || recipe.entrances.Length == 0)
            {
                var entries=new List<SettlementEntrance>();
                void Entry(string name,float yaw,float x,float z,float dx,float dz,float joinX,float joinZ)
                {
                    recipe.modules.Single(m=>m.name==name).yaw=yaw;
                    entries.Add(new SettlementEntrance{moduleName=name,threshold=new Vector3(x,.175f,z),
                        outward=new Vector2(dx,dz),laneJoin=new Vector2(joinX,joinZ)});
                }
                // Anchors measured from the outer edge of the imported stone doorstep, in normalized module space.
                Entry("North court house A",278,-.19306f,-1.46137f,-.11971f,-.99281f,-5,-4);
                Entry("North court house B",180,-.15932f,-1.48788f,-.09983f,-.995f,-3.5f,-4.8f);
                Entry("North court house C",168,.20802f,-1.58996f,.11971f,-.99281f,-1.1f,-4.7f);
                Entry("North court house D",88,.12652f,-1.53233f,.07991f,-.9968f,-1.1f,-4.7f);
                Entry("East lane tall house",85,.17429f,-1.63963f,.09983f,-.995f,2.2f,-2.5f);
                Entry("East lane small house",100,.15932f,-1.48788f,.09983f,-.995f,2.7f,-4.9f);
                Entry("East lane end house",95,.20203f,-1.53733f,.11971f,-.99281f,3.4f,-7.5f);
                recipe.entrances=entries.ToArray();
                var fence=TerraceCourtyardKit.Fence(); var shed=TerraceCourtyardKit.Woodshed();
                var modules=recipe.modules.ToList();
                void Prop(GameObject prefab,string name,float x,float z,float yaw,float scale=1)
                {
                    modules.Add(new SettlementModulePlacement{name=name,group="05 Household yard edges",prefab=prefab,
                        offset=new Vector3(x,0,z),yaw=yaw,scale=Vector3.one*scale,foundation=false,reserve=true,
                        groundSupportPoints=prefab==fence ? new[]{new Vector3(-.6f,.06f,0),new Vector3(.6f,.06f,0)} :
                            new[]{new Vector3(-.5f,.06f,-.31f),new Vector3(.5f,.06f,-.31f),new Vector3(-.5f,.06f,.31f),new Vector3(.5f,.06f,.31f)},
                        groundSupportMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/RiverbendTown/MapPilot12941/Materials/PierTimber.mat")});
                }
                Prop(fence,"West household wind fence",-7.45f,-4.9f,98);
                Prop(fence,"North B side fence",-4.7f,-6.35f,90);
                Prop(fence,"North D rear fence",2.65f,-5.1f,88);
                Prop(fence,"East tall house yard fence",4.2f,-.55f,-5);
                Prop(fence,"East tall house side fence",5.3f,-1.9f,85);
                Prop(fence,"East small house rear fence",5.7f,-5.25f,100);
                Prop(fence,"East end house wind fence",5.1f,-8.65f,5);
                Prop(shed,"North shared wood shelter",-2.1f,-6.8f,168,.75f);
                Prop(shed,"West household wood shelter",-7.6f,-3.6f,98,.72f);
                Prop(shed,"East household wood shelter",6.4f,-7.65f,95,.8f);
                recipe.modules=modules.ToArray();
                recipe.designNotes += "\n院落细化：七户真实石阶锚点接公共小路；住宅转向院内；短篱笆保留入口，三处防雪柴棚。属于美术，不推导玩法供暖产量。";
                EditorUtility.SetDirty(recipe); AssetDatabase.SaveAssets();
            }
            TerraceTownReview.Build();
        }
    }
}
