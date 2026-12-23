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
            var hardEvery = config.FindProperty("hardEveryLevels");
            hardEvery.intValue = Mathf.Max(0, EditorGUILayout.IntField(
                new GUIContent("Hard Every (levels)", "Every Nth level is hard, alternating Hard / Very Hard. 0: none."), hardEvery.intValue));

            if (config.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(GameConfigSO.Instance);

            EditorGUILayout.Space(6f);
            int current = GameConfigSO.Instance.CurrentLevel;
            var json = LevelLoader.FindLevel(current);
            DrawStatus(current, json);
            DrawPlayButton(EditorApplication.isPlaying ? json : LevelLoader.FindLevel(GameConfigSO.Instance.LevelTest));
            DrawWinButton();

            EditorGUILayout.Space(8f);
            DrawRingTexture();

            EditorGUILayout.Space(8f);
            DrawBoosters();
        }

        // ---------- Ring texture ----------

        const int PerLevel = -1, NoPick = -2;
        const float ThumbW = 112f, ThumbH = 16f, CellH = 44f;

        [System.NonSerialized] int pickedTexture = NoPick;
        static readonly System.Collections.Generic.Dictionary<Finish, Texture2D> thumbs = new();
        [System.NonSerialized] PieceStyle style;

        /// <summary>
        /// Texture of every ring in the game (GameConfigSO.RingTexture, also used by builds): click one, then Apply.
        /// In Play the level on screen is redrawn at once.
        /// </summary>
        void DrawRingTexture()
        {
            if (style == null) style = AssetDatabase.LoadAssetAtPath<PieceStyle>(RingAssetSetup.StylePath);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var applied = GameConfigSO.Instance.RingTexture;
                int current = applied.HasValue ? (int)applied.Value : PerLevel;
                if (pickedTexture == NoPick) pickedTexture = current;
                EditorGUILayout.LabelField($"Ring Texture  ·  in use: {TextureName(current)}", EditorStyles.boldLabel);
                if (style == null)
                {
                    EditorGUILayout.HelpBox($"No PieceStyle at {RingAssetSetup.StylePath}.", MessageType.Warning);
                    return;
                }

                var choices = new System.Collections.Generic.List<int> { PerLevel };
                foreach (var look in style.finishes) choices.Add((int)look.finish);
                int columns = Mathf.Max(1, Mathf.FloorToInt((position.width - 30f) / (ThumbW + 16f)));
                for (int i = 0; i < choices.Count; i += columns)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int k = i; k < Mathf.Min(i + columns, choices.Count); k++) DrawTextureChoice(choices[k], current);
                        GUILayout.FlexibleSpace();
                    }

                using (new EditorGUI.DisabledScope(pickedTexture == current))
                    if (GUILayout.Button(pickedTexture == current ? "Applied" : $"Apply {TextureName(pickedTexture)}", GUILayout.Height(ButtonH)))
                        ApplyRingTexture(pickedTexture);
            }
        }

        static GUIStyle textureLabel;
        static GUIStyle TextureLabel => textureLabel ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };

        static string TextureName(int t) => t == PerLevel ? "Per level" : ((Finish)t).ToString();

        void DrawTextureChoice(int t, int current)
        {
            var old = GUI.backgroundColor;
            if (t == pickedTexture) GUI.backgroundColor = new Color(0.45f, 0.8f, 1f);
            var rect = GUILayoutUtility.GetRect(ThumbW + 12f, CellH, GUILayout.Width(ThumbW + 12f));
            if (GUI.Button(rect, new GUIContent("", t == PerLevel ? "Each ring keeps the finish set in its level." : TextureName(t))))
                pickedTexture = t;
            GUI.backgroundColor = old;

            string label = TextureName(t) + (t == current ? "  ✓" : "");
            GUI.Label(new Rect(rect.x, rect.yMax - 20f, rect.width, 18f), label, TextureLabel);
            var thumb = t == PerLevel ? null : Thumbnail((Finish)t);
            if (thumb != null) GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 6f, ThumbW, ThumbH), thumb);
        }

        /// <summary>The body strip shaded like the Ring shader does, in the first palette color (cat tails: their own).</summary>
        Texture2D Thumbnail(Finish finish)
        {
            if (thumbs.TryGetValue(finish, out var cached) && cached != null) return cached;
            var look = style.GetFinish(finish);
            var variant = look?.VariantFor(1);
            var mat = variant != null ? variant.body : look?.body;
            var atlas = mat != null ? mat.mainTexture : null;
            string path = atlas != null ? AssetDatabase.GetAssetPath(atlas) : null;
            if (string.IsNullOrEmpty(path)) return null;

            var src = new Texture2D(2, 2);
            src.LoadImage(System.IO.File.ReadAllBytes(path)); // the imported texture isn't readable
            bool ownColor = mat.GetFloat("_TextureColor") > 0.5f;
            float mid = mat.GetFloat("_MidGray"), strength = mat.GetFloat("_ShadeStrength");
            Color tint = style.GetColor(0).linear;
            Vector2 scale = mat.mainTextureScale, offset = mat.mainTextureOffset;
            const int w = 224, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // The capsule in PathMesh's RingFinal layout, moved onto this atlas by the material's tiling.
                float u = (0.0625f + 0.875f * (x + 0.5f) / w) * scale.x + offset.x;
                float v = (0.625f + 0.25f * (y + 0.5f) / h) * scale.y + offset.y;
                Color c = src.GetPixelBilinear(u, v);
                if (!ownColor)
                {
                    float shade = Mathf.Lerp(1f, c.linear.r / mid, strength);
                    float a = c.a;
                    c = new Color(tint.r * shade, tint.g * shade, tint.b * shade).gamma;
                    c.a = a;
                }
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            DestroyImmediate(src);
            thumbs[finish] = tex;
            return tex;
        }

        static void ApplyRingTexture(int t)
        {
            var so = new SerializedObject(GameConfigSO.Instance);
            so.FindProperty("useRingTexture").boolValue = t != PerLevel;
            if (t != PerLevel) so.FindProperty("ringTexture").intValue = t;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(GameConfigSO.Instance);

            if (!EditorApplication.isPlaying) return;
            var loader = FindFirstObjectByType<LevelLoader>();
            if (loader != null) loader.ApplyRingTexture();
        }

        // ---------- Boosters ----------

        [System.NonSerialized] readonly System.Collections.Generic.Dictionary<BoosterType, int> pendingCount = new();
        [System.NonSerialized] bool showBoosterSettings;

        /// <summary>
        /// The player's booster counts and locks (saved prefs, also in Play: the booster bar updates at once),
        /// and the boosters' settings (buy popup texts, price, a new player's state).
        /// </summary>
        void DrawBoosters()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Boosters", EditorStyles.boldLabel);
                foreach (var type in Boosters.All) DrawBoosterRow(type);

                EditorGUILayout.Space(2f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Reset All to 0", GUILayout.Height(ButtonH)))
                        foreach (var t in Boosters.All) SetCount(t, 0);
                    if (GUILayout.Button("Unlock All", GUILayout.Height(ButtonH)))
                        foreach (var t in Boosters.All) Boosters.SetLocked(t, false);
                    if (GUILayout.Button("Lock All", GUILayout.Height(ButtonH)))
                        foreach (var t in Boosters.All) Boosters.SetLocked(t, true);
                }

                // Plays a booster's unlock tutorial right now (Play only): locks it again, then showcase → fly → free use.
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                using (new EditorGUILayout.HorizontalScope())
                {
                    foreach (var t in Boosters.All)
                        if (GUILayout.Button(new GUIContent($"Test Unlock {t}", "Play mode: plays this booster's unlock tutorial now."),
                                GUILayout.Height(ButtonH)))
                        {
                            var tut = FindFirstObjectByType<BoosterUnlockTutorial>();
                            if (tut != null) tut.Play(t);
                            else Debug.LogWarning("[GameConfig] No BoosterUnlockTutorial in the open scene.");
                        }
                }

                showBoosterSettings = EditorGUILayout.Foldout(showBoosterSettings, "Settings (popup, price, new player)", true);
                if (showBoosterSettings)
                {
                    config.Update();
                    EditorGUILayout.PropertyField(config.FindProperty("boosters"), true);
                    if (config.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(GameConfigSO.Instance);
                }
            }
        }

        void DrawBoosterRow(BoosterType type)
        {
            int count = Boosters.GetCount(type);
            bool locked = Boosters.IsLocked(type);
            if (!pendingCount.TryGetValue(type, out int pending)) pending = count;

            using (new EditorGUILayout.HorizontalScope())
            {
                var setting = Boosters.Setting(type);
                var icon = setting != null && setting.icon != null ? AssetPreview.GetAssetPreview(setting.icon) : null;
                GUILayout.Label(new GUIContent(icon), GUILayout.Width(ButtonH), GUILayout.Height(ButtonH));
                GUILayout.Label(new GUIContent($"{type}: {count}" + (locked ? "  (locked)" : ""), "Saved count of the player."),
                    EditorStyles.boldLabel, GUILayout.Width(130f), GUILayout.Height(ButtonH));

                if (GUILayout.Button("-", GUILayout.Width(StepW), GUILayout.Height(ButtonH))) pending = Mathf.Max(0, pending - 1);
                pending = Mathf.Max(0, EditorGUILayout.IntField(pending, GUILayout.Width(44f), GUILayout.Height(ButtonH)));
                if (GUILayout.Button("+", GUILayout.Width(StepW), GUILayout.Height(ButtonH))) pending++;
                pendingCount[type] = pending;

                if (GUILayout.Button(new GUIContent("Set", "Sets the count to the number on the left."), GUILayout.Height(ButtonH)))
                    SetCount(type, pending);
                if (GUILayout.Button(new GUIContent("Reset 0", "Sets the count to 0."), GUILayout.Height(ButtonH)))
                    SetCount(type, 0);

                var old = GUI.backgroundColor;
                GUI.backgroundColor = locked ? new Color(1f, 0.6f, 0.55f) : new Color(0.65f, 0.95f, 0.6f);
                if (GUILayout.Button(locked ? "Unlock" : "Lock", GUILayout.Width(64f), GUILayout.Height(ButtonH)))
                    Boosters.SetLocked(type, !locked);
                GUI.backgroundColor = old;
            }
        }

        void SetCount(BoosterType type, int count)
        {
            Boosters.SetCount(type, count);
            pendingCount[type] = count;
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
        static readonly string[] MultiplierChoices = PrependAuto(MultiplierNames);

        static string[] PrependAuto(string[] names)
        {
            var list = new System.Collections.Generic.List<string> { "Auto (levels cleared today)" };
            list.AddRange(names);
            return list.ToArray();
        }

        /// <summary>Which rank list tab the acorn appears on, and what its count is multiplied by.</summary>
        static void DrawMultiplierField(SerializedProperty multiplier)
        {
            // 0 = automatic; otherwise the forced tab.
            int index = System.Array.IndexOf(Multipliers, multiplier.intValue) + 1;
            index = EditorGUILayout.Popup(new GUIContent("Acorn Multiplier",
                "Rank list: automatic (levels cleared today) or a forced tab."), Mathf.Max(0, index), MultiplierChoices);
            multiplier.intValue = index == 0 ? 0 : Multipliers[index - 1];
            if (multiplier.intValue == 0)
                EditorGUILayout.LabelField(" ", $"Today: {RankProgress.ClearedToday} cleared → ×{RankProgress.Multiplier}" +
                                                $" · Rank acorns: {RankProgress.Acorns}", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(" ");
                if (GUILayout.Button(new GUIContent("Reset Rank (0 acorns)", "The rank list starts over: 0 acorns, nothing cleared today.")))
                    RankProgress.Reset();
            }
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
