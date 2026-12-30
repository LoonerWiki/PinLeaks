using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PinLeaks
{
    // A shared world-space mesh keeps the effects out of the game's collider,
    // shred and tied-mesh generation. Quads are depth-tested against the room.
    sealed class Effects
    {
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly Texture2D atlas;
        readonly Mesh mesh = new Mesh { name = "Pin holes and whiffs" };
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

        public Effects(Transform parent)
        {
            atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true) {
                name = "Pin marks", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            using (var stream = typeof(Effects).Assembly.GetManifestResourceStream("marks.png"))
            using (var reader = new BinaryReader(stream))
                atlas.LoadImage(reader.ReadBytes((int)stream.Length), true);
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported) shader = Shader.Find("UI/Default");
            material = new Material(shader) { name = "Pin Leaks", mainTexture = atlas, renderQueue = 3010 };
            var go = new GameObject("Pin Leaks effects");
            go.transform.SetParent(parent, false);
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
        }

        void Quad(int tile, Vector3 center, Vector3 right, Vector3 up, float opacity)
        {
            int i = points.Count;
            points.Add(center - right - up);
            points.Add(center - right + up);
            points.Add(center + right + up);
            points.Add(center + right - up);
            float x = (tile % 2) * .5f, y = tile < 2 ? .5f : 0;
            uv.Add(new Vector2(x, y));
            uv.Add(new Vector2(x, y + .5f));
            uv.Add(new Vector2(x + .5f, y + .5f));
            uv.Add(new Vector2(x + .5f, y));
            var color = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(opacity)));
            for (int j = 0; j < 4; ++j) colors.Add(color);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        void Whiffs(Hole hole, Vector3 facing, Vector3 cameraUp, float size)
        {
            var n = hole.Normal;
            var across = Vector3.Cross(facing, cameraUp).normalized;
            float age = Time.time - hole.Start;
            // Curve the stream upward and fan out, so air heading straight
            // towards the viewer still reads as several separate puffs.
            var along = Vector3.ProjectOnPlane(n, facing);
            if (hole.Drift == 0) hole.Drift = Vector3.Dot(along, across) < 0 ? -1 : 1;
            var drift = across * (.52f * hole.Drift) + cameraUp * .52f;
            var flow = n + drift * (1 - along.magnitude);
            var direction = Vector3.ProjectOnPlane(flow, facing).normalized;
            var cross = Vector3.Cross(direction, facing);
            var origin = hole.Point + (n * .2f + direction * .5f) * size;
            float length = size * (2.8f + .24f * Mathf.Sin(18 * age));
            Quad(2, origin + flow * length, direction * length, cross * length * .62f, .8f);
            for (int i = 0; i < 3; ++i) {
                float t = Mathf.Repeat(age * 1.3f + i / 3f, 1);
                float phase = (i - 1) * .24f + .1f * Mathf.Sin(9 * age + i);
                var center = origin + size * (flow * (2.7f + 10 * t) +
                    cross * (phase * 12 * t) + cameraUp * (2 * t * t));
                float radius = size * (1.45f + 2.85f * t);
                var axis = (direction + cross * (phase * t)).normalized * radius;
                var lift = Vector3.Cross(axis, facing) * (i == 1 ? -.8f : .8f);
                Quad(i == 0 ? 2 : 3, center, axis, lift, .78f * Mathf.Sin(Mathf.PI * t));
            }
        }

        public void Draw(Camera view, List<Damage> sets)
        {
            points.Clear(); uv.Clear(); colors.Clear(); triangles.Clear();
            Hole.BeginDraw();
            var eye = view.transform.position;
            var up = view.transform.up;
            foreach (var set in sets) {
                if (!set.Owner || !set.Owner.isActiveAndEnabled) continue;
                bool empty = set.Empty;
                float size = set.Size;
                foreach (var hole in set.Holes) {
                    hole.Follow();
                    var facing = (eye - hole.Point).normalized;
                    if (Vector3.Dot(facing, hole.Normal) <= 0) continue;
                    float radius = hole.Patched ? size * 1.65f : size;
                    var right = Vector3.Cross(hole.Normal, hole.Up).normalized;
                    if (!hole.Patched && !empty)
                        Whiffs(hole, facing, up, Mathf.Min(size, (eye - hole.Point).magnitude * .045f));
                    Quad(hole.Patched ? 1 : 0, hole.Point + hole.Normal * (.1f * size),
                         right * radius, hole.Up * radius, 1);
                }
            }
            mesh.Clear();
            renderer.enabled = points.Count > 0;
            if (!renderer.enabled) return;
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        public void Hide() => renderer.enabled = false;

        public void Dispose()
        {
            if (renderer) Object.Destroy(renderer.gameObject);
            Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(atlas);
        }
    }
}
