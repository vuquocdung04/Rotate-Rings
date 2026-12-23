using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dims the whole screen except a rounded-rect hole (shader UIJuice/UI Hole Rect, ported from Packing-Loop).
/// The hole follows a SCREEN rect (pixels) given by gameplay, re-read every frame, so it stays on target if the camera moves.
/// Focus: the hole shrinks from bigger than the screen down to the target while the dim fades in.
/// Release: it opens up again and the object turns off.
/// Optionally keeps a RectTransform (a banner) right above the hole.
/// </summary>
[RequireComponent(typeof(Image))]
public class UIFocusHole : MonoBehaviour, ICanvasRaycastFilter
{
    private static readonly int HoleCenterId = Shader.PropertyToID("_HoleCenter");
    private static readonly int HoleSizeId = Shader.PropertyToID("_HoleSize");
    private static readonly int HoleRadiusId = Shader.PropertyToID("_HoleRadius");

    [SerializeField] private Vector2 padding = new(40f, 40f);
    [SerializeField] private float cornerRadius = 60f;
    [SerializeField] private float focusTime = 0.45f;
    [SerializeField] private float releaseTime = 0.3f;
    [Tooltip("Banner kept just above the hole's top edge (anchored to the canvas center, pivot at its bottom).")]
    [SerializeField] private RectTransform aboveHole;
    [SerializeField] private float aboveGap = 30f;
    [Tooltip("Lowest the banner may go below the canvas top, so it stays on screen when the hole is tall.")]
    [SerializeField] private float topMargin = 160f;
    [Tooltip("Taps inside the hole reach what is under it (e.g. a button a tutorial points at); taps on the dim are stopped.")]
    [SerializeField] private bool passThroughHole;

    private Image _image;
    private Material _mat;
    private Canvas _canvas;
    private RectTransform _canvasRect;
    private Func<Rect> _screenRect;
    private float _p;
    private float _baseAlpha = -1f;
    private bool _focused; // the hole has closed in: only then do taps go through it

    /// <summary>
    /// Canvas units the banner lacks above the target (it gets pushed down onto it by Top Margin); 0 if it fits.
    /// Gameplay can move the target down by this much (see HammerBooster).
    /// </summary>
    public float BannerOverflow { get; private set; }

    /// <summary>Screen pixels per canvas unit.</summary>
    public float PixelsPerUnit => _canvasRect != null && _canvasRect.rect.height > 0f ? Screen.height / _canvasRect.rect.height : 1f;
    private Rect _hole; // canvas space, as last drawn
    private Tween _tween;

    /// <param name="onFocused">Called once the hole has closed in on the target.</param>
    public void Focus(Func<Rect> screenRect, Action onFocused = null)
    {
        _screenRect = screenRect;
        gameObject.SetActive(true);
        Ensure();
        _tween?.Kill();
        _focused = false;
        var col = _image.color;
        _image.color = new Color(col.r, col.g, col.b, _baseAlpha); // a FadeOut cut short
        _p = 0f;
        Apply();
        _tween = DOTween.To(() => _p, v => { _p = v; Apply(); }, 1f, focusTime).SetEase(Ease.OutCubic)
            .SetUpdate(true).SetTarget(this).OnComplete(() =>
            {
                _focused = true;
                onFocused?.Invoke();
            });
    }

    public void Release(bool instant = false)
    {
        _tween?.Kill();
        if (instant || !gameObject.activeSelf)
        {
            _p = 0f;
            gameObject.SetActive(false);
            return;
        }
        _tween = DOTween.To(() => _p, v => { _p = v; Apply(); }, 0f, releaseTime).SetEase(Ease.InCubic)
            .SetUpdate(true).SetTarget(this).OnComplete(() => gameObject.SetActive(false));
    }

    /// <summary>
    /// Fades the dim out where it stands (the hole doesn't move), then turns off: a soft hand-over to another dim
    /// closing in somewhere else, instead of two holes moving at once.
    /// </summary>
    public void FadeOut(float duration)
    {
        _tween?.Kill();
        if (!gameObject.activeSelf) return;
        Ensure();
        float alpha = _baseAlpha;
        _tween = _image.DOFade(0f, duration).SetEase(Ease.OutQuad).SetUpdate(true).SetTarget(this).OnComplete(() =>
        {
            _p = 0f;
            gameObject.SetActive(false);
            var c = _image.color;
            _image.color = new Color(c.r, c.g, c.b, alpha);
        });
    }

    private void LateUpdate() => Apply();

    private void OnDestroy()
    {
        _tween?.Kill();
        if (_mat != null) Destroy(_mat);
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!passThroughHole || _canvasRect == null) return true;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, eventCamera, out Vector2 p);
        return !_focused || !_hole.Contains(p); // still closing in: the whole screen is blocked
    }

    private void Ensure()
    {
        if (_image == null) _image = GetComponent<Image>();
        if (_baseAlpha < 0f) _baseAlpha = _image.color.a;
        if (_canvas == null) { _canvas = _image.canvas.rootCanvas; _canvasRect = (RectTransform)_canvas.transform; }
        if (_mat == null && _image.material != null)
        {
            _mat = new Material(_image.material);
            _image.material = _mat;
        }
    }

    private void Apply()
    {
        if (_mat == null || _screenRect == null) return;
        Rect s = _screenRect();
        Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, s.min, cam, out Vector2 a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, s.max, cam, out Vector2 b);
        Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

        Vector2 target = r.size + padding * 2f;
        // "Fully open" hole: big enough to clear the whole canvas from the hole's center.
        Rect c = _canvasRect.rect;
        float full = 2f * Mathf.Max(Mathf.Abs(c.xMin - r.center.x), Mathf.Abs(c.xMax - r.center.x),
                                    Mathf.Abs(c.yMin - r.center.y), Mathf.Abs(c.yMax - r.center.y)) + 8f;
        Vector2 size = Vector2.Lerp(new Vector2(full, full) * 1.5f, target, _p);

        // UI vertices reach the shader in root-canvas space, the same space as r.
        _hole = new Rect(r.center - size * 0.5f, size);
        _mat.SetVector(HoleCenterId, r.center);
        _mat.SetVector(HoleSizeId, size);
        _mat.SetFloat(HoleRadiusId, cornerRadius);

        BannerOverflow = 0f;
        if (aboveHole != null)
        {
            float top = r.yMax + padding.y + aboveGap;
            float maxY = c.yMax - aboveHole.rect.height - topMargin;
            BannerOverflow = Mathf.Max(0f, top - maxY);
            aboveHole.anchoredPosition = new Vector2(0f, Mathf.Min(top, maxY));
        }
    }
}
