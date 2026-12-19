using System.Collections.Generic;
using Districts;
using UnityEngine;
using WantedPoster = Bounties.BountyPoster;
using PosterStyle = Bounties.PosterStyle;

namespace CyberpunkCity
{
    public partial class CyberpunkCityGenerator
    {
        // =====================================================================================
        //  Wanted posters
        //  HSC kiosks with a screen on each side and bus shelters with a backlit ad panel along the sidewalks,
        //  weathered wanted boards in the Slums, paper posters pasted on building corners, and "most wanted"
        //  screens beside every police station door. Each one cycles through the bounties the hunter has
        //  unlocked (see Bounties.BountyPoster). Their own random numbers: the city layout is unchanged.
        // =====================================================================================

        [Header("Wanted posters")]
        [Tooltip("Wanted posters around the city (kiosks, bus shelters, building walls, police stations) cycling through the unlocked bounties.")]
        public bool wantedPosters = true;

        Transform _posterRoot;
        int _posterCount;
        Material _shelterGlass;

        Transform PosterRoot
        {
            get
            {
                if (_posterRoot == null) { _posterRoot = new GameObject("Wanted Posters").transform; _posterRoot.SetParent(_streets, false); }
                return _posterRoot;
            }
        }

        Material ShelterGlass
        {
            get
            {
                if (_shelterGlass != null) return _shelterGlass;
                _shelterGlass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Shelter Glass", hideFlags = HideFlags.DontSave };
                _shelterGlass.SetColor("_BaseColor", new Color(0.62f, 0.75f, 0.8f, 0.22f));
                _shelterGlass.SetFloat("_Smoothness", 0.95f);
                _shelterGlass.SetFloat("_Metallic", 0f);
                CityMaterialLibrary.Transparent(_shelterGlass, false, true);
                return _shelterGlass;
            }
        }

        void ResetPosters()
        {
            _posterRoot = null;
            _posterCount = 0;
        }

        WantedPoster AddPoster(Vector3 center, Vector3 outward, float height, PosterStyle style, System.Random r)
        {
            _posterCount++;
            return WantedPoster.Create(PosterRoot, center, outward, height, style, (float)r.NextDouble() * 120f);
        }

        // ================================================================== sidewalks

        struct PosterSite { public Vector3 p, n, right; public int kind; }   // kind: 0 kiosk, 1 bus shelter, 2 board, 3 street tree

        /// <summary>
        /// Picks the spots for this block's kiosks / shelters / boards (between the street lights, away from the
        /// corners) and reserves them so the other street furniture keeps clear. Built by <see cref="BuildPosterSites"/>.
        /// </summary>
        List<PosterSite> PlanPosterSites(Rect block, Vector2Int id, bool isCore)
        {
            var sites = new List<PosterSite>();
            if (!isCore) return sites;
            var r = new System.Random(seed * 211 + id.x * 7919 + id.y * 104729 + 5);
            var zone = ZoneOfBlock(id.x, id.y);
            float kioskChance = zone switch { ZoneId.Downtown => 0.45f, ZoneId.Rich => 0.35f, ZoneId.Slums => 0.3f, _ => 0.15f };
            float shelterChance = zone == ZoneId.Slums ? 0.3f : 0.55f;
            int shelterSide = r.NextDouble() < shelterChance ? r.Next(4) : -1;
            if (!wantedPosters) { kioskChance = 0f; shelterSide = -1; }
            bool trees = Realistic && zone == ZoneId.Downtown;
            var bc = new Vector3(block.center.x, Curb, block.center.y);
            for (int d = 0; d < 4; d++)
            {
                var n = Normals[d];
                var right = Vector3.Cross(n, Vector3.up);
                float len = d % 2 == 0 ? block.width : block.height;
                float depth = d % 2 == 0 ? block.height : block.width;
                var edge = bc + n * (depth * 0.5f);
                int count = Mathf.Max(1, Mathf.FloorToInt((len - 10f) / 26f) + 1);
                float spacing = count > 1 ? (len - 10f) / (count - 1) : 0f;
                if (count < 2) continue;
                // Quarter points between the street lights (the midpoints have bins).
                var slots = new List<float>();
                for (int k = 0; k < count - 1; k++)
                    foreach (float q in new[] { 0.25f, 0.75f })
                    {
                        float s = -len * 0.5f + 5f + (k + q) * spacing;
                        if (Mathf.Abs(s) < len * 0.5f - 13f) slots.Add(s);
                    }
                if (slots.Count == 0) continue;
                // Shuffle.
                for (int i = slots.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (slots[i], slots[j]) = (slots[j], slots[i]); }
                bool shelter = d == shelterSide;
                bool kiosk = r.NextDouble() < kioskChance;
                foreach (float s in slots)
                {
                    if (!shelter && !kiosk && !trees) break;
                    int kind = shelter ? 1 : kiosk ? (zone == ZoneId.Slums ? 2 : 0) : 3;
                    float inset = kind == 1 ? 1.55f : kind == 2 ? 3.3f : 1.15f;
                    var p = edge + right * s - n * inset;
                    if (NearDriveway(p, 3.5f) || NearDoorway(p, kind == 1 ? 3.5f : 2.5f)) continue;
                    if (kind == 3 && NearCurbObstacle(p, 2.5f)) continue;
                    sites.Add(new PosterSite { p = p, n = n, right = right, kind = kind });
                    _doorways.Add(p);                                    // other street furniture keeps clear
                    if (kind == 1) { _doorways.Add(p + right * 1.8f); _doorways.Add(p - right * 1.8f); }
                    if (kind == 1) shelter = false; else if (kind != 3) kiosk = false;
                }
            }
            return sites;
        }

        void BuildPosterSites(CityMeshBuilder b, List<PosterSite> sites, Vector2Int id)
        {
            if (sites == null || sites.Count == 0) return;
            var r = new System.Random(seed * 409 + id.x * 31 + id.y * 1009);
            foreach (var s in sites)
                switch (s.kind)
                {
                    case 0: Kiosk(b, s.p, s.n, s.right, r); break;
                    case 1: BusShelter(b, s.p, s.n, s.right, r); break;
                    case 2: WantedBoard(b, s.p, s.n, s.right, r); break;
                    default: StreetTree(b, s.p, r); break;
                }
        }

        /// <summary>A slim HSC kiosk standing across the sidewalk: a wanted screen on each side, the HSC stripe on top.</summary>
        void Kiosk(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
        {
            float rot = YRot(right);
            var red = DistrictMaterials.Glow(new Color(1f, 0.23f, 0.31f), 3.2f);
            var cyan = DistrictMaterials.Glow(new Color(0.5f, 0.83f, 0.96f), 2.2f);
            var body = DistrictMaterials.Lit(new Color(0.1f, 0.11f, 0.12f), 0.6f, 0.55f);
            b.AddBox(p + Vector3.up * 0.06f, AxisSize(right, n, 0.5f, 0.12f, 1.15f), ConcreteMat, 0f);
            b.AddBox(p + Vector3.up * 1.4f, AxisSize(right, n, 0.32f, 2.6f, 0.98f), body, 0f);
            b.AddBox(p + Vector3.up * 2.62f, AxisSize(right, n, 0.34f, 0.12f, 1.0f), red, 0f);
            b.AddBox(p + Vector3.up * 0.32f, AxisSize(right, n, 0.34f, 0.04f, 1.0f), cyan, 0f);
            _solid.AddBox(p + Vector3.up * 1.35f, AxisSize(right, n, 0.36f, 2.7f, 1.02f));
            for (int s = -1; s <= 1; s += 2)
            {
                var face = p + right * (s * 0.165f) + Vector3.up * 1.55f;
                AddPoster(face + right * (s * 0.004f), right * s, 1.12f, PosterStyle.Screen, r);
            }
        }

        /// <summary>A bus shelter facing the street: glass back, a backlit wanted panel at one end, a bench, a roof.</summary>
        void BusShelter(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
        {
            const float L = 4.2f, D = 1.6f, H = 2.55f;
            var frame = DistrictMaterials.Lit(new Color(0.16f, 0.17f, 0.18f), 0.75f, 0.5f);
            var glassM = ShelterGlass;
            var back = p - n * (D * 0.5f);
            // Posts.
            foreach (float s in new[] { -L * 0.5f, L * 0.5f })
                foreach (float z in new[] { -D * 0.5f + 0.05f, D * 0.5f - 0.1f })
                {
                    var post = p + right * s + n * z + Vector3.up * (H * 0.5f);
                    b.AddBox(post, new Vector3(0.08f, H, 0.08f), frame);
                    _solid.AddBox(post, new Vector3(0.1f, H, 0.1f));
                }
            // Roof (slightly tilted look via a thicker front edge).
            b.AddBox(p + Vector3.up * (H + 0.06f), AxisSize(right, n, L + 0.3f, 0.12f, D + 0.3f), frame, 0f);
            b.AddBox(p + n * (D * 0.5f + 0.12f) + Vector3.up * (H + 0.02f), AxisSize(right, n, L + 0.3f, 0.2f, 0.06f), frame, 0f);
            // Glass back wall in two panes.
            b.AddBox(back + n * 0.05f + Vector3.up * (H * 0.5f + 0.1f), AxisSize(right, n, L - 0.1f, H - 0.35f, 0.02f), glassM, 0f);
            b.AddBox(back + n * 0.05f + Vector3.up * 1.0f, AxisSize(right, n, L, 0.05f, 0.04f), frame, 0f);
            _solid.AddBox(back + n * 0.05f + Vector3.up * (H * 0.5f), AxisSize(right, n, L, H, 0.1f));
            // Bench.
            b.AddBox(back + n * 0.32f + Vector3.up * 0.46f, AxisSize(right, n, L * 0.6f, 0.05f, 0.38f), DistrictMaterials.Lit(new Color(0.35f, 0.25f, 0.17f), 0f, 0.3f), 0f);
            for (int e = -1; e <= 1; e += 2)
                b.AddBox(back + n * 0.32f + right * (e * L * 0.26f) + Vector3.up * 0.22f, AxisSize(right, n, 0.06f, 0.44f, 0.3f), frame, 0f);
            _solid.AddBox(back + n * 0.32f + Vector3.up * 0.25f, AxisSize(right, n, L * 0.6f, 0.5f, 0.4f));
            // The ad panel: a lightbox closing one end, a wanted screen on each face.
            float end = r.NextDouble() < 0.5 ? -1f : 1f;
            var box = p + right * (end * (L * 0.5f)) + Vector3.up * 1.3f;
            b.AddBox(box, AxisSize(right, n, 0.14f, 2.0f, D - 0.15f), frame, 0f);
            _solid.AddBox(box, AxisSize(right, n, 0.18f, 2.0f, D - 0.1f));
            AddPoster(box + right * (end * 0.074f), right * end, 1.6f, PosterStyle.Screen, r);
            AddPoster(box - right * (end * 0.074f), -right * end, 1.6f, PosterStyle.Screen, r);
            // Route sign on a pole.
            var pole = p + right * (-end * (L * 0.5f + 0.7f)) + n * (D * 0.5f - 0.05f);
            b.AddBox(pole + Vector3.up * 1.5f, new Vector3(0.06f, 3f, 0.06f), frame);
            b.AddBox(pole + Vector3.up * 2.75f, AxisSize(right, n, 0.04f, 0.45f, 0.5f), DistrictMaterials.Lit(new Color(0.1f, 0.35f, 0.7f), 0.2f, 0.5f), 0f);
            _solid.AddBox(pole + Vector3.up * 1.5f, new Vector3(0.1f, 3f, 0.1f));
            if (r.NextDouble() < 0.35) AddPointLight(p + Vector3.up * (H - 0.3f), new Color(0.85f, 0.92f, 1f), 1.2f, 5f, "Shelter Light");
        }

        /// <summary>A plywood board on two posts in the Slums, three paper posters stapled to it, facing the street.</summary>
        void WantedBoard(CityMeshBuilder b, Vector3 p, Vector3 n, Vector3 right, System.Random r)
        {
            var ply = DistrictMaterials.Lit(new Color(0.42f, 0.33f, 0.22f), 0f, 0.15f);
            var post = DistrictMaterials.Lit(new Color(0.22f, 0.17f, 0.12f), 0f, 0.15f);
            const float W = 2.2f, H = 1.25f, Y = 1.55f;
            foreach (float s in new[] { -W * 0.45f, W * 0.45f })
                b.AddBox(p + right * s + Vector3.up * 1.15f, new Vector3(0.1f, 2.3f, 0.1f), post);
            b.AddBox(p + n * 0.07f + Vector3.up * Y, AxisSize(right, n, W, H, 0.04f), ply, 0f);
            _solid.AddBox(p + Vector3.up * 1.15f, AxisSize(right, n, W, 2.3f, 0.2f));
            for (int k = 0; k < 3; k++)
            {
                float s = (k - 1) * 0.68f + (float)(r.NextDouble() - 0.5) * 0.06f;
                AddPoster(p + n * 0.095f + right * s + Vector3.up * (Y + (float)(r.NextDouble() - 0.5) * 0.08f), n, 0.82f, PosterStyle.Paper, r);
            }
            // The same on the back (seen from the buildings' side).
            AddPoster(p + n * 0.045f + Vector3.up * Y, -n, 0.82f, PosterStyle.Paper, r);
        }

        bool NearCurbObstacle(Vector3 p, float radius)
        {
            foreach (var o in _curbObstacles)
            {
                float dx = o.x - p.x, dz = o.z - p.z;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>A street tree in a pit with an iron grate, canopy clear of the street lights' arms.</summary>
        void StreetTree(CityMeshBuilder b, Vector3 p, System.Random r)
        {
            var grate = DistrictMaterials.Lit(new Color(0.07f, 0.07f, 0.07f), 0.7f, 0.35f);
            var soil = DistrictMaterials.Lit(new Color(0.12f, 0.09f, 0.07f), 0f, 0.05f);
            var bark = DistrictMaterials.Lit(new Color(0.2f, 0.16f, 0.12f), 0f, 0.15f);
            var leaves = DistrictMaterials.Lit(r.NextDouble() < 0.5 ? new Color(0.13f, 0.25f, 0.1f) : new Color(0.17f, 0.28f, 0.11f), 0f, 0.2f);
            b.AddBox(p + Vector3.up * 0.005f, new Vector3(1.4f, 0.01f, 1.4f), soil);
            b.AddBox(p + Vector3.up * 0.015f, new Vector3(1.3f, 0.02f, 1.3f), grate);
            float sc = 0.85f + (float)r.NextDouble() * 0.35f;
            float th = 3.1f * sc;
            if (HDTrees)
            {
                // Same draws from r as the simple tree below (the street layout after it must not change).
                float a = (float)r.NextDouble(), c = (float)r.NextDouble();
                AddTree(CityTrees.Species.Street, Mathf.FloorToInt(a * CityTrees.Variants), p, c * 360f, sc);
                _solid.AddPrism(p, 0.2f * sc, th, 6);
                return;
            }
            b.AddPrism(p, 0.13f * sc, th, 7, bark, null, Vector2.one, Vector2.zero);
            float rr = 1.7f * sc;
            b.AddPrism(p + Vector3.up * (th - 0.4f), rr, rr * 0.85f, 9, leaves, leaves, new Vector2(2f, 2f), Vector2.zero, (float)r.NextDouble());
            b.AddPrism(p + Vector3.up * (th - 0.4f + rr * 0.85f), rr * 0.72f, rr * 0.7f, 9, leaves, leaves, new Vector2(2f, 2f), Vector2.zero, (float)r.NextDouble());
            b.AddPrism(p + Vector3.up * (th - 0.4f + rr * 1.55f), rr * 0.38f, rr * 0.4f, 7, leaves, leaves, new Vector2(2f, 2f), Vector2.zero);
            _solid.AddPrism(p, 0.2f * sc, th, 6);
        }

        // ================================================================== on the buildings

        /// <summary>Paper wanted posters pasted on the corner piers of some street faces (one, sometimes two stacked).</summary>
        void WallPosters(Tier t, bool[] street, Room room)
        {
            if (!wantedPosters || t.round || _houseStyle) return;
            for (int d = 0; d < 4; d++)
            {
                if (!street[d] || (room != null && d == room.dir)) continue;
                Face(t, d, out var fc, out var n, out var right, out var w);
                if (w < 7f) continue;
                var key = new Vector2Int(Mathf.RoundToInt(fc.x * 2f) + 17, Mathf.RoundToInt(fc.z * 2f) - 5);
                float h = Hash01(key);
                if (h > 0.34f) continue;
                float side = Hash01(key + new Vector2Int(3, 9)) < 0.5f ? -1f : 1f;
                // On the pier's face in the Realistic look (it sticks out 0.1 m), on the wall otherwise.
                float s = side * (Realistic ? w * 0.5f - 0.175f : w * 0.5f - 0.3f);
                float o = Realistic ? 0.112f : 0.012f;
                var p = fc + right * s + n * o + Vector3.up * (t.y0 + 1.62f);
                if (NearDoorway(p, 1.6f)) continue;
                var r = new System.Random(key.x * 7919 + key.y * 31 + seed);
                AddPoster(p, n, 0.6f, PosterStyle.Paper, r);
                if (h < 0.12f) AddPoster(p + Vector3.up * 0.68f + right * (float)(r.NextDouble() - 0.5) * 0.04f, n, 0.6f, PosterStyle.Paper, r);
            }
        }

        /// <summary>"Most wanted" screens either side of a police station's door.</summary>
        void PoliceWantedScreens(Transform parent, Vector3 door, Vector3 n, Vector3 right, float faceWidth)
        {
            if (!wantedPosters) return;
            var r = new System.Random(seed * 13 + Mathf.RoundToInt(door.x) * 7 + Mathf.RoundToInt(door.z));
            var frame = new CityMeshBuilder();
            var body = DistrictMaterials.Lit(new Color(0.08f, 0.09f, 0.1f), 0.6f, 0.5f);
            var blue = DistrictMaterials.Glow(new Color(0.3f, 0.55f, 1f), 3f);
            float off = Mathf.Min(DoorW * 0.5f + 1.55f, faceWidth * 0.5f - 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                var c = door + right * (s * off) + Vector3.up * 1.75f;   // the door is at floor level
                frame.AddBox(c + n * 0.05f, AxisSize(right, n, 1.15f, 1.6f, 0.1f), body, 0f);
                frame.AddBox(c + n * 0.06f + Vector3.up * 0.86f, AxisSize(right, n, 1.15f, 0.08f, 0.1f), blue, 0f);
                AddPoster(c + n * 0.104f, n, 1.4f, PosterStyle.Screen, r);
            }
            Commit(frame, "Most Wanted Screens", parent, Vector3.zero, false);
        }
    }
}
