using UnityEditor.SceneManagement;
using Snowrail.ArtTools;
public static class WildernessFinalCheck { public static void Run(){EditorSceneManager.OpenScene(WildernessPresentationReview.ScenePath);WildernessPresentationReview.ValidateAndCapture();}}
