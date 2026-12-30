// Compile only. The game supplies Unity.TextMeshPro at runtime.
using UnityEngine;
[assembly: System.Runtime.CompilerServices.ReferenceAssembly]

namespace TMPro
{
    public enum TextAlignmentOptions { Center = 514 }
    public class TMP_FontAsset : ScriptableObject {}
    public abstract class TMP_Text : UnityEngine.UI.Graphic
    {
        public TMP_FontAsset font { get; set; }
        public string text { get; set; }
        public float fontSize { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public new Transform transform { get; }
        public new RectTransform rectTransform { get; }
    }
    public class TextMeshProUGUI : TMP_Text {}
}
