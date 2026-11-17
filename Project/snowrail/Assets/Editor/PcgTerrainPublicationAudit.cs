using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgTerrainPublicationAudit
    {
        [Serializable] sealed class State {public string fixture,backup,sceneHash;}
        const string Operation="publication-audit";
        public static void Stage()=>Run(false);
        public static void Recover()=>Run(true);
        static void Run(bool recover)
        {
            string output=Environment.GetEnvironmentVariable("P1_PUBLICATION_AUDIT");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent publication audit required.");
                Directory.CreateDirectory(output);
                if(!recover)
                {
                    string fixture="Library/PublicationAudit-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(fixture);
                    File.Copy("Assets/StreamingAssets/WildernessChunks/P1SharedSurface/Terrain0000.bytes",fixture+"/terrain.bytes");
                    File.Copy(PcgLandmarkScene.ScenePath,fixture+"/scene.unity");File.Copy(PcgLandmarkScene.ScenePath+".meta",fixture+"/scene.unity.meta");
                    File.Copy("Assets/Settings/ArtGuides/P1ProtectedSurface.asset",fixture+"/surface.asset");
                    PcgGenerationFingerprint.SaveNew(output+"/baseline.json",PcgGenerationFingerprint.FromFiles(Directory.GetFiles(fixture)));
                    var publication=PcgTerrainPublication.Begin(Operation,new[]{fixture+"/terrain.bytes",fixture+"/scene.unity",fixture+"/surface.asset",fixture+"/manifest.json"});
                    var state=new State{fixture=fixture,backup=publication.BackupFolder,sceneHash=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)};
                    File.WriteAllText(output+"/state.json",JsonUtility.ToJson(state,true));
                    File.WriteAllText(fixture+"/terrain.bytes","INTERRUPTED COPY");File.WriteAllText(fixture+"/scene.unity","INTERRUPTED SCENE");
                    File.WriteAllText(fixture+"/manifest.json","PARTIAL MANIFEST");File.WriteAllText(fixture+"/manifest.json.meta","PARTIAL META");
                    File.WriteAllText(output+"/staged.txt","Exited before commit after replacing real terrain/scene copies and creating a previously absent manifest/meta. Actual daily scene untouched.");
                }
                else
                {
                    var state=JsonUtility.FromJson<State>(File.ReadAllText(output+"/state.json"));
                    string fixture=state.fixture,backup=state.backup;
                    // A user's intervening change must remain available in the saved
                    // interrupted snapshot, even when rollback restores the old version.
                    File.WriteAllText(fixture+"/surface.asset","INTERVENING EDIT");
                    var interrupted=PcgGenerationFingerprint.FromFiles(Directory.GetFiles(fixture));
                    Reject(()=>PcgSavedWorldScene.Open());
                    Reject(()=>PcgTerrainPublication.Begin("another-publication",new[]{fixture+"/terrain.bytes"}));
                    string journal=backup+"/before.json",text=File.ReadAllText(journal);File.AppendAllText(journal,"corrupt");
                    Reject(()=>PcgTerrainPublication.Recover(Operation));PcgGenerationFingerprint.VerifyFiles(interrupted);File.WriteAllText(journal,text);
                    string first=Directory.GetFiles(backup+"/before").First();byte[] original=File.ReadAllBytes(first);File.WriteAllText(first,"corrupt backup");
                    Reject(()=>PcgTerrainPublication.Recover(Operation));PcgGenerationFingerprint.VerifyFiles(interrupted);File.WriteAllBytes(first,original);
                    if(!PcgTerrainPublication.Recover(Operation))throw new Exception("Fresh process did not recover interrupted publication.");
                    PcgGenerationFingerprint.VerifyFiles(PcgGenerationFingerprint.Read(output+"/baseline.json"));
                    if(File.Exists(fixture+"/manifest.json")||File.Exists(fixture+"/manifest.json.meta"))throw new Exception("Previously absent outputs survived rollback.");
                    if(!Directory.GetDirectories(backup,"interrupted-*").SelectMany(d=>Directory.GetFiles(d)).Any(p=>File.ReadAllText(p)=="INTERVENING EDIT"))throw new Exception("Intervening edits were not preserved.");
                    if(PcgTerrainPublication.Recover(Operation))throw new Exception("Completed rollback repeated.");
                    var committed=PcgTerrainPublication.Begin(Operation,new[]{fixture+"/terrain.bytes",fixture+"/scene.unity",fixture+"/manifest.json"});
                    File.WriteAllText(fixture+"/manifest.json","COMPLETE");committed.Commit();
                    if(PcgTerrainPublication.Recover(Operation)||File.ReadAllText(fixture+"/manifest.json")!="COMPLETE")throw new Exception("Committed output was rolled back.");
                    Reject(()=>PcgTerrainPublication.Begin("invalid-path",new[]{"../outside-publication-target"}));
                    string opened=PcgSavedWorldScene.Open();File.WriteAllText(output+"/opened.txt",opened);
                    if(PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath)!=state.sceneHash)throw new Exception("Daily scene changed.");
                    File.WriteAllText(output+"/verified.txt","PASS: separate Editor process recovered an intentionally uncommitted publication of real saved terrain/scene copies; original content/meta exact; absent manifest/meta removed; intervening edits archived. Corrupt journal, corrupt backup and competing publication rejected before any restore. Repeat rollback no-op; committed publication retained; outside-project path rejected. Actual daily scene unchanged. Tests publication mechanism, not whole-map generation or arbitrary power-loss atomicity.");
                }
                EditorApplication.Exit(0);
            }
            catch(Exception e){if(!string.IsNullOrEmpty(output))File.WriteAllText(output+"/failure.txt",e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Reject(Action action)
        {try{action();}catch(Exception e)when(e is IOException||e is InvalidDataException){return;}throw new Exception("Expected publication rejection.");}
    }
}
