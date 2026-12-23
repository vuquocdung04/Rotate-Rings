using System;
using EventDispatcher;
using RotateRings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A booster on the booster bar. Locked: the lock shows and a tap only says so. Otherwise the red badge shows the
/// count, or "+" at zero; a tap with none opens BuyBoosterBox, a tap with some raises Used (the gameplay spends it).
/// </summary>
[RequireComponent(typeof(Button))]
public class BoosterButton : MonoBehaviour
{
    public BoosterType type;
    [Tooltip("The booster picture: where gifts land. Empty = the child named \"icon\".")]
    [SerializeField] RectTransform icon;
    [SerializeField] GameObject badge;
    [SerializeField] TMP_Text txtCount;
    [SerializeField] GameObject lockIcon;
    [Tooltip("\"Free\" tag, shown instead of the count while the next use is free (unlock tutorial).")]
    [SerializeField] GameObject freeTag;
    [SerializeField] string emptyText = "+";
    [SerializeField] string lockedText = "Unlock it in later levels";

    /// <summary>Tapped with at least one booster. The listener uses it, e.g. with Boosters.TryUse
    /// (the button is passed so effects can start from it).</summary>
    public static event Action<BoosterButton> Used;

    public RectTransform Icon => icon != null ? icon : icon = (transform.Find("icon") as RectTransform) ?? (RectTransform)transform;

    void Awake() => GetComponent<Button>().onClick.AddListener(OnClick);

    void OnEnable()
    {
        this.RegisterListener(EventID.CHANGE_BOOSTER, OnChanged);
        Refresh();
    }

    void OnDisable() => this.RemoveListener(EventID.CHANGE_BOOSTER, OnChanged);

    void OnChanged(object _) => Refresh();

    public void Refresh()
    {
        bool locked = Boosters.IsLocked(type);
        int count = Boosters.GetCount(type);
        bool free = !locked && Boosters.IsFree(type);
        if (lockIcon != null) lockIcon.SetActive(locked);
        if (badge != null) badge.SetActive(!locked && !free);
        if (freeTag != null) freeTag.SetActive(free);
        if (txtCount != null) txtCount.text = count > 0 ? count.ToString() : emptyText;
    }

    void OnClick()
    {
        if (Boosters.IsLocked(type))
        {
            if (GameManager.Instance != null && GameManager.Instance.toastManager != null)
                GameManager.Instance.toastManager.ShowToast(lockedText);
            return;
        }

        if (Boosters.GetCount(type) <= 0 && !Boosters.IsFree(type))
        {
            PopupManager.Show<BuyBoosterBox>(box => box.Setup(type)).Forget();
            return;
        }

        if (Used != null) Used(this);
        else Debug.Log($"[BoosterButton] {type} tapped: no gameplay listens to BoosterButton.Used yet.");
    }
}
