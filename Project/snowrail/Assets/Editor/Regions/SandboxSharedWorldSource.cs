using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions {
 // The shared plan owns geography identity. Local import hashes only invalidate render caches.
 public static class SandboxSharedWorldSource {
  public const string Local="Assets/LocalSandboxDemo/Source";
  public const string Stamp=SandboxDemoPlayBuilder.Local+"/source-fingerprint.txt";
  const string CacheVersion="two-station-render-v1";
  public static SandboxDemoRouteProfile Config => AssetDatabase.LoadAssetAtPath<SandboxDemoRouteProfile>(SandboxDemoRouteProfile.AssetPath);
  public static RegionAtlasProfile Profile => AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(NetworkExpeditionSource.ProfilePath);

  public static RegionAtlasPlan Read(){
   var config=Config;var profile=Profile;
   if(!config||!config.sourcePlan||!profile||string.IsNullOrEmpty(config.sourceRecipeRevision))
    throw new InvalidDataException("缺少共享源世界、生成版本或网络配方；请同步完整两站源码资产。");
   string digest=Digest(config.sourcePlan.bytes);
   if(!string.Equals(digest,config.sourcePlanSha256,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("共享 Atlas.json 校验失败，请恢复与路线配方配套的数据；不会替换为本机旧世界。");
   var plan=JsonUtility.FromJson<RegionAtlasPlan>(config.sourcePlan.text);
   if(plan==null||plan.worldId!=config.sourceWorldId||plan.version!=RegionAtlasProfile.Version||plan.seed!=profile.seed||!plan.UsesRailNetwork)
    throw new InvalidDataException("共享源世界的身份、种子或版本与路线配方不匹配。");
   profile.Validate();return plan;
  }
  public static string Fingerprint(){
   Read();
   return Digest(Encoding.UTF8.GetBytes(CacheVersion+"\n"+Config.sourcePlanSha256+"\n"+Config.sourceRecipeRevision+"\n"+
    AssetDatabase.GetAssetDependencyHash(SandboxDemoRouteProfile.AssetPath)+"\n"+
    AssetDatabase.GetAssetDependencyHash(NetworkExpeditionSource.ProfilePath)+"\n"+
    AssetDatabase.GetAssetDependencyHash(SandboxSceneInstaller.Profile)));
  }
  public static bool CacheMatches()=>File.Exists(Stamp)&&File.ReadAllText(Stamp).Trim()==Fingerprint();
  public static void RequireCache(){if(!CacheMatches())throw new InvalidDataException("本机两站缓存与共享配方不匹配。退出 Play 后运行 Snowrail/沙盘/两站演示/重新生成本机内容；旧缓存不会自动替换源世界。");}
  public static void RecordCache()=>File.WriteAllText(Stamp,Fingerprint());
  public static void Prepare(Action ready){
   var plan=Read();var profile=Profile;
   using(var lease=new PcgGenerationAssetLease(profile))
    RegionAtlasScene.BuildSavedPlan(profile,plan,Local,"../../tmp/shared-world-build",()=>{
     SandboxSceneInstaller.SaveCurrentWorldCache(false);ready?.Invoke();
    },Fingerprint().Substring(0,12),false);
  }
  static string Digest(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");}
 }
}
