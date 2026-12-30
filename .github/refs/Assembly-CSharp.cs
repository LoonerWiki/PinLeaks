// Compile-only game API. Never install this assembly.
using UnityEngine;
[assembly: System.Runtime.CompilerServices.ReferenceAssembly]

public class BalloonSimulator : MonoBehaviour {}
public class BalloonCharacterModel : ScriptableObject { public Mesh bodyMesh; }
public class BalloonDefinition : ScriptableObject
{
    public bool punctures;
    public BalloonCharacterModel characterModel;
}
public class BalloonBodyPhysics : MonoBehaviour
{
    public BalloonDefinition Definition { get; }
    public bool FullyDeflated { get; }
    public float Radius { get; }
    public Vector3[] RenderVerticesLocal { get; }
    public int[] RenderTrianglesLocal { get; }
    public void Deflate(float seconds) => throw new System.NotSupportedException();
}
public class TiedBalloon : MonoBehaviour
{
    public bool Flattened { get; }
    public bool Punctures { get; }
    public float Radius { get; }
    public float ContactRadius { get; }
    public Rigidbody Body { get; }
    public Collider[] Colliders { get; }
    public void Flatten() => throw new System.NotSupportedException();
}
