using System;
using DG.Tweening;
using RotateRings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Buy popup for one booster: ribbon with its name, the big icon over turning light rays, "×N", a description,
/// a free button (e.g. for a rewarded video) and a buy button priced in coins.
/// Texts, icon and price come from GameConfigSO's booster settings. Open it with Setup(type) then Show.
/// </summary>
public class BuyBoosterBox : BaseBox, IPopupScale
{
    [SerializeField] TMP_Text txtTitle;
    [SerializeField] RectTransform rays;
    [SerializeField] Image imgIcon;
    [SerializeField] TMP_Text txtAmount;
    [SerializeField] TMP_Text txtDescription;
    [SerializeField] Button btnBuy;
    [SerializeField] TMP_Text txtPrice;
    [SerializeField] Button btnFree;
    [SerializeField] TMP_Text txtFree;
    [SerializeField] string notEnoughCoins = "Not enough coins";
    [Tooltip("Degrees per second.")]
    [SerializeField] float lightSpin = 20f;
    [SerializeField] string soundGranted = AudioKeys.ITEM_ADD;
    [SerializeField] string soundNoCoins = AudioKeys.UI_DENY;

    /// <summary>The free button asks for this (e.g. a rewarded ad) and gets back true to grant. Unset: it grants at once.</summary>
    public Action<Action<bool>> RequestFreeBooster;

    BoosterType type;
    BoosterSetting setting;

    /// <summary>Call before Show.</summary>
    public void Setup(BoosterType boosterType)
    {
        type = boosterType;
        setting = Boosters.Setting(type);
    }

    protected override void Init()
    {
        btnBuy.onClick.AddListener(OnBuy);
        if (btnFree != null) btnFree.onClick.AddListener(OnFree);
    }

    protected override void InitState()
    {
        setting ??= Boosters.Setting(type);
        if (setting != null)
        {
            txtTitle.text = setting.title;
            if (setting.icon != null) imgIcon.sprite = setting.icon;
            txtAmount.text = $"×{setting.buyAmount}";
            txtDescription.text = setting.description;
            txtPrice.text = NumberFormatter.Format(setting.price);
            if (txtFree != null) txtFree.text = setting.freeAmount == setting.buyAmount || setting.freeAmount <= 1
                ? "Free" : $"Free ×{setting.freeAmount}"; // same amount: the ×N by the icon says it already
        }
        SetButtons(true);

        rays.DOKill();
        rays.localRotation = Quaternion.identity;
        rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / Mathf.Max(1f, lightSpin), RotateMode.FastBeyond360)
            .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(gameObject);

        imgIcon.transform.DOKill();
        imgIcon.transform.localScale = Vector3.one;
        imgIcon.transform.DOScale(1.06f, 0.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
    }

    void OnBuy()
    {
        if (setting == null) return;
        if (UseProfile.Coin < setting.price)
        {
            AudioManager.Sfx(soundNoCoins);
            Toast(notEnoughCoins);
            btnBuy.transform.DOKill(true);
            btnBuy.transform.DOShakePosition(0.3f, new Vector3(12f, 0f, 0f), 20).SetUpdate(true).SetLink(gameObject);
            return;
        }

        UseProfile.Coin -= setting.price;
        PostEventSafe(EventID.CHANGE_COIN);
        Grant(setting.buyAmount);
    }

    void OnFree()
    {
        if (setting == null) return;
        if (RequestFreeBooster == null)
        {
            Grant(setting.freeAmount);
            return;
        }

        SetButtons(false);
        RequestFreeBooster(ok =>
        {
            if (this == null) return;
            if (ok) Grant(setting.freeAmount);
            else SetButtons(true);
        });
    }

    void Grant(int amount)
    {
        SetButtons(false);
        AudioManager.Sfx(soundGranted);
        Boosters.Add(type, amount);
        Close();
    }

    void SetButtons(bool on)
    {
        btnBuy.interactable = on;
        if (btnFree != null) btnFree.interactable = on;
    }

    static void Toast(string text)
    {
        if (GameManager.Instance != null && GameManager.Instance.toastManager != null)
            GameManager.Instance.toastManager.ShowToast(text);
    }
}
