using System;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class RegionJourneyMemory
    {
        public string worldId;public int version;public bool[] visited=new bool[2];public bool north=true,returning;
        public float progress;public bool hasJourney;
    }
    public sealed class RegionExpeditionWorld : MonoBehaviour
    {
        public RegionExpeditionProfile profile;
        public TextAsset document;
        public string worldId,curveFile;
        public bool persistJourney=true;
        RegionExpeditionPlan plan;
        public RegionJourneyMemory Memory{get;private set;}
        public RegionExpeditionPlan Plan => plan??(plan=JsonUtility.FromJson<RegionExpeditionPlan>(document.text));
        public string SavePath=>Path.Combine(Application.persistentDataPath,"RegionExpeditions",worldId+".json");
        void Awake(){LoadMemory();}
        public void LoadMemory()
        {
            if(!profile||!document||Plan.version!=RegionExpeditionProfile.GeneratorVersion)throw new InvalidOperationException("地区配方或生成版本缺失/不匹配。");
            Memory=new RegionJourneyMemory{worldId=worldId,version=Plan.version};
            if(persistJourney&&File.Exists(SavePath)){
                var saved=JsonUtility.FromJson<RegionJourneyMemory>(File.ReadAllText(SavePath));
                if(saved==null||saved.worldId!=worldId||saved.version!=Plan.version||saved.visited==null||saved.visited.Length!=Plan.regions.Length)
                    throw new InvalidDataException("地区存档不匹配，保留原文件，请选择新旅程。");
                Memory=saved;
            }
        }
        public void Visit(Vector3 position)
        {
            if(Plan.TryCell(position,out var region,out _))Memory.visited[region.index]=true;
        }
        public void Save()
        {
            if(!persistJourney||Memory==null)return;
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));var temporary=SavePath+".tmp";
            File.WriteAllText(temporary,JsonUtility.ToJson(Memory,true));
            if(File.Exists(SavePath))File.Replace(temporary,SavePath,SavePath+".bak");else File.Move(temporary,SavePath);
        }
        void OnApplicationQuit(){Save();}
    }
}
