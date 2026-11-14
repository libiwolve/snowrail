using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.ArtTools
{
    public static class PcgSceneOrganizationValidation
    {
        public static void Run()
        {
            const string output="Library/P1SceneOrganization";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                string[] names={"P1TerrainReviewLocal","P1EnvironmentLocal","P1TrainJourneyLocal"};
                var original=names.ToDictionary(name=>name,name=>File.ReadAllBytes("Assets/Scenes/"+name+".unity"));
                var meta=names.ToDictionary(name=>name,name=>File.ReadAllBytes("Assets/Scenes/"+name+".unity.meta"));
                byte[] dressed=File.ReadAllBytes(PcgLandmarkScene.ScenePath);
                PcgLocalScenePaths.Ensure();PcgLocalScenePaths.Ensure();
                foreach(string name in names)
                {
                    string newPath=PcgLocalScenePaths.BuildStages+"/"+name+".unity";
                    if(File.Exists("Assets/Scenes/"+name+".unity") || !original[name].SequenceEqual(File.ReadAllBytes(newPath)) || !meta[name].SequenceEqual(File.ReadAllBytes(newPath+".meta")))
                        throw new Exception("Intermediate scene migration changed bytes or left old entry: "+name);
                }
                PcgWorldEnvironment.VerifyExisting();PcgLandmarkScene.OpenCurrent();
                if(EditorSceneManager.GetActiveScene().path!=PcgLandmarkScene.ScenePath || UnityEngine.SceneManagement.SceneManager.sceneCount!=1 || !dressed.SequenceEqual(File.ReadAllBytes(PcgLandmarkScene.ScenePath)))
                    throw new Exception("Daily entry changed or did not reopen alone.");
                File.WriteAllText(output+"/verified.txt","PASS: three intermediate scenes migrated with unchanged scene/meta bytes; repeated migration is a no-op; actual environment references and source identity verified; daily dressed scene reopened alone with unchanged saved bytes.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
    }
}
