using System.Collections.Generic;
using System.Collections;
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
        {var task=BuildIncremental(plan,profile,data,first,root);while(task.MoveNext()){} }
        public static IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRegionData data,int first,Transform root,int rowCount=16)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            int span=profile.forest.BatchRows;
            var batches=new Dictionary<(Material material,int column,int row),List<CombineInstance>>();var region=plan.regions[data.index];
            var templates=new Dictionary<GameObject,(MeshFilter[] filters,Bounds bounds)>();
            for(int row=first;row<Mathf.Min(first+rowCount,plan.cellRows);row++)for(int col=0;col<plan.cellColumns;col++){
                if((col&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                var cell=data.cells[row*plan.cellColumns+col];if(!cell.tree)continue;
                int x=region.x*plan.cellColumns+col,z=region.z*plan.cellRows+row;
                float shape=RegionExpeditionGenerator.Random01(plan.seed,x,z,8);
                float size=RegionExpeditionGenerator.Random01(plan.seed,x,z,9);
                float turn=RegionExpeditionGenerator.Random01(plan.seed,x,z,10);
                var prefab=Choose(profile,cell.biome,shape);
                int windForm=AtlasWindEdge.Form(plan,data.index,cell,out float bearing);
                if(windForm!=0)prefab=windForm==1?profile.forest.windEdge.flagCedar:profile.forest.windEdge.brokenCrown;
                if(!templates.TryGetValue(prefab,out var template)){
                    var found=prefab.GetComponentsInChildren<MeshFilter>();Bounds box=default;bool has=false;
                    foreach(var filter in found){var b=filter.GetComponent<Renderer>().bounds;if(has)box.Encapsulate(b);else{box=b;has=true;}}
                    template=(found,box);templates.Add(prefab,template);
                }
                var filters=template.filters;var bounds=template.bounds;
                float height=profile.forest.enabledLayer?profile.forest.Template(cell.biome).referenceHeight*Mathf.Lerp(profile.forest.heightRange.x,profile.forest.heightRange.y,size):3.2f+size*2;
                if(windForm!=0)height*=plan.windEdge.heightScale;
                float scale=height/Mathf.Max(.1f,bounds.size.y);var position=plan.CellPosition(data.index,col,row,cell.height);
                var matrix=Matrix4x4.TRS(position,Quaternion.Euler(0,windForm==0?turn*360:bearing,0),Vector3.one*scale)*Matrix4x4.Translate(new Vector3(0,-bounds.min.y,0));
                foreach(var filter in filters){var materials=filter.GetComponent<Renderer>().sharedMaterials;
                    for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++){
                        var mat=materials[Mathf.Min(sub,materials.Length-1)];var key=(mat,col/span,row/span);
                        if(!batches.TryGetValue(key,out var list)){list=new List<CombineInstance>();batches[key]=list;}
                        list.Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=sub,transform=matrix*prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix});
                    }
                }
            }
            int budget=Mathf.Max(16000,profile.forest.combineVertexBudget);
            foreach(var batch in batches){
                int cursor=0,part=0;
                while(cursor<batch.Value.Count){
                    int start=cursor,vertices=0;
                    do{vertices+=batch.Value[cursor++].mesh.vertexCount;}
                    while(cursor<batch.Value.Count&&vertices+batch.Value[cursor].mesh.vertexCount<=budget);
                    yield return null;
                    var name="地区群落林带 "+batch.Key.column+","+batch.Key.row+" · "+part++;var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
                    mesh.CombineMeshes(batch.Value.GetRange(start,cursor-start).ToArray(),true,true);mesh.RecalculateBounds();AtlasMesh.Attach(name,root,batch.Key.material,mesh);
                }
            }
        }
    }
}
