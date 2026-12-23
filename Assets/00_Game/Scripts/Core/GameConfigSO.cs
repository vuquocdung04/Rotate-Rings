using System.Collections.Generic;
using UnityEngine;

public enum LevelDifficulty
{
    Normal,
    Hard,
    VeryHard,
}

[CreateAssetMenu(menuName = "Base/Game/Game Config", fileName = "GameConfigSO")]
public class GameConfigSO : ScriptableObject
{
    public const string RESOURCE_PATH = "GameConfigSO";

    private static GameConfigSO instance;

    public static GameConfigSO Instance
    {
        get
        {
            if (instance != null) return instance;

            instance = Resources.Load<GameConfigSO>(RESOURCE_PATH);

            if (instance == null)
            {
                Debug.LogWarning($"[GameConfigSO] Khong tim thay Resources/{RESOURCE_PATH}, dung gia tri mac dinh.");
                instance = CreateInstance<GameConfigSO>();
            }

            return instance;
        }
    }

    [Header("Application")]
    [SerializeField] private int targetFrameRate = 60;

    [Header("Testing")]
    [SerializeField] private bool testing;
    [SerializeField] private int levelTest = 1;

    public int TargetFrameRate => Mathf.Max(30, targetFrameRate);

    public bool Testing
    {
        get
        {
#if UNITY_EDITOR
            return testing;
#else
            return false;
#endif
        }
    }

    public int LevelTest => Mathf.Max(1, levelTest);

    /// <summary>Next level while testing (Editor): the next button moves the test level on instead of the saved progress.</summary>
    public void SetLevelTest(int level) => levelTest = Mathf.Max(1, level);

    public int CurrentLevel => Testing ? LevelTest : UseProfile.Level;

    [Header("Rank List")]
    [Tooltip("Editor only: forces the rank list's multiplier (1, 2, 4, 8, 10). 0 = automatic, from levels cleared today.")]
    [SerializeField] private int acornMultiplier = 0;
    [Tooltip("Levels cleared today needed for each multiplier tab (×1, ×2, ×4, ×8, ×10), this level included.")]
    [SerializeField] private int[] levelsForMultiplier = { 1, 3, 6, 10, 15 };

    public int AcornMultiplierOverride
    {
        get
        {
#if UNITY_EDITOR
            return Mathf.Max(0, acornMultiplier);
#else
            return 0;
#endif
        }
    }

    public int[] LevelsForMultiplier => levelsForMultiplier;

    [Header("Level Gift")]
    [Tooltip("Levels to clear for one gift (segments of the bar on LevelCompleteBox).")]
    [SerializeField] private int giftEveryLevels = 6;

    public int GiftEveryLevels => Mathf.Max(1, giftEveryLevels);

    [Header("Level Difficulty")]
    [Tooltip("Every Nth level is a hard one, alternating Hard and Very Hard (N=5: 5 Hard, 10 Very Hard, 15 Hard...). 0: none.")]
    [SerializeField] private int hardEveryLevels = 5;

    public int HardEveryLevels => Mathf.Max(0, hardEveryLevels);

    public LevelDifficulty GetDifficulty(int level)
    {
        int every = HardEveryLevels;
        if (every <= 0 || level <= 0 || level % every != 0) return LevelDifficulty.Normal;
        return (level / every) % 2 == 1 ? LevelDifficulty.Hard : LevelDifficulty.VeryHard;
    }

    [Header("Ring Texture")]
    [Tooltip("On: every ring in the game uses Ring Texture. Off: each ring keeps the finish set in its level.")]
    [SerializeField] private bool useRingTexture;
    [SerializeField] private RotateRings.Finish ringTexture = RotateRings.Finish.Plastic;

    /// <summary>Texture of every ring in the game; null = the one set per ring in the level.</summary>
    public RotateRings.Finish? RingTexture => useRingTexture ? ringTexture : (RotateRings.Finish?)null;

    [Header("Boosters")]
    [Tooltip("Buy popup texts, icon, price; count and lock of a new player.")]
    [SerializeField] private List<RotateRings.BoosterSetting> boosters = new();

    public RotateRings.BoosterSetting GetBooster(RotateRings.BoosterType type)
    {
        for (int i = 0; i < boosters.Count; i++)
        {
            if (boosters[i] != null && boosters[i].type == type) return boosters[i];
        }
        return null;
    }
}
