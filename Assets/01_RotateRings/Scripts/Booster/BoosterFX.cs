using DG.Tweening;
using UnityEngine;

namespace RotateRings
{
    /// <summary>Shared booster hit FX, built in code like RingBreakFX: flash, stars, smoke, sound, camera shake.</summary>
    public static class BoosterFX
    {
        [System.Serializable]
        public class Style
        {
            public Material flashMaterial;   // additive glow
            public Material sparkMaterial;   // star
            public Material smokeMaterial;   // soft alpha puff
            public Color glowColor = new(1f, 0.62f, 0.18f);
            [Tooltip("Sorting layer of the FX. The UI canvas is on \"UI\" (order 0), so this draws above it.")]
            public string sortingLayer = "UI";
            public int sortingOrder = 1100;
        }

        /// <summary>A bright flash, stars flying out and a puff of smoke.</summary>
        public static void Burst(Vector2 at, float size, Style s)
        {
            var pos = new Vector3(at.x, at.y, -2f);
            if (s.flashMaterial != null)
            {
                var flash = OneShot("BoosterFlash", pos, s.flashMaterial, s.sortingLayer, s.sortingOrder + 1);
                flash.Emit(new ParticleSystem.EmitParams
                {
                    position = pos, applyShapeToPosition = false, velocity = Vector3.zero,
                    startSize = 2.6f * size, startLifetime = 0.25f, startColor = new Color(1f, 0.85f, 0.5f),
                }, 1);
                for (int i = 0; i < 8; i++)
                    flash.Emit(new ParticleSystem.EmitParams
                    {
                        position = pos, applyShapeToPosition = false,
                        velocity = Random.insideUnitCircle.normalized * Random.Range(2f, 4f) * size,
                        startSize = Random.Range(0.4f, 0.8f) * size, startLifetime = Random.Range(0.25f, 0.4f),
                        startColor = s.glowColor,
                    }, 1);
            }
            if (s.sparkMaterial != null)
            {
                var stars = OneShot("BoosterStars", pos, s.sparkMaterial, s.sortingLayer, s.sortingOrder + 2);
                var m = stars.main;
                m.gravityModifier = 0.8f;
                for (int i = 0; i < 12; i++)
                    stars.Emit(new ParticleSystem.EmitParams
                    {
                        position = pos, applyShapeToPosition = false,
                        velocity = (Random.insideUnitCircle.normalized * Random.Range(2.5f, 5f) + Vector2.up * 1.5f) * size,
                        startSize = Random.Range(0.25f, 0.5f) * size, startLifetime = Random.Range(0.45f, 0.75f),
                        startColor = Color.Lerp(Color.white, new Color(1f, 0.9f, 0.4f), Random.value),
                    }, 1);
            }
            if (s.smokeMaterial != null)
            {
                var smoke = OneShot("BoosterSmoke", pos, s.smokeMaterial, s.sortingLayer, s.sortingOrder - 2);
                for (int i = 0; i < 8; i++)
                    smoke.Emit(new ParticleSystem.EmitParams
                    {
                        position = pos + (Vector3)(Random.insideUnitCircle * 0.3f * size), applyShapeToPosition = false,
                        velocity = Random.insideUnitCircle * 1.2f * size,
                        startSize = Random.Range(0.7f, 1.2f) * size, startLifetime = Random.Range(0.5f, 0.8f),
                        startColor = new Color(1f, 1f, 1f, 0.6f),
                    }, 1);
            }
        }

        public static void PlayClip(AudioClip clip)
        {
            if (clip != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(clip);
        }

        public static void Shake(Camera cam, float size)
        {
            if (cam == null) return;
            cam.transform.DOComplete();
            cam.transform.DOShakePosition(0.25f, 0.12f * size, 20).SetLink(cam.gameObject);
        }

        /// <summary>A particle system that only plays what is emitted into it, then destroys itself.</summary>
        public static ParticleSystem OneShot(string name, Vector3 pos, Material mat, string layer, int order)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.sortingLayerName = layer;
            psr.sortingOrder = order;

            ps.Play();
            return ps;
        }
    }
}
