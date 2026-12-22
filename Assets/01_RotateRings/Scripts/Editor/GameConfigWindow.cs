using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RotateRings.EditorTools
{
    /// <summary>
    /// Tools > Rotate Rings > Game Config.
    /// Picks the level GamePlayScene builds on Play: edits the Testing fields of GameConfigSO, the same asset the game
    /// reads. Typing a level turns Use Test Level on, so both this Play button and Unity's own play that level.
    /// Testing only applies in the Editor; builds always play the saved progress.
    /// </summary>
    [InitializeOnLoad]
    public class GameConfigWindow : OdinEditorWindow
    {
        const string ForceLoadKey = "RotateRings.GameConfig.ForceLoad";

        static GameConfigWindow() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        /// <summary>
        /// Started from this window: build the chosen level even if the scene was saved with pieces under the loader
        /// (e.g. after the level editor's Apply to Scene), which LevelLoader.Start would otherwise keep.
        /// </summary>
        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(ForceLoadKey, false)) return;
            SessionState.EraseBool(ForceLoadKey);
            ReloadLevel();
        }

        const string GameScenePath = "Assets/00_Game/Scenes/GamePlayScene.unity";
        const string LevelsDir = "Assets/01_RotateRings/Resources/" + LevelLoader.ResourceDir;
        const float ButtonH = 26f, StepW = 28f;

        [System.NonSerialized] SerializedObject config;

        [MenuItem("Tools/Rotate Rings/Game Config")]
        static void Open()
        {
            var w = GetWindow<GameConfigWindow>("Game Config");
            w.minSize = new Vector2(320f, 240f);
        }

        [OnInspectorGUI]
        void Draw()
        {
            config ??= new SerializedObject(GameConfigSO.Instance);
            config.Update();
            var testing = config.FindProperty("testing");
            var levelTest = config.FindProperty("levelTest");

            EditorGUILayout.PropertyField(testing, new GUIContent("Use Test Level", "Off: plays the saved progress."));
            if (DrawLevelField(levelTest)) testing.boolValue = true;
            DrawMultiplierField(config.FindProperty("acornMultiplier"));
            var giftEvery = config.FindProperty("giftEveryLevels");
            giftEvery.intValue = Mathf.Max(1, EditorGUILayout.IntField(
                new GUIContent("Gift Every (levels)", "Level complete popup: levels to clear for one gift."), giftEvery.intValue));

            if (config.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(GameConfigSO.Instance);

            EditorGUILayout.Space(6f);
            int current = GameConfigSO.Instance.CurrentLevel;
            var json = LevelLoader.FindLevel(current);
            DrawStatus(current, json);
            DrawPlayButton(EditorApplication.isPlaying ? json : LevelLoader.FindLevel(GameConfigSO.Instance.LevelTest));
            DrawWinButton();
        }

        /// <summary>
        /// Clears the level at once, to see the rank list without breaking every ring.
        /// Win + Gift also fills the gift bar, so the gift drops on the level complete popup.
        /// </summary>
        static void DrawWinButton()
        {
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Win", GUILayout.Height(ButtonH))) Win(false);
                if (GUILayout.Button("Win + Gift", GUILayout.Height(ButtonH))) Win(true);
            }
        }

        static void Win(bool gift)
        {
            var flow = FindFirstObjectByType<LevelFlow>();
            if (flow != null) flow.Win(gift);
            else Debug.LogWarning("[GameConfig] No LevelFlow in the open scene.");
        }

        static readonly int[] Multipliers = RankListBox.Multipliers;
        static readonly string[] MultiplierNames = System.Array.ConvertAll(Multipliers, m => "×" + m);

        /// <summary>Which rank list tab the acorn appears on, and what its count is multiplied by.</summary>
        static void DrawMultiplierField(SerializedProperty multiplier)
        {
            int index = Mathf.Max(0, System.Array.IndexOf(Multipliers, multiplier.intValue));
            index = EditorGUILayout.Popup(new GUIContent("Acorn Multiplier", "Rank list: tab the acorn appears on."), index, MultiplierNames);
            multiplier.intValue = Multipliers[index];
        }

        /// <returns>True if the level was changed.</returns>
        static bool DrawLevelField(SerializedProperty levelTest)
        {
            int before = levelTest.intValue;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Level");
                if (GUILayout.Button("-", GUILayout.Width(StepW))) levelTest.intValue--;
                levelTest.intValue = EditorGUILayout.IntField(levelTest.intValue);
                if (GUILayout.Button("+", GUILayout.Width(StepW))) levelTest.intValue++;
            }
            levelTest.intValue = Mathf.Max(1, levelTest.intValue);
            return levelTest.intValue != before;
        }

        static void DrawStatus(int current, TextAsset json)
        {
            string source = GameConfigSO.Instance.Testing ? "Test level" : "Saved progress";
            if (json == null)
            {
                EditorGUILayout.HelpBox($"{source}: level {current} has no file in {LevelsDir}.", MessageType.Warning);
                return;
            }
            var level = JsonUtility.FromJson<LevelData>(json.text);
            EditorGUILayout.HelpBox($"{source}: Play builds {json.name}  ·  {level.pieces.Count} pieces, " +
                                    $"{level.links.Count} links, {level.arms.Count} arms, {level.clamps.Count} clamps.",
                MessageType.Info);
        }

        static void DrawPlayButton(TextAsset json)
        {
            bool playing = EditorApplication.isPlaying;
            using (new EditorGUI.DisabledScope(json == null || EditorApplication.isCompiling))
            {
                int n = GameConfigSO.Instance.LevelTest;
                if (GUILayout.Button(playing ? $"Reload Level {GameConfigSO.Instance.CurrentLevel}" : $"Play Level {n}", GUILayout.Height(ButtonH)))
                {
                    if (playing) ReloadLevel();
                    else PlayGameScene();
                }
            }
        }

        static void ReloadLevel()
        {
            var loader = FindFirstObjectByType<LevelLoader>();
            if (loader != null) loader.LoadCurrent();
            else Debug.LogWarning("[GameConfig] No LevelLoader in the open scene.");
        }

        static void PlayGameScene()
        {
            // The Play button always plays the level typed above.
            var so = new SerializedObject(GameConfigSO.Instance);
            so.FindProperty("testing").boolValue = true;
            if (so.ApplyModifiedPropertiesWithoutUndo()) AssetDatabase.SaveAssetIfDirty(GameConfigSO.Instance);

            if (SceneManager.GetActiveScene().path != GameScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(GameScenePath);
            }
            SessionState.SetBool(ForceLoadKey, true);
            EditorApplication.isPlaying = true;
        }
    }
}
