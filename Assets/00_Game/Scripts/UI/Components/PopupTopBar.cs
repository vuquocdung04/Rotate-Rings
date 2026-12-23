using System.Collections.Generic;
using DG.Tweening;
using EventDispatcher;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class PopupTopBar : MonoBehaviour
{
    [SerializeField] private float fadeDuration = 0.15f;
    [SerializeField] private bool bringToFront = true;

    private CanvasGroup group;
    private readonly List<BaseBox> open = new();

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.SetCanvasState(false, 0f);
    }

    private void OnEnable()
    {
        this.RegisterListener(EventID.POPUP_OPENED, OnPopupOpened);
        this.RegisterListener(EventID.POPUP_CLOSED, OnPopupClosed);
    }

    private void OnDisable()
    {
        this.RemoveListener(EventID.POPUP_OPENED, OnPopupOpened);
        this.RemoveListener(EventID.POPUP_CLOSED, OnPopupClosed);
        group.DOKill();
    }

    private void OnPopupOpened(object popup)
    {
        open.Add(popup as BaseBox);
        if (bringToFront) transform.SetAsLastSibling();
        Refresh();
    }

    private void OnPopupClosed(object popup)
    {
        open.Remove(popup as BaseBox);
        Refresh();
    }

    private void Refresh()
    {
        // The popup on top decides (rank list and win screens keep the bar hidden).
        open.RemoveAll(box => box == null);
        bool visible = open.Count > 0 && open[^1].ShowsTopBar;

        group.DOKill();
        group.SetCanvasState(visible);
        group.DOFade(visible ? 1f : 0f, fadeDuration).SetUpdate(true).SetLink(gameObject);
    }
}
