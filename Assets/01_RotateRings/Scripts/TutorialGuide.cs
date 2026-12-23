using System.Collections.Generic;
using DG.Tweening;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RotateRings
{
    /// <summary>
    /// First-level tutorial: once the level's intro is over, a hand (spine_guidehand_drag) appears on the ring to turn
    /// and sweeps along it the way it must go, over and over, with a hint line at the top of the screen.
    /// A press hides it; if the level is still not cleared after the release, it comes back a moment later.
    /// The ring and the sweep come from the level's solution (one move), set below.
    /// </summary>
    public class TutorialGuide : MonoBehaviour
    {
        [System.Serializable]
        public class Step
        {
            [Tooltip("Level number this step is shown on.")]
            public int level = 1;
            [Tooltip("Piece to turn: its index in build order (LevelData.pieces).")]
            public int pieceIndex = 1;
            [Tooltip("Sweep of the hand along the ring, degrees (+ = counter-clockwise).")]
            public float degrees = 180f;
            public string hint = "Rotate the ring to set it free!";
        }

        public LevelLoader loader;
        public Camera cam;
        public List<Step> steps = new() { new Step() };

        [Header("Hand")]
        public SkeletonDataAsset handSpine;
        [SpineAnimation(dataField: "handSpine")] public string openAnimation = "guide_drag_open";
        [SpineAnimation(dataField: "handSpine")] public string closeAnimation = "guide_drag_close";
        [Tooltip("Hand scale at camera size 5; follows the camera's zoom.")]
        public float handScale = 0.42f;
        [Tooltip("Fingertip, from the skeleton's origin, in skeleton units at the end of the open animation.")]
        public Vector2 tipOffset = new(-0.39f, 1.7f);
        public int sortingOrder = 2000;

        [Header("Timing")]
        public float holdBefore = 0.2f;
        public float sweepDuration = 1.2f;
        public float holdAfter = 0.15f;
        public float pauseBetween = 0.45f;
        [Tooltip("Seconds after the player lets go before the hand comes back.")]
        public float returnDelay = 1.5f;

        [Header("Hint")]
        public TMP_Text hintText;
        public float hintFade = 0.3f;

        Step step;
        Piece target;
        SkeletonAnimation hand;
        Sequence loop;
        Tween wait;
        bool active, pressed, waitingIntro;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (hintText != null) hintText.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (loader != null) loader.Loaded += OnLoaded;
            Piece.Broken += OnBroken;
        }

        void OnDisable()
        {
            if (loader != null) loader.Loaded -= OnLoaded;
            Piece.Broken -= OnBroken;
            Stop();
        }

        void OnLoaded(LevelLoader l)
        {
            Stop();
            step = steps.Find(s => s.level == l.LoadedLevel);
            if (step == null) return;
            var pieces = l.GetComponentsInChildren<Piece>(true);
            if (step.pieceIndex < 0 || step.pieceIndex >= pieces.Length) return;
            target = pieces[step.pieceIndex];
            active = true;
            ShowHint(true);
            waitingIntro = true; // Update starts the hand once the intro is over
        }

        void OnBroken(Piece p)
        {
            if (!active) return;
            if (p == target) Stop(); // the move is done: the rest of the level follows
        }

        void Update()
        {
            if (!active) return;
            if (waitingIntro)
            {
                if (loader.IntroPlaying) return;
                waitingIntro = false;
                wait = DOVirtual.DelayedCall(0.3f, StartLoop).SetLink(gameObject);
            }
            var pointer = Pointer.current;
            if (pointer == null) return;
            if (pointer.press.wasPressedThisFrame)
            {
                pressed = true;
                wait?.Kill();
                HideHand();
            }
            else if (pressed && pointer.press.wasReleasedThisFrame)
            {
                pressed = false;
                wait?.Kill();
                wait = DOVirtual.DelayedCall(returnDelay, () => { if (active) StartLoop(); }).SetLink(gameObject);
            }
        }

        // ========== HAND ==========
        void StartLoop()
        {
            if (!active || target == null || handSpine == null) return;
            loop?.Kill();
            if (hand == null)
            {
                hand = SkeletonAnimation.NewSkeletonAnimationGameObject(handSpine);
                hand.name = "TutorialHand";
                hand.GetComponent<MeshRenderer>().sortingOrder = sortingOrder;
                hand.gameObject.SetActive(false);
            }

            float size = handScale * (cam != null ? cam.orthographicSize : 5f) / 5f;
            hand.transform.localScale = Vector3.one * size;

            // The sweep is centered on the side of the ring facing away from the rest of the level.
            Vector2 c = RingCenter(target, out float r);
            Vector2 away = c - LevelCenter();
            float mid = away.sqrMagnitude > 1e-4f ? Mathf.Atan2(away.y, away.x) * Mathf.Rad2Deg : 0f;
            float from = mid - step.degrees * 0.5f;
            Vector2 tip = (Vector2)(Vector3.Scale(tipOffset, hand.transform.localScale));

            void PlaceAt(float deg)
            {
                float a = deg * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r - tip;
                hand.transform.position = new Vector3(p.x, p.y, -3f);
            }

            // Placed and posed right away: a sequence's first callback only runs on its next update, and until then the
            // hand would show for a frame where it was (or at the origin, new), then jump.
            void Begin()
            {
                PlaceAt(from);
                hand.AnimationState.SetAnimation(0, openAnimation, false);
                hand.Update(0f);
                hand.LateUpdate();
            }
            Begin();
            hand.gameObject.SetActive(true);

            loop = DOTween.Sequence().SetLink(gameObject);
            loop.AppendCallback(() => { if (loop != null && loop.CompletedLoops() > 0) Begin(); });
            float open = AnimDuration(openAnimation);
            loop.AppendInterval(open + holdBefore);
            loop.Append(DOVirtual.Float(0f, 1f, sweepDuration, k => PlaceAt(from + step.degrees * k)).SetEase(Ease.InOutSine));
            loop.AppendInterval(holdAfter);
            loop.AppendCallback(() => hand.AnimationState.SetAnimation(0, closeAnimation, false));
            loop.AppendInterval(AnimDuration(closeAnimation) + pauseBetween);
            loop.SetLoops(-1);
        }

        void HideHand()
        {
            loop?.Kill();
            loop = null;
            if (hand != null && hand.gameObject.activeSelf)
                hand.AnimationState.SetAnimation(0, closeAnimation, false);
        }

        void Stop()
        {
            active = false;
            pressed = false;
            waitingIntro = false;
            wait?.Kill();
            loop?.Kill();
            wait = loop = null;
            if (hand != null) hand.gameObject.SetActive(false);
            ShowHint(false);
            target = null;
        }

        float AnimDuration(string anim)
        {
            var a = handSpine.GetSkeletonData(false).FindAnimation(anim);
            return a != null ? a.Duration : 0f;
        }

        static Vector2 RingCenter(Piece p, out float radius)
        {
            if (p.shape.TryGetRingCircle(out Vector2 local, out float r))
            {
                radius = r * p.transform.lossyScale.x;
                return p.transform.TransformPoint(local);
            }
            radius = 1f;
            return p.Center;
        }

        Vector2 LevelCenter()
        {
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (var p in Piece.All)
            {
                if (p == null || p.IsBroken) continue;
                sum += p.Center;
                n++;
            }
            return n > 0 ? sum / n : Vector2.zero;
        }

        // ========== HINT ==========
        void ShowHint(bool on)
        {
            if (hintText == null) return;
            hintText.DOKill();
            if (on)
            {
                hintText.text = step != null ? step.hint : hintText.text;
                hintText.gameObject.SetActive(true);
                hintText.alpha = 0f;
                hintText.DOFade(1f, hintFade).SetDelay(0.4f).SetLink(hintText.gameObject);
            }
            else if (hintText.gameObject.activeSelf)
            {
                hintText.DOFade(0f, hintFade).SetLink(hintText.gameObject)
                    .OnComplete(() => hintText.gameObject.SetActive(false));
            }
        }
    }
}
