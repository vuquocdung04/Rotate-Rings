using DG.Tweening;
using UnityEngine;

/// <summary>
/// The game's hint badge (white box, orange-brown border, brown text: "Tap a ring to break it!", "Tap to select Rocket!").
/// Show slides it up into place while it fades in; Hide turns it off. Its position may be driven by someone else
/// every frame (UIFocusHole's aboveHole), so the slide moves the pivot, not the position: a higher pivot draws it lower.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIHintBadge : MonoBehaviour
{
    [SerializeField] float slideFrom = 0.7f;
    [SerializeField] float slideDuration = 0.4f;
    [SerializeField] float fadeDuration = 0.25f;

    RectTransform rt;
    CanvasGroup group;
    float restPivotY = float.NaN;

    void Init()
    {
        if (rt != null) return;
        rt = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        restPivotY = rt.pivot.y;
    }

    public void Show()
    {
        Init();
        Kill();
        gameObject.SetActive(true);
        group.alpha = 0f;
        group.DOFade(1f, fadeDuration).SetUpdate(true).SetTarget(rt).SetLink(gameObject);
        rt.pivot = new Vector2(rt.pivot.x, restPivotY + slideFrom);
        DOTween.To(() => rt.pivot.y, y => rt.pivot = new Vector2(rt.pivot.x, y), restPivotY, slideDuration)
            .SetEase(Ease.OutBack).SetUpdate(true).SetTarget(rt).SetLink(gameObject);
    }

    public void Hide()
    {
        Init();
        Kill();
        gameObject.SetActive(false);
    }

    void Kill()
    {
        rt.DOKill();
        rt.pivot = new Vector2(rt.pivot.x, restPivotY);
        group.alpha = 1f;
    }

    /// <summary>Show/Hide on a badge that may not have the component (falls back on SetActive).</summary>
    public static void Set(RectTransform badge, bool on)
    {
        if (badge == null) return;
        var b = badge.GetComponent<UIHintBadge>();
        if (b == null) badge.gameObject.SetActive(on);
        else if (on) b.Show();
        else b.Hide();
    }
}
