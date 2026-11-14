using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgMountainGuideReview
    {
        [Serializable] sealed class Input {public Vector3[] points;public int[] triangles;}
        const string AssetPath="Assets/Settings/ArtGuides/ValleyMassif.asset";
        public static void Run()
        {
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                var args=Environment.GetCommandLineArgs();int pos=Array.IndexOf(args,"-massifReview");
                if(pos<0||pos+1>=args.Length)throw new Exception("Review folder required.");
                string output=args[pos+1];
                var saved=AssetDatabase.LoadAssetAtPath<MountainArtGuide>(AssetPath);
                bool created=!saved,import=args.Contains("-importMountainGuide");
                // Validate a detached candidate against its reference before changing the asset.
                var guide=saved?(import?Object.Instantiate(saved):saved):ScriptableObject.CreateInstance<MountainArtGuide>();
                if(created||import)
                {
                    var input=JsonUtility.FromJson<Input>(File.ReadAllText(Path.Combine(output,"guide-input.json")));
                    guide.points=input.points;guide.triangles=input.triangles;
                }
                if(guide.samples!=361||guide.spacing!=1)throw new Exception("This fixed-camera review requires 361 samples at one metre spacing.");
                var actual=MountainArtGuideRaster.Generate(guide);
                var again=MountainArtGuideRaster.Generate(guide);
                if(!actual.SequenceEqual(again))throw new Exception("Guide generation is not deterministic.");
                float maxError=0;
                using(var reader=new BinaryReader(File.OpenRead(Path.Combine(output,"reference.f32"))))
                {
                    if(reader.ReadInt32()!=guide.samples||reader.ReadInt32()!=guide.samples)throw new Exception("Reference dimensions differ.");
                    foreach(float h in actual)maxError=Mathf.Max(maxError,Mathf.Abs(h-reader.ReadSingle()));
                    if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new Exception("Reference size differs.");
                }
                if(maxError>.0001f)throw new Exception("Guide differs from reviewed source: "+maxError);
                if(created)
                {
                    if(!AssetDatabase.IsValidFolder("Assets/Settings/ArtGuides"))AssetDatabase.CreateFolder("Assets/Settings","ArtGuides");
                    AssetDatabase.CreateAsset(guide,AssetPath);
                }
                else if(import)
                {
                    guide.name=saved.name;
                    EditorUtility.CopySerialized(guide,saved);Object.DestroyImmediate(guide);guide=saved;
                    EditorUtility.SetDirty(guide);
                }
                if(created||import)AssetDatabase.SaveAssets();
                string before=File.ReadAllText(AssetPath);
                AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceUpdate);
                guide=AssetDatabase.LoadAssetAtPath<MountainArtGuide>(AssetPath);
                if(!actual.SequenceEqual(MountainArtGuideRaster.Generate(guide)))throw new Exception("Saved guide differs after reimport.");
                if(File.ReadAllText(AssetPath)!=before)throw new Exception("Generation mutated the saved guide.");
                MountainArtGuideRaster.Write(Path.Combine(output,"original.f32"),guide.samples,actual);
                File.WriteAllText(Path.Combine(output,"guide-verified.txt"),$"PASS: saved SO {(created?"created":import?"updated":"reopened")}; {actual.Length} samples compare to Python reference, max error {maxError:R}m; repeat and saved reimport identical; generation leaves asset unchanged. No authoritative map edits.\n");
                PcgMassifFieldReview.Run();
            }
            catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
