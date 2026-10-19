// =============================================================================
//  SceneSwitchOnClick.cs — A UI button that switches to another scene
//  Owner: UI/Sandbox.
//
//  Hook OnClick to a Button. Goes through Services.Director (SceneFlowManager),
//  the single entry point for scene switches. SandboxMap uses it for "Enter carriage".
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    public class SceneSwitchOnClick : MonoBehaviour
    {
        [SerializeField] private GameSceneId _target = GameSceneId.InteriorCutaway;

        public void OnClick()
        {
            var director = Services.Director;
            if (director == null)
            {
                Debug.LogWarning($"[UI] {name}: no ICameraDirector (SceneFlowManager), can't switch to {_target}.");
                return;
            }
            director.RequestSwitch(_target, Color.black);
        }
    }
}
