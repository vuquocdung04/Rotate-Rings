using EventDispatcher;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Sits next to LevelLoader. When the last piece breaks the level is cleared: posts LEVEL_COMPLETE, waits a beat,
    /// shows RankListBox, then LevelCompleteBox; its button loads the next level (the same one while GameConfigSO.Testing).
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public class LevelFlow : MonoBehaviour
    {
        [Tooltip("Seconds between the last ring breaking and the rank list.")]
        [SerializeField] float popupDelay = 0.6f;
        [Tooltip("Score shown on LevelCompleteBox for each ring broken in the level.")]
        [SerializeField] int scorePerRing = 250;

        LevelLoader loader;
        bool cleared;
        bool forceGift;
        int broken;

        void Awake() => loader = GetComponent<LevelLoader>();

        void OnEnable() => Piece.Broken += OnPieceBroken;

        void OnDisable() => Piece.Broken -= OnPieceBroken;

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
            if (EventDispatcher.EventDispatcher.HasInstance() &&
                EventDispatcher.EventDispatcher.Instance.HasListener(EventID.LEVEL_COMPLETE))
                this.PostEvent(EventID.LEVEL_COMPLETE);
            ShowRankList();
        }

        async void ShowRankList()
        {
            try { await Awaitable.WaitForSecondsAsync(popupDelay, destroyCancellationToken); }
            catch (System.OperationCanceledException) { return; }
            await PopupManager.Show<RankListBox>(box => box.OnContinue = ShowLevelComplete);
        }

        void ShowLevelComplete()
        {
            var config = GameConfigSO.Instance;
            int next = config.Testing ? config.CurrentLevel : config.CurrentLevel + 1;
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
            if (!GameConfigSO.Instance.Testing) UseProfile.Level++;
            cleared = false;
            broken = 0;
            loader.LoadCurrent();
        }
    }
}
