using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Editor generation only: align the centres of crossing steel rails while
 // preserving the first through curve and all endpoint positions/tangents.
 // This does not establish clearance of the full rail strip or sleepers.
 public static class AtlasJunctionRailHeight {
  const int Modes=6;
  sealed class Crossing { public double[] row;public double difference; }
  public static void Align(AtlasRailJunction junction,float maximumGrade){
   if(junction.turns.Length!=3)throw new ArgumentException("接轨高度修整需要三条连接曲线。");
   var lines=junction.turns.Select(t=>(Vector3[])t.points.Clone()).ToArray();
   var basis=lines.Select(Basis).ToArray();var constraints=new List<Crossing>();
   for(int a=0;a<lines.Length;a++)for(int b=a+1;b<lines.Length;b++){
    var aa=lines[a];var bb=lines[b];var ra=Sides(aa);var rb=Sides(bb);
    var shared=new[]{aa[0],aa.Last()}.Where(p=>new[]{bb[0],bb.Last()}.Any(q=>Vector3.Distance(p,q)<.001f)).ToArray();
    foreach(float sa in new[]{-.38f,.38f})foreach(float sb in new[]{-.38f,.38f})
     for(int i=1;i<aa.Length;i++)for(int k=1;k<bb.Length;k++){
      if(!Intersection(aa[i-1]+ra[i-1]*sa,aa[i]+ra[i]*sa,bb[k-1]+rb[k-1]*sb,bb[k]+rb[k]*sb,out double t,out double u))continue;
      var p=Vector3.LerpUnclamped(aa[i-1]+ra[i-1]*sa,aa[i]+ra[i]*sa,(float)t);
      if(shared.Any(q=>SandboxDemoRouteBuilder.Flat(p,q)<.65f))continue;
      var row=new double[Modes*2];
      if(a>0)for(int mode=0;mode<Modes;mode++)row[(a-1)*Modes+mode]+=(1-t)*basis[a][i-1,mode]+t*basis[a][i,mode];
      if(b>0)for(int mode=0;mode<Modes;mode++)row[(b-1)*Modes+mode]-=(1-u)*basis[b][k-1,mode]+u*basis[b][k,mode];
      double difference=(1-u)*bb[k-1].y+u*bb[k].y-(1-t)*aa[i-1].y-t*aa[i].y;
      if(!constraints.Any(c=>Squared(c.row,row)<1e-12))constraints.Add(new Crossing{row=row,difference=difference});
     }
   }
   if(constraints.Count==0)return;
   var matrix=new double[constraints.Count,constraints.Count];var rhs=new double[constraints.Count];
   for(int i=0;i<rhs.Length;i++){rhs[i]=constraints[i].difference;for(int k=0;k<rhs.Length;k++)matrix[i,k]=Dot(constraints[i].row,constraints[k].row);}
   var multipliers=Solve(matrix,rhs);var coefficients=new double[Modes*2];
   for(int i=0;i<rhs.Length;i++)for(int k=0;k<coefficients.Length;k++)coefficients[k]+=constraints[i].row[k]*multipliers[i];
   if(constraints.Any(c=>Math.Abs(Dot(c.row,coefficients)-c.difference)>.0001))throw new InvalidOperationException("道岔轨心接缝高度未收敛。");
   for(int i=1;i<lines.Length;i++)for(int k=1;k<lines[i].Length-1;k++){
    double delta=0;for(int mode=0;mode<Modes;mode++)delta+=basis[i][k,mode]*coefficients[(i-1)*Modes+mode];
    lines[i][k].y+=(float)delta;
   }
   foreach(var line in lines)for(int k=1;k<line.Length;k++)
    if(Mathf.Abs(line[k].y-line[k-1].y)>SandboxDemoRouteBuilder.Flat(line[k],line[k-1])*maximumGrade+.00001f)
     throw new InvalidOperationException("道岔接缝修整超出原线路坡度上限。");
   // Publish only a complete accepted result; failure leaves the junction intact.
   for(int i=1;i<lines.Length;i++)junction.turns[i].points=lines[i];
  }
  static double[,] Basis(Vector3[] line){
   var distance=new double[line.Length];for(int i=1;i<line.Length;i++)distance[i]=distance[i-1]+SandboxDemoRouteBuilder.Flat(line[i-1],line[i]);
   if(distance.Last()<.001)throw new ArgumentException("连接曲线没有长度。");
   var result=new double[line.Length,Modes];for(int i=1;i<line.Length-1;i++){
    double t=distance[i]/distance.Last(),s=Math.Sin(Math.PI*t);
    for(int mode=0;mode<Modes;mode++)result[i,mode]=s*s*Math.Cos(mode*Math.PI*t)/((mode+1)*(mode+1));
   }return result;
  }
  static Vector3[] Sides(Vector3[] line){
   Vector3 Side(Vector3 d)=>Vector3.Cross(Vector3.up,d).normalized;
   var result=new Vector3[line.Length];result[0]=Side(line[1]-line[0]);result[line.Length-1]=Side(line.Last()-line[line.Length-2]);
   for(int i=1;i<line.Length-1;i++){var a=Side(line[i]-line[i-1]);var b=Side(line[i+1]-line[i]);var mid=(a+b).normalized;result[i]=mid/Mathf.Max(.5f,Vector3.Dot(mid,b));}return result;
  }
  static bool Intersection(Vector3 a,Vector3 b,Vector3 c,Vector3 d,out double t,out double u){
   double ax=b.x-a.x,az=b.z-a.z,bx=d.x-c.x,bz=d.z-c.z,dx=c.x-a.x,dz=c.z-a.z,den=ax*bz-az*bx;t=u=0;
   if(Math.Abs(den)<1e-10)return false;t=(dx*bz-dz*bx)/den;u=(dx*az-dz*ax)/den;
   return t>=0&&t<=1&&u>=0&&u<=1;
  }
  static double Dot(double[] a,double[] b){double sum=0;for(int i=0;i<a.Length;i++)sum+=a[i]*b[i];return sum;}
  static double Squared(double[] a,double[] b){double sum=0;for(int i=0;i<a.Length;i++){double d=a[i]-b[i];sum+=d*d;}return sum;}
  static double[] Solve(double[,] a,double[] b){
   int n=b.Length;
   for(int c=0;c<n;c++){
    int pivot=c;for(int r=c+1;r<n;r++)if(Math.Abs(a[r,c])>Math.Abs(a[pivot,c]))pivot=r;
    if(Math.Abs(a[pivot,c])<1e-12)throw new InvalidOperationException("接轨约束重复或不足，不能安装候选。");
    for(int k=c;k<n;k++){double value=a[c,k];a[c,k]=a[pivot,k];a[pivot,k]=value;}double rhs=b[c];b[c]=b[pivot];b[pivot]=rhs;
    double scale=a[c,c];for(int k=c;k<n;k++)a[c,k]/=scale;b[c]/=scale;
    for(int r=0;r<n;r++)if(r!=c){double factor=a[r,c];for(int k=c;k<n;k++)a[r,k]-=factor*a[c,k];b[r]-=factor*b[c];}
   }return b;
  }
 }
}
