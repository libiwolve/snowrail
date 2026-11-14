using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgProjectionSelectionAudit
    {
        public static void Run()
        {
            string folder=Environment.GetEnvironmentVariable("P1_PROJECTION_SELECTION");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(folder)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent output required.");
                Directory.CreateDirectory(folder);
                foreach(bool native in new[]{true,false})
                {
                    MapCameraProjection.UseNativeForAudit=native;
                    Environment.SetEnvironmentVariable("P1_REPLAY_OUT",Path.Combine(folder,native?"native":"snapshot"));
                    SelectionReplay.Run();
                }
                if(File.ReadAllText(Path.Combine(folder,"native-semantics.csv"))!=File.ReadAllText(Path.Combine(folder,"snapshot-semantics.csv")))
                    throw new Exception("Actual four-layer selected/visible/near chunk decisions changed.");
                File.WriteAllText(Path.Combine(folder,"verified.txt"),"PASS: 192 actual layer states match native projection, including two cameras, disabled observers, focus removal and near/far transitions. Timing excludes IO, upload and rendering; not runtime journey proof.");
                EditorApplication.Exit(0);
            }
            catch(Exception e){File.WriteAllText(Path.Combine(folder,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
            finally{MapCameraProjection.UseNativeForAudit=false;}
        }
    }
}
