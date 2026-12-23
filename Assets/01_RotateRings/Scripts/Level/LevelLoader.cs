using System.Collections.Generic;
using Core.GameUI.Util;
using DG.Tweening;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Runtime: builds a level from JSON under this object on Start, and optionally fits the camera to it.
    /// The level comes from GameConfigSO.CurrentLevel unless levelJson forces a file.
    /// Skips building if pieces are already here (e.g. a level opened in the editor tool).
    /// Intro: once built (and the camera fitted to its real size), everything pops in from scale 0, top to bottom.
    /// Pieces can't be dragged until it is done.
    /// </summary>
    public class LevelLoader : MonoBehaviour
    {
        public const string ResourceDir = "Levels";

        [Tooltip("Always plays this file. Empty = the current level from GameConfigSO.")]
        public TextAsset levelJson;
        public PieceStyle style;
        public Camera fitCamera;
        [Tooltip("Part of the screen the level must fit in. Empty = the whole screen.")]
        public ScreenArea area;
        [Tooltip("World units of empty space kept around the level when fitting the camera.")]
        public float margin = 0.8f;
        [Tooltip("Small levels stop zooming in here, so rings keep a similar size from level to level.")]
        public float minOrthographicSize = 5f;

        [Header("Intro")]
        public bool playIntro = true;
        public float introDelay = 0.1f;
        [Tooltip("Pop time of one ring.")]
        public float introDuration = 0.4f;
        [Tooltip("Seconds between two rings starting, top to bottom.")]
        public float introStagger = 0.07f;
        public Ease introEase = Ease.OutBack;

        Sequence intro;

        /// <summary>Raised after a level is built (its intro has just started). Args: the loader.</summary>
        public event System.Action<LevelLoader> Loaded;

        /// <summary>Number of the level last loaded through LoadCurrent; 0 for a forced levelJson or a direct Load.</summary>
        public int LoadedLevel { get; private set; }

        /// <summary>True while the level's intro plays.</summary>
        public bool IntroPlaying => intro != null && intro.IsActive();

        /// <summary>Level N is the file Resources/Levels/level_00N.json; null if it does not exist.</summary>
        public static TextAsset FindLevel(int number) => Resources.Load<TextAsset>($"{ResourceDir}/level_{number:000}");

        static int levelCount = -1;

        /// <summary>How many levels there are: level_001, level_002... up to the first gap.</summary>
        public static int LevelCount
        {
            get
            {
                if (levelCount < 0)
                {
                    levelCount = 0;
                    while (FindLevel(levelCount + 1) != null) levelCount++;
                }
                return levelCount;
            }
        }

        /// <summary>The file that plays as level N: past the last level they go round again from level 1.</summary>
        public static TextAsset LevelFor(int number)
        {
            int count = LevelCount;
            if (count == 0) return null;
            return FindLevel((Mathf.Max(1, number) - 1) % count + 1);
        }

        void OnEnable()
        {
            if (area != null) area.Changed += FitCamera;
        }

        void OnDisable()
        {
            if (area != null) area.Changed -= FitCamera;
            StopIntro();
        }

        void Start()
        {
            if (GetComponentInChildren<Piece>(true) != null) return;
            LoadCurrent();
        }

        public void LoadCurrent()
        {
            int number = GameConfigSO.Instance.CurrentLevel;
            var json = levelJson != null ? levelJson : LevelFor(number);
            if (json == null || style == null)
            {
                Debug.LogError(style == null
                    ? "[LevelLoader] Piece style is not assigned."
                    : $"[LevelLoader] Level {number} not found in Resources/{ResourceDir}.", this);
                return;
            }
            Load(JsonUtility.FromJson<LevelData>(json.text));
            LoadedLevel = levelJson != null ? 0 : number;
            Loaded?.Invoke(this);
        }

        public void Load(LevelData level)
        {
            LoadedLevel = 0;
            StopIntro();
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                child.SetParent(null); // Destroy waits for the frame's end: FitCamera must not measure the old level
                Destroy(child.gameObject);
            }
            LevelBuilder.Build(level, style, transform);
            authored.Clear();
            ApplyFinishes();
            if (Application.isPlaying)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayMusic(AudioKeys.MUSIC_LEVEL); // runs on across levels
                AudioManager.Sfx(AudioKeys.ROUND_START);
            }
            if (fitCamera != null) FitCamera();
            if (playIntro && Application.isPlaying) PlayIntro();
        }

        /// <summary>The finish each piece has in the level file, to go back to when the game texture is turned off.</summary>
        readonly Dictionary<Piece, Finish> authored = new();

        /// <summary>Re-reads GameConfigSO.RingTexture and redraws the level on screen with it.</summary>
        public void ApplyRingTexture()
        {
            StopIntro(); // parts must be at full size to be laid out
            ApplyFinishes();
            foreach (var piece in GetComponentsInChildren<Piece>(true))
            {
                if (piece.IsBroken) continue;
                piece.Rebuild(); // lays its links out too
                foreach (var arm in piece.GetComponentsInChildren<PieceArm>(true)) arm.Layout();
            }
        }

        void ApplyFinishes()
        {
            var texture = GameConfigSO.Instance.RingTexture;
            foreach (var piece in GetComponentsInChildren<Piece>(true))
            {
                if (!authored.TryGetValue(piece, out var own)) authored[piece] = own = piece.finish;
                var wanted = texture ?? own;
                if (piece.finish != wanted) style.ApplyFinish(piece, wanted);
            }
        }

        /// <summary>Every top-level part of the level (rings, pipes, clamps) scales up from 0, top to bottom.</summary>
        void PlayIntro()
        {
            var parts = new List<Transform>();
            foreach (Transform child in transform) parts.Add(child);
            if (parts.Count == 0) return;
            // Top first; left to right on a row.
            parts.Sort((a, b) =>
            {
                float dy = b.position.y - a.position.y;
                return Mathf.Abs(dy) > 0.3f ? (dy > 0f ? 1 : -1) : a.position.x.CompareTo(b.position.x);
            });

            // Links and arms size themselves in world units on the pieces' first rebuild: do it now, at full size.
            // Left to their first Update they would be laid out at scale 0 and stay broken.
            foreach (var piece in GetComponentsInChildren<Piece>(true)) piece.Rebuild();
            foreach (var clamp in GetComponentsInChildren<PipeClamp>(true)) clamp.Layout();

            PieceInput.Locked = true;
            intro = DOTween.Sequence().SetLink(gameObject);
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                Vector3 full = part.localScale;
                part.localScale = Vector3.zero;
                intro.Insert(introDelay + i * introStagger, part.DOScale(full, introDuration).SetEase(introEase));
            }
            intro.OnComplete(() => PieceInput.Locked = false);
            intro.OnKill(() => intro = null);
        }

        /// <summary>Ends the intro at once (everything at full size) and frees the input.</summary>
        void StopIntro()
        {
            if (intro == null) return;
            intro.Complete(); // runs OnComplete: input unlocked
            intro?.Kill();
            intro = null;
            PieceInput.Locked = false;
        }

        /// <summary>
        /// Zooms and moves the orthographic camera so the pieces sit in the middle of the area, with a margin.
        /// The camera moves, not the level: collisions and link sizes are in world units and would not survive scaling.
        /// </summary>
        public void FitCamera()
        {
            if (fitCamera == null || IntroPlaying) return; // mid-intro the level is smaller than it will be
            var renderers = GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);

            Rect view = area != null ? area.ViewportRect() : new Rect(0f, 0f, 1f, 1f);
            if (view.width <= 0f || view.height <= 0f) return;

            float aspect = Mathf.Max(0.01f, fitCamera.aspect);
            float size = Mathf.Max(
                (b.extents.y + margin) / view.height,
                (b.extents.x + margin) / (view.width * aspect),
                minOrthographicSize);
            fitCamera.orthographicSize = size;

            // How far the area's center sits from the screen's, in world units at this zoom.
            float offsetX = (view.center.x - 0.5f) * 2f * size * aspect;
            float offsetY = (view.center.y - 0.5f) * 2f * size;
            var cp = fitCamera.transform.position;
            fitCamera.transform.position = new Vector3(b.center.x - offsetX, b.center.y - offsetY, cp.z);
        }
    }
}
