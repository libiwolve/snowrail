using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // Lives only in the comparison scene. Both arms use the same Player and route.
    [DefaultExecutionOrder(9000)]
    public sealed class MapUploadComparison : MonoBehaviour
    {
        public MapNativeChunkCatalog catalog;
        sealed class Watch { public MapStreamController layer; public MapStreamChunk chunk; public string prefix; public bool resident; }
        readonly List<Watch> targets=new List<Watch>();
        StreamWriter log;
        PcgTrainJourney journey;
        void Awake()
        {
            var args=Environment.GetCommandLineArgs();
            int arm=Array.IndexOf(args,"-p1UploadArm"),outDir=Array.IndexOf(args,"-journeyReport");
            if(arm<0){enabled=false;return;}
            if(Application.isEditor||arm+1>=args.Length||outDir<0||outDir+1>=args.Length)throw new ArgumentException("Standalone comparison needs an arm and output directory.");
            string mode=args[arm+1];if(mode!="original"&&mode!="native")throw new ArgumentException("Unknown comparison arm: "+mode);
            Directory.CreateDirectory(args[outDir+1]);
            foreach(var s in FindObjectsOfType<MapStreamController>())
            {
                if(s.profile.nativeMeshes!=catalog)continue;
                foreach(var c in s.chunks)if(catalog.Find(c.relativeFile)!=null)targets.Add(new Watch{layer=s,chunk=c,prefix=c.relativeFile+" / "});
                // These profiles are private copies saved only in the comparison scene.
                if(mode=="original")s.profile.nativeMeshes=null;
            }
            if(targets.Count!=catalog.entries.Length||targets.Count==0)throw new InvalidOperationException("Comparison catalog does not match scene.");
            journey=FindObjectOfType<PcgTrainJourney>();
            log=new StreamWriter(new FileStream(Path.Combine(args[outDir+1],"upload-arm.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
            log.WriteLine("frame,engineSeconds,headS,chunk,phase,stepMs");
            foreach(var w in targets)Record(w.chunk.relativeFile,mode,0);
            MapNativeChunkRead.Observed+=NativeEvent;
        }
        void NativeEvent(string key,string phase)=>Record(key,phase,0);
        void Record(string key,string phase,double ms)
        {
            if(log==null)return;
            float arc=journey&&journey.Convoy?journey.Convoy.Progress:-1;
            log.WriteLine(FormattableString.Invariant($"{Time.frameCount},{Time.realtimeSinceStartupAsDouble:F5},{arc:F4},{key},{phase},{ms:F5}"));
        }
        void LateUpdate()
        {
            foreach(var w in targets)
            {
                var stage=w.layer.LastUploadStepDescription;
                if(stage!=null&&stage.StartsWith(w.prefix,StringComparison.Ordinal))
                    Record(w.chunk.relativeFile,stage.Substring(w.prefix.Length).Split(';')[0],w.layer.LastUploadStepMilliseconds);
                if(w.resident==w.chunk.Resident)continue;
                w.resident=w.chunk.Resident;
                Record(w.chunk.relativeFile,!w.resident?"evicted":w.chunk.NativeRenderer?"resident-native":"resident-original",0);
            }
        }
        void OnDestroy(){MapNativeChunkRead.Observed-=NativeEvent;log?.Dispose();log=null;}
    }
}
