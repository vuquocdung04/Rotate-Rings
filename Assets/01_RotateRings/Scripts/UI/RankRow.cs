using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One line of RankListBox: rank, avatar, name, acorns. Positioned by RankListBox, not a LayoutGroup.</summary>
public class RankRow : MonoBehaviour
{
    public TMP_Text txtRank;
    public Image imgAvatar;
    public TMP_Text txtName;
    public TMP_Text txtAcorn;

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
        if (txtRank != null) txtRank.text = rank.ToString();
    }
}
