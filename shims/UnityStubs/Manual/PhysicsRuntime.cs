namespace UnityEngine
{
    public struct RaycastHit
    {
        public Collider collider { get; internal set; }
        public int triangleIndex { get; internal set; }
        public Vector3 point { get; internal set; }
        public float distance { get; internal set; }
    }

    public class Physics
    {
        private static readonly bool RaycastCacheEnabled = !string.Equals(
            Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_DISABLE_RAYCAST_CACHE"), "1", StringComparison.Ordinal);
        private static bool cachedRaycastValid;
        private static Vector3 cachedRayOrigin;
        private static Vector3 cachedRayDirection;
        private static float cachedMaxDistance;
        private static int cachedLayerMask;
        private static long cachedColliderSignature;
        private static bool cachedRaycastHit;
        private static RaycastHit cachedHitInfo;

        public static bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance = float.PositiveInfinity, int layerMask = -1)
        {
            hitInfo = default;
            Vector3 dir = ray.direction.normalized;
            if (dir.sqrMagnitude < 0.5f)
            {
                return false;
            }

            long signature = RaycastCacheEnabled ? ComputeColliderSignature() : 0;
            if (RaycastCacheEnabled
                && cachedRaycastValid
                && cachedColliderSignature == signature
                && cachedMaxDistance == maxDistance
                && cachedLayerMask == layerMask
                && cachedRayOrigin.x == ray.origin.x && cachedRayOrigin.y == ray.origin.y && cachedRayOrigin.z == ray.origin.z
                && cachedRayDirection.x == ray.direction.x && cachedRayDirection.y == ray.direction.y && cachedRayDirection.z == ray.direction.z)
            {
                hitInfo = cachedHitInfo;
                return cachedRaycastHit;
            }

            float bestWorldDist = maxDistance;
            MeshCollider bestCollider = null;
            int bestTriangle = -1;
            Vector3 bestWorldPoint = default;
            bool hit = false;

            var colliders = MeshCollider.AllColliders;
            for (int c = colliders.Count - 1; c >= 0; c--)
            {
                MeshCollider col = colliders[c];
                if (col is null || col.IsDestroyedFlag)
                {
                    colliders.RemoveAt(c);
                    continue;
                }

                GameObject go = col.gameObject;
                if (go is null || !go.activeInHierarchy)
                {
                    continue;
                }

                int layerBit = 1 << go.layer;
                if ((layerMask & layerBit) == 0)
                {
                    continue;
                }

                Mesh mesh = col.sharedMesh;
                if (mesh is null)
                {
                    continue;
                }

                MeshRaycastData data = MeshRaycastData.For(mesh);
                if (data.Raycast(localOriginFor(col, ray.origin), localDirectionFor(col, ray.origin, dir), ray.origin,
                    col.transform.localToWorldMatrix, ref bestWorldDist, ref bestCollider, ref bestTriangle, ref bestWorldPoint, col))
                {
                    hit = true;
                }
            }

            if (RaycastCacheEnabled)
            {
                cachedRaycastValid = true;
                cachedRayOrigin = ray.origin;
                cachedRayDirection = ray.direction;
                cachedMaxDistance = maxDistance;
                cachedLayerMask = layerMask;
                cachedColliderSignature = signature;
                cachedRaycastHit = hit;
                cachedHitInfo = hit
                    ? new RaycastHit
                    {
                        collider = bestCollider,
                        triangleIndex = bestTriangle,
                        point = bestWorldPoint,
                        distance = bestWorldDist
                    }
                    : default;
            }

            if (!hit)
            {
                return false;
            }

            hitInfo = new RaycastHit
            {
                collider = bestCollider,
                triangleIndex = bestTriangle,
                point = bestWorldPoint,
                distance = bestWorldDist
            };
            return true;
        }

        private static Vector3 localOriginFor(MeshCollider col, Vector3 origin)
        {
            return col.transform.worldToLocalMatrix.MultiplyPoint3x4(origin);
        }

        private static Vector3 localDirectionFor(MeshCollider col, Vector3 origin, Vector3 dir)
        {
            Matrix4x4 worldToLocal = col.transform.worldToLocalMatrix;
            Vector3 localOrigin = worldToLocal.MultiplyPoint3x4(origin);
            return worldToLocal.MultiplyPoint3x4(origin + dir) - localOrigin;
        }

        private static long ComputeColliderSignature()
        {
            long hash = 17;
            var colliders = MeshCollider.AllColliders;
            hash = hash * 31 + colliders.Count;
            for (int i = 0; i < colliders.Count; i++)
            {
                MeshCollider col = colliders[i];
                if (col is null)
                {
                    hash = hash * 31 + 1;
                    continue;
                }

                hash = hash * 31 + (col.IsDestroyedFlag ? 2 : 3);
                hash = hash * 31 + col.GetHashCode();
                Mesh mesh = col.sharedMesh;
                hash = hash * 31 + (mesh?.GetHashCode() ?? 0);
                hash = hash * 31 + (mesh?.Version ?? -1);
                GameObject go = col.gameObject;
                hash = hash * 31 + (go?.activeInHierarchy == true ? 1 : 0);
                hash = hash * 31 + (go?.layer ?? 0);
                Transform transform = col.transform;
                if (transform is not null)
                {
                    Vector3 position = transform.position;
                    Quaternion rotation = transform.rotation;
                    Vector3 scale = transform.localScale;
                    hash = MixFloat(hash, position.x);
                    hash = MixFloat(hash, position.y);
                    hash = MixFloat(hash, position.z);
                    hash = MixFloat(hash, rotation.x);
                    hash = MixFloat(hash, rotation.y);
                    hash = MixFloat(hash, rotation.z);
                    hash = MixFloat(hash, rotation.w);
                    hash = MixFloat(hash, scale.x);
                    hash = MixFloat(hash, scale.y);
                    hash = MixFloat(hash, scale.z);
                }
            }

            return hash;
        }

        private static long MixFloat(long hash, float value)
        {
            return hash * 31 + BitConverter.SingleToInt32Bits(value);
        }

        internal static bool RayIntersectsBox(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max, out float enter, out float exit)
        {
            float tMin = 0f;
            float tMax = float.PositiveInfinity;
            if (!Slab(origin.x, dir.x, min.x, max.x, ref tMin, ref tMax)
                || !Slab(origin.y, dir.y, min.y, max.y, ref tMin, ref tMax)
                || !Slab(origin.z, dir.z, min.z, max.z, ref tMin, ref tMax)
                || !(tMax >= tMin && tMax >= 0f))
            {
                enter = 0f;
                exit = 0f;
                return false;
            }

            enter = tMin;
            exit = tMax;
            return true;
        }

        private static bool Slab(float o, float d, float min, float max, ref float tMin, ref float tMax)
        {
            if (MathF.Abs(d) < 1e-8f)
            {
                return o >= min && o <= max;
            }

            float inv = 1f / d;
            float t0 = (min - o) * inv;
            float t1 = (max - o) * inv;
            if (t0 > t1)
            {
                (t0, t1) = (t1, t0);
            }

            if (t0 > tMin) tMin = t0;
            if (t1 < tMax) tMax = t1;
            return tMin <= tMax;
        }

        internal static bool RayIntersectsTriangle(Vector3 origin, Vector3 dir, Vector3 v0, Vector3 v1, Vector3 v2, out float t)
        {
            t = 0f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (MathF.Abs(det) < 1e-7f)
            {
                return false;
            }

            float invDet = 1f / det;
            Vector3 s = origin - v0;
            float u = Vector3.Dot(s, p) * invDet;
            if (u < -1e-5f || u > 1f + 1e-5f)
            {
                return false;
            }

            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(dir, q) * invDet;
            if (v < -1e-5f || u + v > 1f + 1e-5f)
            {
                return false;
            }

            t = Vector3.Dot(e2, q) * invDet;
            return t > 1e-5f;
        }
    }

    public class MeshCollider : Collider
    {
        internal static readonly List<MeshCollider> AllColliders = new();

        public MeshCollider()
        {
            AllColliders.Add(this);
        }

        public Mesh sharedMesh { get; set; }
    }
}
