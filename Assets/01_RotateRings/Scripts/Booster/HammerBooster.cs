using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RotateRings
{
    /// <summary>
    /// Hammer booster: a tap on its button arms it: the HUD hides, the screen dims around the rings and a hint shows
    /// (the cancel button backs out).
    /// The next tap on a piece spends one: the hammer swings down on that spot and breaks the piece,
    /// whatever still holds it. Pieces can't be dragged while it is armed or swinging.
    /// </summary>
    public class HammerBooster : MonoBehaviour
    {
        [Header("Hammer")]
        public Sprite hammerSprite;
        public Camera cam;
        [Tooltip("Hammer scale at camera size 5; follows the camera's zoom.")]
        public float hammerScale = 0.8f;
        [Tooltip("Where the hand holds the handle, in sprite units from the sprite's center (the swing pivot).")]
        public Vector2 handlePivot = new(0.86f, -0.96f);
        [Tooltip("The part of the head that lands on the piece, in sprite units from the sprite's center.")]
        public Vector2 strikePoint = new(-0.45f, 0.15f);

        [Header("Swing (degrees, + = counter-clockwise; 0 = head on the target)")]
        public float raisedAngle = -45f;
        public float windUpAngle = -65f;
        public float appearDuration = 0.15f;
        public float windUpDuration = 0.18f;
        public float slamDuration = 0.1f;

        [Header("Focus (while armed)")]
        [Tooltip("Dims the screen except a hole around the rings. Falls back to a toast if empty.")]
        public UIFocusHole focusHole;
        [Tooltip("The HUD to hide while armed (the game UI, not popups).")]
        public CanvasGroup hud;
        [Tooltip("Cancels the hammer (the HUD with the hammer button is hidden while armed).")]
        public Button cancelButton;
        [Tooltip("Banner with the hint, shown once the hole is in place.")]
        public RectTransform hintBadge;
        public string hintText = "Tap a ring to break it!";
        public float hudFade = 0.25f;

        [Header("Make room for the hint")]
        [Tooltip("Moved down while armed when the rings sit too high for the hint to fit above them (the HUD is hidden, " +
                 "so there is room below). Empty = the LevelLoader's object.")]
        public Transform board;
        public float shiftDuration = 0.35f;
        [Tooltip("Screen gap (canvas units) kept between the rings and the cancel button when moving them down.")]
        public float bottomGap = 30f;

        [Header("FX")]
        public BoosterFX.Style fx = new();

        [Header("Audio")]
        public AudioClip armClip;
        public AudioClip hitClip;

        bool armed, busy;
        float boardRestY;
        bool shifted;
        Tween shiftTween;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (cancelButton != null) cancelButton.onClick.AddListener(Cancel);
            if (focusHole != null) focusHole.Release(true);
            if (board == null)
            {
                var loader = FindAnyObjectByType<LevelLoader>();
                if (loader != null) board = loader.transform;
            }
        }

        void OnEnable() => BoosterButton.Used += OnUsed;

        void OnDisable()
        {
            BoosterButton.Used -= OnUsed;
            if (armed || busy) ShowFocus(false, true);
            armed = busy = false;
            PieceInput.Locked = false;
            RestoreBoard(true);
        }

        void OnUsed(BoosterButton button)
        {
            if (button.type != BoosterType.Hammer || busy || armed) return;
            if (PieceInput.Locked) return; // e.g. a rocket is still flying

            armed = true;
            PieceInput.Locked = true;
            BoosterFX.PlayClip(armClip);
            ShowFocus(true, false);
        }

        /// <summary>Back out without spending a hammer.</summary>
        public void Cancel()
        {
            if (!armed || busy) return;
            armed = false;
            ShowFocus(false, false);
            RestoreBoard(false);
            PieceInput.Locked = false;
        }

        /// <summary>On: HUD fades out, the screen dims around the rings and the hint shows. Off: the reverse.</summary>
        void ShowFocus(bool on, bool instant)
        {
            if (hud != null)
            {
                hud.DOKill();
                hud.blocksRaycasts = !on;
                hud.interactable = !on;
                if (instant) hud.alpha = on ? 0f : 1f;
                else hud.DOFade(on ? 0f : 1f, hudFade).SetUpdate(true).SetLink(hud.gameObject);
            }

            if (focusHole == null)
            {
                if (on && !string.IsNullOrEmpty(hintText) && GameManager.Instance != null && GameManager.Instance.toastManager != null)
                    GameManager.Instance.toastManager.ShowToast(hintText);
                return;
            }

            // The hint shows only once the hole has closed in on the rings, and goes as soon as it opens.
            UIHintBadge.Set(hintBadge, false);
            if (on)
            {
                focusHole.Focus(RingsScreenRect, () =>
                {
                    if (armed) UIHintBadge.Set(hintBadge, true); // slides up into place
                });
                ShiftBoardForHint(); // Focus has just measured: BannerOverflow is current
            }
            else
                focusHole.Release(instant);
        }

        /// <summary>
        /// The hint sits above the rings; when they are too high for it (e.g. the lower rings are gone), the board slides
        /// down into the room the hidden HUD leaves, stopping above the cancel button. The hole follows it.
        /// </summary>
        void ShiftBoardForHint()
        {
            if (board == null || focusHole == null || cam == null) return;
            float overflowPx = focusHole.BannerOverflow * focusHole.PixelsPerUnit;
            if (overflowPx <= 0.5f) return;

            // Lowest the rings may go: above the cancel button (or the screen's bottom).
            float floorPx = bottomGap * focusHole.PixelsPerUnit;
            if (cancelButton != null)
            {
                var corners = new Vector3[4];
                ((RectTransform)cancelButton.transform).GetWorldCorners(corners);
                var canvas = cancelButton.GetComponentInParent<Canvas>().rootCanvas;
                Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                floorPx += RectTransformUtility.WorldToScreenPoint(uiCam, corners[1]).y;
            }
            float roomPx = RingsScreenRect().yMin - floorPx;
            float shiftPx = Mathf.Min(overflowPx, Mathf.Max(0f, roomPx));
            if (shiftPx <= 0.5f) return;

            float worldPerPx = 2f * cam.orthographicSize / Screen.height;
            if (!shifted) boardRestY = board.position.y;
            shifted = true;
            shiftTween?.Kill();
            shiftTween = board.DOMoveY(boardRestY - shiftPx * worldPerPx, shiftDuration).SetEase(Ease.OutCubic)
                .SetUpdate(true).SetLink(board.gameObject);
        }

        /// <summary>The board back where it was (after the smash, or on cancel).</summary>
        void RestoreBoard(bool instant)
        {
            if (!shifted || board == null) return;
            shifted = false;
            shiftTween?.Kill();
            if (instant)
            {
                var p = board.position;
                board.position = new Vector3(p.x, boardRestY, p.z);
                return;
            }
            shiftTween = board.DOMoveY(boardRestY, shiftDuration).SetEase(Ease.InOutCubic)
                .SetUpdate(true).SetLink(board.gameObject);
        }

        /// <summary>Screen rect around every piece still on the board (bodies, links, arms; shadows left out).</summary>
        Rect RingsScreenRect()
        {
            bool any = false;
            Bounds b = default;
            foreach (var p in Piece.All)
            {
                if (p == null || p.IsBroken) continue;
                foreach (var r in p.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.name == "Shadow" || r.name == "Outline") continue;
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
            }
            if (!any || cam == null) return new Rect(Screen.width * 0.5f, Screen.height * 0.5f, 0f, 0f);
            Vector2 a = cam.WorldToScreenPoint(b.min), c = cam.WorldToScreenPoint(b.max);
            return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, c.y), Mathf.Max(a.x, c.x), Mathf.Max(a.y, c.y));
        }

        void Update()
        {
            if (!armed || busy) return;
            var pointer = Pointer.current;
            if (pointer == null || cam == null || !pointer.press.wasPressedThisFrame) return;
            // Taps on the UI (e.g. the cancel button) are the UI's.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Vector2 sp = pointer.position.ReadValue();
            Vector2 wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
            var target = PieceInput.PickAt(wp);
            if (target == null || !Boosters.TryUse(BoosterType.Hammer)) return;

            armed = false;
            busy = true;
            // The dim opens and the HUD comes back right away; the hammer swings while it clears.
            ShowFocus(false, false);
            Smash(target, target.ClosestOnBody(wp));
        }

        void Smash(Piece target, Vector2 hit)
        {
            float size = hammerScale * cam.orthographicSize / 5f;

            // Root sits on the handle and turns; the sprite hangs off it so the head swings around the hand.
            var root = new GameObject("HammerBooster_Hammer").transform;
            var sr = new GameObject("Sprite").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root, false);
            sr.transform.localPosition = -handlePivot;
            sr.sprite = hammerSprite;
            sr.sortingLayerName = fx.sortingLayer;
            sr.sortingOrder = fx.sortingOrder;

            Vector2 pivot = hit - (strikePoint - handlePivot) * size;
            root.position = new Vector3(pivot.x, pivot.y, -2f);
            root.rotation = Quaternion.Euler(0f, 0f, raisedAngle + 15f);
            root.localScale = Vector3.zero;

            var seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(root.DOScale(size, appearDuration).SetEase(Ease.OutBack));
            seq.Join(root.DORotate(new Vector3(0f, 0f, raisedAngle), appearDuration).SetEase(Ease.OutQuad));
            seq.Append(root.DORotate(new Vector3(0f, 0f, windUpAngle), windUpDuration).SetEase(Ease.OutQuad));
            seq.Append(root.DORotate(new Vector3(0f, 0f, 3f), slamDuration).SetEase(Ease.InQuad));
            seq.AppendCallback(() =>
            {
                BoosterFX.PlayClip(hitClip);
                BoosterFX.Burst(hit, size, fx);
                BoosterFX.Shake(cam, size);
                if (target != null) target.ForceBreak();
            });
            seq.Append(root.DORotate(new Vector3(0f, 0f, -14f), 0.1f).SetEase(Ease.OutQuad));
            seq.Append(root.DOScale(0f, 0.2f).SetEase(Ease.InBack));
            seq.Join(sr.DOFade(0f, 0.2f));
            seq.OnComplete(() =>
            {
                busy = false;
                RestoreBoard(false); // after the swing: the hammer struck where the piece was
                PieceInput.Locked = false;
            });
            seq.OnKill(() =>
            {
                if (root != null) Destroy(root.gameObject);
                if (!busy) return;
                busy = false;
                ShowFocus(false, true);
                RestoreBoard(true);
                PieceInput.Locked = false;
            });
        }
    }
}
