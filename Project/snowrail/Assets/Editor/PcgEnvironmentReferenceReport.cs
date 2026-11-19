using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    /// <summary>Read-only inspection of imported local assets, without opening or saving a scene.</summary>
    public static class PcgEnvironmentReferenceReport
    {
        public const string Output="Library/P1EnvironmentReferences";
        [InitializeOnLoadMethod]
        static void Pending()
        {
            if(!Application.isBatchMode && (File.Exists(Output+"/inspect.request") || File.Exists(Output+"/repair.request")))EditorApplication.update+=InspectWhenReady;
        }
        static void InspectWhenReady()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            if(File.Exists(Output+"/repair.request") && EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorApplication.update-=InspectWhenReady;
            if(File.Exists(Output+"/repair.request"))
            {
                File.Delete(Output+"/repair.request");
                try{PcgEnvironmentReferences.LoadVerified();Inspect();File.WriteAllText(Output+"/repaired.txt","PASS: existing environment imports restored; no scene changes.\n");}
                catch(Exception error){File.WriteAllText(Output+"/repaired.txt","FAIL\n"+error);Debug.LogException(error);Inspect();}
            }
            if(!File.Exists(Output+"/inspect.request"))return;
            File.Delete(Output+"/inspect.request");Inspect();
        }
        [MenuItem("Snowrail/沙盘表现/P1 长途地图/检查本地环境资源引用")]
        public static void Inspect()
        {
            Directory.CreateDirectory(Output);var text=new StringBuilder();
            text.AppendLine("UTC="+DateTime.UtcNow.ToString("O")+"; playing="+Application.isPlaying);
            foreach(string path in new[]{PcgWorldRailSurface.PrefabPath,PcgWorldEnvironment.Folder+"/Environment.prefab"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);text.AppendLine(path+"; loaded="+(bool)prefab);
                if(!prefab)continue;
                int count=0,missing=0;
                foreach(var stream in prefab.GetComponentsInChildren<MapStreamController>(true))
                foreach(var chunk in stream.chunks)
                {
                    count++;
                    if(!chunk){text.AppendLine(stream.name+": missing chunk #"+count);missing++;continue;}
                    var filter=chunk.GetComponent<MeshFilter>();
                    if(chunk.overview && chunk.material && filter && filter.sharedMesh)continue;
                    missing++;
                    text.AppendLine($"{stream.name}/{chunk.name}: overview={(bool)chunk.overview}; material={(bool)chunk.material}; filter={(bool)filter}; mesh={(bool)(filter && filter.sharedMesh)}; file={chunk.relativeFile}");
                    if(filter)
                    {
                        var property=new SerializedObject(filter).FindProperty("m_Mesh");
                        text.AppendLine("mesh reference instance="+property.objectReferenceInstanceIDValue);
                        string assetPath=PcgWorldEnvironment.Folder+"/Forest/"+chunk.name+"Overview.asset";
                        if(File.Exists(assetPath))
                        {
                            string guid=AssetDatabase.AssetPathToGUID(assetPath);
                            text.AppendLine("existing mesh path="+assetPath+"; GUID="+guid+"; resolved="+AssetDatabase.GUIDToAssetPath(guid));
                            string metaPath=assetPath+".meta";
                            if(File.Exists(metaPath))
                                foreach(string line in File.ReadLines(metaPath))
                                    if(line.StartsWith("guid:",StringComparison.Ordinal))text.AppendLine("disk "+line);
                            foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                            {
                                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out string assetGuid,out long localId);
                                text.AppendLine("loaded asset="+asset.name+"; type="+asset.GetType().Name+"; GUID="+assetGuid+"; localId="+localId);
                            }
                        }
                    }
                }
                text.AppendLine($"chunks={count}; missing={missing}");
            }
            File.WriteAllText(Output+"/references.txt",text.ToString());
            Debug.Log("P1 reference inspection saved: "+Output+"/references.txt");
        }
        public static void InspectBatch(){Inspect();EditorApplication.Exit(0);}
        public static void RepairBatch()
        {
            Directory.CreateDirectory(Output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Batch repair entry requires batch mode.");
                PcgEnvironmentReferences.LoadVerified();Inspect();
                File.WriteAllText(Output+"/repaired.txt","PASS: existing imports restored; no generation or scene save.\n");EditorApplication.Exit(0);
            }
            catch(Exception error){Inspect();File.WriteAllText(Output+"/repaired.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
