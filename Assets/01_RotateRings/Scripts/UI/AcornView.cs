using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RotateRings
{
    /// <summary>
    /// Acorn bar: hidden off the left edge of the screen. When a ring holding an acorn breaks, the bar slides in, the
    /// acorn pops out of the ring, holds a beat while growing (the flipbook already turning), then glides along an arc to the bar's icon; the count goes up as it
    /// lands. Once nothing is left in the air the bar holds a beat and slides back out.
    /// Place the bar where it should sit when shown: it hides itself on Awake.
    /// </summary>
    public class AcornView : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI txtCount;
        [Tooltip("Where flying acorns land; punches on each arrival.")]
        [SerializeField] RectTransform icon;
        [Tooltip("Camera that draws the level. Empty = Camera.main.")]
        [SerializeField] Camera worldCamera;

        [Header("Bar")]
        [SerializeField] float slideInDuration = 0.28f;
        [SerializeField] float slideOutDuration = 0.245f;
        [Tooltip("Seconds the bar stays after the last acorn lands.")]
        [SerializeField] float stayAfterLanding = 0.56f;

        [Header("Flight")]
        [SerializeField] float popScale = 1.05f;
        [SerializeField] float popDuration = 0.15f;
        [Tooltip("Seconds the acorn hangs where its ring broke, slowly growing to Hold Scale, before it flies.")]
        [SerializeField] float holdDuration = 0.3f;
        [SerializeField] float holdScale = 1.2f;
        [SerializeField] float flyDuration = 0.525f;
        [SerializeField] Ease flyEase = Ease.InOutQuad;
        [Tooltip("Sideways bend of the flight path, as a fraction of its length.")]
        [SerializeField] float arc = 0.35f;
        [SerializeField] string sfxKey = AudioKeys.ACORN_COUNT_UP;

        [Header("Landing")]
        [Tooltip("Glow, ring and sparkles on the icon as each acorn lands.")]
        [SerializeField] UILandingFX landingFx = new();

        [Header("Spin (tex_sequence_002)")]
        [Tooltip("Flipbook frames played in a loop while the acorn flies. Empty = the ring's still acorn sprite.")]
        [SerializeField] Sprite[] spinFrames;
        [SerializeField] float spinFps = 24f;
        [Tooltip("Frame height / acorn height inside a frame (the frames have empty margins).")]
        [SerializeField] float frameContentScale = 1.45f;
        [Tooltip("Width / height the frames are drawn at. tex_sequence_002 is painted squashed for a square particle " +
                 "quad: drawn at its own 128x171 cell shape the acorn looks too thin.")]
        [SerializeField] float frameAspect = 1f;

        /// <summary>Acorns in the air right now, over every bar: the win popup waits until they have all landed.</summary>
        public static int Flying { get; private set; }

        RectTransform bar;
        float shownX, hiddenX;
        Tween slide;
        int displayed;
        int inFlight;

        void Awake()
        {
            bar = (RectTransform)transform;
            shownX = bar.anchoredPosition.x;
            // Fully past the left edge of the parent, whatever the anchor and pivot.
            var parent = (RectTransform)bar.parent;
            float barLeft = bar.anchorMin.x * parent.rect.width + shownX - bar.pivot.x * bar.rect.width;
            hiddenX = shownX - barLeft - bar.rect.width - 20f;
            bar.anchoredPosition = new Vector2(hiddenX, bar.anchoredPosition.y);
        }

        LevelLoader loader;

        void OnEnable()
        {
            RingAcorn.Collected += OnCollected;
            // The bar counts this level's acorns only (the total lives in UseProfile.Acorn): back to 0 on every load.
            loader = FindAnyObjectByType<LevelLoader>();
            if (loader != null) loader.Loaded += OnLevelLoaded;
            txtCount.text = displayed.ToString();
        }

        void OnDisable()
        {
            RingAcorn.Collected -= OnCollected;
            if (loader != null) loader.Loaded -= OnLevelLoaded;
        }

        void OnLevelLoaded(LevelLoader _)
        {
            inFlight = 0; // acorns of the previous level still in the air are killed with it
            displayed = 0;
            txtCount.text = "0";
        }

        void OnDestroy() => slide?.Kill();

        void SlideTo(float x, float duration, Ease ease, float delay = 0f)
        {
            slide?.Kill();
            slide = bar.DOAnchorPosX(x, duration).SetEase(ease).SetDelay(delay).SetLink(gameObject);
        }

        void OnCollected(Vector3 world, float worldSize, Sprite sprite)
        {
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var root = (RectTransform)canvas.transform;
            var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var cam = worldCamera != null ? worldCamera : Camera.main;
            if (cam == null) return;

            inFlight++;
            Flying++;
            bool landed = false;
            SlideTo(shownX, slideInDuration, Ease.OutCubic);

            // Start where the acorn sat, at the size it had on screen.
            Vector2 screen = cam.WorldToScreenPoint(world);
            Vector2 screenTop = cam.WorldToScreenPoint(world + Vector3.up * worldSize);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCam, out Vector2 start);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenTop, uiCam, out Vector2 startTop);
            float startHeight = Mathf.Max(1f, Vector2.Distance(start, startTop));

            var go = new GameObject("FlyingAcorn", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.SetAsLastSibling();
            var img = go.GetComponent<Image>();
            bool spin = spinFrames != null && spinFrames.Length > 0;
            var first = spin ? spinFrames[0] : sprite;
            img.sprite = first;
            img.preserveAspect = !spin; // frames are stretched to frameAspect on purpose
            img.raycastTarget = false;
            // Sized so the acorn itself (not the frame's margins) matches the one in the ring.
            float height = startHeight * (spin ? frameContentScale : 1f);
            float aspect = spin ? frameAspect : first != null ? first.rect.width / first.rect.height : 1f;
            rt.sizeDelta = new Vector2(height * aspect, height);
            rt.localPosition = start;
            rt.localScale = Vector3.one;

            var seq = DOTween.Sequence().SetLink(go);
            // Pop out, then hold a beat where the ring broke while slowly growing a little.
            seq.Append(rt.DOScale(popScale, popDuration).SetEase(Ease.OutBack));
            seq.Append(rt.DOScale(holdScale, holdDuration).SetEase(Ease.InOutSine));
            // Then glide to the icon. The end is read every frame: the bar may still be sliding in.
            seq.Append(DOVirtual.Float(0f, 1f, flyDuration, t =>
            {
                Vector2 end = root.InverseTransformPoint(icon.position);
                Vector2 dir = end - start;
                Vector2 control = (start + end) * 0.5f + new Vector2(-dir.y, dir.x) * arc;
                float u = 1f - t;
                rt.localPosition = u * u * start + 2f * u * t * control + t * t * end;
                rt.localScale = Vector3.one * Mathf.Lerp(holdScale, icon.rect.height / startHeight, t);
            }).SetEase(flyEase));
            // The flipbook plays from the pop on, so the acorn already turns while it hangs there.
            if (spin)
            {
                float spinStart = Time.time;
                seq.OnUpdate(() => img.sprite = spinFrames[(int)((Time.time - spinStart) * spinFps) % spinFrames.Length]);
            }
            // The acorn is already saved (RingAcorn.Collect); the flight only drives the display.
            seq.OnComplete(() =>
            {
                landed = true;
                Flying = Mathf.Max(0, Flying - 1);
                Land();
            });
            seq.OnKill(() =>
            {
                if (!landed) Flying = Mathf.Max(0, Flying - 1); // cut short (level reloaded): don't hold the win up
                if (go != null) Destroy(go);
            });
        }

        void Land()
        {
            inFlight = Mathf.Max(0, inFlight - 1);
            displayed++;
            txtCount.text = displayed.ToString();
            icon.DOKill(true);
            icon.localScale = Vector3.one;
            icon.DOPunchScale(Vector3.one * 0.3f, 0.35f, 6, 0.6f);
            landingFx.Play(icon);
            if (AudioManager.Instance != null && !string.IsNullOrEmpty(sfxKey)) AudioManager.Instance.PlaySfx(sfxKey);

            if (inFlight == 0) SlideTo(hiddenX, slideOutDuration, Ease.InCubic, stayAfterLanding);
        }
    }
}
