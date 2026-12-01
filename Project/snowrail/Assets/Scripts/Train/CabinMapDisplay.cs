using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Player;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>Projects the acquired chart onto the existing train paper; never changes routes or fog.</summary>
    [RequireComponent(typeof(MeshRenderer), typeof(Collider))]
    public sealed class CabinMapDisplay : MonoBehaviour
    {
        public CabinMapProfile settings;
        Renderer paper;
        Collider paperCollider;
        CardReadingProfile shown;
        SandboxTrainBridge bridge;
        Canvas canvas;
        CabinMapNotice notice;
        AudioSource audioSource;
        float noticeElapsed;
        bool showingNotice;
        public CardReadingProfile ShownMap => shown;

        void Start()
        {
            if (!settings || !settings.startingMap || !settings.regionalMap || !settings.paperMaterial)
            { Debug.LogError("车内地图缺少地图页或纸面材质配置。", this); enabled = false; return; }
            paperCollider = GetComponent<Collider>();
            ApplyPage(settings.HasRegionalMap(GameManager.Instance?.State?.Progress));
        }
        public void ApplyPage(bool regional)
        {
            paper = GetComponent<Renderer>();
            shown = regional ? settings.regionalMap : settings.startingMap;
            paper.sharedMaterial = settings.paperMaterial;
            var block = new MaterialPropertyBlock(); paper.GetPropertyBlock(block);
            block.SetTexture("_BaseMap", shown.Page); block.SetTexture("_MainTex", shown.Page);
            paper.SetPropertyBlock(block);
            // Fit the complete chart inside the authored sheet footprint.
            float aspect = (float)shown.Page.width / shown.Page.height;
            float width = Mathf.Min(settings.paperFootprint.x, settings.paperFootprint.y * aspect);
            transform.localScale = new Vector3(width, width / aspect, 1);
        }
        void Update()
        {
            var progress = GameManager.Instance?.State?.Progress;
            var page = settings.HasRegionalMap(progress) ? settings.regionalMap : settings.startingMap;
            if (shown != page) ApplyPage(settings.HasRegionalMap(progress));
            if (!bridge) bridge = FindObjectOfType<SandboxTrainBridge>();
            var camera = bridge ? bridge.CabinCamera : null;
            bool available = camera && camera.enabled && bridge.IsFirstPerson &&
                Services.Director?.IsTransitioning != true && !CursorController.UiWantsFree;
            if (!available) { if (notice) notice.SetVisible(false); return; }
            if (!canvas && HandCardHud.Instance) canvas = HandCardHud.Instance.GetComponentInParent<Canvas>();
            if (!canvas) return;
            var point = transform.position;
            var viewport = camera.WorldToViewportPoint(point);
            bool inView = viewport.z > 0 && viewport.x > .12f && viewport.x < .88f && viewport.y > .1f && viewport.y < .8f &&
                Vector3.Distance(camera.transform.position, point) < settings.viewingDistance;
            if (inView && Physics.Linecast(camera.transform.position, point, out var obstruction, ~0, QueryTriggerInteraction.Ignore))
                inView = obstruction.collider == paperCollider;
            if (!inView) { if (notice) notice.SetVisible(false); return; }
            if (!showingNotice && settings.NeedsNotice(progress))
            {
                if (!notice) notice = CabinMapNotice.Create(canvas, settings);
                showingNotice = true; noticeElapsed = 0;
                if (progress.StoryMilestones == null) progress.StoryMilestones = new List<string>();
                progress.StoryMilestones.Add(settings.noticeMilestone);
                if (settings.unfoldSound)
                {
                    if (!audioSource) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0; }
                    audioSource.PlayOneShot(settings.unfoldSound, settings.volume);
                }
            }
            if (showingNotice)
            {
                noticeElapsed += Time.unscaledDeltaTime;
                notice.SetVisible(noticeElapsed < settings.noticeSeconds);
                notice.Place(camera, point + settings.noticeWorldOffset, noticeElapsed);
                if (noticeElapsed >= settings.noticeSeconds) showingNotice = false;
            }
            if (Input.GetMouseButtonDown(0) && !Input.GetMouseButton(1) &&
                (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) &&
                Physics.Raycast(camera.ScreenPointToRay(Input.mousePosition), out var hit, settings.viewingDistance) && hit.collider == paperCollider)
                CardReadingWindow.Show(shown, canvas);
        }
        void OnDisable() { if (notice) notice.SetVisible(false); }
        void OnDestroy() { if (notice) Destroy(notice.gameObject); }
    }
}
