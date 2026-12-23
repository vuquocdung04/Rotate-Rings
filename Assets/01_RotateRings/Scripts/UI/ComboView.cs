using System.Collections.Generic;
using EventDispatcher;
using Spine.Unity;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Listens to RING_BROKEN and groups rings that break at (nearly) the same time into one burst. Each burst plays
    /// one tier: among the tiers with the highest combo not above the burst's ring count, one picked at random. It
    /// shows the tier's text spine (Great, Excellent, ...) over the broken rings, with one of its emoji spines above
    /// it, and its voice, replacing whatever was playing, so bursts never talk over each other.
    /// Stretch this RectTransform over the play area: spines are kept inside it.
    /// </summary>
    public class ComboView : MonoBehaviour
    {
        [System.Serializable]
        public class Tier
        {
            [Tooltip("Rings broken at once needed for this tier. Tiers sharing a value form a group: one plays at random.")]
            public int combo = 1;
            public SkeletonGraphic spine;
            public string animation = "in";
            [Tooltip("One of these plays above the text, picked at random. Empty: text only.")]
            public SkeletonGraphic[] emojis;
            public string emojiAnimation = "appear";
            [Tooltip("AudioKeys key played with the spine (a voice: \"Great!\"). Empty: silent.")]
            public string sound;
        }

        [Tooltip("Breaks less than this many seconds apart count as one burst (broken at the same time).")]
        [SerializeField] float burstWindow = 0.15f;
        [Tooltip("Ordered by combo, lowest first.")]
        [SerializeField] List<Tier> tiers = new();
        [Tooltip("Added to the broken ring's position on screen, in canvas units.")]
        [SerializeField] Vector2 offset = Vector2.zero;
        [Tooltip("Emoji center, from the text's center.")]
        [SerializeField] Vector2 emojiOffset = new(0f, 150f);
        [Tooltip("Keep the whole spine this far inside this rect's edges.")]
        [SerializeField] float edgePadding = 20f;

        int burst;                 // rings in the current burst, 0 when none
        float lastBreak;
        Vector3 worldSum;          // of the burst's rings that had a position
        int worldCount;
        AudioSource voice;
        AudioClip voiceClip;
        readonly List<SkeletonGraphic> playing = new();
        readonly List<Tier> candidates = new();

        void Awake()
        {
            foreach (var t in tiers)
            {
                if (t.spine != null) t.spine.gameObject.SetActive(false);
                if (t.emojis == null) continue;
                foreach (var e in t.emojis)
                    if (e != null) e.gameObject.SetActive(false);
            }
        }

        void OnEnable() => this.RegisterListener(EventID.RING_BROKEN, OnRingBroken);

        void OnDisable()
        {
            this.RemoveListener(EventID.RING_BROKEN, OnRingBroken);
            burst = 0;
        }

        void OnRingBroken(object param)
        {
            // Read the position now: the piece is destroyed right after the event.
            if (param is Piece piece && piece != null)
            {
                worldSum += piece.transform.position;
                worldCount++;
            }
            burst++;
            lastBreak = Time.time;
        }

        void Update()
        {
            if (burst == 0 || Time.time - lastBreak < burstWindow) return;
            int count = burst;
            Vector3? world = worldCount > 0 ? worldSum / worldCount : null;
            burst = 0;
            worldSum = Vector3.zero;
            worldCount = 0;

            var tier = PickTier(count);
            if (tier != null) Play(tier, world);
        }

        /// <summary>A random tier among those with the highest combo that count reaches; null if none.</summary>
        Tier PickTier(int count)
        {
            int best = int.MinValue;
            foreach (var t in tiers)
                if (t.spine != null && t.combo <= count && t.combo > best) best = t.combo;
            candidates.Clear();
            foreach (var t in tiers)
                if (t.spine != null && t.combo == best) candidates.Add(t);
            return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
        }

        void Play(Tier tier, Vector3? world)
        {
            foreach (var s in playing)
                if (s != null) s.gameObject.SetActive(false);
            playing.Clear();

            var emoji = PickEmoji(tier);
            var text = (RectTransform)tier.spine.transform;
            if (world.HasValue && TryToLocal(world.Value, out var at))
            {
                // Leave room above the text for the emoji, so it isn't pushed into the text at the top edge.
                float roomAbove = 0f;
                if (emoji != null)
                    roomAbove = Mathf.Max(0f, emojiOffset.y + HalfSize(emoji.rectTransform).y - HalfSize(text).y);
                var textAt = Clamp(at + offset, HalfSize(text), roomAbove);
                text.localPosition = new Vector3(textAt.x, textAt.y, text.localPosition.z);
                if (emoji != null)
                {
                    var e = emoji.rectTransform;
                    var emojiAt = Clamp(textAt + emojiOffset, HalfSize(e), 0f);
                    e.localPosition = new Vector3(emojiAt.x, emojiAt.y, e.localPosition.z);
                }
            }

            // Cut the previous voice, unless its pooled source was already reused for another sound.
            if (voice != null && voice.isPlaying && voice.clip == voiceClip) voice.Stop();
            voice = string.IsNullOrEmpty(tier.sound) ? null : AudioManager.SfxSource(tier.sound);
            voiceClip = voice != null ? voice.clip : null;
            if (emoji != null) Run(emoji, tier.emojiAnimation);
            Run(tier.spine, tier.animation); // text drawn over the emoji
        }

        static SkeletonGraphic PickEmoji(Tier tier)
        {
            if (tier.emojis == null || tier.emojis.Length == 0) return null;
            var e = tier.emojis[Random.Range(0, tier.emojis.Length)];
            return e;
        }

        /// <summary>Plays animation once from the start, then hides the spine (unless it was replaced meanwhile).</summary>
        void Run(SkeletonGraphic spine, string animation)
        {
            var go = spine.gameObject;
            go.SetActive(true);
            go.transform.SetAsLastSibling();
            spine.Initialize(false);
            var state = spine.AnimationState;
            if (state == null)
            {
                go.SetActive(false);
                return;
            }
            spine.Skeleton.SetToSetupPose();
            playing.Add(spine);
            var entry = state.SetAnimation(0, animation, false);
            entry.Complete += _ =>
            {
                if (spine == null || !playing.Contains(spine)) return;
                playing.Remove(spine);
                spine.gameObject.SetActive(false);
            };
        }

        bool TryToLocal(Vector3 world, out Vector2 local)
        {
            local = default;
            var area = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var worldCam = Camera.main != null ? Camera.main : uiCam;
            if (worldCam == null) return false;
            Vector2 screen = worldCam.WorldToScreenPoint(world);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, uiCam, out local);
        }

        static Vector2 HalfSize(RectTransform rt) => rt.rect.size * 0.5f * (Vector2)rt.localScale;

        /// <summary>Keeps a box of this half size (plus extraTop above it) inside this rect, edgePadding in.</summary>
        Vector2 Clamp(Vector2 p, Vector2 half, float extraTop)
        {
            Rect r = ((RectTransform)transform).rect;
            float minX = r.xMin + half.x + edgePadding, maxX = r.xMax - half.x - edgePadding;
            float minY = r.yMin + half.y + edgePadding, maxY = r.yMax - half.y - edgePadding - extraTop;
            p.x = minX > maxX ? r.center.x : Mathf.Clamp(p.x, minX, maxX);
            p.y = minY > maxY ? r.center.y : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }
    }
}
