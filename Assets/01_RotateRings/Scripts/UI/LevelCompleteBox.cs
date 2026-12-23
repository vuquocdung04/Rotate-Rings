using RotateRings;
using System;
using System.Threading;
using DG.Tweening;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Great Work!" popup after the rank list: squirrel over turning light rays, ribbon, the level's score counting up,
/// confetti. Its button names the next level and starts it. Below it, a gift bar: one segment per level of the cycle;
/// this level's segment fills. On the last one the screen dims, a gift box falls in and opens (Spine) on a reward to claim.
/// </summary>
public class LevelCompleteBox : BaseBox, IPopupScale
{
    public override bool ShowsTopBar => false;

    [SerializeField] RectTransform rays;
    [Tooltip("spine_jieusuan_songshu_01: plays Open once, then loops Idle.")]
    [SerializeField] SkeletonGraphic squirrel;
    [SpineAnimation(dataField: "squirrel")] [SerializeField] string openAnimation = "open";
    [SpineAnimation(dataField: "squirrel")] [SerializeField] string idleAnimation = "idle1";
    [Tooltip("Looped once the Next button lights up (after the gift's reward lands in it, when there is one): glow sticks, cheering.")]
    [SpineAnimation(dataField: "squirrel")] [SerializeField] string cheerAnimation = "idle3";
    [SerializeField] float cheerMix = 0.2f;
    [SerializeField] RectTransform ribbon;
    [SerializeField] CanvasGroup scoreGroup;
    [SerializeField] TMP_Text txtScore;
    [SerializeField] CanvasGroup message;
    [SerializeField] Button btnNext;
    [SerializeField] TMP_Text txtNext;
    [SerializeField] UIConfettiBurst confetti;

    [Header("Gift bar")]
    [SerializeField] CanvasGroup giftPanel;
    [Tooltip("\"Only N levels left!\"")]
    [SerializeField] TMP_Text txtLevelsLeft;
    [SerializeField] Color leftNumberColor = new Color32(63, 160, 40, 255);
    [SerializeField] string giftReadyText = "Reward Unlocked!";
    [Tooltip("Holds the segments (a HorizontalLayoutGroup).")]
    [SerializeField] RectTransform segmentRoot;
    [Tooltip("One empty segment with a child Image named Fill (pivot left). Cloned per level; stays inactive.")]
    [SerializeField] Image segmentTemplate;
    [Tooltip("Still gift at the end of the bar.")]
    [SerializeField] RectTransform giftIcon;
    [SerializeField] float segmentFillDuration = 0.35f;

    [Header("Gift open")]
    [Tooltip("Full-screen layer over the popup, with a dark Image that blocks taps. Inactive until the gift is ready.")]
    [SerializeField] CanvasGroup giftLayer;
    [SerializeField] float giftDim = 0.85f;
    [Tooltip("spine_daily_box: 01 blue, 02 red. Bounces, squashes, its lid flies off, then it fades.")]
    [SerializeField] SkeletonGraphic giftSpine;
    [SpineAnimation(dataField: "giftSpine")] [SerializeField] string giftAnimation = "02";
    [Tooltip("Animation time held while the box falls (whole box, full size); it plays on from here once it lands.")]
    [SerializeField] float giftFallPose = 0.6f;
    [Tooltip("Animation time the lid flies off: the reward shows then.")]
    [SerializeField] float giftLidTime = 1.5f;
    [SerializeField] float giftFallHeight = 1500f;
    [SerializeField] float giftFallDuration = 0.45f;

    [Header("Gift reward")]
    [Tooltip("\"Congratulations!\", the reward and the Claim buttons; shown when the box bursts.")]
    [SerializeField] CanvasGroup rewardGroup;
    [SerializeField] RectTransform rewardTitle;
    [SerializeField] RectTransform rewardRays;
    [SerializeField] Image rewardIcon;
    [SerializeField] TMP_Text txtRewardAmount;
    [SerializeField] Button btnClaimDouble;
    [SerializeField] Button btnClaim;
    [Tooltip("Boosters in the gift (x2 on Claim x2): one kind, picked at random among those the player has unlocked. " +
             "0 = no boosters, the gift is Reward Id below.")]
    [Min(0)] [SerializeField] int giftBoosterAmount = 1;
    [Tooltip("RewardKeys id granted when there is no booster to give (none unlocked yet, or the amount above is 0).")]
    [SerializeField] string rewardId = RewardKeys.Coin;
    [SerializeField] int rewardAmount = 50;
    [Tooltip("Leave empty to use the reward catalog's icon.")]
    [SerializeField] Sprite rewardIconOverride;

    [Tooltip("Where the reward starts when the box bursts, from the box's pivot: it rises out of the box to its place.")]
    [SerializeField] Vector2 rewardRiseFrom = new(0f, 120f);
    [SerializeField] float rewardRiseDuration = 0.45f;
    [Tooltip("On Claim the reward jumps into the Next button.")]
    [SerializeField] float claimJumpPower = 260f;
    [SerializeField] float claimJumpDuration = 0.55f;

    /// <summary>Claim x2 asks for this (e.g. a rewarded ad) and gets back true to double. Unset: it doubles at once.</summary>
    public Action<Action<bool>> RequestDoubleReward;

    [Header("Motion")]
    [Tooltip("Degrees per second.")]
    [SerializeField] float lightSpin = 20f;
    [SerializeField] float scoreCountDuration = 0.8f;

    [Header("Sounds (AudioKeys)")]
    [SerializeField] string soundSquirrel = AudioKeys.VO_SQUIRREL;
    [SerializeField] string soundSegmentFill = AudioKeys.PROGRESS_UP;
    [Tooltip("The gift box lands.")]
    [SerializeField] string soundGiftLand = AudioKeys.CHEST_POP;
    [Tooltip("The lid flies off.")]
    [SerializeField] string soundGiftOpen = AudioKeys.CHEST_UNLOCK;
    [Tooltip("The reward rises out of the box.")]
    [SerializeField] string soundReward = AudioKeys.REWARD_OPEN;
    [SerializeField] string soundClaimDouble = AudioKeys.REWARD_DOUBLE;
    [Tooltip("The reward lands in the Next button.")]
    [SerializeField] string soundClaimLand = AudioKeys.ITEM_ADD;

    public Action OnNext;

    int score, giftDone, giftTotal;
    BoosterType? giftBooster; // what the open gift holds; null = rewardId
    Vector2 giftHome, titleHome, iconHome;
    Transform iconParent;
    int iconSibling;
    Sequence giftSeq;
    readonly System.Collections.Generic.List<Image> fills = new();
    Sequence seq;
    CancellationTokenSource countCts;

    /// <summary>Call before Show. giftDone: levels cleared in this gift cycle, this one included (1..giftTotal).</summary>
    public void Setup(int levelScore, int nextLevel, int giftDone, int giftTotal)
    {
        score = levelScore;
        txtNext.text = $"Level {nextLevel}";
        this.giftTotal = Mathf.Max(1, giftTotal);
        this.giftDone = Mathf.Clamp(giftDone, 1, this.giftTotal);
    }

    bool GiftReady => giftDone >= giftTotal;

    protected override void Init()
    {
        btnNext.onClick.AddListener(OnClickNext);
        if (giftSpine != null) giftHome = giftSpine.rectTransform.anchoredPosition;
        if (rewardTitle != null) titleHome = rewardTitle.anchoredPosition;
        if (rewardIcon != null)
        {
            iconHome = rewardIcon.rectTransform.anchoredPosition;
            iconParent = rewardIcon.transform.parent;
            iconSibling = rewardIcon.transform.GetSiblingIndex();
        }
        if (btnClaim != null) btnClaim.onClick.AddListener(() => ClaimGift(false));
        if (btnClaimDouble != null) btnClaimDouble.onClick.AddListener(() => ClaimGift(true));
    }

    protected override void InitState()
    {
        Kill();
        txtScore.text = "0";
        PlaySquirrel();
        ribbon.localScale = Vector3.zero;
        scoreGroup.alpha = 0f;
        message.alpha = 0f;
        btnNext.transform.localScale = Vector3.zero;
        btnNext.interactable = false;
        if (confetti != null) confetti.Clear();
        ResetGiftBar();

        rays.DOKill();
        rays.localRotation = Quaternion.identity;
        rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / Mathf.Max(1f, lightSpin), RotateMode.FastBeyond360)
            .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject);

        seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        seq.InsertCallback(0.2f, () => AudioManager.Sfx(soundSquirrel));
        seq.Insert(0.35f, ribbon.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
        seq.InsertCallback(0.45f, () => { if (confetti != null) confetti.Play(); });
        seq.Insert(0.6f, scoreGroup.DOFade(1f, 0.2f));
        seq.InsertCallback(0.6f, CountScore);
        seq.Insert(0.75f, message.DOFade(1f, 0.3f));
        seq.Insert(0.9f, btnNext.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
        seq.InsertCallback(1.2f, () =>
        {
            // With a gift, Next stays off (and the squirrel waits) until its reward is claimed: see FinishGift.
            if (!GiftReady) EnableNext();
        });

        // Gift bar: this level's segment fills, then the count (or the gift) updates.
        seq.Insert(0.9f, giftPanel.DOFade(1f, 0.3f));
        var fill = fills[giftDone - 1].rectTransform;
        seq.Insert(1.3f, fill.DOScaleX(1f, segmentFillDuration).SetEase(Ease.OutQuad));
        seq.InsertCallback(1.3f, () => AudioManager.Sfx(soundSegmentFill));
        seq.InsertCallback(1.3f + segmentFillDuration, () =>
        {
            SetLevelsLeft(giftTotal - giftDone);
            if (GiftReady) DropGift();
        });
    }

    // ========== GIFT BAR ==========
    void ResetGiftBar()
    {
        giftPanel.alpha = 0f;
        segmentTemplate.gameObject.SetActive(false);
        while (fills.Count < giftTotal)
        {
            var seg = Instantiate(segmentTemplate, segmentRoot);
            fills.Add(seg.transform.Find("Fill").GetComponent<Image>());
        }
        for (int i = 0; i < fills.Count; i++)
        {
            var seg = fills[i].transform.parent.gameObject;
            seg.SetActive(i < giftTotal);
            fills[i].rectTransform.DOKill();
            // Levels already cleared before this one show full; this one fills during the show.
            fills[i].rectTransform.localScale = new Vector3(i < giftDone - 1 ? 1f : 0f, 1f, 1f);
        }
        SetLevelsLeft(giftTotal - giftDone + 1);

        giftIcon.DOKill();
        giftIcon.localScale = Vector3.one;
        giftSeq?.Kill();
        if (giftLayer != null)
        {
            giftLayer.DOKill();
            giftLayer.gameObject.SetActive(false);
        }
    }

    void SetLevelsLeft(int left)
    {
        if (left <= 0)
        {
            txtLevelsLeft.text = giftReadyText;
            return;
        }
        string hex = ColorUtility.ToHtmlStringRGB(leftNumberColor);
        txtLevelsLeft.text = $"Only <color=#{hex}>{left}</color> {(left == 1 ? "level" : "levels")} left!";
    }

    /// <summary>Dims the screen; the gift box falls in, bounces and throws its lid off; the reward and its Claim buttons show.</summary>
    void DropGift()
    {
        giftIcon.DOPunchScale(Vector3.one * 0.3f, 0.35f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        if (giftLayer == null || giftSpine == null || rewardGroup == null)
        {
            EnableNext(); // no gift to open: don't leave the player stuck
            return;
        }

        giftLayer.gameObject.SetActive(true);
        giftLayer.alpha = 1f;
        giftLayer.blocksRaycasts = true;
        var dim = giftLayer.GetComponent<Image>();
        if (dim != null)
        {
            dim.DOKill();
            dim.color = new Color(0f, 0f, 0f, 0f);
        }
        ResetReward();

        // Hold the whole box while it falls; the Spine takes over once it lands.
        var box = giftSpine.rectTransform;
        box.DOKill();
        giftSpine.gameObject.SetActive(true);
        giftSpine.UnscaledTime = true;
        giftSpine.freeze = true;
        if (!giftSpine.IsValid) giftSpine.Initialize(false);
        var state = giftSpine.AnimationState;
        state.ClearTracks();
        giftSpine.Skeleton.SetToSetupPose();
        state.SetAnimation(0, giftAnimation, false).TrackTime = giftFallPose;
        giftSpine.Update(0f);
        giftSpine.LateUpdate();
        box.anchoredPosition = giftHome + Vector2.up * giftFallHeight;
        box.localScale = Vector3.one;

        giftSeq?.Kill();
        giftSeq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        if (dim != null) giftSeq.Insert(0f, dim.DOFade(giftDim, 0.25f));

        float t = 0.15f;
        giftSeq.Insert(t, box.DOAnchorPos(giftHome, giftFallDuration).SetEase(Ease.InQuad));
        t += giftFallDuration;
        giftSeq.InsertCallback(t, () =>
        {
            giftSpine.freeze = false;
            AudioManager.Sfx(soundGiftLand);
        });
        giftSeq.Insert(t, box.DOScale(new Vector3(1.15f, 0.85f, 1f), 0.08f).SetEase(Ease.OutQuad));
        giftSeq.Insert(t + 0.08f, box.DOScale(1f, 0.25f).SetEase(Ease.OutBack));

        t += Mathf.Max(0f, giftLidTime - giftFallPose);
        giftSeq.InsertCallback(t, () =>
        {
            AudioManager.Sfx(soundGiftOpen);
            if (confetti != null) confetti.BurstAt(box.position, 36, 160f, 130f, 0.7f);
        });
        // The lid flies up and fades by the end of the animation; the reward takes its place.
        ShowReward(t + 0.2f);
        giftSeq.InsertCallback(t + 0.3f, () => giftSpine.gameObject.SetActive(false));
    }

    void ResetReward()
    {
        giftBooster = PickGiftBooster();
        Sprite icon = giftBooster is { } b ? Boosters.Setting(b)?.icon
            : rewardIconOverride != null ? rewardIconOverride
            : RewardManager.Instance != null ? RewardManager.Instance.GetIcon(rewardId) : null;
        if (icon != null) rewardIcon.sprite = icon;
        rewardIcon.preserveAspect = true;
        // A claim jumped it out to the Next button: back in the reward group.
        var iconRect = rewardIcon.rectTransform;
        iconRect.DOKill();
        if (iconRect.parent != iconParent)
        {
            iconRect.SetParent(iconParent, false);
            iconRect.SetSiblingIndex(iconSibling);
        }
        iconRect.anchoredPosition = iconHome;
        iconRect.localScale = Vector3.one;
        rewardIcon.gameObject.SetActive(true);
        txtRewardAmount.text = GiftAmountText(1);

        rewardGroup.DOKill();
        rewardGroup.alpha = 0f;
        rewardGroup.interactable = false;
        rewardGroup.gameObject.SetActive(false);
        if (rewardRays != null) rewardRays.DOKill();
    }

    BoosterType? PickGiftBooster()
    {
        if (giftBoosterAmount <= 0) return null;
        var unlocked = new System.Collections.Generic.List<BoosterType>();
        foreach (var t in Boosters.All)
            if (Boosters.Setting(t) != null && !Boosters.IsLocked(t)) unlocked.Add(t);
        if (unlocked.Count == 0) return null;
        return unlocked[UnityEngine.Random.Range(0, unlocked.Count)];
    }

    string GiftAmountText(int times)
    {
        if (giftBooster != null) return $"×{giftBoosterAmount * times}";
        var manager = RewardManager.Instance;
        return manager != null ? manager.Format(rewardId, rewardAmount * times) : (rewardAmount * times).ToString();
    }

    /// <summary>Adds the reward's entrance to giftSeq from time t.</summary>
    void ShowReward(float t)
    {
        giftSeq.InsertCallback(t, () =>
        {
            AudioManager.Sfx(soundReward);
            rewardGroup.gameObject.SetActive(true);
            if (rewardRays != null)
                rewardRays.DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / Mathf.Max(1f, lightSpin), RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject);
        });
        giftSeq.Insert(t, rewardGroup.DOFade(1f, 0.15f));

        if (rewardRays != null)
        {
            rewardRays.localScale = Vector3.zero;
            giftSeq.Insert(t, rewardRays.DOScale(1f, 0.4f).SetEase(Ease.OutBack));
        }
        // The reward rises out of the box (small) to its place, growing as it goes.
        var icon = rewardIcon.rectTransform;
        icon.localScale = Vector3.zero;
        giftSeq.InsertCallback(t, () =>
        {
            var box = giftSpine.rectTransform;
            icon.position = box.TransformPoint((Vector3)rewardRiseFrom);
            icon.localScale = Vector3.one * 0.3f;
        });
        giftSeq.Insert(t, icon.DOAnchorPos(iconHome, rewardRiseDuration).SetEase(Ease.OutBack));
        giftSeq.Insert(t, icon.DOScale(1f, rewardRiseDuration).SetEase(Ease.OutBack));
        txtRewardAmount.transform.localScale = Vector3.zero;
        giftSeq.Insert(t + 0.2f, txtRewardAmount.transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack));

        if (rewardTitle != null)
        {
            rewardTitle.anchoredPosition = titleHome + Vector2.up * 160f;
            rewardTitle.localScale = Vector3.one * 1.25f;
            giftSeq.Insert(t + 0.1f, rewardTitle.DOAnchorPos(titleHome, 0.4f).SetEase(Ease.OutBack));
            giftSeq.Insert(t + 0.1f, rewardTitle.DOScale(1f, 0.4f).SetEase(Ease.OutBack));
        }

        float b = t + 0.45f;
        foreach (var btn in new[] { btnClaimDouble, btnClaim })
        {
            if (btn == null) continue;
            btn.transform.localScale = Vector3.zero;
            giftSeq.Insert(b, btn.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            b += 0.1f;
        }
        giftSeq.InsertCallback(b + 0.2f, () => rewardGroup.interactable = true);
    }

    void ClaimGift(bool twice)
    {
        if (!rewardGroup.interactable) return;
        rewardGroup.interactable = false;
        if (twice && RequestDoubleReward != null) RequestDoubleReward(ok => FinishGift(ok ? 2 : 1));
        else FinishGift(twice ? 2 : 1);
    }

    void FinishGift(int times)
    {
        var manager = RewardManager.Instance;
        if (giftBooster is { } booster) Boosters.Add(booster, giftBoosterAmount * times); // saved with the player's boosters
        else if (manager != null && !string.IsNullOrEmpty(rewardId)) manager.Grant(rewardId, rewardAmount * times);
        else Debug.LogWarning($"[LevelCompleteBox] Gift not granted: no RewardManager or reward id ({rewardId} x{rewardAmount * times}).");

        if (times > 1)
        {
            AudioManager.Sfx(soundClaimDouble);
            txtRewardAmount.text = GiftAmountText(times);
            txtRewardAmount.transform.DOPunchScale(Vector3.one * 0.4f, 0.3f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        }
        giftSeq?.Kill();
        giftSeq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        float t = times > 1 ? 0.3f : 0f;

        // The reward jumps out of the dimmed layer into the Next button, while the layer fades away under it.
        var icon = rewardIcon.rectTransform;
        giftSeq.InsertCallback(t, () =>
        {
            icon.SetParent(mainPanel, true);
            icon.SetAsLastSibling();
            if (rewardRays != null) rewardRays.DOKill();
        });
        giftSeq.Insert(t, giftLayer.DOFade(0f, 0.3f));
        Vector3 target = btnNext.transform.position;
        float power = claimJumpPower * mainPanel.lossyScale.y;
        giftSeq.Insert(t, icon.DOJump(target, power, 1, claimJumpDuration).SetEase(Ease.InQuad));
        giftSeq.Insert(t, icon.DOScale(0.35f, claimJumpDuration).SetEase(Ease.InQuad));
        t += claimJumpDuration;
        giftSeq.InsertCallback(t, () =>
        {
            AudioManager.Sfx(soundClaimLand);
            rewardIcon.gameObject.SetActive(false);
            giftLayer.gameObject.SetActive(false);
            if (confetti != null) confetti.BurstAt(btnNext.transform.position, 18, 120f, 100f, 0.5f);
            btnNext.transform.DOKill(true);
            btnNext.transform.localScale = Vector3.one;
            btnNext.transform.DOPunchScale(Vector3.one * 0.15f, 0.35f, 6, 0.6f).SetUpdate(true).SetLink(gameObject);
        });
        giftSeq.InsertCallback(t + 0.2f, () => btnNext.interactable = true);
        giftSeq.InsertCallback(t, Cheer);
    }

    void PlaySquirrel()
    {
        if (squirrel == null) return;
        squirrel.UnscaledTime = true; // popups run on unscaled time
        if (!squirrel.IsValid) squirrel.Initialize(false);
        var state = squirrel.AnimationState;
        state.ClearTracks();
        squirrel.Skeleton.SetToSetupPose();
        state.SetAnimation(0, openAnimation, false);
        state.AddAnimation(0, idleAnimation, true, 0f);
        squirrel.Update(0f);
    }

    void EnableNext()
    {
        btnNext.interactable = true;
        Cheer();
    }

    /// <summary>The Next button lights up: the squirrel switches to its cheering loop.</summary>
    void Cheer()
    {
        if (squirrel == null || string.IsNullOrEmpty(cheerAnimation)) return;
        if (!squirrel.IsValid) squirrel.Initialize(false);
        var entry = squirrel.AnimationState.SetAnimation(0, cheerAnimation, true);
        if (entry != null) entry.MixDuration = cheerMix;
    }

    void CountScore()
    {
        countCts?.Cancel();
        countCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        txtScore.CountTo(score, scoreCountDuration, 0, v => Mathf.RoundToInt((float)v).ToString("N0"), countCts.Token).Forget();
    }

    void OnClickNext()
    {
        btnNext.interactable = false;
        Close();
        OnNext?.Invoke();
    }

    void Kill()
    {
        seq?.Kill();
        seq = null;
        giftSeq?.Kill();
        giftSeq = null;
        countCts?.Cancel();
        countCts = null;
    }

    protected override void OnDestroy()
    {
        Kill();
        base.OnDestroy();
    }
}
