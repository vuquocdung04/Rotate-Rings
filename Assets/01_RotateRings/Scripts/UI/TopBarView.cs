using DG.Tweening;
using TMPro;
using UnityEngine;

namespace RotateRings
{
    /// <summary>
    /// Top bar during play: the level number (set as each level loads) and the level's score, which starts at 0 and
    /// counts up by LevelFlow.ScorePerRing each time a ring breaks.
    /// </summary>
    public class TopBarView : MonoBehaviour
    {
        [SerializeField] LevelLoader loader;
        [SerializeField] LevelFlow flow;
        [SerializeField] TMP_Text txtLevel;
        [SerializeField] TMP_Text txtScore;
        [SerializeField] float countDuration = 0.35f;

        int score;
        float shown;
        Tween count;

        void OnEnable()
        {
            if (loader != null) loader.Loaded += OnLoaded;
            Piece.Broken += OnBroken;
            ShowLevel();
            SetScore(0, false);
        }

        void OnDisable()
        {
            if (loader != null) loader.Loaded -= OnLoaded;
            Piece.Broken -= OnBroken;
            count?.Kill();
        }

        void OnLoaded(LevelLoader _)
        {
            ShowLevel();
            SetScore(0, false);
        }

        void OnBroken(Piece _) => SetScore(score + (flow != null ? flow.ScorePerRing : 200), true);

        void ShowLevel()
        {
            if (txtLevel != null && GameConfigSO.Instance != null) txtLevel.text = GameConfigSO.Instance.CurrentLevel.ToString();
        }

        void SetScore(int value, bool animate)
        {
            score = value;
            count?.Kill();
            if (txtScore == null) return;
            if (!animate)
            {
                shown = value;
                txtScore.text = value.ToString("N0");
                return;
            }
            count = DOTween.To(() => shown, v => { shown = v; txtScore.text = Mathf.RoundToInt(v).ToString("N0"); }, value, countDuration)
                .SetEase(Ease.OutQuad).SetLink(gameObject);
            var t = txtScore.transform;
            t.DOKill(true);
            t.localScale = Vector3.one;
            t.DOPunchScale(Vector3.one * 0.15f, 0.25f, 6, 0.6f).SetLink(gameObject);
        }
    }
}
