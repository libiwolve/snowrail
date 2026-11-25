using UnityEngine;

namespace Snowrail.UI
{
    // One narration channel per table. Selection/refresh must not restart a spoken line.
    internal sealed class EventTableNarration
    {
        readonly Transform owner;
        AudioSource source;
        AudioClip shownClip;
        string instance, module, shownCaption;
        int step, resumeSample;
        bool suspended, wasPlaying;

        public EventTableNarration(Transform owner) { this.owner = owner; }

        public void Show(string eventId, string moduleId, int stepIndex, AudioClip clip, float volume, string caption = null)
        {
            bool changed = instance != eventId || module != moduleId || step != stepIndex ||
                shownClip != clip || shownCaption != caption;
            if (changed)
            {
                Stop();
                instance = eventId; module = moduleId; step = stepIndex;
                shownClip = clip;
                shownCaption = caption;
                if (!clip && string.IsNullOrWhiteSpace(caption)) return;
                if (Snowrail.Exploration.ExpeditionDialogue.Current)
                {
                    float seconds = clip ? clip.length : Mathf.Max(4f, caption.Length / 5f);
                    Snowrail.Exploration.ExpeditionDialogue.Current.Replace(caption,clip,seconds,volume);
                    return;
                }
                if (!clip) return;
                if (!source)
                {
                    var go = new GameObject("[EventCardVoice]");
                    go.transform.SetParent(owner, false);
                    source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false; source.loop = false; source.spatialBlend = 0;
                }
                source.clip = clip;
                source.volume = volume;
                source.Play();
                wasPlaying = true;
            }
            else if (source)
            {
                source.volume = volume;
                if (suspended)
                {
                    suspended = false;
                    source.timeSamples = Mathf.Clamp(resumeSample, 0, source.clip.samples - 1);
                    source.Play();
                }
                wasPlaying = source.isPlaying;
                if (wasPlaying) resumeSample = source.timeSamples;
            }
        }

        public void Suspend()
        {
            if (!source || (!source.isPlaying && !wasPlaying)) return;
            // A disabled table also disables its AudioSource, so explicitly preserve the cursor.
            if (source.isPlaying) resumeSample = source.timeSamples;
            suspended = true;
            source.Stop();
        }

        public void Stop()
        {
            suspended = wasPlaying = false; resumeSample = 0;
            if (source) { source.Stop(); source.clip = null; }
            instance = module = null;
            shownClip = null;
            shownCaption = null;
        }
    }
}
