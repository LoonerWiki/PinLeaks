// Compile only. The game supplies UnityEngine.UI at runtime.
using UnityEngine.Events;
[assembly: System.Runtime.CompilerServices.ReferenceAssembly]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace UnityEngine.UI
{
    public abstract class Graphic : MonoBehaviour
    {
        public RectTransform rectTransform { get; }
        public Color color { get; set; }
        public bool raycastTarget { get; set; }
    }
    public class Image : Graphic
    {
        public enum Type { Simple = 0, Sliced = 1 }
        public Type type { get; set; }
        public Sprite sprite { get; set; }
    }
    public struct Navigation
    {
        public enum Mode { None = 0 }
        public Mode mode { get; set; }
    }
    public class Selectable : MonoBehaviour
    {
        public Graphic targetGraphic { get; set; }
        public Navigation navigation { get; set; }
    }
    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent {}
        public ButtonClickedEvent onClick { get; }
    }
    public class Toggle : Selectable
    {
        public class ToggleEvent : UnityEvent<bool> {}
        public ToggleEvent onValueChanged;
        public void SetIsOnWithoutNotify(bool value) => throw new System.NotSupportedException();
    }
}
