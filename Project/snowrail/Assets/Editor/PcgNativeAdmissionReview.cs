using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgNativeAdmissionReview
    {
        sealed class PendingOwner:IDisposable
        {
            public bool released;
            readonly IDisposable lease;
            public PendingOwner(IDisposable lease){this.lease=lease;}
            public void Dispose(){released=true;}
            public void Complete()=>lease.Dispose();
        }
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
            SessionState.SetBool("P1.NativeAdmissionReview",true);EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        static void Resume()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("P1.NativeAdmissionReview",false))return;
                SessionState.SetBool("P1.NativeAdmissionReview",false);Execute();
            };
        }
        static void Execute()
        {
            string output=Environment.GetEnvironmentVariable("P1_ADMISSION_REVIEW");
            var root=new GameObject("Admission boundary fixture");root.SetActive(false);
            var profile=ScriptableObject.CreateInstance<MapStreamingProfile>();
            var meshes=new List<Mesh>();var owners=new List<PendingOwner>();
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output))throw new Exception("Independent batch evidence required.");
                var stream=root.AddComponent<MapStreamController>();stream.profile=profile;profile.maxResidentChunks=3;
                var next=root.AddComponent<MapStreamChunk>();next.meshBytes=160000;
                stream.chunks=new MapStreamChunk[5];
                var field=typeof(MapStreamController).GetField("nativeReservations",BindingFlags.Instance|BindingFlags.NonPublic);
                object reservations=field.GetValue(stream);
                var reserve=reservations.GetType().GetMethod("TryReserve");
                var install=typeof(MapStreamChunk).GetMethod("Install",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(Mesh),typeof(IDisposable)},null);
                var admit=typeof(MapStreamController).GetMethod("ReserveCapacity",BindingFlags.Instance|BindingFlags.NonPublic);
                for(int i=0;i<5;i++)
                {
                    var go=new GameObject("Block "+i);go.transform.SetParent(root.transform);
                    var c=go.AddComponent<MapStreamChunk>();stream.chunks[i]=c;c.meshBytes=160000;
                    typeof(MapStreamChunk).GetProperty("LastNeeded").GetSetMethod(true).Invoke(c,new object[]{(float)i});
                    var mesh=new Mesh();meshes.Add(mesh);
                    if(i<2)
                    {
                        var lease=(IDisposable)reserve.Invoke(reservations,new object[]{160000L,3,1048576L});
                        if(lease==null)throw new Exception("Could not create reserved native fixture.");
                        var owner=new PendingOwner(lease);owners.Add(owner);install.Invoke(c,new object[]{mesh,owner});
                    }
                    else c.Install(mesh);
                }
                var selected=new HashSet<MapStreamChunk>{stream.chunks[2]};
                bool Fits(long budget,out int count,out long bytes)
                {
                    object[] args={next,selected,budget,0,0L};
                    bool answer=(bool)admit.Invoke(stream,args);count=(int)args[3];bytes=(long)args[4];return answer;
                }
                void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
                Require(!Fits(1048576,out int c0,out long b0),"Pending unloads must still prevent admission.");
                Require(owners.TrueForAll(o=>o.released)&&stream.NativeReservedCount==2&&stream.chunks[2].Resident&&c0==1&&b0==160000,"Incorrect pending or selected accounting.");
                foreach(var o in owners)o.Complete();
                Require(Fits(1048576,out c0,out b0)&&stream.NativeReservedCount==0&&c0==1,"Completed unload did not make capacity available.");
                var extra=new Mesh();meshes.Add(extra);stream.chunks[3].Install(extra);
                next.meshBytes=800000;
                Require(Fits(1048576,out c0,out b0)&&c0==1&&!stream.chunks[3].Resident&&stream.chunks[2].Resident,"Byte budget or external install not observed.");
                next.meshBytes=1000000;Require(!Fits(1048576,out c0,out b0)&&stream.chunks[2].Resident,"Selected chunk was evicted to force admission.");
                File.WriteAllText(Path.Combine(output,"verified.txt"),"PASS: actual chunk installs/releases; pending native unload leases remain charged, selected chunk retained, completed unload releases capacity, external install recounted, byte limit respected. Synthetic owners delay release deliberately; not a real AssetBundle timing or rendered performance test.");
                EditorApplication.Exit(0);
            }
            catch(Exception ex){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(1);}
            finally
            {
                foreach(var c in root.GetComponentsInChildren<MapStreamChunk>(true))c.Release();
                foreach(var o in owners)o.Complete();
                Object.DestroyImmediate(root);Object.DestroyImmediate(profile);
                foreach(var mesh in meshes)if(mesh)Object.DestroyImmediate(mesh);
            }
        }
    }
}
