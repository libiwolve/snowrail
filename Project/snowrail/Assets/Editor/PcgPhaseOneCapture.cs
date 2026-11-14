using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgPhaseOneCapture
    {
        public static void Save(Scene scene, Transform map, Vector3 target, float size, string file, float yaw = 60)
        {
            var cam = new GameObject("Temporary phase-one camera").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(cam.gameObject, scene); cam.scene = scene;
            cam.orthographic = true; cam.orthographicSize = size; cam.nearClipPlane = .1f; cam.farClipPlane = 1200;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.18f, .22f, .26f);
            var point = map.TransformPoint(target);
            cam.transform.position = point + Quaternion.Euler(0, yaw, 0) * new Vector3(16, 27, -22).normalized * (size * 3 + 50);
            cam.transform.LookAt(point);
            var rt = new RenderTexture(1600, 1100, 24); rt.Create(); var previous = RenderTexture.active;
            try
            {
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(1600, 1100, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 1100), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(PcgPhaseOneAssets.Output, file), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            }
            finally { cam.targetTexture = null; RenderTexture.active = previous; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(cam.gameObject); }
        }
    }
}
