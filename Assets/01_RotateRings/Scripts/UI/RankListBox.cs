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
    [Tooltip("One per entry of Multipliers, left to right; each has its label as a TMP child.")]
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

    [Header("Art")]
    [SerializeField] Sprite[] botAvatars;
    [SerializeField] Sprite playerAvatar;
    [SerializeField] string playerName = "You";
    [SerializeField] string[] botNames =
    {
        "Aaron", "Wayne", "Aoi Tora", "Swift-Bolt", "Yuki Hana", "Nova Wolf", "Luna", "Milo", "Hazel", "Oliver",
        "Pip", "Nutmeg", "Clover", "Juniper", "Basil", "Maple", "Rowan", "Willow", "Poppy", "Finn"
    };

    [Header("Ranks")]
    [SerializeField] int firstRank = 30;
    [SerializeField] int lastRank = 45;
    [SerializeField] int startRankMin = 42;
    [Tooltip("Exclusive, as Random.Range.")]
    [SerializeField] int startRankMax = 44;
    [SerializeField] int targetRank = 34;

    [Header("Acorns")]
    [SerializeField] int topAcorns = 60;
    [SerializeField] int acornStep = 3;
    [SerializeField] int acornJitter = 2;

    [Header("Layout")]
    [Tooltip("Row height + spacing.")]
    [SerializeField] float rowStep = 132f;

    [Header("Timeline")]
    [SerializeField] float acornPopDelay = 0.3f;
    [Tooltip("+0 counting up to the base gain, the acorn still.")]
    [SerializeField] float gainCountDuration = 0.4f;
    [Tooltip("Pause after each count.")]
    [SerializeField] float gainHold = 0.2f;
    [Tooltip("Base gain counting up to base × multiplier (skipped at ×1).")]
    [SerializeField] float multiplyDuration = 0.35f;
    [Tooltip("Then the acorn grows a little, starts spinning and flies.")]
    [SerializeField] float growScale = 1.2f;
    [SerializeField] float growDuration = 0.25f;
    [SerializeField] float flyDuration = 0.5f;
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

    public Action OnContinue;

    /// <summary>Tab values, left to right. GameConfigSO.AcornMultiplier picks one.</summary>
    public static readonly int[] Multipliers = { 1, 2, 4, 8, 10 };

    readonly List<RankRow> pool = new();
    readonly Dictionary<int, RankRow> botAt = new(); // rank -> bot row standing there
    Sequence seq;
    Vector2 tabAcornHome;
    GameObject tabLabel; // label of the selected tab, hidden while the acorn sits there
    int multiplier, gainBase;
    Image tabAcornImage;
    Sprite tabAcornStill;
    Vector2 acornSize;
    float acornHeight; // on-screen height of the acorn itself, without the frames' margins
    bool spinning;
    float spinStart;
    CancellationTokenSource countCts;
    int startRank, shownRank, playerStartAcorns, playerEndAcorns;
    float playerPos;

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
        tabAcornImage = tabAcorn.GetComponent<Image>();
        tabAcornStill = tabAcornImage.sprite;
        acornSize = tabAcorn.sizeDelta;
        acornHeight = acornSize.y;
    }

    protected override void InitState()
    {
        Kill();
        int m = GameConfigSO.Instance.AcornMultiplier;
        int tab = Mathf.Max(0, Array.IndexOf(Multipliers, m));
        multiplier = Multipliers[tab];
        SetupTabs(tab);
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
            tabAcornImage.sprite = spinFrames[(int)((Time.unscaledTime - spinStart) * spinFps) % spinFrames.Length];
        if (txtTimer == null) return;
        var left = DateTime.Today.AddDays(1) - DateTime.Now;
        txtTimer.text = $"{(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }

    // ========== DATA ==========
    int[] acornsAt; // acorns of whoever stands at each rank before the slide, index = rank - firstRank

    void BuildFakeData()
    {
        startRank = Random.Range(startRankMin, startRankMax);
        shownRank = startRank;

        // Strictly decreasing by rank, so the order always holds.
        acornsAt = new int[SlotCount];
        int v = topAcorns + Random.Range(0, acornJitter + 1);
        for (int i = 0; i < SlotCount; i++)
        {
            acornsAt[i] = Mathf.Max(SlotCount - i, v);
            v -= acornStep + Random.Range(0, acornJitter + 1);
        }
        playerStartAcorns = acornsAt[startRank - firstRank];
        // Just enough to pass the bot at targetRank, rounded up to a multiple of the multiplier.
        int needed = acornsAt[targetRank - firstRank] + 1 - playerStartAcorns;
        gainBase = Mathf.Max(1, Mathf.CeilToInt(needed / (float)multiplier));
        playerEndAcorns = playerStartAcorns + gainBase * multiplier;
        // Rounding up may overshoot: keep every bot above targetRank ahead of the player's final count.
        int floor = playerEndAcorns;
        for (int rank = targetRank - 1; rank >= firstRank; rank--)
        {
            int i = rank - firstRank;
            if (acornsAt[i] <= floor) acornsAt[i] = floor + acornStep;
            floor = acornsAt[i];
        }

        var names = new List<string>(botNames);
        for (int i = names.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (names[i], names[j]) = (names[j], names[i]);
        }

        botAt.Clear();
        int b = 0;
        for (int rank = firstRank; rank <= lastRank; rank++)
        {
            if (rank == startRank) continue;
            var row = pool[b];
            string n = names.Count > 0 ? names[b % names.Count] : "Player";
            Sprite avatar = botAvatars != null && botAvatars.Length > 0 ? botAvatars[Random.Range(0, botAvatars.Length)] : null;
            row.Set(rank, n, acornsAt[rank - firstRank], avatar);
            botAt[rank] = row;
            b++;
        }
        playerRow.Set(startRank, playerName, playerStartAcorns, playerAvatar);
        playerRow.txtRank.text = startRank.ToString();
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
    void SetupTabs(int selected)
    {
        if (tabs == null || tabs.Length == 0) return;
        float total = 0f;
        for (int i = 0; i < tabs.Length; i++) total += (i == selected ? tabOnSize.x : tabOffSize.x) - (i > 0 ? tabOverlap : 0f);
        float x = -total * 0.5f;
        for (int i = 0; i < tabs.Length; i++)
        {
            bool on = i == selected, first = i == 0, last = i == tabs.Length - 1;
            var img = tabs[i];
            img.sprite = on ? (first ? tabOnFirst : last ? tabOnLast : tabOnMid)
                            : (first ? tabOffFirst : last ? tabOffLast : tabOffMid);
            var r = img.rectTransform;
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = on ? tabOnSize : tabOffSize;
            if (i > 0) x -= tabOverlap;
            r.anchoredPosition = new Vector2(x, 0f);
            x += r.sizeDelta.x;

            var label = img.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "×" + Multipliers[Mathf.Min(i, Multipliers.Length - 1)];
                label.color = on ? tabLabelOnColor : tabLabelOffColor;
                var mat = on ? tabLabelOnMaterial : tabLabelOffMaterial;
                if (mat != null) label.fontSharedMaterial = mat;
                label.gameObject.SetActive(true);
            }
        }
        // The selected tab sits on top of its neighbours; the acorn and +N go with it.
        var sel = tabs[selected].rectTransform;
        sel.SetAsLastSibling();
        tabLabel = tabs[selected].GetComponentInChildren<TMP_Text>(true)?.gameObject;
        var gain = txtGain.rectTransform;
        gain.SetParent(sel.parent, false);
        gain.SetAsLastSibling();
        gain.anchoredPosition = new Vector2(sel.anchoredPosition.x + sel.sizeDelta.x * 0.5f - 6f, gain.anchoredPosition.y);
    }

    // ========== MOTION ==========
    void ResetTabAcorn()
    {
        flying = false;
        spinning = false;
        tabAcornImage.sprite = tabAcornStill;
        tabAcornImage.preserveAspect = true;
        tabAcorn.sizeDelta = acornSize;
        tabAcorn.SetParent(tabs != null && tabs.Length > 0 ? tabs[Array.IndexOf(Multipliers, multiplier)].transform : tabAcorn.parent, false);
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
        seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

        // 1. A still acorn pops into the selected tab, +0 above it.
        float t = acornPopDelay;
        seq.InsertCallback(t, () => { if (tabLabel != null) tabLabel.SetActive(false); });
        seq.Insert(t, tabAcorn.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
        seq.Insert(t + 0.1f, txtGain.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
        seq.Insert(t + 0.1f, txtGain.DOFade(1f, 0.15f));

        // 2. +N counts up to the base gain, then (above ×1) to base × multiplier.
        t += 0.4f;
        seq.Insert(t, CountGain(0, gainBase, gainCountDuration));
        t += gainCountDuration + gainHold;
        if (multiplier > 1)
        {
            seq.Insert(t, CountGain(gainBase, gainBase * multiplier, multiplyDuration));
            seq.Insert(t + multiplyDuration, txtGain.transform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.6f));
            t += multiplyDuration + 0.3f + gainHold;
        }

        // 3. The acorn grows a little, starts spinning, then flies down to the player's acorn icon.
        seq.Insert(t, tabAcorn.DOScale(growScale, growDuration).SetEase(Ease.OutQuad));
        t += growDuration;
        seq.InsertCallback(t, StartSpin);
        seq.Insert(t, DOVirtual.Float(0f, 1f, flyDuration, Fly).SetEase(flyEase));
        seq.Insert(t, txtGain.DOFade(0f, 0.25f));
        t += flyDuration;
        seq.InsertCallback(t, () =>
        {
            spinning = false;
            tabAcorn.gameObject.SetActive(false);
            if (tabLabel != null) tabLabel.SetActive(true);
            playerAcornIcon.DOPunchScale(Vector3.one * 0.35f, 0.3f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        });

        // 4. The player row lifts, slides up past the bots, drops.
        var player = playerRow.transform;
        float landed = t;
        seq.Insert(landed + liftDelay, player.DOScale(liftScale, 0.2f).SetEase(Ease.OutQuad));
        if (playerShadow != null) seq.Insert(landed + liftDelay, playerShadow.DOFade(1f, 0.2f));

        float slideStart = landed + slideDelay;
        seq.Insert(slideStart, DOVirtual.Float(SlotY(startRank), SlotY(targetRank), slideDuration, OnSlide).SetEase(slideEase));
        seq.InsertCallback(slideStart, CountAcorns);

        float end = slideStart + slideDuration;
        seq.Insert(end, player.DOScale(1f, 0.2f).SetEase(Ease.OutQuad));
        if (playerShadow != null) seq.Insert(end, playerShadow.DOFade(0f, 0.2f));

        // 5. Continue shows up.
        float shown = end + 0.35f;
        seq.Insert(shown, continueGroup.DOFade(1f, 0.25f));
        seq.Insert(shown, continueGroup.transform.DOScale(1f, 0.25f).SetEase(Ease.OutCubic));
        seq.InsertCallback(shown + 0.25f, () =>
        {
            continueGroup.blocksRaycasts = true;
            btnContinue.interactable = true;
        });
    }

    Vector3 flyFrom;
    bool flying;

    Tween CountGain(int from, int to, float duration) =>
        DOVirtual.Float(from, to, duration, v => txtGain.text = "+" + Mathf.RoundToInt(v)).SetEase(Ease.Linear);

    void StartSpin()
    {
        if (!HasSpin) return;
        // Frames have empty margins: draw them bigger so the acorn itself keeps its size.
        float h = acornHeight * frameContentScale;
        tabAcorn.sizeDelta = new Vector2(h * frameAspect, h);
        tabAcornImage.preserveAspect = false;
        tabAcornImage.sprite = spinFrames[0];
        spinning = true;
        spinStart = Time.unscaledTime;
    }

    void Fly(float k)
    {
        if (!flying)
        {
            flying = true;
            tabAcorn.SetParent(mainPanel, true); // out of the tab, drawn above the list
            flyFrom = tabAcorn.position;
        }
        // Read the target every frame: in case the list scrolls.
        // Drops down under the tab first, dips a little below the landing point, then swings up into it.
        Vector3 to = playerAcornIcon.position;
        float len = Vector3.Distance(flyFrom, to);
        Vector3 down = -mainPanel.up;
        Vector3 c1 = flyFrom + down * (len * 0.6f);
        Vector3 c2 = new Vector3(Mathf.Lerp(flyFrom.x, to.x, 0.35f), to.y, to.z) + down * (len * flyArc);
        float u = 1f - k;
        tabAcorn.position = u * u * u * flyFrom + 3f * u * u * k * c1 + 3f * u * k * k * c2 + k * k * k * to;
        float targetScale = playerAcornIcon.rect.height / Mathf.Max(1f, acornHeight);
        tabAcorn.localScale = Vector3.one * Mathf.Lerp(growScale, targetScale, k);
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
        }
        ScrollToPlayer();
    }

    void CountAcorns()
    {
        countCts?.Cancel();
        countCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        playerRow.txtAcorn.CountTo(playerEndAcorns, slideDuration, playerStartAcorns,
            v => Mathf.RoundToInt((float)v).ToString(), countCts.Token).Forget();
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
        foreach (var row in pool) row.Rect.DOKill();
    }

    protected override void OnDestroy()
    {
        Kill();
        base.OnDestroy();
    }
}
