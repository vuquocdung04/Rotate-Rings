using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// Light-up when something lands on a UI icon (an acorn reaching a counter): a warm glow flares behind it, a quick flash
/// over it, a ring spreads out and a few sparkles fly off. Built from plain Images that remove themselves.
/// </summary>
[Serializable]
public class UILandingFX
{
    [Tooltip("fx_glow: soft round light.")]
    public Sprite glow;
    [Tooltip("fx_glow_ring: ring that spreads out.")]
    public Sprite ring;
    [Tooltip("fx_sparkle: little stars thrown out.")]
    public Sprite sparkle;
    public Color color = new(1f, 0.86f, 0.35f, 1f);
    public int sparkles = 3;

    public void Play(RectTransform icon)
    {
        if (icon == null) return;
        var parent = icon.parent;
        Vector3 at = icon.position;
        float h = icon.rect.height;

        if (glow != null)
        {
            var g = Make("LandGlow", glow, parent, at, Vector2.one * h * 2.2f, color);
            g.transform.SetSiblingIndex(icon.GetSiblingIndex()); // behind the icon
            g.transform.localScale = Vector3.one * 0.5f;
            g.transform.DOScale(1.15f, 0.2f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(g.gameObject);
            g.DOFade(0f, 0.3f).SetDelay(0.12f).SetUpdate(true).SetLink(g.gameObject);
            End(g, 0.45f);

            var flash = Make("LandFlash", glow, parent, at, Vector2.one * h * 1.3f, new Color(1f, 1f, 0.9f, 0.9f));
            flash.transform.localScale = Vector3.one * 0.6f;
            flash.transform.DOScale(1f, 0.12f).SetUpdate(true).SetLink(flash.gameObject);
            flash.DOFade(0f, 0.18f).SetDelay(0.05f).SetUpdate(true).SetLink(flash.gameObject);
            End(flash, 0.3f);
        }

        if (ring != null)
        {
            var r = Make("LandRing", ring, parent, at, Vector2.one * h * 1.4f, color);
            r.transform.localScale = Vector3.one * 0.4f;
            r.transform.DOScale(1.6f, 0.35f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(r.gameObject);
            r.DOFade(0f, 0.35f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(r.gameObject);
            End(r, 0.4f);
        }

        if (sparkle != null)
        {
            for (int i = 0; i < sparkles; i++)
            {
                var star = Make("LandSparkle", sparkle, parent, at, Vector2.one * h * Random.Range(0.35f, 0.55f), Color.white);
                var rt = star.rectTransform;
                Vector2 dir = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)) * Vector2.up;
                rt.localScale = Vector3.zero;
                rt.DOAnchorPos(rt.anchoredPosition + dir * h * Random.Range(0.6f, 0.9f), 0.4f).SetEase(Ease.OutCubic)
                    .SetUpdate(true).SetLink(star.gameObject);
                rt.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(star.gameObject);
                rt.DOScale(0f, 0.2f).SetDelay(0.22f).SetUpdate(true).SetLink(star.gameObject);
                End(star, 0.45f);
            }
        }
    }

    static Image Make(string name, Sprite sprite, Transform parent, Vector3 worldPos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.position = worldPos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static void End(Image img, float after)
    {
        var go = img.gameObject;
        DOVirtual.DelayedCall(after, () => { if (go != null) UnityEngine.Object.Destroy(go); }, true).SetLink(go);
    }
}
