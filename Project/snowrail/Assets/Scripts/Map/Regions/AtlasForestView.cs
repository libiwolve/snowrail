using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Regions
{
    public static class AtlasForestView
    {
        public static GameObject Choose(RegionAtlasProfile profile,int biome,float random)
        {
            if(!profile.forest.enabledLayer){
                var common=profile.landscape.treeTemplates;
                return common[Mathf.Min(common.Length-1,(int)(random*common.Length))];
            }
            var template=profile.forest.Template(biome);var w=template.weights;
            float pick=random*(w.x+w.y+w.z);
            return template.prefabs[pick<w.x?0:pick<w.x+w.y?1:2];
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,int first,Transform root)
        {
            var batches=new Dictionary<Material,List<CombineInstance>>();var region=plan.regions[data.index];
            for(int row=first;row<Mathf.Min(first+16,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                var cell=data.cells[row*plan.cellColumns+col];if(!cell.tree)continue;
                int x=region.x*plan.cellColumns+col,z=region.z*plan.cellRows+row;
                float shape=RegionExpeditionGenerator.Random01(plan.seed,x,z,8);
                float size=RegionExpeditionGenerator.Random01(plan.seed,x,z,9);
                float turn=RegionExpeditionGenerator.Random01(plan.seed,x,z,10);
                var prefab=Choose(profile,cell.biome,shape);
                int windForm=AtlasWindEdge.Form(plan,data.index,cell,out float bearing);
                if(windForm!=0)prefab=windForm==1?profile.forest.windEdge.flagCedar:profile.forest.windEdge.brokenCrown;
                var filters=prefab.GetComponentsInChildren<MeshFilter>();Bounds bounds=default;bool has=false;
                foreach(var filter in filters){var b=filter.GetComponent<Renderer>().bounds;if(has)bounds.Encapsulate(b);else{bounds=b;has=true;}}
                float height=profile.forest.enabledLayer?profile.forest.Template(cell.biome).referenceHeight*Mathf.Lerp(profile.forest.heightRange.x,profile.forest.heightRange.y,size):3.2f+size*2;
                if(windForm!=0)height*=plan.windEdge.heightScale;
                float scale=height/Mathf.Max(.1f,bounds.size.y);var position=plan.CellPosition(data.index,col,row,cell.height);
                var matrix=Matrix4x4.TRS(position,Quaternion.Euler(0,windForm==0?turn*360:bearing,0),Vector3.one*scale)*Matrix4x4.Translate(new Vector3(0,-bounds.min.y,0));
                foreach(var filter in filters){var materials=filter.GetComponent<Renderer>().sharedMaterials;
                    for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++){
                        var mat=materials[Mathf.Min(sub,materials.Length-1)];if(!batches.TryGetValue(mat,out var list)){list=new List<CombineInstance>();batches[mat]=list;}
                        list.Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=sub,transform=matrix*prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                    }
                }
            }
            foreach(var batch in batches){var mesh=new Mesh{name="地区群落林带 "+first,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(batch.Value.ToArray(),true,true);mesh.RecalculateBounds();AtlasMesh.Attach("地区群落林带 "+first,root,batch.Key,mesh);}
        }
    }
}
