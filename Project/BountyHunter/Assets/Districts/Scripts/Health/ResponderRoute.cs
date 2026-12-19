using CyberpunkCity;
using UnityEngine;

namespace Districts
{
    /// <summary>
    /// How an emergency vehicle (the EMTs' ambulance, a police cruiser) drives up to someone: along the street right
    /// next to them, from the city's block grid (every grid line is a road, out to the city limits; ground traffic
    /// only runs on the core ones), pulling up in the curb lane on their side, driving on the right unless that would
    /// mean coming in from beyond the city wall. Falls back to the nearest traffic lane when there's no block grid.
    /// </summary>
    internal struct ResponderRoute
    {
        public bool valid;
        /// <summary>Start of the run-in and the way along the road.</summary>
        public Vector3 start, dir;
        /// <summary>Distances along <see cref="dir"/>: where it appears and where it stops.</summary>
        public float s0, s1;
        /// <summary>Seconds for the run-in (fast, then braking hard).</summary>
        public float driveT;

        public Vector3 Point(float s) => start + dir * s;
        public Vector3 StopPoint => Point(s1);

        /// <summary>The way in to <paramref name="target"/>; <paramref name="who"/> names the vehicle in warnings.</summary>
        public static ResponderRoute Find(Vector3 target, string who = "Responder", float runIn = 85f, float speed = 11f)
        {
            var r = new ResponderRoute();
            if (GridRoad(target, runIn, speed, ref r)) return r;
            var sys = CityTrafficSystem.Instance;
            if (sys == null || sys.roadLanes.Count == 0)
            {
                Debug.LogWarning($"[{who}] no roads to drive on: they come on foot.");
                return r;
            }
            float best = float.MaxValue;
            CityTrafficSystem.RoadLane bestLane = null;
            float bestS = 0f;
            foreach (var l in sys.roadLanes)
            {
                float s = Mathf.Clamp(Vector3.Dot(target - l.start, l.dir), 0f, l.length);
                var p = l.Point(s);
                var d = target - p;
                d.y = 0f;
                float score = d.magnitude - (l.outer ? 2.5f : 0f);
                if (score < best) { best = score; bestLane = l; bestS = s; }
            }
            if (bestLane == null) return r;
            if (best > 120f) Debug.LogWarning($"[{who}] nearest road is {best:F0} m away: it parks there.");
            r.valid = true;
            r.start = bestLane.start;
            r.dir = bestLane.dir;
            r.s1 = Mathf.Clamp(bestS - 5f, Mathf.Min(10f, bestLane.length), bestLane.length - 2f);   // stop just short
            r.s0 = Mathf.Max(0f, r.s1 - runIn);
            r.driveT = Mathf.Max(3.5f, (r.s1 - r.s0) / speed);
            return r;
        }

        static bool GridRoad(Vector3 target, float runIn, float speed, ref ResponderRoute r)
        {
            if (!CityZones.HasLayout || CityZones.Pitch <= 0f) return false;
            var o = CityZones.Origin;
            float pitch = CityZones.Pitch;
            int kx = Mathf.Clamp(Mathf.RoundToInt((target.x - o.x) / pitch), 0, CityZones.BlocksX);
            int kz = Mathf.Clamp(Mathf.RoundToInt((target.z - o.y) / pitch), 0, CityZones.BlocksZ);
            float cx = o.x + kx * pitch, cz = o.y + kz * pitch;
            bool alongZ = Mathf.Abs(target.x - cx) <= Mathf.Abs(target.z - cz);   // the road runs along Z at x = cx
            var across = alongZ ? Vector3.right : Vector3.forward;
            var along = alongZ ? Vector3.forward : Vector3.right;
            float centre = alongZ ? cx : cz;
            float side = (alongZ ? target.x : target.z) - centre >= 0f ? 1f : -1f;
            float min = alongZ ? o.y : o.x;
            float max = min + (alongZ ? CityZones.BlocksZ : CityZones.BlocksX) * pitch;
            float at = alongZ ? target.z : target.x;

            // Right-hand traffic: the lane on the target's side runs the way whose right is that side.
            float dir = Vector3.Dot(Vector3.Cross(Vector3.up, along), across * side) > 0f ? 1f : -1f;
            float stop = 0f, start = 0f;
            for (int attempt = 0; attempt < 2; attempt++, dir = -dir)
            {
                stop = Mathf.Clamp(at - 5f * dir, min + 4f, max - 4f);
                start = Mathf.Clamp(stop - runIn * dir, min + 2f, max - 2f);
                if (Mathf.Abs(stop - start) >= 30f) break;
            }
            if (Mathf.Abs(stop - start) < 1f) return false;
            dir = Mathf.Sign(stop - start);

            var lateral = across * (centre + side * CityZones.RoadWidth * 0.345f);
            r.start = lateral + along * start;
            r.dir = along * dir;
            r.s0 = 0f;
            r.s1 = Mathf.Abs(stop - start);
            r.driveT = Mathf.Max(3.5f, r.s1 / speed);
            r.valid = true;
            return true;
        }
    }
}
