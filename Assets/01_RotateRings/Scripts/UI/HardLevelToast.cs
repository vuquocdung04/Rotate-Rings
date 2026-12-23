using DG.Tweening;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RotateRings
{
    /// <summary>
    /// Intro shown when a Hard or Very Hard level starts (GameConfigSO.GetDifficulty): the screen dims, the ribbon opens
    /// in the middle, the squirrel (spine_hardlevelsquirrel_prompt) jumps onto it, the devil pops up, the fire
    /// (spine_hard_level_01) flies to its place beside the title, then it all fades. Taps are blocked while it shows.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class HardLevelToast : MonoBehaviour
    {
        [System.Serializable]
        public class Look
        {
            public string title = "Hard Level";
            [Tooltip("Font material of the title (outline color). Empty: keep the current one.")]
            public Material titleMaterial;
            public Sprite panel;
            public Sprite devil;
            public Sprite bolt;
            [Tooltip("Only sizes the fire slot in the layout; the spine draws the fire.")]
            public Sprite fire;
            [Tooltip("spine_hard_level_01: hard_start or superhard_start.")]
            public string fireAnimation = "hard_start";
            [Tooltip("spine_hardlevelsquirrel_prompt: hard_level or super_hard.")]
            public string squirrelAnimation = "hard_level";
            [Tooltip("AudioKeys key played as the banner opens.")]
            public string sound = AudioKeys.HARD_LEVEL;
        }

        [SerializeField] LevelLoader loader;
        [SerializeField] Look hard = new();
        [SerializeField] Look veryHard = new()
        {
            title = "Super Hard", fireAnimation = "superhard_start", squirrelAnimation = "super_hard", sound = AudioKeys.SUPER_HARD_LEVEL,
        };

        [Header("Refs")]
        [Tooltip("Full-screen dark image behind the banner; it also blocks taps while shown.")]
        [SerializeField] Image dim;
        [SerializeField] RectTransform banner;
        [SerializeField] Image panel;
        [SerializeField] SkeletonGraphic squirrel;
        [SerializeField] Image devil;
        [SerializeField] Image bolt;
        [SerializeField] RectTransform content;
        [SerializeField] Image fire;
        [SerializeField] SkeletonGraphic fireSpine;
        [SerializeField] TMP_Text txtTitle;

        [Header("Layout")]
        [Tooltip("Where the squirrel's center sits, in the banner's space.")]
        [SerializeField] Vector2 squirrelSpot = new(-330f, 250f);
        [Tooltip("The squirrel spine is drawn ~760 units tall: scaled down to fit the banner.")]
        [SerializeField] float squirrelScale = 0.5f;
        [Tooltip("Squirrel animation time it holds at (before its own pop-out at the end).")]
        [SerializeField] float squirrelHoldTime = 1.6f;
        [Tooltip("Gap between the fire and the title.")]
        [SerializeField] float fireGap = 10f;
        [Tooltip("Fire animation time it holds at: the fire has landed by ~0.75s and flies off again from ~1.6s.")]
        [SerializeField] float fireHoldTime = 1.4f;

        [Header("Motion")]
        [SerializeField, Range(0f, 1f)] float dimAlpha = 0.75f;
        [SerializeField] float delay = 0.1f;
        [SerializeField] float inDuration = 0.35f;
        [Tooltip("Seconds fully shown, from the end of the open.")]
        [SerializeField] float hold = 1.8f;
        [SerializeField] float outDuration = 0.35f;

        CanvasGroup group;
        Sequence seq;
        Vector2 devilHome, boltHome;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            devilHome = devil.rectTransform.anchoredPosition;
            boltHome = bolt.rectTransform.anchoredPosition;
            Hide();
        }

        void OnEnable()
        {
            if (loader != null) loader.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (loader != null) loader.Loaded -= OnLoaded;
        }

        void OnDestroy() => seq?.Kill();

        void OnLoaded(LevelLoader l)
        {
            var config = GameConfigSO.Instance;
            var difficulty = config != null && l.LoadedLevel > 0 ? config.GetDifficulty(l.LoadedLevel) : LevelDifficulty.Normal;
            if (difficulty == LevelDifficulty.Normal) Hide();
            else Show(difficulty);
        }

        /// <summary>Invisible and click-through; stays active to keep listening.</summary>
        void Hide()
        {
            seq?.Kill();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            if (fireSpine != null) fireSpine.gameObject.SetActive(false);
            if (squirrel != null) squirrel.gameObject.SetActive(false);
        }

        public void Show(LevelDifficulty difficulty)
        {
            var look = difficulty == LevelDifficulty.VeryHard ? veryHard : hard;
            seq?.Kill();

            panel.sprite = look.panel;
            Set(devil, look.devil);
            Set(bolt, look.bolt);
            fire.sprite = look.fire;
            txtTitle.text = look.title;
            if (look.titleMaterial != null) txtTitle.fontSharedMaterial = look.titleMaterial;
            Layout(look);

            group.alpha = 1f;
            group.blocksRaycasts = true;
            dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0f);
            banner.localScale = new Vector3(1f, 0f, 1f);
            devil.transform.localScale = Vector3.zero;
            bolt.transform.localScale = Vector3.zero;
            txtTitle.alpha = 0f;
            txtTitle.transform.localScale = Vector3.one * 1.4f;
            fire.color = new Color(1f, 1f, 1f, 0f); // only a layout slot: the spine draws the fire
            fireSpine.gameObject.SetActive(false);
            squirrel.gameObject.SetActive(false);

            float t = delay;
            seq = DOTween.Sequence().SetLink(gameObject);
            seq.Insert(0f, dim.DOFade(dimAlpha, 0.25f));
            seq.InsertCallback(t, () => AudioManager.Sfx(look.sound));
            seq.Insert(t, banner.DOScaleY(1f, inDuration).SetEase(Ease.OutBack));
            seq.InsertCallback(t + 0.1f, () => PlaySquirrel(look.squirrelAnimation));
            seq.Insert(t + 0.2f, devil.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
            seq.Insert(t + 0.3f, bolt.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            seq.Insert(t + 0.2f, txtTitle.DOFade(1f, 0.2f));
            seq.Insert(t + 0.2f, txtTitle.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            // The fire pops in mid-banner, flies left to its slot and holds there (its animation would fly it off again).
            seq.InsertCallback(t + 0.15f, () => PlaySpine(fireSpine, look.fireAnimation, fireHoldTime));

            float end = Mathf.Max(t + inDuration + hold, t + 0.15f + fireHoldTime);
            seq.Insert(end, group.DOFade(0f, outDuration));
            seq.Insert(end, banner.DOScaleY(0f, outDuration).SetEase(Ease.InBack));
            seq.OnComplete(Hide);
        }

        static void Set(Image img, Sprite sprite)
        {
            img.sprite = sprite;
            img.enabled = sprite != null;
        }

        /// <summary>
        /// Fire then title, centered on the banner. The fire spine is placed so its fire comes to rest on the fire slot;
        /// the squirrel spine so the squirrel stands on squirrelSpot.
        /// </summary>
        void Layout(Look look)
        {
            txtTitle.ForceMeshUpdate();
            float textW = txtTitle.preferredWidth;
            float fireW = fire.rectTransform.rect.width;
            float total = fireW + fireGap + textW;
            float fireX = -total * 0.5f + fireW * 0.5f;
            fire.rectTransform.anchoredPosition = new Vector2(fireX, fire.rectTransform.anchoredPosition.y);
            var text = txtTitle.rectTransform;
            text.sizeDelta = new Vector2(textW, text.sizeDelta.y);
            text.anchoredPosition = new Vector2(fireX + fireW * 0.5f + fireGap + textW * 0.5f, text.anchoredPosition.y);

            var fireRect = fireSpine.rectTransform;
            fireRect.anchoredPosition = fire.rectTransform.anchoredPosition - ShownCenter(fireSpine, look.fireAnimation, fireHoldTime);

            var sq = squirrel.rectTransform;
            sq.localScale = Vector3.one * squirrelScale;
            sq.anchoredPosition = squirrelSpot - ShownCenter(squirrel, look.squirrelAnimation, squirrelHoldTime) * squirrelScale;
        }

        void PlaySquirrel(string animation) => PlaySpine(squirrel, animation, squirrelHoldTime);

        /// <summary>Plays animation once from the start. holdAt > 0: stops there and holds that pose.</summary>
        static void PlaySpine(SkeletonGraphic spine, string animation, float holdAt)
        {
            if (spine == null || string.IsNullOrEmpty(animation)) return;
            spine.gameObject.SetActive(true);
            spine.Initialize(false);
            var state = spine.AnimationState;
            if (state == null) return;
            state.ClearTracks();
            spine.Skeleton.SetToSetupPose();
            var entry = state.SetAnimation(0, animation, false);
            if (entry != null && holdAt > 0f && holdAt < entry.AnimationEnd) entry.AnimationEnd = holdAt;
            spine.Update(0f);
        }

        static Spine.Animation FindAnimation(SkeletonGraphic spine, string animation)
        {
            var data = spine != null && spine.skeletonDataAsset != null ? spine.skeletonDataAsset.GetSkeletonData(true) : null;
            return data?.FindAnimation(animation);
        }


        /// <summary>Center of what the animation shows at time (clamped to its end), in the spine's unscaled canvas units.</summary>
        static Vector2 ShownCenter(SkeletonGraphic spine, string animation, float time)
        {
            var anim = FindAnimation(spine, animation);
            if (anim == null) return Vector2.zero;
            var skeleton = new Spine.Skeleton(spine.skeletonDataAsset.GetSkeletonData(true));
            skeleton.SetToSetupPose();
            anim.Apply(skeleton, 0f, Mathf.Min(time, anim.Duration), false, null, 1f, Spine.MixBlend.Setup, Spine.MixDirection.In);
            skeleton.UpdateWorldTransform(Spine.Skeleton.Physics.Update);
            float[] buffer = null;
            skeleton.GetBounds(out float x, out float y, out float w, out float h, ref buffer);
            if (w <= 0f || h <= 0f) return Vector2.zero;
            // SkeletonGraphic draws a skeleton unit as referencePixelsPerUnit canvas units. Not spine.MeshScale:
            // it reads 1 until the graphic has been initialized (here it is still inactive).
            var canvas = spine.GetComponentInParent<Canvas>(true);
            float ppu = canvas != null ? canvas.rootCanvas.referencePixelsPerUnit : 100f;
            return new Vector2(x + w * 0.5f, y + h * 0.5f) * ppu;
        }
    }
}
