using UnityEngine;

namespace Snowrail.Exploration
{
    // Presentation only: one sound per completed cell, never on clicks or route previews.
    public sealed class ExpeditionFootsteps : MonoBehaviour
    {
        ExpeditionFootstepSettings settings;
        ExpeditionBoardWalk walk;
        ExplorationSystem system;
        AudioSource source;
        int groundStep, pavedStep;

        public void Bind(ExpeditionBoardWalk board, ExplorationSystem exploration, ExpeditionFootstepSettings profile)
        {
            Unbind();
            walk = board; system = exploration; settings = profile;
            groundStep = pavedStep = 0;
            if (!source)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.loop = false;
            }
            if (isActiveAndEnabled && system) system.CellStepSettled += Step;
        }

        void OnEnable() { if (system) system.CellStepSettled += Step; }
        void OnDisable() { Unbind(); if (source) source.Stop(); }
        void Unbind() { if (system) system.CellStepSettled -= Step; }

        void Step(Vector3 position, int minutes)
        {
            if (!settings || !walk || walk.Grid == null || !source || settings.volume <= 0) return;
            bool paved = walk.Grid.Streets.Contains(walk.CurrentCell);
            var clips = paved ? settings.paving : settings.ground;
            if (clips == null || clips.Length == 0) return;
            int index = paved ? pavedStep : groundStep;
            AudioClip clip = null;
            for (int i = 0; i < clips.Length && !clip; i++) clip = clips[(index + i) % clips.Length];
            if (!clip) return;
            if (paved) pavedStep++; else groundStep++;
            // Local variation leaves the shared world/event random state untouched.
            source.pitch = 1 + ((index % 3) - 1) * settings.pitchVariation;
            source.PlayOneShot(clip, settings.volume);
        }
    }
}
