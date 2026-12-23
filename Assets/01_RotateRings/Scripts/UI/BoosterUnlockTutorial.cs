using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RotateRings
{
    /// <summary>
    /// Booster unlock tutorial. On the level a booster unlocks at (BoosterSetting.unlockLevel, while it is still locked),
    /// once the level's intro is over:
    /// 1. Showcase: the screen dims, "Booster Unlocked!" drops in, the booster turns up on spinning rays with sparkles and
    ///    its gift count; "Tap to continue".
    /// 2. A tap splits it into the gift (one icon each, up to maxFlyers), which fly to the booster's button; each landing
    ///    adds one, the first one unlocks it.
    /// 3. The screen dims around the button, which shows "Free"; a hint asks to tap it. The tap uses the booster for
    ///    free (Boosters.SetFree) and the tutorial ends. The board can't be played until then.
    /// </summary>
    public class BoosterUnlockTutorial : MonoBehaviour
    {
        [SerializeField] LevelLoader loader;
        [Tooltip("Booster bar buttons. Empty = every BoosterButton in the scene.")]
        [SerializeField] BoosterButton[] buttons;

        [Header("Showcase")]
        [SerializeField] CanvasGroup showcase;
        [Tooltip("Full-screen dim of the showcase (fades out as the gifts fly).")]
        [SerializeField] Graphic dim;
        [SerializeField] Button tapArea;
        [SerializeField] RectTransform title;
        [SerializeField] RectTransform rays;
        [SerializeField] RectTransform glow;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text txtCount;
        [SerializeField] TMP_Text txtTap;
        [SerializeField] RectTransform[] sparkles;
        [SerializeField] float raysTurnSeconds = 10f;
        [SerializeField] float tapDelay = 0.9f;

        [Header("Fly to the button")]
        [SerializeField] int maxFlyers = 5;
        [Tooltip("How far the icons spread from the showcase centre before flying.")]
        [SerializeField] float spread = 170f;
        [SerializeField] float splitDuration = 0.35f;
        [SerializeField] float holdAfterSplit = 0.25f;
        [SerializeField] float flyDuration = 0.6f;
        [SerializeField] float flyStagger = 0.12f;
        [Tooltip("Sideways bow of each flight, as a share of its length.")]
        [SerializeField] float arc = 0.25f;
        [SerializeField] UILandingFX landingFx = new();

        [Header("Trail (particles behind each flyer)")]
        [Tooltip("Soft round light left behind.")]
        [SerializeField] Sprite trailGlow;
        [Tooltip("Little stars thrown off now and then.")]
        [SerializeField] Sprite trailSparkle;
        [SerializeField] Color trailColor = new(1f, 0.82f, 0.4f, 0.9f);
        [Tooltip("Seconds between two trail particles of one flyer.")]
        [SerializeField] float trailInterval = 0.025f;
        [SerializeField] float trailLife = 0.4f;
        [Tooltip("Trail particle size, as a share of the flyer's height.")]
        [SerializeField] float trailSize = 0.45f;
        [Range(0f, 1f)] [SerializeField] float sparkleChance = 0.35f;

        [Header("Select")]
        [SerializeField] UIFocusHole focus;
        [SerializeField] RectTransform hintBox;
        [SerializeField] TMP_Text txtHint;
        [SerializeField] string hintFormat = "Tap to select <color=#F07A1E>{0}</color>!";

        [Header("Audio")]
        [SerializeField] string sfxShow = AudioKeys.CHEST_UNLOCK;
        [SerializeField] string sfxLand = AudioKeys.ITEM_ADD;

        /// <summary>True from the showcase until the free use.</summary>
        public static bool Running { get; private set; }

        readonly List<Tween> loops = new();
        Coroutine routine;
        BoosterType current;
        int pending; // gift boosters not landed yet: given at once if the tutorial is cut short
        bool tapped, used;

        void Awake()
        {
            if (loader == null) loader = FindAnyObjectByType<LevelLoader>();
            if (buttons == null || buttons.Length == 0)
                buttons = FindObjectsByType<BoosterButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (tapArea != null) tapArea.onClick.AddListener(() => tapped = true);
            HideAll();
        }

        void OnEnable()
        {
            if (loader != null) loader.Loaded += OnLoaded;
            BoosterButton.Used += OnUsed;
        }

        void OnDisable()
        {
            if (loader != null) loader.Loaded -= OnLoaded;
            BoosterButton.Used -= OnUsed;
            Abort();
        }

        void OnLoaded(LevelLoader l)
        {
            Abort();
            int level = l.LoadedLevel;
            if (level <= 0) return;
            // Below its unlock level a booster is always locked, whatever the save says (e.g. going back to level 1 to test).
            foreach (var t in Boosters.All)
                if (Boosters.Setting(t) is { } b && level < b.unlockLevel && !Boosters.IsLocked(t)) Boosters.SetLocked(t, true);

            foreach (var t in Boosters.All)
            {
                var s = Boosters.Setting(t);
                if (s == null || s.unlockLevel <= 0 || level < s.unlockLevel || !Boosters.IsLocked(t)) continue;
                var button = ButtonFor(t);
                if (button == null) continue;
                routine = StartCoroutine(Run(t, s, button));
                return; // one per level
            }
        }

        /// <summary>Testing: plays the tutorial of this booster now (it is locked again first, its count kept).</summary>
        public void Play(BoosterType t)
        {
            var s = Boosters.Setting(t);
            var button = ButtonFor(t);
            if (s == null || button == null) return;
            Abort();
            Boosters.SetLocked(t, true);
            routine = StartCoroutine(Run(t, s, button));
        }

        BoosterButton ButtonFor(BoosterType t)
        {
            foreach (var b in buttons)
                if (b != null && b.type == t) return b;
            return null;
        }

        void OnUsed(BoosterButton b)
        {
            if (Running && b.type == current) used = true;
        }

        IEnumerator Run(BoosterType type, BoosterSetting setting, BoosterButton button)
        {
            Running = true;
            current = type;
            PieceInput.Blocked = true;
            while (loader != null && loader.IntroPlaying) yield return null;
            yield return new WaitForSeconds(0.15f);

            // ---- 1. Showcase ----
            int amount = Mathf.Max(1, setting.unlockAmount);
            pending = amount;
            Boosters.SetCount(type, 0); // the gift counts up from 0 on the button: 1, 2, 3…
            icon.sprite = setting.icon != null ? setting.icon : button.Icon.GetComponent<Image>()?.sprite;
            icon.preserveAspect = true;
            if (txtCount != null) txtCount.text = amount.ToString();
            tapped = false;
            ShowShowcase();
            AudioManager.Sfx(sfxShow);

            yield return new WaitForSeconds(tapDelay);
            if (txtTap != null)
            {
                txtTap.gameObject.SetActive(true);
                txtTap.alpha = 0f;
                loops.Add(txtTap.DOFade(1f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject));
            }
            tapArea.gameObject.SetActive(true);
            while (!tapped) yield return null;
            tapArea.gameObject.SetActive(false);

            // ---- 2. Split and fly to the button ----
            yield return FlyToButton(button, amount);

            // ---- 3. Free first use ----
            Boosters.SetFree(type, true);
            used = false;
            if (txtHint != null) txtHint.text = string.Format(hintFormat, setting.title);
            UIHintBadge.Set(hintBox, false);
            var target = (RectTransform)button.transform;
            loops.Add(target.DOScale(1.08f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject));
            focus.Focus(() => ScreenRect(target), () =>
            {
                if (used || hintBox == null) return;
                UIHintBadge.Set(hintBox, true); // slides up into place
            });
            // The board stays blocked until the booster is chosen (boosters wait on Locked, not Blocked), and the dim stops
            // taps on anything but the button. The showcase's (clear) dim kept the screen covered until the hole was up.
            showcase.gameObject.SetActive(false);
            while (!used) yield return null;
            PieceInput.Blocked = false;

            KillLoops();
            target.DOScale(1f, 0.15f).SetLink(target.gameObject);
            UIHintBadge.Set(hintBox, false);
            // The hammer dims the screen round the rings itself: hand over at once, or the two dims stack up.
            if (type == BoosterType.Hammer) focus.FadeOut(0.35f);
            else focus.Release();
            routine = null;
            Running = false;
        }

        void ShowShowcase()
        {
            showcase.gameObject.SetActive(true);
            showcase.alpha = 0f;
            showcase.DOFade(1f, 0.25f).SetLink(gameObject);
            if (dim != null) { var c = dim.color; dim.color = new Color(c.r, c.g, c.b, DimAlpha); }

            Pop(title, 0.05f, 0.45f);
            Pop(glow, 0.15f, 0.4f);
            Pop(rays, 0.15f, 0.5f);
            Pop((RectTransform)icon.transform, 0.25f, 0.45f);
            if (txtCount != null) Pop(txtCount.rectTransform, 0.45f, 0.35f);
            if (txtTap != null) txtTap.gameObject.SetActive(false);
            if (title != null) title.anchoredPosition = titlePos + Vector2.up * 60f;
            if (title != null) title.DOAnchorPos(titlePos, 0.45f).SetEase(Ease.OutBack).SetDelay(0.05f).SetLink(gameObject);

            if (rays != null)
                loops.Add(rays.DOLocalRotate(new Vector3(0f, 0f, -360f), raysTurnSeconds, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1, LoopType.Incremental).SetLink(gameObject));
            if (glow != null)
                loops.Add(glow.DOScale(1.08f, 0.9f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetDelay(0.6f).SetLink(gameObject));
            loops.Add(icon.transform.DOLocalMoveY(iconPos.y + 12f, 1.1f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
                .SetDelay(0.7f).SetLink(gameObject));

            if (sparkles != null)
                for (int i = 0; i < sparkles.Length; i++)
                {
                    var s = sparkles[i];
                    if (s == null) continue;
                    s.gameObject.SetActive(true);
                    s.localScale = Vector3.zero;
                    float d = Random.Range(0.6f, 1.1f);
                    loops.Add(DOTween.Sequence().SetDelay(0.3f + i * 0.17f)
                        .Append(s.DOScale(Random.Range(0.8f, 1.2f), d * 0.5f).SetEase(Ease.OutSine))
                        .Join(s.DOLocalRotate(new Vector3(0f, 0f, 90f), d, RotateMode.LocalAxisAdd).SetEase(Ease.Linear))
                        .Append(s.DOScale(0f, d * 0.5f).SetEase(Ease.InSine))
                        .AppendInterval(Random.Range(0.1f, 0.5f))
                        .SetLoops(-1).SetLink(gameObject));
                }
        }

        static void Pop(RectTransform t, float delay, float duration)
        {
            if (t == null) return;
            t.gameObject.SetActive(true);
            t.localScale = Vector3.zero;
            t.DOScale(1f, duration).SetEase(Ease.OutBack).SetDelay(delay).SetLink(t.gameObject);
        }

        IEnumerator FlyToButton(BoosterButton button, int amount)
        {
            KillLoops();
            // Everything but the booster goes; the dim follows while the icons fly.
            float fade = 0.2f;
            foreach (var t in new[] { title, rays, glow })
                if (t != null) t.DOScale(0f, fade).SetEase(Ease.InBack).SetLink(t.gameObject);
            if (txtCount != null) txtCount.DOFade(0f, fade).SetLink(gameObject);
            if (txtTap != null) txtTap.DOFade(0f, fade).SetLink(gameObject);
            if (sparkles != null)
                foreach (var s in sparkles)
                    if (s != null) s.DOScale(0f, fade).SetLink(s.gameObject);

            int n = Mathf.Clamp(amount, 1, Mathf.Max(1, maxFlyers));
            var iconRt = (RectTransform)icon.transform;
            var parent = (RectTransform)iconRt.parent;
            Vector2 center = iconRt.anchoredPosition;
            var flyers = new List<RectTransform>();
            for (int i = 0; i < n; i++)
            {
                var f = Instantiate(iconRt, parent);
                f.name = "Gift" + i;
                f.DOKill();
                f.anchoredPosition = center;
                f.localRotation = Quaternion.identity;
                f.localScale = iconRt.localScale;
                // Spread round the centre, first one up, a little turned like they were thrown.
                float a = (90f + 360f * i / n) * Mathf.Deg2Rad;
                Vector2 to = center + (n == 1 ? Vector2.zero : new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spread);
                f.DOAnchorPos(to, splitDuration).SetEase(Ease.OutBack).SetLink(f.gameObject);
                f.DOScale(0.8f, splitDuration).SetEase(Ease.OutBack).SetLink(f.gameObject);
                f.DOLocalRotate(new Vector3(0f, 0f, Random.Range(-25f, 25f)), splitDuration).SetLink(f.gameObject);
                flyers.Add(f);
            }
            iconRt.gameObject.SetActive(false);
            yield return new WaitForSeconds(splitDuration + holdAfterSplit);

            if (dim != null) dim.DOFade(0f, 0.35f).SetLink(gameObject);

            var dest = button.Icon;
            var trailLayer = new GameObject("Trail", typeof(RectTransform)).transform;
            trailLayer.gameObject.layer = gameObject.layer;
            trailLayer.SetParent(transform, false);
            trailLayer.SetSiblingIndex(showcase.transform.GetSiblingIndex() + 1);
            foreach (var f in flyers)
            {
                f.SetParent(transform, true);
                f.SetSiblingIndex(trailLayer.GetSiblingIndex() + 1);
            }
            int perFlyer = amount / n, extra = amount % n;
            int landed = 0;
            for (int i = 0; i < n; i++)
            {
                var f = flyers[i];
                int give = perFlyer + (i < extra ? 1 : 0);
                Vector3 start = f.position;
                float nextTrail = 0f;
                float startScale = f.localScale.x;
                float endScale = startScale * dest.rect.height * dest.lossyScale.y / Mathf.Max(1f, f.rect.height * f.lossyScale.y);
                f.DOLocalRotate(Vector3.zero, flyDuration).SetDelay(i * flyStagger).SetLink(f.gameObject);
                DOVirtual.Float(0f, 1f, flyDuration, t =>
                    {
                        Vector3 end = dest.position;
                        Vector3 dir = end - start;
                        Vector3 control = (start + end) * 0.5f + new Vector3(-dir.y, dir.x, 0f) * arc;
                        float u = 1f - t;
                        f.position = u * u * start + 2f * u * t * control + t * t * end;
                        f.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t);
                        if (Time.time >= nextTrail)
                        {
                            nextTrail = Time.time + trailInterval;
                            Trail(trailLayer, f);
                        }
                    })
                    .SetEase(Ease.InQuad).SetDelay(i * flyStagger).SetLink(f.gameObject)
                    .OnComplete(() =>
                    {
                        Destroy(f.gameObject);
                        Land(button, give);
                        landed++;
                    });
            }
            while (landed < n) yield return null;
            Destroy(trailLayer.gameObject, trailLife + 0.1f);
            // The big icon stays hidden (the showcase is still up for a moment); Pop or Abort turns it back on.
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>One trail particle where the flyer is: a warm glow that shrinks and fades, sometimes a star that drifts off.</summary>
        void Trail(Transform layer, RectTransform flyer)
        {
            float h = flyer.rect.height * flyer.localScale.y;
            // Empty fields fall back on the landing FX's sprites.
            var glowSprite = trailGlow != null ? trailGlow : landingFx.glow;
            var starSprite = trailSparkle != null ? trailSparkle : landingFx.sparkle;
            bool star = starSprite != null && Random.value < sparkleChance;
            var sprite = star ? starSprite : glowSprite;
            if (sprite == null) return;
            var go = new GameObject(star ? "TrailStar" : "TrailGlow", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.position = flyer.position;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.color = star ? Color.white : trailColor;
            float size = h * (star ? Random.Range(0.2f, 0.32f) : trailSize * Random.Range(0.8f, 1.2f));
            rt.sizeDelta = new Vector2(size, size);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float life = trailLife * Random.Range(0.75f, 1.15f);
            if (star)
            {
                Vector2 drift = Random.insideUnitCircle.normalized * h * Random.Range(0.25f, 0.5f);
                rt.DOAnchorPos(rt.anchoredPosition + drift, life).SetEase(Ease.OutQuad).SetLink(go);
                rt.DOLocalRotate(new Vector3(0f, 0f, 180f), life, RotateMode.LocalAxisAdd).SetLink(go);
            }
            rt.DOScale(0.1f, life).SetEase(Ease.InQuad).SetLink(go);
            img.DOFade(0f, life).SetEase(Ease.InQuad).SetLink(go);
            Destroy(go, life + 0.05f);
        }

        void Land(BoosterButton button, int give)
        {
            if (Boosters.IsLocked(button.type)) Boosters.SetLocked(button.type, false);
            Boosters.Add(button.type, give);
            pending = Mathf.Max(0, pending - give);
            var t = button.Icon;
            t.DOKill(true);
            t.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6, 0.6f).SetLink(t.gameObject);
            landingFx.Play(t);
            AudioManager.Sfx(sfxLand);
        }

        static Rect ScreenRect(RectTransform t)
        {
            var corners = new Vector3[4];
            t.GetWorldCorners(corners);
            var canvas = t.GetComponentInParent<Canvas>().rootCanvas;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        float DimAlpha => dimAlpha;
        float dimAlpha;
        Vector2 titlePos, iconPos;
        bool captured;

        void Capture()
        {
            if (captured) return;
            captured = true;
            dimAlpha = dim != null ? dim.color.a : 0f;
            if (title != null) titlePos = title.anchoredPosition;
            iconPos = icon.transform.localPosition;
        }

        void HideAll()
        {
            Capture();
            if (showcase != null) showcase.gameObject.SetActive(false);
            if (tapArea != null) tapArea.gameObject.SetActive(false);
            UIHintBadge.Set(hintBox, false);
            if (focus != null) focus.Release(true);
        }

        void KillLoops()
        {
            foreach (var t in loops) t?.Kill();
            loops.Clear();
        }

        /// <summary>Cut short (level reloaded, scene closed): the gift is still given, the board freed.</summary>
        void Abort()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            KillLoops();
            if (Running)
            {
                if (pending > 0)
                {
                    Boosters.SetLocked(current, false);
                    Boosters.Add(current, pending);
                }
                Boosters.SetFree(current, false);
                foreach (var b in buttons)
                    if (b != null) b.transform.localScale = Vector3.one;
            }
            pending = 0;
            Running = false;
            PieceInput.Blocked = false;
            if (icon != null) { icon.gameObject.SetActive(true); icon.transform.localPosition = iconPos; }
            if (dim != null) { var c = dim.color; dim.color = new Color(c.r, c.g, c.b, dimAlpha); }
            if (txtCount != null) txtCount.alpha = 1f;
            if (txtTap != null) txtTap.alpha = 1f;
            foreach (Transform c in transform)
                if (c.name.StartsWith("Gift") || c.name == "Trail") Destroy(c.gameObject);
            HideAll();
        }
    }
}
