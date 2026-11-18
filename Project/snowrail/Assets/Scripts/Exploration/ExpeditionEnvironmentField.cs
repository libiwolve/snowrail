using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public enum ExpeditionEnvironmentHabitat { Dry, Shore, GlacierWater, Reserve }

    /// <summary>Rendering-independent dimensions and habitat rules from the selected art library.</summary>
    public sealed class ExpeditionEnvironmentRule
    {
        public ExpeditionBiome Biome;
        public ExpeditionEnvironmentHabitat Habitat;
        public float Height, Aspect, Weight, Density;
    }

    public struct ExpeditionEnvironmentSpec
    {
        public int Entry;
        public float X, Z, Height, Width;
        public bool Flip;
    }

    /// <summary>Decorative placement only. Never changes terrain, heights, nodes or traversability.</summary>
    public static class ExpeditionEnvironmentField
    {
        public static List<ExpeditionEnvironmentSpec> Generate(ExpeditionMapPlan plan,
            ExpeditionEnvironmentRule[] rules, int attempts, int maximum, float gap)
        {
            var result = new List<ExpeditionEnvironmentSpec>();
            if (!plan.ContextDriven) return result;
            var rng = new Random(unchecked(plan.Seed ^ 0x3175A2D));
            var choices = new List<int>();
            var counts = new int[13];
            var areas = new float[13];
            float cellArea=plan.MapWidth*plan.MapLength/(plan.GridW*plan.GridH);
            for(int i=0;i<plan.Theme.Length;i++)
                if(plan.Theme[i]<13 && plan.HeightKnown[i]) areas[plan.Theme[i]]+=cellArea;
            int shoreCount=0,icebergCount=0;
            for (int n=0;n<attempts && result.Count<maximum;n++)
            {
                float x=(float)(rng.NextDouble()-.5)*plan.MapWidth;
                float z=(float)(rng.NextDouble()-.5)*plan.MapLength;
                choices.Clear(); float total=0;
                for (int i=0;i<rules.Length;i++)
                    if (rules[i].Weight>0 && AnchorMatches(plan,rules[i],x,z))
                    { choices.Add(i); total+=rules[i].Weight; }
                if (choices.Count==0) continue;
                float pick=(float)rng.NextDouble()*total;
                int selected=choices[choices.Count-1];
                foreach (int i in choices) { pick-=rules[i].Weight; if(pick<=0){selected=i;break;} }
                var rule=rules[selected];
                int biome=(int)plan.ThemeAt(x,z);
                if (counts[biome]>=(int)Math.Ceiling(areas[biome]*rule.Density)) continue;
                if(rule.Habitat==ExpeditionEnvironmentHabitat.Shore && shoreCount>=8) continue;
                if(rule.Habitat==ExpeditionEnvironmentHabitat.GlacierWater && icebergCount>=6) continue;
                float height=rule.Height*(.85f+(float)rng.NextDouble()*.3f);
                var item=new ExpeditionEnvironmentSpec { Entry=selected,X=x,Z=z,
                    Height=height,Width=height*rule.Aspect,Flip=rng.Next(2)==0 };
                if (!CanPlace(plan,rule,item)) continue;
                bool overlaps=false;
                foreach (var other in result)
                    if (Math.Abs(item.X-other.X)<(item.Width+other.Width)*.5f+gap
                        && item.Z<other.Z+other.Height+gap && item.Z+item.Height+gap>other.Z)
                    { overlaps=true;break; }
                if(!overlaps)
                {
                    result.Add(item);counts[biome]++;
                    if(rule.Habitat==ExpeditionEnvironmentHabitat.Shore) shoreCount++;
                    if(rule.Habitat==ExpeditionEnvironmentHabitat.GlacierWater) icebergCount++;
                }
            }
            return result;
        }

        static bool Known(ExpeditionMapPlan plan,float x,float z)
        {
            if(x < -plan.MapWidth*.5f || x>=plan.MapWidth*.5f || z < -plan.MapLength*.5f || z>=plan.MapLength*.5f) return false;
            int gx=(int)((x/plan.MapWidth+.5f)*plan.GridW), gy=(int)((z/plan.MapLength+.5f)*plan.GridH);
            int i=gy*plan.GridW+gx;
            return plan.Theme!=null && i<plan.Theme.Length && plan.Theme[i]!=(byte)ExpeditionBiome.Unknown
                && plan.HeightKnown!=null && i<plan.HeightKnown.Length && plan.HeightKnown[i];
        }

        static bool Near(ExpeditionMapPlan plan,float x,float z,ExpeditionBiome biome,float radius)
        {
            float step=Math.Max(.04f,Math.Min(plan.MapWidth/plan.GridW,plan.MapLength/plan.GridH));
            for(float dz=-radius;dz<=radius;dz+=step)
            for(float dx=-radius;dx<=radius;dx+=step)
                if(dx*dx+dz*dz<=radius*radius && Known(plan,x+dx,z+dz) && plan.ThemeAt(x+dx,z+dz)==biome) return true;
            return false;
        }

        public static bool AnchorMatches(ExpeditionMapPlan plan,ExpeditionEnvironmentRule rule,float x,float z)
        {
            if(!Known(plan,x,z)) return false;
            var biome=plan.ThemeAt(x,z);
            switch(rule.Habitat)
            {
                case ExpeditionEnvironmentHabitat.Reserve: return false;
                case ExpeditionEnvironmentHabitat.Shore:
                    return biome!=ExpeditionBiome.Water && biome!=ExpeditionBiome.Glacier
                        && biome!=ExpeditionBiome.WindRidge && biome!=ExpeditionBiome.Geothermal
                        && Near(plan,x,z,ExpeditionBiome.Water,.65f);
                case ExpeditionEnvironmentHabitat.GlacierWater:
                    return biome==ExpeditionBiome.Water && Near(plan,x,z,ExpeditionBiome.Glacier,1.8f);
                default: return biome==rule.Biome && biome!=ExpeditionBiome.Water;
            }
        }

        public static bool CanPlace(ExpeditionMapPlan plan,ExpeditionEnvironmentRule rule,ExpeditionEnvironmentSpec item)
        {
            if(!AnchorMatches(plan,rule,item.X,item.Z)) return false;
            float half=item.Width*.5f;
            if(!ExpeditionPropField.InBorder(plan,item.X,item.Z,half,item.Height,.3f)) return false;
            if(ExpeditionLandmarks.BlocksPropRect(plan.Landmarks,item.X,item.Z,half,item.Height)) return false;
            // Check the complete visual rectangle, including its interior, at sub-cell resolution.
            float step=Math.Max(.025f,Math.Min(plan.MapWidth/plan.GridW,plan.MapLength/plan.GridH)*.5f);
            int nx=Math.Max(1,(int)Math.Ceiling(item.Width/step));
            int nz=Math.Max(1,(int)Math.Ceiling(item.Height/step));
            var baseBiome=plan.ThemeAt(item.X,item.Z);
            for(int iz=0;iz<=nz;iz++)
            for(int ix=0;ix<=nx;ix++)
            {
                float x=item.X-half+item.Width*ix/nx,z=item.Z+item.Height*iz/nz;
                if(!Known(plan,x,z) || plan.ThemeAt(x,z)!=baseBiome) return false;
                if(!ExpeditionPropField.FreeOfNodes(plan,x,z,0,plan.Rules)
                    || !ExpeditionPropField.FreeOfCorridor(plan,x,z,0,plan.Rules)) return false;
            }
            return true;
        }
    }
}
