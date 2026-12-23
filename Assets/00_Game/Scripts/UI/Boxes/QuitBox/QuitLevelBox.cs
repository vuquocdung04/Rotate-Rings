using UnityEngine.UI;

/// <summary>
/// "Give up?" asked before restarting a level from the settings: restarting costs a heart.
/// Restart: closes this and the settings, spends a heart (none left: the more lives popup) and reloads the scene.
/// </summary>
public class QuitLevelBox : BaseBox, IPopupScale
{
    public Button btnRestart;

    private UIPopupFeel feel;

    protected override void Init()
    {
        feel = GetComponent<UIPopupFeel>();
        if (btnRestart != null) btnRestart.onClick.AddListener(Restart);
    }

    protected override void InitState()
    {
        if (feel != null) feel.Play();
    }

    private void Restart()
    {
        Close();
        var setting = PopupManager.Peek<SettingGameBox>();
        if (setting != null) setting.Close();

        var hearts = HeartManager.Instance;
        if (hearts != null && !HeartManager.BypassHeartCost && !hearts.TryUseHeart())
        {
            PopupManager.Show<MoreLivesBox>().Forget();
            return;
        }

        // A clean start: the whole scene is loaded again (with the transition when there is one).
        var transition = SceneTransitionManager.Instance;
        if (transition != null) transition.ReloadScene();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }
}
