using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    // A reference surface for art review only. Does not modify MapData or scenes.
    public static class MountainArtGuideRaster
    {
        [MenuItem("Snowrail/美术参考/导出选中山群控制面")]
        static void ExportSelected()
        {
            var guide=Selection.activeObject as MountainArtGuide;
            if(!guide)throw new InvalidOperationException("请先选择山群美术参考配置。");
            var data=Generate(guide);
            string path=EditorUtility.SaveFilePanel("导出米制高度场","",guide.name+".f32","f32");
            if(!string.IsNullOrEmpty(path))Write(path,guide.samples,data);
        }

        public static float[] Generate(MountainArtGuide guide)
        {
            if(!guide||guide.samples<2||guide.samples>1025||!Finite(guide.spacing)||guide.spacing<=0
                ||!Finite(guide.peakHeight)||guide.peakHeight<=0||!Finite(guide.smoothingSigma)||guide.smoothingSigma<0
                ||guide.smoothingRadius<0||guide.smoothingRadius>16||guide.points==null||guide.points.Length<3
                ||guide.triangles==null||guide.triangles.Length==0||guide.triangles.Length%3!=0)
                throw new InvalidDataException("山群控制面配置缺失或尺寸无效。");
            int size=guide.samples;double spacing=guide.spacing,extent=(size-1)*spacing;
            if(guide.points.Any(p=>!Finite(p.x)||!Finite(p.y)||!Finite(p.z)||p.x<0||p.z<0||p.x>extent||p.z>extent||p.y<0)
                ||guide.triangles.Any(i=>i<0||i>=guide.points.Length))throw new InvalidDataException("控制点或三角索引越界。");
            var field=new double[size*size];var covered=new bool[field.Length];
            for(int i=0;i<guide.triangles.Length;i+=3)
            {
                var a=guide.points[guide.triangles[i]];var b=guide.points[guide.triangles[i+1]];var c=guide.points[guide.triangles[i+2]];
                double ux=b.x-a.x,uz=b.z-a.z,vx=c.x-a.x,vz=c.z-a.z,det=ux*vz-vx*uz;
                if(det<=1e-6)throw new InvalidDataException("控制面翻折或退化。");
                int x0=(int)Math.Floor(Math.Min(a.x,Math.Min(b.x,c.x))/spacing),x1=(int)Math.Ceiling(Math.Max(a.x,Math.Max(b.x,c.x))/spacing);
                int z0=(int)Math.Floor(Math.Min(a.z,Math.Min(b.z,c.z))/spacing),z1=(int)Math.Ceiling(Math.Max(a.z,Math.Max(b.z,c.z))/spacing);
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                {
                    double dx=x*spacing-a.x,dz=z*spacing-a.z;
                    double s=(dx*vz-dz*vx)/det,t=(dz*ux-dx*uz)/det;
                    if(s< -1e-9||t< -1e-9||s+t>1+1e-9)continue;
                    int index=z*size+x;
                    if(s>1e-8&&t>1e-8&&s+t<1-1e-8){if(covered[index])throw new InvalidDataException("控制面存在重叠采样。");covered[index]=true;}
                    field[index]=a.y+s*(b.y-a.y)+t*(c.y-a.y);
                }
            }
            int radius=guide.smoothingRadius;
            if(guide.smoothingSigma>0&&radius>0)
            {
                var taps=new double[radius*2+1];double total=0;
                for(int k=-radius;k<=radius;k++){double d=k*spacing/guide.smoothingSigma;taps[k+radius]=Math.Exp(-.5*d*d);total+=taps[k+radius];}
                for(int k=0;k<taps.Length;k++)taps[k]/=total;
                for(int axis=0;axis<2;axis++)
                {
                    var next=new double[field.Length];
                    for(int z=0;z<size;z++)for(int x=0;x<size;x++)for(int k=-radius;k<=radius;k++)
                    {
                        int nx=axis==1?x+k:x,nz=axis==0?z+k:z;
                        if(nx>=0&&nz>=0&&nx<size&&nz<size)next[z*size+x]+=field[nz*size+nx]*taps[k+radius];
                    }
                    field=next;
                }
            }
            double max=field.Max();if(max<=0)throw new InvalidDataException("控制面没有有效山体。");
            return field.Select(h=>(float)(Math.Max(0,h)*guide.peakHeight/max)).ToArray();
        }
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static void Write(string path,int size,float[] field)
        {
            using(var writer=new BinaryWriter(File.Create(path))){writer.Write(size);writer.Write(size);foreach(float h in field)writer.Write(h);}
        }
    }
}
