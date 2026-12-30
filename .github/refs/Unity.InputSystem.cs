// Compile only. The game supplies Unity.InputSystem at runtime.
using UnityEngine.InputSystem.Controls;
[assembly: System.Runtime.CompilerServices.ReferenceAssembly]
[assembly: System.Reflection.AssemblyVersion("1.19.0.0")]

namespace UnityEngine.InputSystem
{
    public class InputControl<T> where T : struct
    {
        public T ReadValue() => throw new System.NotSupportedException();
    }

    public class Keyboard
    {
        public static Keyboard current { get; }
        public KeyControl f8Key { get; }
        public KeyControl gKey { get; }
        public KeyControl pKey { get; }
    }

    public class Pointer
    {
        public static Pointer current { get; }
        public Vector2Control position { get; }
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class ButtonControl { public bool wasPressedThisFrame { get; } }
    public class KeyControl : ButtonControl {}
    public class Vector2Control : InputControl<Vector2> {}
}
