using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Finds somewhere a body can stand: solid ground under it, nothing solid where it would be. Used to put people
    /// down without sticking them inside a wall, a car or a shop front (teleports, getting up after a knockdown,
    /// "unstuck").
    /// </summary>
    public static class SafeSpot
    {
        static readonly Collider[] Overlaps = new Collider[16];

        /// <summary>Solid things a body can't stand inside (not people, bodies or triggers).</summary>
        static int Mask => Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian);

        /// <summary>
        /// Does a standing capsule (<paramref name="radius"/>, <paramref name="height"/>) with its feet at
        /// <paramref name="feet"/> overlap nothing solid? Colliders under <paramref name="ignore"/> (the body itself) don't count.
        /// </summary>
        public static bool Fits(Vector3 feet, float radius, float height, Transform ignore = null)
        {
            float r = Mathf.Max(0.05f, radius * 0.92f);
            var bottom = feet + Vector3.up * (r + 0.06f);
            var top = feet + Vector3.up * Mathf.Max(r + 0.07f, height - r);
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, Overlaps, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = Overlaps[i];
                if (c == null) continue;
                if (ignore != null && c.transform.IsChildOf(ignore)) continue;
                return false;
            }
            return true;
        }

        /// <summary>The ground under <paramref name="p"/> within <paramref name="drop"/> metres (looking from a little above it).</summary>
        public static bool Ground(Vector3 p, float drop, Transform ignore, out Vector3 ground)
        {
            ground = p;
            var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, drop + 1.2f, Mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.normal.y < 0.55f) continue;   // a wall or a steep slope, not a floor
                if (h.distance < best) { best = h.distance; ground = h.point; found = true; }
            }
            return found;
        }

        /// <summary>
        /// The nearest place within <paramref name="maxRadius"/> of <paramref name="near"/> where a standing body fits,
        /// on the ground. Tries the spot itself first, then rings around it.
        /// </summary>
        public static bool Find(Vector3 near, float radius, float height, float maxRadius, Transform ignore, out Vector3 feet)
        {
            feet = near;
            if (!IsFinite(near)) return false;
            if (Try(near, radius, height, ignore, out feet)) return true;
            const int Dirs = 12;
            for (float ring = 0.5f; ring <= maxRadius + 0.01f; ring += 0.5f)
                for (int i = 0; i < Dirs; i++)
                {
                    float a = (i + (ring * 2f % 2f) * 0.5f) * Mathf.PI * 2f / Dirs;
                    var p = near + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring;
                    if (Try(p, radius, height, ignore, out feet)) return true;
                }
            feet = near;
            return false;
        }

        static bool Try(Vector3 p, float radius, float height, Transform ignore, out Vector3 feet)
        {
            feet = p;
            // Floors at, a little above (a kerb, a step) or below (a ledge) the spot.
            if (!Ground(p + Vector3.up * 0.6f, 2.6f, ignore, out var g)) return false;
            if (!Fits(g + Vector3.up * 0.03f, radius, height, ignore)) return false;
            feet = g + Vector3.up * 0.03f;
            return true;
        }

        public static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
