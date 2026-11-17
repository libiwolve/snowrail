using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgEnvironmentGuidValidation
    {
        public static void Run()
        {
            const string output="Library/P1EnvironmentGuidValidation";
            const string meshPath=PcgWorldEnvironment.Folder+"/Forest/Forest0513Overview.asset";
            string metaPath=meshPath+".meta",prefabPath=PcgWorldEnvironment.Folder+"/Environment.prefab";
            byte[] original=null;Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
                var prefab=PcgEnvironmentReferences.LoadVerified();
                byte[] prefabBefore=File.ReadAllBytes(prefabPath),meshBefore=File.ReadAllBytes(meshPath);
                byte[] sceneBefore=File.ReadAllBytes(PcgLandmarkScene.ScenePath);
                original=File.ReadAllBytes(metaPath);string originalGuid=AssetDatabase.AssetPathToGUID(meshPath);
                string temporaryGuid=Guid.NewGuid().ToString("N");
                File.WriteAllText(metaPath,File.ReadAllText(metaPath).Replace(originalGuid,temporaryGuid));
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(prefabPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if(AssetDatabase.AssetPathToGUID(meshPath)!=temporaryGuid||PcgEnvironmentReferences.Missing(prefab).Length==0)
                    throw new Exception("Failed to reproduce unresolved prefab mesh GUID.");
                // Restore the correct on-disk metadata, leaving the imported database stale until recovery.
                DateTime importedTimestamp=File.GetLastWriteTimeUtc(metaPath);
                File.WriteAllBytes(metaPath,original);
                File.SetLastWriteTimeUtc(metaPath,importedTimestamp);
                if(AssetDatabase.AssetPathToGUID(meshPath)!=temporaryGuid)throw new Exception("Stale GUID control not established.");
                File.WriteAllText(output+"/control.txt","Disk GUID="+originalGuid+"; imported GUID="+temporaryGuid+"\n"+string.Join("\n",PcgEnvironmentReferences.Missing(prefab)));
                var restored=PcgEnvironmentReferences.LoadVerified();
                if(AssetDatabase.AssetPathToGUID(meshPath)!=originalGuid||PcgEnvironmentReferences.Missing(restored).Length!=0)
                    throw new Exception("GUID refresh did not restore references.");
                if(!File.ReadAllBytes(prefabPath).SequenceEqual(prefabBefore)||!File.ReadAllBytes(meshPath).SequenceEqual(meshBefore)||
                    !File.ReadAllBytes(metaPath).SequenceEqual(original)||!File.ReadAllBytes(PcgLandmarkScene.ScenePath).SequenceEqual(sceneBefore))
                    throw new Exception("Recovery changed source bytes.");
                File.WriteAllText(output+"/verified.txt","PASS: stale imported GUID differs from correct disk metadata with preserved imported timestamp; missing mesh detected; recovery restores exact original GUID and every environment reference; prefab/mesh/meta/daily scene bytes unchanged.\n");
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);}
            finally
            {
                if(original!=null){File.WriteAllBytes(metaPath,original);AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);}
            }
            EditorApplication.Exit(File.ReadAllText(output+"/verified.txt").StartsWith("PASS")?0:1);
        }
    }
}
