using System.Collections.Generic;
namespace Snowrail.Map.Regions
{
    public sealed class AtlasRouteNote
    {
        public int leg,choice;
        public string title,status;
    }
    // A read-only view of knowledge already stored by reports or the player's own journey.
    public static class AtlasRouteNotes
    {
        public static List<AtlasRouteNote> Read(RegionAtlasPlan plan,AtlasJourneyMemory memory){
            var notes=new List<AtlasRouteNote>();
            if(plan==null||memory?.knownRoutes==null)return notes;
            for(int leg=0;leg<plan.legs.Length;leg++)for(int choice=0;choice<3;choice++){
                if(!memory.knownRoutes.Contains(plan.legs[leg].id+":"+choice))continue;
                notes.Add(new AtlasRouteNote{leg=leg,choice=choice,title=AtlasRouteWayfinding.ChoiceName(plan,leg,choice),status=Status(plan.legs[leg].End(choice))});
            }
            return notes;
        }
        public static string Status(AtlasRouteEnd end)=>end==AtlasRouteEnd.Through?"可通往下一地区":
            end==AtlasRouteEnd.BrokenTrack?"断轨，不能穿越":"尽头支线，需原路返回";
    }
}
