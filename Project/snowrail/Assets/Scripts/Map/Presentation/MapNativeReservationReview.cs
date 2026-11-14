#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    public static class MapNativeReservationReview
    {
        static MapMeshReservations budget;
        static MapNativeChunkCatalog.Entry first,second;
        static MapNativeChunkRead request;
        static Mesh mesh;
        static int state,checks;
        static string output;
        static double start;
        static bool unloadObserved;
        static void Require(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        static IDisposable Lease(MapNativeChunkCatalog.Entry entry)=>budget.TryReserve(entry.meshBytes,1,first.meshBytes+second.meshBytes);
        public static void Run()
        {
            try{
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required");
                output=Environment.GetEnvironmentVariable("P1_RESERVATION_REVIEW");
                MapNativeChunkRead.Observed+=OnRead;
                var catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>("Assets/Settings/LongJourneyP1/P1NativeMeshes.asset");
                first=catalog.entries[0];second=catalog.entries[1];budget=new MapMeshReservations();
                var lease=Lease(first);Require(lease!=null,"Initial reservation");
                request=MapNativeChunkRead.TryStart(first,lease);Require(request!=null,"Initial request");
                request.Dispose();Require(budget.Count==1&&budget.Bytes==first.meshBytes,"Cancel freed reservation before engine completed");
                Require(Lease(second)==null,"Cancel allowed a second asset to bypass one-slot cap");
                start=EditorApplication.timeSinceStartup;EditorApplication.update+=Poll;
            }catch(Exception e){Fail(e);}
        }
        static void OnRead(string key,string phase)
        {
            if(state!=3||key!=second.relativeFile||phase!="asset-start")return;
            Require(request!=null&&!request.Ready,"Cancellation control must run before asset completion");
            request.Dispose();Require(budget.Count==1,"Asset-read cancellation lost reservation");state=4;
        }
        static void Poll()
        {
            try{
                Require(EditorApplication.timeSinceStartup-start<60,"Timeout");
                if(state==0){
                    if(budget.Count!=0)return;
                    Require(budget.Bytes==0,"Cancelled request leaked bytes");
                    request=MapNativeChunkRead.TryStart(first,Lease(first));Require(request!=null,"Cancelled path still claimed");state=1;return;
                }
                if(state==1){
                    if(!request.Ready)return;
                    Require(request.Error==null&&request.Mesh,"Load error");mesh=request.Mesh;
                    Require(budget.Count==1&&budget.Bytes==first.meshBytes,"Ready mesh lost charge");
                    Require(budget.TryReserve(second.meshBytes,4,first.meshBytes+second.meshBytes-1)==null,"Byte cap ignored");
                    Require(Lease(second)==null,"Resident slot ignored");
                    request.Dispose();
                    unloadObserved=budget.Count==1;
                    Require(unloadObserved,"Async unload was not charged");
                    Require(Lease(second)==null,"Unloading slot ignored");state=2;return;
                }
                if(state==2){
                    if(budget.Count!=0)return;
                    Require(budget.Bytes==0&&!mesh,"Unloaded native asset survived");
                    request=MapNativeChunkRead.TryStart(second,Lease(second));Require(request!=null,"Released capacity not reusable");state=3;return;
                }
                if(state==3){
                    return;
                }
                if(state==4){
                    if(budget.Count!=0)return;
                    Require(budget.Bytes==0,"Cancelled second asset leaked");
                    var invalid=JsonUtility.FromJson<MapNativeChunkCatalog.Entry>(JsonUtility.ToJson(first));invalid.bundleFile="../bad";
                    bool threw=false;try{MapNativeChunkRead.TryStart(invalid,Lease(first));}catch(InvalidDataException){threw=true;}
                    Require(threw&&budget.Count==0&&budget.Bytes==0,"Invalid entry did not release reservation");
                    var a=Lease(first);a.Dispose();a.Dispose();Require(budget.Count==0&&budget.Bytes==0,"Double release changed counts");
                    EditorApplication.update-=Poll;MapNativeChunkRead.Observed-=OnRead;
                    File.WriteAllText(output,"PASS: actual bundle open cancellation; loaded mesh residency; asynchronous unload charge; re-use; asset-read cancellation; slot/byte caps; invalid input; idempotent release. No scene writes. Checks="+checks);
                    EditorApplication.Exit(0);
                }
            }catch(Exception e){Fail(e);}
        }
        static void Fail(Exception e){EditorApplication.update-=Poll;MapNativeChunkRead.Observed-=OnRead;request?.Dispose();Debug.LogException(e);if(output!=null)File.WriteAllText(output,"FAIL\n"+e);EditorApplication.Exit(1);}
    }
}
#endif
