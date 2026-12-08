using TMPro;
using UnityEngine;

namespace GoldCards.UI
{
    /// <summary>
    /// CSS "paint-order: stroke fill" for TextMeshPro. This object renders outline + underlay (preset material);
    /// a child "Fill" copy with the plain font material is drawn on top, so the stroke of one letter never
    /// covers the face of its neighbour. Set text/color on this object as usual: the fill copies it.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    [DisallowMultipleComponent]
    public class TMPStrokeFill : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI fill;

        private TMP_Text _source;

        private TMP_Text Source => _source != null ? _source : (_source = GetComponent<TMP_Text>());

        private void OnEnable()
        {
            EnsureFill();
            Sync(true);
        }

        private void LateUpdate() => Sync(false);

        /// <summary>Copies all text settings to the fill layer right now (used by the prefab builder).</summary>
        public void SyncNow()
        {
            EnsureFill();
            Sync(true);
        }

        private void EnsureFill()
        {
            if (fill != null) return;
            Transform existing = transform.Find("Fill");
            if (existing != null) fill = existing.GetComponent<TextMeshProUGUI>();
            if (fill != null) return;

            var go = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            fill = go.GetComponent<TextMeshProUGUI>();
            fill.raycastTarget = false;
        }

        private void Sync(bool force)
        {
            TMP_Text s = Source;
            if (fill == null || s == null) return;

            if (force || fill.font != s.font)
            {
                fill.font = s.font;
                if (s.font != null) fill.fontSharedMaterial = s.font.material;
            }

            if (force || fill.text != s.text) fill.text = s.text;
            if (force || fill.color != s.color) fill.color = s.color;
            if (force || !Mathf.Approximately(fill.fontSize, s.fontSize)) fill.fontSize = s.fontSize;
            if (force || fill.enableAutoSizing != s.enableAutoSizing)
            {
                fill.enableAutoSizing = s.enableAutoSizing;
                fill.fontSizeMin = s.fontSizeMin;
                fill.fontSizeMax = s.fontSizeMax;
            }
            if (force || fill.fontStyle != s.fontStyle) fill.fontStyle = s.fontStyle;
            if (force || fill.alignment != s.alignment) fill.alignment = s.alignment;
            if (force || !Mathf.Approximately(fill.characterSpacing, s.characterSpacing)) fill.characterSpacing = s.characterSpacing;
            if (force || !Mathf.Approximately(fill.wordSpacing, s.wordSpacing)) fill.wordSpacing = s.wordSpacing;
            if (force || !Mathf.Approximately(fill.lineSpacing, s.lineSpacing)) fill.lineSpacing = s.lineSpacing;
            if (force || fill.textWrappingMode != s.textWrappingMode) fill.textWrappingMode = s.textWrappingMode;
            if (force || fill.overflowMode != s.overflowMode) fill.overflowMode = s.overflowMode;
            if (force || fill.margin != s.margin) fill.margin = s.margin;
            if (force || fill.richText != s.richText) fill.richText = s.richText;
            if (force || fill.enabled != s.enabled) fill.enabled = s.enabled;
        }
    }
}
