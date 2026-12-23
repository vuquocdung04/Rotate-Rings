using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RotateRings
{
    /// <summary>
    /// Light touch feedback: wherever the screen is pressed, a small ring spreads out and a few stars drift off and fade.
    /// Sits on a full-screen RectTransform, last in the canvas so it draws over popups. Its images are pooled and never
    /// take raycasts, so it doesn't get in the way of buttons or of dragging rings.
    /// </summary>
    public class TapFX : MonoBehaviour
    {
        [SerializeField] Sprite ring;
        [SerializeField] Sprite sparkle;

        [Header("Ring")]
        [SerializeField] Color ringColor = new(1f, 0.36f, 0.55f, 0.7f);
        [Tooltip("Size it spreads to, canvas units.")]
        [SerializeField] float ringSize = 130f;
        [SerializeField] float ringLife = 0.35f;

        [Header("Stars")]
        [SerializeField] int sparkles = 6;
        [Tooltip("Taken in turn, one per star. Keep them away from the cream background.")]
        [SerializeField] Color[] sparkleColors =
        {
            new(1f, 0.36f, 0.55f, 1f), new(0.2f, 0.66f, 1f, 1f), new(0.62f, 0.36f, 0.95f, 1f)
        };
        [SerializeField] Vector2 sparkleSize = new(28f, 44f);
        [Tooltip("How far they drift, canvas units.")]
        [SerializeField] Vector2 sparkleDistance = new(50f, 90f);
        [SerializeField] float sparkleLife = 0.45f;

        class Particle
        {
            public Image img;
            public RectTransform rt;
            public Vector2 from, move;
            public float age, life, scaleFrom, scaleTo, spin;
            public Color color;
        }

        readonly List<Particle> live = new();
        readonly Stack<Particle> pool = new();
        RectTransform area;
        Canvas canvas;

        void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
        }

        void OnDisable()
        {
            foreach (var p in live) Release(p);
            live.Clear();
        }

        void Update()
        {
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) Play(pointer.position.ReadValue());

            // Unscaled: popups may pause the game.
            float dt = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.age += dt;
                float t = p.age / p.life;
                if (t >= 1f)
                {
                    Release(p);
                    live.RemoveAt(i);
                    continue;
                }
                Pose(p, t);
            }
        }

        /// <summary>Plays the effect at a screen position.</summary>
        public void Play(Vector2 screen)
        {
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, cam, out Vector2 at)) return;

            if (ring != null) Spawn(ring, ringColor, at, Vector2.zero, ringSize, ringLife, 0.25f, 1f, 0f);
            if (sparkle == null || sparkleColors.Length == 0) return;
            float turn = Random.Range(0f, 360f);
            for (int i = 0; i < sparkles; i++)
            {
                float a = turn + 360f * i / sparkles + Random.Range(-20f, 20f);
                Vector2 dir = Quaternion.Euler(0f, 0f, a) * Vector2.up;
                Spawn(sparkle, sparkleColors[i % sparkleColors.Length], at + dir * 15f, dir * Random.Range(sparkleDistance.x, sparkleDistance.y),
                    Random.Range(sparkleSize.x, sparkleSize.y), sparkleLife * Random.Range(0.8f, 1.15f), 1f, 0.2f, Random.Range(-120f, 120f));
            }
        }

        void Spawn(Sprite sprite, Color color, Vector2 from, Vector2 move, float size, float life, float scaleFrom, float scaleTo, float spin)
        {
            var p = pool.Count > 0 ? pool.Pop() : Create();
            p.img.sprite = sprite;
            p.rt.sizeDelta = new Vector2(size, size);
            p.color = color;
            p.from = from;
            p.move = move;
            p.life = Mathf.Max(0.01f, life);
            p.age = 0f;
            p.scaleFrom = scaleFrom;
            p.scaleTo = scaleTo;
            p.spin = spin;
            Pose(p, 0f);
            p.img.enabled = true;
            live.Add(p);
        }

        /// <summary>Fast out then slowing down; fades over the second part of its life.</summary>
        static void Pose(Particle p, float t)
        {
            float e = 1f - (1f - t) * (1f - t);
            p.rt.anchoredPosition = p.from + p.move * e;
            p.rt.localScale = Vector3.one * Mathf.Lerp(p.scaleFrom, p.scaleTo, e);
            p.rt.localRotation = Quaternion.Euler(0f, 0f, p.spin * e);
            var c = p.color;
            c.a *= 1f - Mathf.InverseLerp(0.3f, 1f, t);
            p.img.color = c;
        }

        Particle Create()
        {
            var go = new GameObject("Tap", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(area, false);
            // Local points are measured from the area's pivot.
            rt.anchorMin = rt.anchorMax = area.pivot;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return new Particle { img = img, rt = rt };
        }

        void Release(Particle p)
        {
            if (p.img == null) return;
            p.img.enabled = false;
            pool.Push(p);
        }
    }
}
