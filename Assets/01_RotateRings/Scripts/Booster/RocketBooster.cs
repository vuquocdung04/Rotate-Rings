using DG.Tweening;
using Spine.Unity;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Rocket booster: a tap on its button spends one right away. The rocket (spine_junei_rocket) rises from the
    /// button the way its picture points, then curves into the lowest piece on the board and breaks it, whatever still holds it.
    /// Input is locked while it flies.
    /// </summary>
    public class RocketBooster : MonoBehaviour
    {
        [Header("Rocket")]
        public SkeletonDataAsset rocketSpine;
        public string spinAnimation = "zhuan";
        public Camera cam;
        [Tooltip("Rocket scale at camera size 5; follows the camera's zoom.")]
        public float rocketScale = 0.6f;
        [Tooltip("Sorting layer of the rocket and its FX. The UI canvas is on \"UI\" (order 0), so this draws above it.")]
        public string sortingLayer = "UI";
        public int sortingOrder = 1100;

        [Header("Flight")]
        public float appearDuration = 0.18f;
        public float flyDuration = 0.7f;
        [Tooltip("Way the rocket points as it takes off, like its picture on the button: degrees from straight up, + = left.")]
        public float launchAngle = 35f;
        [Tooltip("How far it keeps to that way before turning to the target, as a share of the distance.")]
        [Range(0.1f, 1f)] public float launchReach = 0.5f;

        [Header("FX")]
        public Material flameMaterial;   // additive glow
        public Material smokeMaterial;   // soft alpha puff
        public Material sparkMaterial;   // star
        public Color flameColor = new(1f, 0.62f, 0.18f);

        [Header("Audio")]
        public AudioClip launchClip;
        public AudioClip[] hitClips;

        bool busy;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        void OnEnable() => BoosterButton.Used += OnUsed;

        void OnDisable()
        {
            BoosterButton.Used -= OnUsed;
            if (busy) PieceInput.Locked = false;
            busy = false;
        }

        void OnUsed(BoosterButton button)
        {
            if (button.type != BoosterType.Rocket || busy || rocketSpine == null) return;
            if (PieceInput.Locked) return; // another booster (e.g. the hammer) is still playing

            Vector2 from = LaunchPoint(button);
            Piece target = PickTarget(from, out Vector2 hit);
            if (target == null || !Boosters.TryUse(BoosterType.Rocket)) return;

            busy = true;
            PieceInput.Locked = true;
            Launch(from, target, hit);
        }

        /// <summary>The button's position, brought from the UI canvas into the game world.</summary>
        Vector2 LaunchPoint(BoosterButton button)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            Camera uiCam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, button.transform.position);
            return cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        }

        /// <summary>The lowest piece: the rocket comes from below and hits the first thing in its way.</summary>
        static Piece PickTarget(Vector2 from, out Vector2 hit)
        {
            Piece best = null;
            hit = default;
            float bestY = float.MaxValue;
            foreach (var p in Piece.All)
            {
                if (p == null || p.IsBroken) continue;
                Vector2 h = p.ClosestOnBody(new Vector2(p.Center.x, from.y));
                if (h.y >= bestY) continue;
                bestY = h.y;
                best = p;
                hit = h;
            }
            return best;
        }

        void Launch(Vector2 from, Piece target, Vector2 hit)
        {
            float size = rocketScale * cam.orthographicSize / 5f;

            var rocket = SkeletonAnimation.NewSkeletonAnimationGameObject(rocketSpine);
            rocket.name = "RocketBooster_Rocket";
            rocket.AnimationState.SetAnimation(0, spinAnimation, true);
            var mr = rocket.GetComponent<MeshRenderer>();
            mr.sortingLayerName = sortingLayer;
            mr.sortingOrder = sortingOrder;
            var tf = rocket.transform;
            tf.position = new Vector3(from.x, from.y, -2f);
            tf.localScale = Vector3.zero;

            // Trail at the rocket's tail, simulated in world space so it stays behind.
            var trail = new GameObject("RocketTrail").transform;
            trail.SetParent(tf, false);
            trail.localPosition = new Vector3(0f, -0.8f, 0f);
            var flame = Trail(trail, flameMaterial, size, true);
            var smoke = Trail(trail, smokeMaterial, size, false);

            // Quadratic Bezier: take off the way the button's rocket points, then turn into the hit point wherever it is.
            Vector2 launchDir = Quaternion.Euler(0f, 0f, launchAngle) * Vector3.up;
            Vector2 start = from - launchDir * (0.25f * size); // pulls back a little before it goes
            Vector2 ctrl = from + launchDir * ((hit - from).magnitude * launchReach);
            tf.rotation = Quaternion.Euler(0f, 0f, launchAngle);

            BoosterFX.PlayClip(launchClip);
            var seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(tf.DOScale(size, appearDuration).SetEase(Ease.OutBack));
            seq.Join(tf.DOMove(new Vector3(start.x, start.y, -2f), appearDuration).SetEase(Ease.OutQuad));
            seq.Append(DOVirtual.Float(0f, 1f, flyDuration, t =>
            {
                Vector2 p = Bezier(start, ctrl, hit, t);
                Vector2 ahead = Bezier(start, ctrl, hit, Mathf.Min(1f, t + 0.02f)) - p;
                tf.position = new Vector3(p.x, p.y, -2f);
                if (ahead.sqrMagnitude > 1e-6f) tf.rotation = Quaternion.Euler(0f, 0f, Heading(ahead));
            }).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                Detach(flame);
                Detach(smoke);
                Destroy(rocket.gameObject);
                Impact(target, hit, size);
                busy = false;
                PieceInput.Locked = false;
            });
            seq.OnKill(() =>
            {
                if (!busy) return;
                if (rocket != null) Destroy(rocket.gameObject);
                busy = false;
                PieceInput.Locked = false;
            });
        }

        void Impact(Piece target, Vector2 hit, float size)
        {
            BoosterFX.PlayClip(hitClips != null && hitClips.Length > 0 ? hitClips[Random.Range(0, hitClips.Length)] : null);
            BoosterFX.Burst(hit, size, new BoosterFX.Style
            {
                flashMaterial = flameMaterial, sparkMaterial = sparkMaterial, smokeMaterial = smokeMaterial,
                glowColor = flameColor, sortingLayer = sortingLayer, sortingOrder = sortingOrder,
            });
            BoosterFX.Shake(cam, size);
            if (target != null) target.ForceBreak();
        }

        static Vector2 Bezier(Vector2 a, Vector2 c, Vector2 b, float t) =>
            (1f - t) * (1f - t) * a + 2f * (1f - t) * t * c + t * t * b;

        /// <summary>Rotation that turns the rocket's nose (local up) toward a direction.</summary>
        static float Heading(Vector2 d) => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;

        // ---------- Trail particles (built in code, like RingBreakFX) ----------

        ParticleSystem Trail(Transform parent, Material mat, float size, bool isFlame)
        {
            if (mat == null) return null;
            var go = new GameObject(isFlame ? "Flame" : "Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // cone points along local -Y: out of the tail
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = isFlame ? new ParticleSystem.MinMaxCurve(0.15f, 0.25f) : new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            main.startSpeed = isFlame ? new ParticleSystem.MinMaxCurve(2f * size, 3f * size) : new ParticleSystem.MinMaxCurve(0.4f * size, 0.9f * size);
            main.startSize = isFlame ? new ParticleSystem.MinMaxCurve(0.45f * size, 0.7f * size) : new ParticleSystem.MinMaxCurve(0.35f * size, 0.6f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = isFlame ? flameColor : new Color(1f, 1f, 1f, 0.55f);
            main.maxParticles = 200;

            var emission = ps.emission;
            emission.rateOverTime = isFlame ? 70f : 0f;
            emission.rateOverDistance = isFlame ? 0f : 10f / Mathf.Max(0.1f, size);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isFlame ? 12f : 25f;
            shape.radius = 0.05f * size;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = isFlame
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                isFlame
                    ? new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1f) }
                    : new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(isFlame ? 0.8f : 0.6f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.sortingLayerName = sortingLayer;
            psr.sortingOrder = isFlame ? sortingOrder - 1 : sortingOrder - 2;

            ps.Play();
            return ps;
        }

        /// <summary>Leaves the trail where it is and lets its last particles fade out.</summary>
        static void Detach(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.transform.SetParent(null, true);
            var main = ps.main;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
