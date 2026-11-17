using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Local art study at an observed mountain pass. It never saves the daily scene or changes its source profile.
    public static class RailTunnelSample
    {
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("此隧道样段仅供后台取景，不在用户编辑器里改写场景。");
            EditorSceneManager.OpenScene(File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;var prior=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var oldField=new RegionAtlasField(prior,p);
            const int lineId=8;const float centerArc=180,halfLength=9,depth=3.2f,ramp=22;
            var source=prior.RailLines().ElementAt(lineId);var line=plan.RailLines().ElementAt(lineId);var center=AtlasRailGeometry.At(source,centerArc);
            plan.Coordinates(center,out int region,out _,out _);float prefix=0;int changed=0;
            for(int i=0;i<line.Length;i++){
                if(i>0)prefix+=Vector3.Distance(source[i-1],source[i]);float d=Mathf.Abs(prefix-centerArc);
                if(d>=halfLength+ramp)continue;
                float weight=1-Mathf.SmoothStep(0,1,(d-halfLength)/ramp);line[i].y-=depth*weight;changed++;
            }
            var mid=center-Vector3.up*depth;var tangent=(AtlasRailGeometry.At(source,centerArc+1)-AtlasRailGeometry.At(source,centerArc-1)).normalized;
            plan.linePoles=plan.linePoles.Where(v=>AtlasTracePlanner.Horizontal(v.foot,center)>halfLength+ramp+5).ToArray();
            var field=new RegionAtlasField(plan,p);var cam=Camera.main;cam.cullingMask&=~(1<<31);
            string output="../../美术/地区远征-山口隧道样段/"+plan.worldId;Directory.CreateDirectory(output);
            var existing=world.initialRegions.FirstOrDefault(r=>r.index==region);if(existing!=null)existing.visual.SetActive(false);
            var root=new GameObject("山口隧道局部样段");
            try{
                var build=RegionAtlasVisuals.Build(plan,p,field.Generate(region),field,root.transform);while(build.MoveNext()){}
                var rock=new AtlasMesh();var lining=new AtlasMesh();var snow=new AtlasMesh();var trim=new AtlasMesh();
                var inner=new Vector3[19][];var outer=new Vector3[19][];
                for(int i=0;i<19;i++){
                    var rail=AtlasRailGeometry.At(source,centerArc-halfLength+i)-Vector3.up*depth;
                    var dir=AtlasRailGeometry.At(source,centerArc-halfLength+i+.25f)-AtlasRailGeometry.At(source,centerArc-halfLength+i-.25f);dir.y=0;dir.Normalize();var right=Vector3.Cross(Vector3.up,dir);
                    inner[i]=new[]{rail-right*1.4f-Vector3.up*.7f,rail-right*1.4f+Vector3.up*1.3f,rail-right*.8f+Vector3.up*2.2f,rail+right*.8f+Vector3.up*2.2f,rail+right*1.4f+Vector3.up*1.3f,rail+right*1.4f-Vector3.up*.7f};
                    outer[i]=new Vector3[6];float[] across={-6,-5,-2,2,5,6};
                    for(int k=0;k<6;k++){
                        var point=rail+right*across[k];float natural=oldField.HeightAt(point);
                        point.y=k==0||k==5?field.HeightAt(point)-.1f:Mathf.Max(rail.y+2.65f,natural);
                        outer[i][k]=point;
                    }
                    if(i>0)for(int k=0;k<5;k++){
                        // Inside faces point into the bore; outer top follows the original mountain surface.
                        lining.Quad(inner[i-1][k+1],inner[i][k+1],inner[i][k],inner[i-1][k]);
                        if(k==0||k==4)rock.Quad(outer[i-1][k+1],outer[i-1][k],outer[i][k],outer[i][k+1]);
                    }
                    if(i==0||i==18)for(int k=0;k<5;k++){
                        if(i==0)rock.Quad(inner[i][k+1],inner[i][k],outer[i][k],outer[i][k+1]);
                        else rock.Quad(inner[i][k],inner[i][k+1],outer[i][k+1],outer[i][k]);
                        // Discrete masonry voussoirs keep the six-sided mouth legible against the snow.
                        var a=inner[i][k];var b=inner[i][k+1];int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/.5f));
                        for(int n=0;n<count;n++){
                            var lo=Vector3.Lerp(a,b,(n+.03f)/count);var hi=Vector3.Lerp(a,b,(n+.97f)/count);
                            var outward=(lo+hi)*.5f-(rail+Vector3.up*.9f);outward-=dir*Vector3.Dot(outward,dir);outward.Normalize();
                            Beam(trim,lo+outward*.12f,hi+outward*.12f,.22f);
                        }
                    }
                }
                // Restore discrete hexagonal mountain caps above the hollow bore rather than a rectangular snow sheet.
                var axis=tangent;axis.y=0;axis.Normalize();var lateral=Vector3.Cross(Vector3.up,axis);
                for(int row=0;row<plan.cellRows;row++)for(int col=0;col<plan.cellColumns;col++){
                    var pos=plan.CellPosition(region,col,row,0);float along=Vector3.Dot(pos-center,axis),across=Vector3.Dot(pos-center,lateral);
                    if(Mathf.Abs(along)>halfLength+plan.hexRadius||Mathf.Abs(across)>6+plan.hexRadius)continue;
                    var polygon=new System.Collections.Generic.List<Vector3>();
                    for(int k=0;k<6;k++){float angle=(30+k*60)*Mathf.Deg2Rad;polygon.Add(pos+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*plan.hexRadius);}
                    Clip(axis,halfLength);Clip(-axis,halfLength);Clip(lateral,6);Clip(-lateral,6);if(polygon.Count<3)continue;
                    var baseRail=AtlasRailGeometry.At(source,centerArc+Mathf.Clamp(along,-halfLength,halfLength))-Vector3.up*depth;
                    float ceiling=baseRail.y+2.25f,top=Mathf.Max(oldField.HeightAt(pos),ceiling+.4f);
                    var centroid=polygon.Aggregate(Vector3.zero,(sum,v)=>sum+v)/polygon.Count;centroid.y=top;
                    for(int k=0;k<polygon.Count;k++){
                        var a=polygon[k];var b=polygon[(k+1)%polygon.Count];a.y=b.y=top;snow.Triangle(centroid,b,a);
                        var edge=(a+b)*.5f;float low=ceiling;
                        if(Mathf.Abs(Vector3.Dot(edge-center,lateral))>3)low=Mathf.Min(ceiling,field.HeightAt(edge)-.1f);
                        var ad=a;var bd=b;ad.y=bd.y=low;rock.Quad(a,b,bd,ad);
                    }
                    void Clip(Vector3 normal,float limit){
                        var result=new System.Collections.Generic.List<Vector3>();if(polygon.Count==0)return;
                        for(int j=0;j<polygon.Count;j++){
                            var a=polygon[j];var b=polygon[(j+1)%polygon.Count];float da=Vector3.Dot(a-center,normal)-limit,db=Vector3.Dot(b-center,normal)-limit;
                            if(da<=0)result.Add(a);if((da<=0)!=(db<=0))result.Add(Vector3.Lerp(a,b,da/(da-db)));
                        }polygon=result;
                    }
                }
                rock.Build("隧道岩肩与两端洞壁",root.transform,p.landscape.rock);snow.Build("原山口上方雪面",root.transform,p.landscape.snow);
                lining.Build("六边洞壁内衬",root.transform,p.landscape.railSteel);trim.Build("洞口分块石圈",root.transform,p.scenery.exposedRock);
                RegionSceneCapture.Frame(cam,center,22);RegionSceneCapture.Capture(cam,output+"/01-山口与两端.png");
                var mouth=AtlasRailGeometry.At(source,centerArc-halfLength)-Vector3.up*depth;
                cam.orthographic=true;cam.aspect=16f/9;cam.orthographicSize=5;cam.transform.position=mouth-tangent*13+Vector3.up*5;cam.transform.LookAt(mouth+Vector3.up*.8f);
                RegionSceneCapture.Capture(cam,output+"/02-六边洞口.png");
                // Static copies of the existing placeholder dimensions show the aperture scale, without train code.
                var cars=new AtlasMesh();var roofs=new AtlasMesh();
                for(int i=0;i<3;i++){
                    var at=AtlasRailGeometry.At(line,RegionAtlasPlan.ClosestArc(line,mouth)-1-i*1.8f);var rotation=Quaternion.LookRotation(tangent);
                    cars.Box(at+Vector3.up*.43f,new Vector3(.68f,.65f,1.45f),rotation);roofs.Box(at+Vector3.up*.79f,new Vector3(.72f,.08f,1.5f),rotation);
                }
                cars.Build("静态三节比例参照",root.transform,AssetDatabase.LoadAssetAtPath<Material>(RegionSceneCapture.Art+"/TrainBody.mat"));roofs.Build("参照车顶",root.transform,p.landscape.snow);
                cam.orthographicSize=7;cam.transform.position=mouth-tangent*10+Vector3.Cross(Vector3.up,tangent)*7+Vector3.up*7;cam.transform.LookAt(mouth+Vector3.up*.3f);
                RegionSceneCapture.Capture(cam,output+"/03-列车尺寸参照.png");
                File.WriteAllText(output+"/result.txt",$"{plan.worldId}\nART STUDY ONLY; line={lineId}; arc={centerArc}; region={region}; boreLength={halfLength*2}; lower={depth}; ramps={ramp}; changedRailVertices={changed}\nOriginal source plan/profile/daily scene untouched. Train copies are static dimensional references, not a driving test. Tunnel planning, shared roof/floor data, exploration rejection, pole handling and persistent migration are NOT integrated.\n");
                Debug.Log("TUNNEL_SAMPLE_COMPLETE "+output);
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);
            }
        }
        static void Beam(AtlasMesh mesh,Vector3 a,Vector3 b,float size)=>mesh.Box((a+b)*.5f,new Vector3(size,size,(a-b).magnitude),Quaternion.LookRotation(b-a));
    }
}
