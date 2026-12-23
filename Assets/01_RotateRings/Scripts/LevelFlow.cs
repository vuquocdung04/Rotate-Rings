using EventDispatcher;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Sits next to LevelLoader. When the last piece breaks the level is cleared: posts LEVEL_COMPLETE, waits for the
    /// acorns still flying to land in the acorn bar, then a beat, shows RankListBox (only if the level gave acorns), then
    /// LevelCompleteBox; its button loads the next level (while GameConfigSO.Testing, the next test level).
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public class LevelFlow : MonoBehaviour
    {
        [Tooltip("Seconds between the last acorn landing (or the last ring breaking, if none fly) and the rank list.")]
        [SerializeField] float popupDelay = 0.6f;
        [Tooltip("Score shown on LevelCompleteBox for each ring broken in the level.")]
        [SerializeField] int scorePerRing = 200;

        /// <summary>Score for each ring broken (the top bar adds it as rings break; the win popup shows the level's total).</summary>
        public int ScorePerRing => scorePerRing;

        LevelLoader loader;
        bool cleared;
        bool forceGift;
        int broken;
        int acorns; // collected this level

        void Awake() => loader = GetComponent<LevelLoader>();

        void OnEnable()
        {
            Piece.Broken += OnPieceBroken;
            RingAcorn.Collected += OnAcorn;
            loader.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            Piece.Broken -= OnPieceBroken;
            RingAcorn.Collected -= OnAcorn;
            loader.Loaded -= OnLoaded;
        }

        void OnLoaded(LevelLoader _)
        {
            cleared = false;
            broken = 0;
            acorns = 0;
        }

        void OnAcorn(Vector3 _, float __, Sprite ___) => acorns++;

        void OnPieceBroken(Piece _)
        {
            if (cleared) return;
            broken++;
            foreach (var p in Piece.All)
                if (p != null && !p.IsBroken) return;
            Win();
        }

        /// <summary>Clears the level now, whatever is left on the board. gift: fill the gift bar (testing).</summary>
        public void Win(bool gift = false)
        {
            if (cleared) return;
            cleared = true;
            forceGift = gift;
            RankProgress.RecordClear();
            AudioManager.Sfx(AudioKeys.LEVEL_COMPLETE);
            if (AudioManager.Instance != null) AudioManager.Instance.StopMusic(); // back on with the next level's load
            if (EventDispatcher.EventDispatcher.HasInstance() &&
                EventDispatcher.EventDispatcher.Instance.HasListener(EventID.LEVEL_COMPLETE))
                this.PostEvent(EventID.LEVEL_COMPLETE);
            ShowRankList();
        }

        async void ShowRankList()
        {
            try
            {
                // The last ring's acorn takes off right after the ring breaks: give it a frame, then wait it in.
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                while (AcornView.Flying > 0) await Awaitable.NextFrameAsync(destroyCancellationToken);
                await Awaitable.WaitForSecondsAsync(popupDelay, destroyCancellationToken);
            }
            catch (System.OperationCanceledException) { return; }
            // The rank list is about acorns: only a level that gave some shows it.
            if (acorns > 0)
                await PopupManager.Show<RankListBox>(box =>
                {
                    box.Setup(acorns);
                    box.OnContinue = ShowLevelComplete;
                });
            else ShowLevelComplete();
        }

        void ShowLevelComplete()
        {
            var config = GameConfigSO.Instance;
            int next = config.CurrentLevel + 1;
            // Gift bar: levels cleared in the current cycle, counting this one.
            int every = config.GiftEveryLevels;
            int done = forceGift ? every : (config.CurrentLevel - 1) % every + 1;
            PopupManager.Show<LevelCompleteBox>(box =>
            {
                box.Setup(broken * scorePerRing, next, done, every);
                box.OnNext = NextLevel;
            }).Forget();
        }

        void NextLevel()
        {
            var config = GameConfigSO.Instance;
            // Testing (Editor) moves the test level on, round to level 1 after the last; play moves the progress on.
            if (config.Testing) config.SetLevelTest(config.LevelTest % Mathf.Max(1, LevelLoader.LevelCount) + 1);
            else UseProfile.Level++;
            loader.LoadCurrent(); // resets the counts through Loaded
        }
    }
}
