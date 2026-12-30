using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PinLeaks
{
    sealed class RepairButton
    {
        public readonly GameObject Root;
        readonly TextMeshProUGUI status;
        readonly Image action;
        readonly Sprite rounded;
        readonly TMP_FontAsset font;
        readonly Color mint = new Color(.49f, .94f, .83f);
        readonly Color dark = new Color(.075f, .11f, .17f, .96f);
        float confirmedUntil;
        int displayed = -1;

        public RepairButton(Canvas canvas, Sprite rounded, UnityAction repair)
        {
            this.rounded = rounded;
            font = Resources.Load<TMP_FontAsset>("Fonts/Poppins Bold SDF");
            var panel = Panel(canvas.transform, "Pin leak", 0, 216, 46, dark);
            Root = panel.gameObject;
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(.5f, 1);
            panel.rectTransform.anchoredPosition = new Vector2(0, -43);
            status = Label(panel.transform, "Air leak", -51, 110, 17, new Color(1, .8f, .48f));
            action = Panel(panel.transform, "Patch", 51, 102, 36, mint);
            action.raycastTarget = true;
            var button = action.gameObject.AddComponent<Button>();
            button.targetGraphic = action;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(repair);
            var key = Panel(action.transform, "Shortcut", -30, 23, 23, dark);
            Label(key.transform, "P", 0, 23, 15, Color.white);
            Label(action.transform, "Patch", 13, 67, 17, dark);
        }

        RectTransform Rect(Transform parent, string name, float x, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, 0);
            return rect;
        }

        Image Panel(Transform parent, string name, float x, float w, float h, Color color)
        {
            var image = Rect(parent, name, x, w, h).gameObject.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        TextMeshProUGUI Label(Transform parent, string text, float x, float w, float size, Color color)
        {
            var label = Rect(parent, text, x, w, size + 8).gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        public void Confirm() => confirmedUntil = Time.unscaledTime + 1;

        public void Show(bool visible, int count)
        {
            if (!Root) return;
            Root.SetActive(visible && (count > 0 || Time.unscaledTime < confirmedUntil));
            if (count == displayed) return;
            displayed = count;
            action.gameObject.SetActive(count > 0);
            status.rectTransform.anchoredPosition = new Vector2(count > 0 ? -51 : 0, 0);
            ((RectTransform)Root.transform).sizeDelta = new Vector2(count > 0 ? 216 : 122, 46);
            status.color = count > 0 ? new Color(1, .8f, .48f) : mint;
            status.text = count == 0 ? "Patched" : count == 1 ? "Air leak" : count + " leaks";
        }
    }
}
