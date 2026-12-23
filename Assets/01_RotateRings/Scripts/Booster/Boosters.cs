using System;
using UnityEngine;

namespace RotateRings
{
    public enum BoosterType { Rocket, Hammer }

    /// <summary>One booster as set in GameConfigSO: what the buy popup shows and sells, and a new player's state.</summary>
    [Serializable]
    public class BoosterSetting
    {
        public BoosterType type;
        public string title = "Rocket";
        [TextArea(2, 4)] public string description = "";
        [Tooltip("Large icon on the buy popup.")]
        public Sprite icon;
        [Min(1)] public int buyAmount = 3;
        [Min(0)] public int price = 600;
        [Tooltip("Boosters given by the free (video) button.")]
        [Min(1)] public int freeAmount = 1;
        [Tooltip("Count of a new player.")]
        [Min(0)] public int startCount;
        [Tooltip("Locked for a new player.")]
        public bool startLocked;

        [Header("Unlock tutorial")]
        [Tooltip("Level that unlocks it (Booster Unlocked showcase, then a free first use). 0 = no tutorial.")]
        [Min(0)] public int unlockLevel;
        [Tooltip("Boosters given when it unlocks.")]
        [Min(0)] public int unlockAmount = 3;
    }

    /// <summary>Booster counts and locks, saved per player. Every change posts EventID.CHANGE_BOOSTER.</summary>
    public static class Boosters
    {
        public static readonly BoosterType[] All = (BoosterType[])Enum.GetValues(typeof(BoosterType));

        static string CountKey(BoosterType t) => "booster_count_" + t;
        static string LockKey(BoosterType t) => "booster_locked_" + t;

        public static BoosterSetting Setting(BoosterType t) => GameConfigSO.Instance.GetBooster(t);

        // A new player reads the config, not a saved default: GamePrefs caches whatever default Get is given.
        public static int GetCount(BoosterType t) =>
            GamePrefs.Has(CountKey(t)) ? GamePrefs.Get(CountKey(t), 0) : Setting(t)?.startCount ?? 0;

        public static void SetCount(BoosterType t, int count)
        {
            GamePrefs.Set(CountKey(t), Mathf.Max(0, count));
            Changed();
        }

        public static void Add(BoosterType t, int amount) => SetCount(t, GetCount(t) + amount);

        static readonly System.Collections.Generic.HashSet<BoosterType> free = new();

        /// <summary>The next use costs nothing (the unlock tutorial's first try). Not saved.</summary>
        public static bool IsFree(BoosterType t) => free.Contains(t);

        public static void SetFree(BoosterType t, bool on)
        {
            if (on ? free.Add(t) : free.Remove(t)) Changed();
        }

        /// <summary>Spends one (or the free use); false if there is none or it is locked.</summary>
        public static bool TryUse(BoosterType t)
        {
            if (IsLocked(t)) return false;
            if (free.Remove(t))
            {
                Changed();
                return true;
            }
            if (GetCount(t) <= 0) return false;
            SetCount(t, GetCount(t) - 1);
            return true;
        }

        public static bool IsLocked(BoosterType t) =>
            GamePrefs.Has(LockKey(t)) ? GamePrefs.Get(LockKey(t), false) : Setting(t)?.startLocked ?? false;

        public static void SetLocked(BoosterType t, bool locked)
        {
            GamePrefs.Set(LockKey(t), locked);
            Changed();
        }

        static void Changed()
        {
            if (!EventDispatcher.EventDispatcher.HasInstance()) return;
            var dispatcher = EventDispatcher.EventDispatcher.Instance;
            if (dispatcher.HasListener(EventID.CHANGE_BOOSTER)) dispatcher.PostEvent(EventID.CHANGE_BOOSTER);
        }
    }
}
