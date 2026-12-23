using System;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// The player's standing on the acorn rank list (saved): acorns earned there (each level's acorns × the multiplier)
    /// and levels cleared today, which set the multiplier. Today resets at midnight, when the rank list's timer runs out.
    /// </summary>
    public static class RankProgress
    {
        const string AcornsKey = "rank_acorns";
        const string DayKey = "rank_day";
        const string TodayKey = "rank_cleared_today";

        static string Today => DateTime.Now.ToString("yyyy-MM-dd");

        public static int Acorns
        {
            get => GamePrefs.Get(AcornsKey, 0);
            set => GamePrefs.Set(AcornsKey, Mathf.Max(0, value));
        }

        public static int ClearedToday => GamePrefs.Get(DayKey, "") == Today ? GamePrefs.Get(TodayKey, 0) : 0;

        /// <summary>A level was cleared: one more for today (the first of a new day starts the count again).</summary>
        public static void RecordClear()
        {
            int n = ClearedToday + 1;
            GamePrefs.Set(DayKey, Today);
            GamePrefs.Set(TodayKey, n);
        }

        /// <summary>
        /// Multiplier for the level just cleared: the highest tab whose levels-today requirement is met
        /// (GameConfigSO.LevelsForMultiplier), unless the Editor forces one (GameConfigSO.AcornMultiplierOverride).
        /// </summary>
        public static int Multiplier
        {
            get
            {
                var config = GameConfigSO.Instance;
                int[] tabs = RankListBox.Multipliers;
                int forced = config != null ? config.AcornMultiplierOverride : 0;
                if (forced > 0) return forced;
                int[] need = config != null ? config.LevelsForMultiplier : null;
                if (need == null || need.Length == 0) return 1;
                int today = ClearedToday, tab = 0;
                for (int i = 0; i < Mathf.Min(need.Length, tabs.Length); i++)
                    if (today >= need[i]) tab = i;
                return tabs[tab];
            }
        }

        /// <summary>Testing: back to a new player (0 acorns, nothing cleared today).</summary>
        public static void Reset()
        {
            Acorns = 0;
            GamePrefs.Set(TodayKey, 0);
        }
    }
}
