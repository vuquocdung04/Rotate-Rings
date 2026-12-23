using System;
using System.Collections.Generic;
using System.Threading;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// Fake leaderboard shown when a level is cleared (Docs/RankList_README.md). The player starts at rank 42–43 and
/// slides up to 34, pushing each bot it passes one slot down. Nothing is read from or written to the save.
/// Rows are placed by hand (SlotY), not by a LayoutGroup, so they can tween.
/// </summary>
public class RankListBox : BaseBox, IPopupScale
{
    public override bool ShowsTopBar => false;

    [Header("Refs")]
    [SerializeField] RectTransform viewport;
    [SerializeField] RectTransform content;
    [Tooltip("Bot row; cloned into a pool. Stays inactive.")]
    [SerializeField] RankRow botTemplate;
    [SerializeField] RankRow playerRow;
    [Tooltip("Optional: faded in while the player row is lifted.")]
    [SerializeField] CanvasGroup playerShadow;
    [Tooltip("Hidden until the animation is done; closes the popup.")]
    [SerializeField] Button btnContinue;
    [SerializeField] CanvasGroup continueGroup;
    [SerializeField] TMP_Text txtTimer;

    [Header("Multiplier tabs")]
    [Tooltip("One per entry of Multipliers, left to right; each has its label as a TMP child. All drawn off (beige); " +
             "a separate green highlight, cloned from the first at runtime, sits on the selected one and slides.")]
    [SerializeField] Image[] tabs;
    [SerializeField] Sprite tabOnFirst, tabOnMid, tabOnLast;
    [SerializeField] Sprite tabOffFirst, tabOffMid, tabOffLast;
    [SerializeField] Vector2 tabOnSize = new(176f, 104f);
    [SerializeField] Vector2 tabOffSize = new(154f, 90f);
    [Tooltip("How much each tab tucks under the previous one.")]
    [SerializeField] float tabOverlap = 12f;
    [SerializeField] Material tabLabelOnMaterial;
    [SerializeField] Material tabLabelOffMaterial;
    [SerializeField] Color tabLabelOnColor = Color.white;
    [SerializeField] Color tabLabelOffColor = new Color32(168, 106, 60, 255);

    [Header("Multiplier acorn")]
    [Tooltip("Acorn that pops in the selected tab, then flies to the player's row.")]
    [SerializeField] RectTransform tabAcorn;
    [Tooltip("+N above the selected tab.")]
    [SerializeField] TMP_Text txtGain;
    [Tooltip("Where the acorn lands: the acorn icon of the player row.")]
    [SerializeField] RectTransform playerAcornIcon;
    [Tooltip("Flipbook (tex_sequence_002) looped from the pop until it lands. Empty = the still sprite.")]
    [SerializeField] Sprite[] spinFrames;
    [SerializeField] float spinFps = 24f;
    [Tooltip("Frame height / acorn height inside a frame (the frames have empty margins).")]
    [SerializeField] float frameContentScale = 1.45f;
    [Tooltip("Width / height the frames are drawn at (they are painted squashed).")]
    [SerializeField] float frameAspect = 1f;

    [Header("Multiplier slide")]
    [Tooltip("Before the acorn pops, the selection slides from ×1 to the multiplier, one tab at a time. " +
             "Seconds from the popup opening: leave time for its show animation, so the slide is seen from ×1.")]
    [SerializeField] float tabSlideDelay = 0.7f;
    [Tooltip("Glide time per tab passed (the whole glide is at least 0.35 s).")]
    [SerializeField] float tabStepDuration = 0.22f;
    [SerializeField] float tabSlideHold = 0.05f;

    [Header("Acorn shower")]
    [Tooltip("The gain flies as at most this many acorns, each worth an even share of it.")]
    [SerializeField] int maxFlyingAcorns = 5;
    [Tooltip("Seconds between two acorns leaving the tab.")]
    [SerializeField] float flyStagger = 0.1f;
    [Tooltip("Sideways spread of the paths, as a fraction of the flight's length.")]
    [SerializeField] float flySpread = 0.3f;

    [Header("FX")]
    [Tooltip("fx_glow: soft light behind the player's acorn as each one lands.")]
    [SerializeField] Sprite glowSprite;
    [Tooltip("fx_glow_ring: ring spreading out from the acorn on landing.")]
    [SerializeField] Sprite glowRingSprite;
    [Tooltip("fx_sparkle: little stars thrown out on landing.")]
    [SerializeField] Sprite sparkleSprite;
    [SerializeField] Color glowColor = new(1f, 0.86f, 0.35f, 1f);
    [Tooltip("fx_rank_arrow (tex_object_018_1): arrows rising under the player's row while it climbs.")]
    [SerializeField] Sprite arrowSprite;
    [SerializeField] Color arrowColor = new(1f, 0.85f, 0.2f, 1f);
    [SerializeField] Vector2 arrowSize = new(66f, 60f);
    [SerializeField] float arrowInterval = 0.11f;

    [Header("Art")]
    [SerializeField] Sprite[] botAvatars;
    [SerializeField] Sprite playerAvatar;
    [SerializeField] string playerName = "You";
    [SerializeField] string[] botNames =
    {
        "Aaron", "Wayne", "Aoi Tora", "Swift-Bolt", "Yuki Hana", "Nova Wolf", "Luna", "Milo", "Hazel", "Oliver",
        "Pip", "Nutmeg", "Clover", "Juniper", "Basil", "Maple", "Rowan", "Willow", "Poppy", "Finn"
    };

    [Header("Board")]
    [Tooltip("Bots on the board, in rank order; the player is one more row.")]
    [SerializeField] int botCount = 50;
    [Tooltip("Acorns between two bots: the last bot has this many, each rank above one step more " +
             "(50 bots × 3 → 3, 6, ... 150 at rank 1).")]
    [SerializeField] int acornStep = 3;
    [Tooltip("Same bots (names, faces) every time.")]
    [SerializeField] int botSeed = 20261223;

    [Header("Layout")]
    [Tooltip("Row height + spacing.")]
    [SerializeField] float rowStep = 132f;

    [Header("Timeline")]
    [SerializeField] float acornPopDelay = 0.05f;
    [Tooltip("+0 counting up to the base gain, the acorn still.")]
    [SerializeField] float gainCountDuration = 0.25f;
    [Tooltip("Pause after each count.")]
    [SerializeField] float gainHold = 0.08f;
    [Tooltip("Base gain counting up to base × multiplier (skipped at ×1).")]
    [SerializeField] float multiplyDuration = 0.25f;
    [Tooltip("Then the acorn grows a little, starts spinning and flies.")]
    [SerializeField] float growScale = 1.2f;
    [SerializeField] float growDuration = 0.15f;
    [Tooltip("Flight speed in canvas units per second: the time follows the distance from the tab to the player's acorn " +
             "(a near player row is reached fast), kept between Fly Min and Fly Max Duration.")]
    [SerializeField] float flySpeed = 1800f;
    [SerializeField] float flyMinDuration = 0.22f;
    [SerializeField] float flyMaxDuration = 0.6f;
    [SerializeField] Ease flyEase = Ease.InOutQuad;
    [Tooltip("How far below the landing point the path dips before swinging up into it, as a fraction of the flight's length.")]
    [SerializeField] float flyArc = 0.3f;
    [Tooltip("After the acorn lands.")]
    [SerializeField] float liftDelay = 0.1f;
    [SerializeField] float liftScale = 1.06f;
    [Tooltip("After the acorn lands.")]
    [SerializeField] float slideDelay = 0.25f;
    [SerializeField] float slideDuration = 1.2f;
    [SerializeField] Ease slideEase = Ease.InOutCubic;
    [SerializeField] float botShiftDuration = 0.15f;

    [Header("Sounds (AudioKeys)")]
    [Tooltip("The selection lands on the multiplier's tab.")]
    [SerializeField] string soundTab = AudioKeys.RANK_TAB;
    [Tooltip("+N starts counting.")]
    [SerializeField] string soundCount = AudioKeys.RANK_SCORE_BEGIN;
    [Tooltip("Each acorn landing on the player's icon: variant k for the k-th acorn, so the notes climb.")]
    [SerializeField] string soundLand = AudioKeys.RANK_SCORE;
    [Tooltip("The player row starts sliding up.")]
    [SerializeField] string soundRankUp = AudioKeys.RANK_UP;
    [Tooltip("Each bot the player passes: variant k for the k-th one, so the notes climb.")]
    [SerializeField] string soundPass = AudioKeys.RANK_SCORE;

    int passes;

    public Action OnContinue;

    /// <summary>Tab values, left to right. GameConfigSO.AcornMultiplier picks one.</summary>
    public static readonly int[] Multipliers = { 1, 2, 4, 8, 10 };

    /// <summary>One acorn of the shower: the tab's own acorn for the first, clones for the rest.</summary>
    class Flyer
    {
        public RectTransform rt;
        public Image img;
        public bool clone, started;
        public Vector3 from;
        public float side;
    }

    readonly List<Flyer> flyers = new();
    readonly List<GameObject> fxObjects = new();
    readonly List<RankRow> pool = new();
    readonly Dictionary<int, RankRow> botAt = new(); // rank -> bot row standing there
    Sequence seq;
    Vector2 tabAcornHome;
    GameObject tabLabel; // the highlight's label, hidden while the acorn sits there
    Image highlight;     // the green tab, separate from the row of beige tabs
    TMP_Text highlightLabel;
    float[] tabX;        // left edge of each beige tab
    int multiplier, gainBase, selectedTab;
    Image tabAcornImage;
    Sprite tabAcornStill;
    Vector2 acornSize;
    float acornHeight; // on-screen height of the acorn itself, without the frames' margins
    bool spinning;
    float spinStart;
    CancellationTokenSource countCts;
    int startRank, shownRank, playerStartAcorns, playerEndAcorns;
    float playerPos;

    const int firstRank = 1;
    int lastRank => Mathf.Max(1, botCount) + 1;
    int targetRank;
    int collected; // acorns from the level, before the multiplier

    /// <summary>Call before Show: acorns collected in the level just cleared.</summary>
    public void Setup(int levelAcorns) => collected = Mathf.Max(0, levelAcorns);

    int SlotCount => lastRank - firstRank + 1;
    float SlotY(int rank) => -(rank - firstRank) * rowStep;

    protected override void Init()
    {
        botTemplate.gameObject.SetActive(false);
        for (int i = 0; i < SlotCount - 1; i++)
            pool.Add(Instantiate(botTemplate, content));
        playerRow.transform.SetAsLastSibling();
        content.sizeDelta = new Vector2(content.sizeDelta.x, SlotCount * rowStep);
        btnContinue.onClick.AddListener(OnClickContinue);
        tabAcornHome = tabAcorn.anchoredPosition;
        if (tabs != null && tabs.Length > 0)
        {
            highlight = Instantiate(tabs[0], tabs[0].transform.parent, false);
            highlight.name = "tabHighlight";
            foreach (Transform c in highlight.transform)
                if (c.GetComponent<TMP_Text>() == null) Destroy(c.gameObject); // keep only the label (drops the acorn's copy)
            highlightLabel = highlight.GetComponentInChildren<TMP_Text>(true);
            highlight.raycastTarget = false;
        }
        tabAcornImage = tabAcorn.GetComponent<Image>();
        tabAcornStill = tabAcornImage.sprite;
        acornSize = tabAcorn.sizeDelta;
        acornHeight = acornSize.y;
    }

    protected override void InitState()
    {
        Kill();
        int m = RotateRings.RankProgress.Multiplier;
        int tab = Mathf.Max(0, Array.IndexOf(Multipliers, m));
        multiplier = Multipliers[tab];
        selectedTab = tab;
        SetupTabs(0); // slides to the multiplier's tab in Play
        BuildFakeData();
        PlaceRows();
        btnContinue.interactable = false;
        continueGroup.DOKill();
        continueGroup.alpha = 0f;
        continueGroup.blocksRaycasts = false;
        continueGroup.transform.localScale = Vector3.one * 0.85f;
        if (playerShadow != null) playerShadow.alpha = 0f;
        playerRow.transform.localScale = Vector3.one;
        ResetTabAcorn();
        ScrollToPlayer();
        Play();
    }

    bool HasSpin => spinFrames != null && spinFrames.Length > 0;

    void Update()
    {
        if (spinning && HasSpin)
        {
            var frame = spinFrames[(int)((Time.unscaledTime - spinStart) * spinFps) % spinFrames.Length];
            foreach (var f in flyers)
                if (f.rt != null && f.rt.gameObject.activeSelf) f.img.sprite = frame;
        }
        if (txtTimer == null) return;
        var left = DateTime.Today.AddDays(1) - DateTime.Now;
        txtTimer.text = $"{(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }

    // ========== DATA ==========
    static readonly string[] ExtraNames =
    {
        "Swift-Bear", "Delta-Bear", "Raik Kage", "Asher", "Ember", "Kiwi", "Sora", "Bramble", "Tiki", "Mochi",
        "Hiro", "Zara", "Nico", "Lola", "Bean", "Remy", "Pika", "Toby", "Jade", "Ollie",
        "Coco", "Ash-Fox", "Sunny", "Ivy", "Max", "Bella", "Leo", "Ruby", "Oscar", "Daisy"
    };

    /// <summary>
    /// The board: botCount fixed bots (same names and faces every time) in rank order, acorns evenly spaced by
    /// acornStep down to the last bot. The player stands where their saved acorns put them (a new player, at 0, is
    /// last), earns the level's acorns × multiplier (saved at once) and climbs past every bot they now have more than.
    /// </summary>
    void BuildFakeData()
    {
        int bots = SlotCount - 1;
        var botAcorns = new int[bots];
        for (int i = 0; i < bots; i++)
            botAcorns[i] = (bots - i) * Mathf.Max(1, acornStep); // evenly spaced, highest first

        playerStartAcorns = RotateRings.RankProgress.Acorns;
        gainBase = Mathf.Max(1, collected);
        playerEndAcorns = playerStartAcorns + gainBase * multiplier;
        RotateRings.RankProgress.Acorns = playerEndAcorns;

        // A bot with as many acorns stays ahead: the player has to beat it.
        startRank = RankFor(playerStartAcorns, botAcorns);
        targetRank = RankFor(playerEndAcorns, botAcorns);
        shownRank = startRank;

        var rng = new System.Random(botSeed);
        var names = new List<string>(botNames);
        foreach (var n in ExtraNames)
            if (!names.Contains(n)) names.Add(n);
        for (int i = names.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (names[i], names[j]) = (names[j], names[i]);
        }

        botAt.Clear();
        int b = 0;
        for (int rank = firstRank; rank <= lastRank; rank++)
        {
            if (rank == startRank) continue;
            var row = pool[b];
            string n = names.Count > 0 ? names[b % names.Count] : "Player";
            if (b >= names.Count) n += " " + (b / names.Count + 1);
            Sprite avatar = botAvatars != null && botAvatars.Length > 0 ? botAvatars[(b * 7 + botSeed) % botAvatars.Length] : null;
            row.Set(rank, n, botAcorns[b], avatar);
            botAt[rank] = row;
            b++;
        }
        playerRow.Set(startRank, playerName, playerStartAcorns, playerAvatar);
        playerRow.txtRank.text = startRank.ToString();
    }

    static int RankFor(int acorns, int[] botAcorns)
    {
        int ahead = 0;
        foreach (int v in botAcorns)
            if (v >= acorns) ahead++;
        return ahead + 1;
    }

    void PlaceRows()
    {
        foreach (var pair in botAt)
        {
            pair.Value.gameObject.SetActive(true);
            pair.Value.Rect.anchoredPosition = new Vector2(0f, SlotY(pair.Key));
        }
        playerPos = SlotY(startRank);
        playerRow.Rect.anchoredPosition = new Vector2(0f, playerPos);
    }

    // ========== TABS ==========
    /// <summary>Lays the beige row out and puts the green highlight on a tab at once.</summary>
    void SetupTabs(int selected)
    {
        LayoutTabs();
        MoveHighlight(selected, 0f);
        FinishTabs(selected);
    }

    /// <summary>Every tab beige and the same size, each tucked under the previous one, centered as a row.</summary>
    void LayoutTabs()
    {
        if (tabs == null || tabs.Length == 0) return;
        tabX = new float[tabs.Length];
        float total = tabs.Length * tabOffSize.x - (tabs.Length - 1) * tabOverlap;
        float x = -total * 0.5f;
        for (int i = 0; i < tabs.Length; i++)
        {
            bool first = i == 0, last = i == tabs.Length - 1;
            var img = tabs[i];
            img.sprite = first ? tabOffFirst : last ? tabOffLast : tabOffMid;
            var r = img.rectTransform;
            r.DOKill(true);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = tabOffSize;
            r.anchoredPosition = new Vector2(x, 0f);
            r.SetSiblingIndex(tabs.Length - 1 - i); // each tab's point lies over the next one
            tabX[i] = x;
            x += tabOffSize.x - tabOverlap;

            var label = img.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "×" + Multipliers[Mathf.Min(i, Multipliers.Length - 1)];
                label.color = tabLabelOffColor;
                if (tabLabelOffMaterial != null) label.fontSharedMaterial = tabLabelOffMaterial;
                label.gameObject.SetActive(true);
            }
        }
    }

    /// <summary>Slides the green highlight onto tab i (0 = at once). Its shape and label switch halfway.</summary>
    void MoveHighlight(int i, float duration)
    {
        if (highlight == null || tabX == null) return;
        var r = highlight.rectTransform;
        r.DOKill(true);
        r.pivot = new Vector2(0f, 0.5f);
        r.sizeDelta = tabOnSize;
        r.SetAsLastSibling();
        var pos = new Vector2(tabX[i] + (tabOffSize.x - tabOnSize.x) * 0.5f, 0f);
        if (duration <= 0f)
        {
            r.anchoredPosition = pos;
            DressHighlight(i);
            return;
        }
        r.DOAnchorPos(pos, duration).SetEase(Ease.InOutQuad).SetUpdate(true).SetLink(gameObject);
        DOVirtual.DelayedCall(duration * 0.5f, () => DressHighlight(i), true).SetLink(highlight.gameObject);
    }

    int dressedTab = -1;

    /// <summary>Highlight at a fractional tab index; its shape and label follow the nearest tab.</summary>
    void SetHighlightAt(float f)
    {
        if (highlight == null || tabX == null) return;
        int a = Mathf.Clamp(Mathf.FloorToInt(f), 0, tabX.Length - 1), b = Mathf.Min(a + 1, tabX.Length - 1);
        float x = Mathf.Lerp(tabX[a], tabX[b], f - a) + (tabOffSize.x - tabOnSize.x) * 0.5f;
        highlight.rectTransform.anchoredPosition = new Vector2(x, 0f);
        int near = Mathf.Clamp(Mathf.RoundToInt(f), 0, tabX.Length - 1);
        if (near != dressedTab) DressHighlight(near);
    }

    void DressHighlight(int i)
    {
        dressedTab = i;
        bool first = i == 0, last = i == tabs.Length - 1;
        highlight.sprite = first ? tabOnFirst : last ? tabOnLast : tabOnMid;
        if (highlightLabel == null) return;
        highlightLabel.text = "×" + Multipliers[Mathf.Min(i, Multipliers.Length - 1)];
        highlightLabel.color = tabLabelOnColor;
        if (tabLabelOnMaterial != null) highlightLabel.fontSharedMaterial = tabLabelOnMaterial;
    }

    /// <summary>The acorn and +N go with the highlight.</summary>
    void FinishTabs(int selected)
    {
        if (highlight == null) return;
        var sel = highlight.rectTransform;
        tabLabel = highlightLabel != null ? highlightLabel.gameObject : null;
        var gain = txtGain.rectTransform;
        gain.SetParent(sel.parent, false);
        gain.SetAsLastSibling();
        gain.anchoredPosition = new Vector2(sel.anchoredPosition.x + sel.sizeDelta.x * 0.5f - 6f, gain.anchoredPosition.y);
    }

    // ========== MOTION ==========
    void ResetTabAcorn()
    {
        ClearFlyers();
        spinning = false;
        tabAcornImage.sprite = tabAcornStill;
        tabAcornImage.preserveAspect = true;
        tabAcorn.sizeDelta = acornSize;
        tabAcorn.SetParent(highlight != null ? highlight.transform : tabAcorn.parent, false);
        tabAcorn.anchoredPosition = tabAcornHome;
        tabAcorn.localScale = Vector3.zero;
        tabAcorn.gameObject.SetActive(true);
        if (tabLabel != null) tabLabel.SetActive(true);
        txtGain.text = "+0";
        txtGain.alpha = 0f;
        txtGain.transform.localScale = Vector3.zero;
        playerAcornIcon.localScale = Vector3.one;
    }

    void Play()
    {
        passes = 0;
        seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

        // 0. The selection slides from ×1 to the multiplier's tab, one tab at a time.
        float t = tabSlideDelay;
        if (selectedTab > 0)
        {
            // One continuous glide (no stop at each tab), easing in and out; a little bounce on arrival.
            float slide = Mathf.Max(0.35f, tabStepDuration * selectedTab);
            seq.Insert(t, DOVirtual.Float(0f, selectedTab, slide, SetHighlightAt).SetEase(Ease.InOutSine));
            t += slide;
            seq.InsertCallback(t, () =>
            {
                AudioManager.Sfx(soundTab);
                highlight.rectTransform.DOPunchScale(new Vector3(0.12f, -0.08f, 0f), 0.3f, 6, 0.5f).SetUpdate(true).SetLink(gameObject);
            });
            t += tabSlideHold;
        }
        seq.InsertCallback(t, () => FinishTabs(selectedTab));

        // 1. A still acorn pops into the selected tab, +0 above it.
        t += acornPopDelay;
        seq.InsertCallback(t, () => { if (tabLabel != null) tabLabel.SetActive(false); });
        seq.Insert(t, tabAcorn.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        seq.Insert(t + 0.05f, txtGain.transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
        seq.Insert(t + 0.05f, txtGain.DOFade(1f, 0.1f));

        // 2. +N counts up to the base gain, then (above ×1) to base × multiplier.
        t += 0.2f;
        seq.InsertCallback(t, () => AudioManager.Sfx(soundCount));
        seq.Insert(t, CountGain(0, gainBase, gainCountDuration));
        t += gainCountDuration + gainHold;
        if (multiplier > 1)
        {
            seq.Insert(t, CountGain(gainBase, gainBase * multiplier, multiplyDuration));
            seq.Insert(t + multiplyDuration, txtGain.transform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.6f));
            t += multiplyDuration + 0.15f + gainHold;
        }

        // 3. The acorn grows a little and starts spinning; then up to maxFlyingAcorns leave the tab one after
        //    another and rain down on the player's acorn icon, each adding its share as it lands.
        seq.Insert(t, tabAcorn.DOScale(growScale, growDuration).SetEase(Ease.OutQuad));
        t += growDuration;
        int total = gainBase * multiplier;
        int count = Mathf.Clamp(total, 1, Mathf.Max(1, maxFlyingAcorns));
        seq.InsertCallback(t, () =>
        {
            CreateFlyers(count);
            StartSpin();
        });
        seq.Insert(t, txtGain.DOFade(0f, 0.25f));
        int shown = playerStartAcorns;
        float flyDuration = FlyDuration();
        for (int k = 0; k < count; k++)
        {
            int index = k;
            // Even shares; the remainder goes to the first ones. The last one lands on the exact total.
            int share = total / count + (k < total % count ? 1 : 0);
            float start = t + k * flyStagger;
            seq.Insert(start, DOVirtual.Float(0f, 1f, flyDuration, v => Fly(index, v)).SetEase(flyEase));
            seq.InsertCallback(start + flyDuration, () =>
            {
                AudioManager.SfxStep(soundLand, index);
                shown += share;
                Land(index, index == count - 1 ? playerEndAcorns : shown);
            });
        }
        t += (count - 1) * flyStagger + flyDuration;
        seq.InsertCallback(t, () =>
        {
            spinning = false;
            if (tabLabel != null) tabLabel.SetActive(true);
        });

        // 4. If the player passed anyone: the row lifts, slides up past the bots, drops.
        //    The slide takes longer the more ranks it climbs (slideDuration for 8 ranks, half to twice that).
        var player = playerRow.transform;
        float landed = t;
        float end = landed;
        int climbed = startRank - targetRank;
        if (climbed > 0)
        {
            float slide = slideDuration * Mathf.Clamp(climbed / 8f, 0.5f, 2f);
            seq.Insert(landed + liftDelay, player.DOScale(liftScale, 0.2f).SetEase(Ease.OutQuad));
            if (playerShadow != null) seq.Insert(landed + liftDelay, playerShadow.DOFade(1f, 0.2f));

            float slideStart = landed + slideDelay;
            seq.InsertCallback(slideStart, () => AudioManager.Sfx(soundRankUp));
            seq.Insert(slideStart, DOVirtual.Float(SlotY(startRank), SlotY(targetRank), slide, OnSlide).SetEase(slideEase));
            for (float a = slideStart; a < slideStart + slide - 0.1f; a += arrowInterval)
                seq.InsertCallback(a, SpawnArrow);

            end = slideStart + slide;
            seq.Insert(end, player.DOScale(1f, 0.2f).SetEase(Ease.OutQuad));
            if (playerShadow != null) seq.Insert(end, playerShadow.DOFade(0f, 0.2f));
        }

        // 5. Continue shows up.
        float done = end + 0.35f;
        seq.Insert(done, continueGroup.DOFade(1f, 0.25f));
        seq.Insert(done, continueGroup.transform.DOScale(1f, 0.25f).SetEase(Ease.OutCubic));
        seq.InsertCallback(done + 0.25f, () =>
        {
            continueGroup.blocksRaycasts = true;
            btnContinue.interactable = true;
        });
    }

    Tween CountGain(int from, int to, float duration) =>
        DOVirtual.Float(from, to, duration, v => txtGain.text = "+" + Mathf.RoundToInt(v)).SetEase(Ease.Linear);

    /// <summary>The tab's acorn is the first flyer; clones of it, stacked on it, are the rest. Paths fan out evenly.</summary>
    void CreateFlyers(int count)
    {
        ClearFlyers();
        var order = new List<float>();
        for (int k = 0; k < count; k++) order.Add(count == 1 ? 0f : Mathf.Lerp(-1f, 1f, k / (float)(count - 1)));
        for (int k = order.Count - 1; k > 0; k--)
        {
            int j = Random.Range(0, k + 1);
            (order[k], order[j]) = (order[j], order[k]);
        }
        for (int k = 0; k < count; k++)
        {
            RectTransform rt = tabAcorn;
            bool clone = k > 0;
            if (clone)
            {
                rt = Instantiate(tabAcorn, tabAcorn.parent, false);
                rt.name = "FlyingAcorn";
                rt.SetSiblingIndex(tabAcorn.GetSiblingIndex()); // under the tab's own acorn
            }
            flyers.Add(new Flyer { rt = rt, img = rt.GetComponent<Image>(), clone = clone, side = order[k] * flySpread });
        }
    }

    void ClearFlyers()
    {
        foreach (var f in flyers)
            if (f.clone && f.rt != null) Destroy(f.rt.gameObject);
        flyers.Clear();
    }

    void StartSpin()
    {
        if (!HasSpin) return;
        // Frames have empty margins: draw them bigger so the acorn itself keeps its size.
        float h = acornHeight * frameContentScale;
        foreach (var f in flyers)
        {
            f.rt.sizeDelta = new Vector2(h * frameAspect, h);
            f.img.preserveAspect = false;
            f.img.sprite = spinFrames[0];
        }
        spinning = true;
        spinStart = Time.unscaledTime;
    }

    /// <summary>Flight time from the tab's acorn to the player's: distance / speed, clamped. The path bends (drops under
    /// the tab, dips below the landing point), so it is a bit longer than the straight line.</summary>
    float FlyDuration()
    {
        if (tabAcorn == null || playerAcornIcon == null || mainPanel == null) return flyMaxDuration;
        Vector3 a = mainPanel.InverseTransformPoint(tabAcorn.position);
        // Measured before the selection glides: the acorn will leave from the selected tab, not where it is now.
        if (highlight != null && tabX != null && tabX.Length > 0)
        {
            int i = Mathf.Clamp(selectedTab, 0, tabX.Length - 1);
            float dx = tabX[i] + (tabOffSize.x - tabOnSize.x) * 0.5f - highlight.rectTransform.anchoredPosition.x;
            var parent = highlight.rectTransform.parent;
            if (parent != null) a += mainPanel.InverseTransformVector(parent.TransformVector(new Vector3(dx, 0f, 0f)));
        }
        Vector3 b = mainPanel.InverseTransformPoint(playerAcornIcon.position);
        float path = Vector2.Distance(a, b) * (1f + flyArc);
        return Mathf.Clamp(path / Mathf.Max(1f, flySpeed), flyMinDuration, Mathf.Max(flyMinDuration, flyMaxDuration));
    }

    void Fly(int index, float k)
    {
        if (index >= flyers.Count) return;
        var f = flyers[index];
        if (f.rt == null) return;
        if (!f.started)
        {
            f.started = true;
            f.rt.SetParent(mainPanel, true); // out of the tab, drawn above the list
            f.rt.SetAsLastSibling();
            f.from = f.rt.position;
        }
        // Read the target every frame: in case the list scrolls.
        // Drops down under the tab first (fanned out sideways), dips a little below the landing point, then swings up into it.
        Vector3 to = playerAcornIcon.position;
        float len = Vector3.Distance(f.from, to);
        Vector3 down = -mainPanel.up, right = mainPanel.right;
        Vector3 c1 = f.from + down * (len * 0.6f) + right * (len * f.side);
        Vector3 c2 = new Vector3(Mathf.Lerp(f.from.x, to.x, 0.35f), to.y, to.z) + down * (len * flyArc) + right * (len * f.side * 0.5f);
        float u = 1f - k;
        f.rt.position = u * u * u * f.from + 3f * u * u * k * c1 + 3f * u * k * k * c2 + k * k * k * to;
        float targetScale = playerAcornIcon.rect.height / Mathf.Max(1f, acornHeight);
        f.rt.localScale = Vector3.one * Mathf.Lerp(growScale, targetScale, k);
    }

    /// <summary>An acorn reaches the player's icon: it goes, the count steps up, the icon punches and lights up.</summary>
    void Land(int index, int acorns)
    {
        if (index < flyers.Count && flyers[index].rt != null) flyers[index].rt.gameObject.SetActive(false);
        playerRow.txtAcorn.text = acorns.ToString();
        playerRow.txtAcorn.transform.DOKill(true);
        playerRow.txtAcorn.transform.DOPunchScale(Vector3.one * 0.25f, 0.25f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        playerAcornIcon.DOKill(true);
        playerAcornIcon.localScale = Vector3.one;
        playerAcornIcon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        LandingGlow();
    }

    // ========== FX ==========
    /// <summary>A UI image for a one-off effect, removed when its tweens end or the popup resets.</summary>
    Image Fx(string fxName, Sprite sprite, Transform parent, Vector3 worldPos, Vector2 size, Color color)
    {
        var go = new GameObject(fxName, typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.position = worldPos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        fxObjects.Add(go);
        return img;
    }

    void EndFx(Image img, float after)
    {
        var go = img.gameObject;
        DOVirtual.DelayedCall(after, () =>
        {
            fxObjects.Remove(go);
            if (go != null) Destroy(go);
        }, true).SetLink(go);
    }

    void LandingGlow() =>
        new UILandingFX { glow = glowSprite, ring = glowRingSprite, sparkle = sparkleSprite, color = glowColor }.Play(playerAcornIcon);

    /// <summary>A yellow arrow rises from the bottom edge of the player's row (drawn over it) and fades: the row is climbing.</summary>
    void SpawnArrow()
    {
        if (arrowSprite == null) return;
        var row = playerRow.Rect;
        float w = row.rect.width, h = row.rect.height;
        // Mostly under the right half (the acorn count), sometimes further left.
        float x = Random.value < 0.7f ? Random.Range(0.55f, 0.92f) : Random.Range(0.1f, 0.55f);
        Vector3 local = new Vector3((x - row.pivot.x) * w, (0f - row.pivot.y) * h - arrowSize.y * 0.3f, 0f);
        var arrow = Fx("RankArrow", arrowSprite, row, row.TransformPoint(local), arrowSize * Random.Range(0.8f, 1.1f), arrowColor);
        var rt = arrow.rectTransform;
        rt.SetAsLastSibling(); // over the row's card
        var c = arrow.color;
        c.a = 0f;
        arrow.color = c;
        rt.DOAnchorPosY(rt.anchoredPosition.y + arrowSize.y * 0.9f, 0.45f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(rt.gameObject);
        arrow.DOFade(1f, 0.12f).SetUpdate(true).SetLink(rt.gameObject);
        arrow.DOFade(0f, 0.2f).SetDelay(0.25f).SetUpdate(true).SetLink(rt.gameObject);
        EndFx(arrow, 0.5f);
    }

    void OnSlide(float y)
    {
        playerPos = y;
        playerRow.Rect.anchoredPosition = new Vector2(0f, y);

        int rank = Mathf.RoundToInt(-y / rowStep) + firstRank;
        while (rank < shownRank)
        {
            // The player passes the bot standing one slot above: it drops into the player's old slot.
            int passed = shownRank - 1;
            if (botAt.TryGetValue(passed, out var bot))
            {
                botAt.Remove(passed);
                botAt[shownRank] = bot;
                bot.SetRank(shownRank);
                bot.Rect.DOAnchorPosY(SlotY(shownRank), botShiftDuration).SetUpdate(true).SetLink(bot.gameObject);
            }
            shownRank--;
            playerRow.SetRank(shownRank);
            AudioManager.SfxStep(soundPass, passes++);
        }
        ScrollToPlayer();
    }

    void ScrollToPlayer()
    {
        float viewH = viewport.rect.height;
        float max = Mathf.Max(0f, SlotCount * rowStep - viewH);
        float y = -playerPos + rowStep * 0.5f - viewH * 0.5f;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
    }

    // ========== CLOSE ==========
    void OnClickContinue()
    {
        btnContinue.interactable = false;
        Close();
        OnContinue?.Invoke();
    }

    void Kill()
    {
        seq?.Kill();
        seq = null;
        tabAcorn.DOKill();
        txtGain.DOKill();
        txtGain.transform.DOKill();
        playerAcornIcon.DOKill(true);
        countCts?.Cancel();
        countCts = null;
        playerRow.transform.DOKill();
        playerRow.txtAcorn.transform.DOKill(true);
        foreach (var row in pool) row.Rect.DOKill();
        if (tabs != null)
            foreach (var tab in tabs)
                if (tab != null) tab.rectTransform.DOKill(true);
        if (highlight != null) highlight.rectTransform.DOKill(true);
        ClearFlyers();
        foreach (var go in fxObjects)
            if (go != null) Destroy(go);
        fxObjects.Clear();
    }

    protected override void OnDestroy()
    {
        Kill();
        base.OnDestroy();
    }
}
