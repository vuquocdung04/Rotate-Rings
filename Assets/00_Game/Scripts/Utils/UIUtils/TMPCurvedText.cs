using TMPro;
using UnityEngine;

/// <summary>
/// Bends a TextMeshPro text along a circular arc: each character is moved onto the arc and turned to follow it.
/// Works on the mesh TMP is about to draw (OnPreRenderText), so it costs nothing per frame and survives text changes,
/// outline and underlay. Each line bends on its own, around its own center.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(TMP_Text))]
[DisallowMultipleComponent]
public class TMPCurvedText : MonoBehaviour
{
    [Tooltip("Angle the whole line spans. Positive arches up (rainbow), negative bends down (smile).")]
    [Range(-180f, 180f)] public float arcDegrees = 20f;

    TMP_Text text;

    public float ArcDegrees
    {
        get => arcDegrees;
        set
        {
            arcDegrees = value;
            Refresh();
        }
    }

    void OnEnable()
    {
        text = GetComponent<TMP_Text>();
        text.OnPreRenderText += Bend;
        Refresh();
    }

    void OnDisable()
    {
        if (text == null) return;
        text.OnPreRenderText -= Bend;
        Refresh();
    }

    void OnValidate()
    {
        if (isActiveAndEnabled) Refresh();
    }

    void Refresh()
    {
        if (text == null) return;
        text.havePropertiesChanged = true;
        text.SetVerticesDirty();
    }

    void Bend(TMP_TextInfo info)
    {
        if (Mathf.Abs(arcDegrees) < 0.01f) return;

        for (int line = 0; line < info.lineCount; line++)
        {
            var li = info.lineInfo[line];
            int first = li.firstVisibleCharacterIndex, last = li.lastVisibleCharacterIndex;
            if (first < 0 || last < first) continue;

            float minX = info.characterInfo[first].bottomLeft.x;
            float maxX = info.characterInfo[last].topRight.x;
            float width = maxX - minX;
            if (width <= 0f) continue;

            float radius = width / (arcDegrees * Mathf.Deg2Rad); // negative for a smile
            float centerX = (minX + maxX) * 0.5f;

            for (int i = first; i <= last; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;

                var verts = info.meshInfo[c.materialReferenceIndex].vertices;
                int v = c.vertexIndex;

                // The character turns around the middle of its baseline.
                var pivot = new Vector3((c.bottomLeft.x + c.topRight.x) * 0.5f, c.baseLine, 0f);
                float theta = (pivot.x - centerX) / radius;
                var onArc = new Vector3(
                    centerX + radius * Mathf.Sin(theta),
                    pivot.y + radius * (Mathf.Cos(theta) - 1f),
                    0f);
                var turn = Quaternion.Euler(0f, 0f, -theta * Mathf.Rad2Deg);

                for (int k = 0; k < 4; k++)
                    verts[v + k] = turn * (verts[v + k] - pivot) + onArc;
            }
        }
    }
}
