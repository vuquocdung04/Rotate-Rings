using System;
using System.Collections.Generic;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// An acorn sitting in the middle of a ring. It stays upright while the ring turns, draws above it, and when the
    /// ring breaks it is added to the player's acorns and announced through <see cref="Collected"/> so the UI can
    /// fly it to the acorn bar.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Piece))]
    public class RingAcorn : MonoBehaviour
    {
        public static readonly List<RingAcorn> All = new();

        /// <summary>World position, world height and sprite of an acorn whose ring just broke.</summary>
        public static event Action<Vector3, float, Sprite> Collected;

        public SpriteRenderer sprite;
        [Tooltip("Height in world units.")]
        public float size = 1.3f;

        Piece piece;

        void OnEnable()
        {
            All.Add(this);
            piece = GetComponent<Piece>();
            Layout();
        }

        void OnDisable() => All.Remove(this);

        void LateUpdate() => Layout();

        /// <summary>Center of the ring, upright, sized, one step above the ring's own draw order.</summary>
        public void Layout()
        {
            if (sprite == null || piece == null) return;
            Vector2 center = Vector2.zero;
            if (piece.shape != null && piece.shape.TryGetRingCircle(out Vector2 c, out _)) center = c;

            var t = sprite.transform;
            t.SetPositionAndRotation(piece.transform.TransformPoint(center) + new Vector3(0f, 0f, -0.01f), Quaternion.identity);
            float h = sprite.sprite != null ? sprite.sprite.bounds.size.y : 0f;
            t.localScale = Vector3.one * (h > 0f ? size / h : 1f);
            sprite.sortingOrder = piece.sortingOrder + 5;
        }

        /// <summary>Called by the ring as it breaks.</summary>
        public void Collect()
        {
            if (sprite == null || !sprite.enabled) return;
            sprite.enabled = false;
            UseProfile.Acorn++;
            AudioManager.Sfx(AudioKeys.ACORN_COLLECT);
            Collected?.Invoke(sprite.transform.position, size, sprite.sprite);
        }
    }
}
