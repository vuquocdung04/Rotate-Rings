using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One line of RankListBox: rank, avatar, name, acorns. Positioned by RankListBox, not a LayoutGroup.
/// Ranks 1–3 show a medal (rank_badge1..3) in place of the number.
/// </summary>
public class RankRow : MonoBehaviour
{
    public TMP_Text txtRank;
    public Image imgAvatar;
    public TMP_Text txtName;
    public TMP_Text txtAcorn;
    [Tooltip("Medal shown in place of the rank number for the top ranks.")]
    public Image imgMedal;
    [Tooltip("Medals for rank 1, 2, 3...")]
    public Sprite[] medals;

    public RectTransform Rect => (RectTransform)transform;

    public void Set(int rank, string playerName, int acorns, Sprite avatar)
    {
        SetRank(rank);
        if (txtName != null) txtName.text = playerName;
        if (txtAcorn != null) txtAcorn.text = acorns.ToString();
        if (imgAvatar != null && avatar != null) imgAvatar.sprite = avatar;
    }

    public void SetRank(int rank)
    {
        bool medal = imgMedal != null && medals != null && rank >= 1 && rank <= medals.Length && medals[rank - 1] != null;
        if (imgMedal != null)
        {
            imgMedal.gameObject.SetActive(medal);
            if (medal) imgMedal.sprite = medals[rank - 1];
        }
        if (txtRank != null)
        {
            txtRank.text = rank.ToString();
            txtRank.gameObject.SetActive(!medal);
        }
    }
}
