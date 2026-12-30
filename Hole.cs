using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PinLeaks
{
    sealed class Hole
    {
        public bool Patched;
        public Vector3 Point, Normal, Up;
        public readonly float Start = Time.time;
        public float Drift;

        Transform frame;
        Vector3 point, normal, up;
        BalloonBodyPhysics body;
        Mesh skin;
        int a, b, c;
        float u, v, side;
        static readonly List<Vector3> vertices = new List<Vector3>();
        static readonly List<int> indices = new List<int>();
        static Mesh sampled;
        static readonly System.Reflection.FieldInfo parts = AccessTools.Field(typeof(TiedBalloon), "squashParts");

        Hole(Vector3 position, Vector3 outward)
        {
            Point = position;
            Normal = outward;
            Up = Vector3.ProjectOnPlane(Mathf.Abs(outward.y) > .95f ? Vector3.forward : Vector3.up,
                                        outward).normalized;
        }

        void Bind(Transform target)
        {
            frame = target;
            point = frame.InverseTransformPoint(Point);
            normal = frame.localToWorldMatrix.transpose.MultiplyVector(Normal);
            up = frame.InverseTransformVector(Up);
            body = null;
            skin = null;
        }

        // The game discards tied render meshes' CPU data. Bind to the moving
        // parts under its squash transform, using the struck hull for new holes.
        public void AttachTo(TiedBalloon tied) => Bind((Transform)parts.GetValue(tied) ?? tied.transform);

        public static Hole OnTied(TiedBalloon tied, Ray ray, Vector3 fallback)
        {
            var hole = new Hole(fallback, -ray.direction);
            float limit = float.PositiveInfinity;
            foreach (var collider in tied.Colliders) {
                if (!collider || !collider.Raycast(ray, out var hit, limit)) continue;
                hole = new Hole(hit.point, hit.normal);
                limit = hit.distance;
            }
            hole.AttachTo(tied);
            return hole;
        }

        public static Hole OnBody(BalloonBodyPhysics body, Ray ray, Vector3 fallback, Transform part)
        {
            sampled = null;
            var hole = new Hole(fallback, -ray.direction);
            hole.Bind(part ? part : body.transform);
            float distance = float.PositiveInfinity;
            foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>()) {
                if (!renderer.enabled || renderer.forceRenderingOff || !renderer.bounds.IntersectRay(ray)) continue;
                var transform = renderer.transform;
                var inverse = transform.worldToLocalMatrix;
                var origin = inverse.MultiplyPoint3x4(ray.origin);
                var direction = inverse.MultiplyVector(ray.direction);
                if (transform == body.transform) {
                    if (hole.Intersect(body.RenderVerticesLocal, body.RenderTrianglesLocal, origin, direction,
                                       ref distance)) {
                        hole.frame = transform;
                        hole.body = body;
                        hole.skin = null;
                    }
                    continue;
                }
                // Character skins and attached parts can extend beyond the solver.
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                if (!mesh || !mesh.isReadable) continue;
                mesh.GetVertices(vertices);
                for (int i = 0; i < mesh.subMeshCount; ++i) {
                    if (mesh.GetTopology(i) != MeshTopology.Triangles) continue;
                    mesh.GetTriangles(indices, i);
                    if (!hole.Intersect(vertices, indices, origin, direction, ref distance)) continue;
                    hole.frame = transform;
                    hole.body = null;
                    hole.skin = mesh;
                }
            }
            hole.Follow();
            return hole;
        }

        // Store barycentric coordinates once. Subsequent frames need just the
        // three current corners, even when the player stretches or taps the skin.
        bool Intersect(IList<Vector3> points, IList<int> triangles, Vector3 origin, Vector3 direction,
                       ref float distance)
        {
            if (points == null || triangles == null) return false;
            bool hit = false;
            for (int i = 0; i + 2 < triangles.Count; i += 3) {
                int x = triangles[i], y = triangles[i+1], z = triangles[i+2];
                Vector3 ab = points[y] - points[x], ac = points[z] - points[x];
                Vector3 p = Vector3.Cross(direction, ac);
                float det = Vector3.Dot(ab, p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                var delta = origin - points[x];
                float s = Vector3.Dot(delta, p) / det;
                if (s < 0 || s > 1) continue;
                Vector3 q = Vector3.Cross(delta, ab);
                float t = Vector3.Dot(direction, q) / det;
                if (t < 0 || s + t > 1) continue;
                float depth = Vector3.Dot(ac, q) / det;
                if (depth < 0 || depth >= distance) continue;
                a = x; b = y; c = z;
                u = s; v = t;
                side = Mathf.Sign(det);
                distance = depth;
                hit = true;
            }
            return hit;
        }

        // Multiple holes on a detailed skin can share one vertex read per draw.
        public static void BeginDraw() => sampled = null;

        public void Follow()
        {
            if (!frame) return;
            if (!body && !skin) {
                Point = frame.TransformPoint(point);
                Normal = frame.worldToLocalMatrix.transpose.MultiplyVector(normal).normalized;
                Up = frame.TransformVector(up).normalized;
                return;
            }
            IList<Vector3> points;
            if (body) points = body.RenderVerticesLocal;
            else {
                if (sampled != skin) {
                    skin.GetVertices(vertices);
                    sampled = skin;
                }
                points = vertices;
            }
            if (points == null || a >= points.Count || b >= points.Count || c >= points.Count) return;
            var ab = frame.TransformVector(points[b] - points[a]);
            var ac = frame.TransformVector(points[c] - points[a]);
            Point = frame.TransformPoint(points[a]) + ab * u + ac * v;
            var n = Vector3.Cross(ab, ac) * side;
            if (n.sqrMagnitude < 1e-20f) return;
            Normal = n / Mathf.Sqrt(n.sqrMagnitude);
            Up = ab.normalized;
        }
    }
}
