using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity
{
    /// <summary>
    /// Procedurally builds a complete cyberpunk city: downtown megatowers, setback skyscrapers, neon signage,
    /// holographic billboards, wet streets with street lights, ground + flying traffic, an elevated monorail,
    /// sweeping searchlights, rain and night fog. The same seed always produces the same city.
    ///
    /// By default the generated objects are not written into the scene file (they are rebuilt, identically, when the
    /// scene opens or play starts) which keeps the scene tiny. Use "Bake To Prefab" in the inspector for an
    /// editable, saved copy.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public partial class CyberpunkCityGenerator : MonoBehaviour
    {
        public const string RootName = "Generated City";

        public enum CityLook { Realistic, Stylized }

        [Header("Materials (auto-created by the editor tools)")]
        public CityMaterialLibrary library;
        [Tooltip("Realistic: real-world night lighting, sparing neon. Stylized: saturated synthwave look.")]
        public CityLook look = CityLook.Realistic;
        bool Realistic => look == CityLook.Realistic;

        [Header("Layout")]
        public int seed = 2077;
        [Range(2, 24)] public int blocksX = 10;
        [Range(2, 24)] public int blocksZ = 10;
        [Tooltip("Extra rings of simpler buildings around the core that fade into the fog as a distant skyline.")]
        [Range(0, 6)] public int outskirtRings = 3;
        [Range(30f, 120f)] public float blockSize = 64f;
        [Range(8f, 30f)] public float roadWidth = 16f;
        [Range(2f, 8f)] public float sidewalkWidth = 4.5f;

        [Header("Skyline")]
        [Range(8f, 60f)] public float minHeight = 14f;
        [Range(60f, 600f)] public float maxHeight = 240f;
        [Tooltip("Higher = heights drop off faster away from downtown.")]
        [Range(0.3f, 4f)] public float downtownFalloff = 1.4f;
        [Range(0, 6)] public int megaTowers = 3;
        [Range(0, 3)] public int plazas = 1;

        [Header("Detail")]
        [Range(0f, 1f)] public float signDensity = 0.8f;
        [Range(0f, 1f)] public float propDensity = 0.8f;
        [Range(0f, 1f)] public float neonTrimChance = 0.45f;
        [Range(0, 600)] public int maxPointLights = 220;
        public bool addColliders = true;
        [Tooltip("In play, merge the static buildings and street blocks into a few big meshes per area (far fewer draws in wide views).")]
        public bool mergeStaticGeometry = true;

        [Header("Interiors & Player")]
        [Tooltip("Enterable shops (noodle bar, arcade, club, clinic) in downtown buildings, besides the player's hideout.")]
        [Range(0, 30)] public int interiorCount = 12;
        [Tooltip("Spawn a player when Play starts (inside the hideout, or at the custom spawn point).")]
        public bool spawnPlayer = true;
        [Tooltip("Optional: your own player prefab. If empty, a first-person controller is created.")]
        public GameObject playerPrefab;
        [Tooltip("Optional: spawn here instead of inside the generated apartment.")]
        public Transform customSpawnPoint;
        [Tooltip("Build the residential tower with the player's apartment and a working elevator.")]
        public bool apartmentTower = true;
        [Range(6, 40)] public int towerFloors = 16;
        [Tooltip("Floor of the player's apartment (the lobby is floor 1).")]
        [Range(2, 39)] public int apartmentFloor = 10;

        [Header("Life")]
        [Tooltip("Ground cars per lane, per block length.")]
        [Range(0f, 2f)] public float groundTraffic = 0.5f;
        [Range(0, 80)] public int flyingLanes = 36;
        [Range(0, 16)] public int flyingCarsPerLane = 6;
        [Range(0, 4)] public int adBarges = 2;
        public bool monorail = true;
        [Range(0, 24)] public int searchlights = 8;

        [Header("Atmosphere")]
        public bool applyEnvironment = true;
        public bool rain = true;
        [Range(0.1f, 3f)] public float rainIntensity = 1f;
        [Range(0f, 0.01f)] public float fogDensity = 0.0019f;
        public Color fogColor = CityMaterialLibrary.DefaultHorizon;
        public bool createMoonLight = true;

        [Header("Lifecycle")]
        [Tooltip("Rebuild the city automatically when the scene opens / play mode starts.")]
        public bool generateOnEnable = true;
        [Tooltip("When off, generated objects are not saved into the scene (they are rebuilt deterministically).")]
        public bool saveGeneratedObjects = false;

        // ---- effective materials (PBR when available) ----
        Material DarkMetal, ConcreteMat, RoofMat, RoadMat, SidewalkMat, PaintMat, PaintYellowMat;

        // ---- generation state ----
        System.Random _rng;
        CityMaterialLibrary _lib;
        bool _ownsLibrary;
        Transform _root, _buildings, _streets, _traffic, _lights, _fx;
        int _lightBudget;
        int _buildingCount;
        float _pitch, _originX, _originZ;
        int _nx, _nz;                     // total blocks including outskirts
        readonly List<Vector4> _rooftops = new List<Vector4>(); // xyz = roof centre, w = height (for searchlights)
        readonly HashSet<int> _monorailRoadsX = new HashSet<int>(), _monorailRoadsZ = new HashSet<int>();
        readonly List<Object> _generatedAssets = new List<Object>();
        // Collision for street furniture / rooftop gear (per block) and for poles and pillars along the streets.
        readonly CityCollisionBuilder _solid = new CityCollisionBuilder(), _streetSolid = new CityCollisionBuilder();

        public Transform GeneratedRoot => transform.Find(RootName);
        public float CityHalfExtent => blocksX * (blockSize + 2 * sidewalkWidth + roadWidth) * 0.5f;

        void OnEnable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
            AutoGenerate();
        }

        void OnDisable()
        {
            // Unsaved (DontSave) cities must be cleaned up when the scene closes or play mode starts.
            if (!saveGeneratedObjects && !Application.isPlaying) Clear();
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            // The hierarchy is destroyed along with this object; only free the procedural meshes/textures.
            if (!saveGeneratedObjects) ReleaseAssets();
        }

        void AutoGenerate()
        {
            if (!generateOnEnable || !isActiveAndEnabled) return;
            // In the editor the tools assign a saved material library first; don't build a throwaway one.
            if (!Application.isPlaying && (library == null || !library.IsValid)) return;
            var existing = GeneratedRoot;
            if (existing == null || existing.childCount == 0) Generate();
        }

#if UNITY_EDITOR
        // Handles "Enter Play Mode Options" with domain/scene reload disabled (the Unity 6 default), where
        // OnEnable/OnDisable are not called on play-mode transitions and DontSave objects would otherwise
        // leak between edit mode and play mode.
        void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (this == null) { UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged; return; }
            switch (state)
            {
                case UnityEditor.PlayModeStateChange.ExitingEditMode:
                case UnityEditor.PlayModeStateChange.ExitingPlayMode:
                    if (!saveGeneratedObjects) Clear();
                    break;
                case UnityEditor.PlayModeStateChange.EnteredPlayMode:
                case UnityEditor.PlayModeStateChange.EnteredEditMode:
                    AutoGenerate();
                    break;
            }
        }
#endif

        // =====================================================================================
        //  Public API
        // =====================================================================================

        [ContextMenu("Generate")]
        public void Generate()
        {
            Clear();
            _lib = library;
            _ownsLibrary = false;
            if (_lib == null || !_lib.IsValid)
            {
                _lib = CityMaterialLibrary.Create(seed);
                _ownsLibrary = true;
            }

            // Effective palette: realistic CC0 PBR materials when imported, procedural ones otherwise.
            var pl = _lib.props;
            bool hasProps = pl != null;
            DarkMetal = hasProps && pl.blackMetal != null ? pl.blackMetal : _lib.darkMetal;
            ConcreteMat = hasProps && pl.concreteSmooth != null ? pl.concreteSmooth : _lib.concrete;
            RoofMat = hasProps && pl.gravel != null ? pl.gravel : null;
            RoadMat = hasProps && pl.asphalt != null ? pl.asphalt : null;
            SidewalkMat = hasProps && pl.pavers != null ? pl.pavers : _lib.sidewalk;
            if (Realistic && _lib.hdLook)
            {
                // HD: wet asphalt and concrete slabs with world-space puddles (CyberpunkCity/Ground).
                if (_lib.roadHD != null) RoadMat = _lib.roadHD;
                if (_lib.sidewalkHD != null) SidewalkMat = _lib.sidewalkHD;
            }
            PaintMat = hasProps && pl.paintWhite != null ? pl.paintWhite : _lib.paint;
            PaintYellowMat = hasProps && pl.paintYellow != null ? pl.paintYellow : _lib.paint;
            CitySurfaceTextures.EnsureKeywords(_lib);

            _rng = new System.Random(seed);
            _lightBudget = Realistic ? Mathf.Max(maxPointLights, 320) : maxPointLights;
            _buildingCount = 0;
            _rooftops.Clear();
            _monorailRoadsX.Clear(); _monorailRoadsZ.Clear();

            _root = new GameObject(RootName).transform;
            _root.SetParent(transform, false);
            _buildings = Child("Buildings");
            _streets = Child("Streets");
            _traffic = Child("Traffic");
            _lights = Child("Lights");
            _fx = Child("FX");
            // In play, street lights, bollards, hydrants... are breakable: registered there, not merged into the blocks.
            StreetBreakables.BeginCity(_root, _lights);

            _pitch = blockSize + 2f * sidewalkWidth + roadWidth;
            _nx = blocksX + 2 * outskirtRings;
            _nz = blocksZ + 2 * outskirtRings;
            _originX = -_nx * _pitch * 0.5f;
            _originZ = -_nz * _pitch * 0.5f;
            {
                // Sidewalk corner next to the central intersection (used if no hideout could be placed).
                int ci = outskirtRings + blocksX / 2, cj = outskirtRings + blocksZ / 2;
                FallbackSpawnPosition = new Vector3(RoadX(ci) + roadWidth * 0.5f + 1.2f, Curb, RoadZ(cj) + roadWidth * 0.5f + 3.8f);
                FallbackSpawnRotation = Quaternion.identity;
            }

            _lightRequests.Clear();
            ResetInteriors();
            int lampsPerEdge = Mathf.Max(1, Mathf.FloorToInt((blockSize + 2f * sidewalkWidth - 10f) / 26f) + 1);
            _lampLightChance = Mathf.Clamp01(maxPointLights * 0.6f / Mathf.Max(1f, blocksX * blocksZ * 4f * lampsPerEdge));

            _solid.Clear();
            _streetSolid.Clear();
            _foliageCells.Clear();
            if (monorail) PickMonorailRoads();
            BuildGroundAndRoads();
            BuildBlocks();
            BuildFoliage();
            BuildFarGround();
            BuildTraffic();
            if (monorail) BuildMonorail();
            BuildSearchlights();
            BuildAtmosphere();
            BuildBoundary();
            BuildZoneBarriers();
            FlushLights();
            StreetBreakables.FinishCity();   // after the lights exist: each lamp finds its own
            if (addColliders)
            {
                var sc = new GameObject("Street Collision");
                sc.transform.SetParent(_streets, false);
                var m = _streetSolid.Apply(sc, Vector3.zero, "Streets");
                if (m != null) { if (!saveGeneratedObjects) m.hideFlags = HideFlags.DontSave; _generatedAssets.Add(m); }
            }
            _streetSolid.Clear();

            // Wide views over the city drew every building on its own: merge the static shells and street blocks.
            if (Application.isPlaying && mergeStaticGeometry)
                CityMeshMerger.Merge(_root, new[] { _buildings, _streets }, _generatedAssets, _generatedAssets);

            var anim = _root.gameObject.AddComponent<CityAmbientAnimator>();
            anim.library = _lib;
            anim.cityRoot = _root;
            anim.steadyScreens = Realistic;
            // In play, only the city lights near the camera stay on (Options > Graphics > Dynamic Lights). In the
            // editor every light stays on so the scene view shows the whole city lit.
            if (Application.isPlaying) _root.gameObject.AddComponent<CityLightManager>().RegisterAllUnder(_root);

            if (!saveGeneratedObjects) MarkDontSave(_root);
            Generated?.Invoke(this);
            if (Application.isPlaying && spawnPlayer) CityPlayerSpawner.SpawnOrMove(this);
        }

        /// <summary>Raised after every (re)generation.</summary>
        public event System.Action<CyberpunkCityGenerator> Generated;

        [ContextMenu("Clear")]
        public void Clear()
        {
            Transform existing;
            while ((existing = GeneratedRoot) != null)
            {
                // Destroy procedurally created meshes that belong to the city.
                foreach (var mf in existing.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    if (m != null && IsSceneOwned(m)) SafeDestroy(m);
                }
                SafeDestroy(existing.gameObject);
                if (Application.isPlaying) existing.SetParent(null); // Destroy is deferred in play mode
            }
            ReleaseAssets();
        }

        /// <summary>Frees procedural meshes and any runtime-created material library.</summary>
        void ReleaseAssets()
        {
            foreach (var o in _generatedAssets) if (o != null && IsSceneOwned(o)) SafeDestroy(o);
            _generatedAssets.Clear();
            if (_ownsLibrary && _lib != null) CityMaterialLibrary.DestroyRuntime(_lib);
            _ownsLibrary = false;
            _lib = null;
            _vehicleMeshes.Clear();
            _coneMesh = null;
        }

        /// <summary>Lot / road layout info so other tools can query the city.</summary>
        public Rect CoreBounds
        {
            get
            {
                float p = blockSize + 2f * sidewalkWidth + roadWidth;
                return new Rect(-blocksX * p * 0.5f, -blocksZ * p * 0.5f, blocksX * p, blocksZ * p);
            }
        }

        /// <summary>
        /// Street-level points on the sidewalks of the core city blocks (around every intersection and
        /// mid-block), for spawning NPCs such as bounty targets. Callers should still check each point is clear.
        /// </summary>
        public List<Vector3> GetSidewalkPoints()
        {
            var list = new List<Vector3>();
            float pitch = blockSize + 2f * sidewalkWidth + roadWidth;
            int nx = blocksX + 2 * outskirtRings, nz = blocksZ + 2 * outskirtRings;
            float ox = -nx * pitch * 0.5f, oz = -nz * pitch * 0.5f;
            float off = roadWidth * 0.5f + sidewalkWidth * 0.5f;
            for (int i = outskirtRings; i <= outskirtRings + blocksX; i++)
            for (int j = outskirtRings; j <= outskirtRings + blocksZ; j++)
            {
                float x = ox + i * pitch, z = oz + j * pitch;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    list.Add(new Vector3(x + sx * off, Curb, z + sz * off));
                if (i < outskirtRings + blocksX)
                {
                    list.Add(new Vector3(x + pitch * 0.5f, Curb, z + off));
                    list.Add(new Vector3(x + pitch * 0.5f, Curb, z - off));
                }
                if (j < outskirtRings + blocksZ)
                {
                    list.Add(new Vector3(x + off, Curb, z + pitch * 0.5f));
                    list.Add(new Vector3(x - off, Curb, z + pitch * 0.5f));
                }
            }
            return list;
        }

        // =====================================================================================
        //  Helpers
        // =====================================================================================

        Transform Child(string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(_root, false);
            return t;
        }

        float Rand() => (float)_rng.NextDouble();
        float Rand(float a, float b) => a + (b - a) * (float)_rng.NextDouble();
        int RandInt(int a, int bExclusive) => _rng.Next(a, bExclusive);
        bool Chance(float p) => _rng.NextDouble() < p;
        T Pick<T>(T[] arr) => arr[_rng.Next(arr.Length)];

        static bool IsSceneOwned(Object o)
        {
#if UNITY_EDITOR
            return !UnityEditor.AssetDatabase.Contains(o);
#else
            return true;
#endif
        }

        static void SafeDestroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        static void MarkDontSave(Transform t)
        {
            t.gameObject.hideFlags = HideFlags.DontSave;
            foreach (Transform c in t) MarkDontSave(c);
        }

        GameObject Commit(CityMeshBuilder b, string name, Transform parent, Vector3 pivot, bool castShadows = true)
        {
            var go = b.Build(name, parent, pivot);
            if (go == null) return null;
            var mf = go.GetComponent<MeshFilter>();
            if (!saveGeneratedObjects) mf.sharedMesh.hideFlags = HideFlags.DontSave;
            _generatedAssets.Add(mf.sharedMesh);
            if (!castShadows) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        struct LightRequest { public Vector3 pos; public Color color; public float intensity, range, priority; public string name; }
        readonly List<LightRequest> _lightRequests = new List<LightRequest>();

        /// <summary>
        /// Queues a point light. Lights are created at the end, spread fairly across the city up to the budget.
        /// Lights with priority >= 10 (interiors) are always created.
        /// </summary>
        void AddPointLight(Vector3 pos, Color color, float intensity, float range, string name = "Light", float priority = -1f)
        {
            if (priority < 0f) priority = (intensity >= 10f ? 2f : 0f) + Rand(); // landmark lights first
            if (_dropLights) return;   // a hidden sign's light: same random numbers, no light
            _lightRequests.Add(new LightRequest { pos = pos, color = color, intensity = intensity, range = range, name = name, priority = priority });
        }

        void FlushLights()
        {
            _lightRequests.Sort((a, b) => b.priority.CompareTo(a.priority));
            int forced = 0;
            foreach (var r in _lightRequests) if (r.priority >= 10f) forced++;
            int n = Mathf.Min(Mathf.Max(_lightBudget, forced), _lightRequests.Count);
            for (int i = 0; i < n; i++)
            {
                var r = _lightRequests[i];
                var go = new GameObject(r.name);
                go.transform.SetParent(_lights, false);
                go.transform.position = r.pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = r.color;
                l.intensity = r.intensity;
                l.range = r.range;
                l.shadows = LightShadows.None;
            }
            _lightRequests.Clear();
        }

        // Road centre-line coordinate k (0.._nx) along X, and block spans.
        float RoadX(int k) => _originX + k * _pitch;
        float RoadZ(int k) => _originZ + k * _pitch;
        bool IsCoreX(int i) => i >= outskirtRings && i < outskirtRings + blocksX;
        bool IsCoreZ(int j) => j >= outskirtRings && j < outskirtRings + blocksZ;

        void PickMonorailRoads()
        {
            // One line in each direction, near (but not exactly on) the centre.
            int cx = outskirtRings + blocksX / 2 + (blocksX >= 6 ? -2 : 0);
            int cz = outskirtRings + blocksZ / 2 + (blocksZ >= 6 ? 1 : 0);
            _monorailRoadsX.Add(cx);
            _monorailRoadsZ.Add(cz);
        }

        // =====================================================================================
        //  Ground + roads
        // =====================================================================================

        void BuildGroundAndRoads()
        {
            var b = new CityMeshBuilder();
            float hw = roadWidth * 0.5f;
            float minX = RoadX(0) - hw, maxX = RoadX(_nx) + hw;
            float minZ = RoadZ(0) - hw, maxZ = RoadZ(_nz) + hw;

            // The far ground plane (beyond the grid, under the fog) is built after the blocks: BuildFarGround.

            // Intersections
            for (int i = 0; i <= _nx; i++)
                for (int j = 0; j <= _nz; j++)
                {
                    float x = RoadX(i), z = RoadZ(j);
                    if (RoadMat != null) FloorQuad(b, RoadMat, x - hw, z - hw, x + hw, z + hw, 0f, 4f);
                    else FloorQuad(b, _lib.asphalt, x - hw, z - hw, x + hw, z + hw, 0f, roadWidth);
                }

            // Road segments along Z (constant x) and along X (constant z).
            float tile = roadWidth * 2f;
            for (int i = 0; i <= _nx; i++)
                for (int j = 0; j < _nz; j++)
                {
                    float x = RoadX(i), z0 = RoadZ(j) + hw, z1 = RoadZ(j + 1) - hw;
                    float v0 = z0 / tile, v1 = z1 / tile;
                    if (RoadMat != null)
                    {
                        FloorQuad(b, RoadMat, x - hw, z0, x + hw, z1, 0f, 4f);
                        if (j >= outskirtRings - 1 && j <= outskirtRings + blocksZ)
                            LaneMarkings(b, new Vector3(x, 0, z0), new Vector3(x, 0, z1), Signalized(i, j + 1), Signalized(i, j));
                    }
                    else FloorQuad(b, _lib.road, x - hw, z0, x + hw, z1, 0f,
                        new Vector2(0, v0), new Vector2(1, v0), new Vector2(1, v1), new Vector2(0, v1));
                    bool core = IsCoreZ(j) && i >= outskirtRings && i <= outskirtRings + blocksX;
                    if (core) { Crosswalk(b, new Vector3(x, 0, z0 + 2f), true); Crosswalk(b, new Vector3(x, 0, z1 - 2f), true); }
                    if (core && !_monorailRoadsX.Contains(i) && Chance(0.12f * signDensity))
                        StreetBanner(b, new Vector3(x, 0, (z0 + z1) * 0.5f - 10f), true);   // off-centre: a street light stands mid-block
                }
            for (int j = 0; j <= _nz; j++)
                for (int i = 0; i < _nx; i++)
                {
                    float z = RoadZ(j), x0 = RoadX(i) + hw, x1 = RoadX(i + 1) - hw;
                    float v0 = x0 / tile, v1 = x1 / tile;
                    // u runs across the road (along Z), v along X.
                    if (RoadMat != null)
                    {
                        FloorQuad(b, RoadMat, x0, z - hw, x1, z + hw, 0f, 4f);
                        if (i >= outskirtRings - 1 && i <= outskirtRings + blocksX)
                            LaneMarkings(b, new Vector3(x0, 0, z), new Vector3(x1, 0, z), Signalized(i + 1, j), Signalized(i, j));
                    }
                    else FloorQuad(b, _lib.road, x0, z - hw, x1, z + hw, 0f,
                        new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0));
                    bool core = IsCoreX(i) && j >= outskirtRings && j <= outskirtRings + blocksZ;
                    if (core) { Crosswalk(b, new Vector3(x0 + 2f, 0, z), false); Crosswalk(b, new Vector3(x1 - 2f, 0, z), false); }
                    if (core && !_monorailRoadsZ.Contains(j) && Chance(0.12f * signDensity))
                        StreetBanner(b, new Vector3((x0 + x1) * 0.5f - 10f, 0, z), false);
                }
            Commit(b, "Roads", _streets, Vector3.zero, false);

            if (addColliders)
            {
                var col = new GameObject("Ground Collider");
                col.transform.SetParent(_streets, false);
                var bc = col.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, -0.5f, 0);
                bc.size = new Vector3(maxX - minX + 400f, 1f, maxZ - minZ + 400f);
            }
        }

        /// <summary>Upward-facing quad. UVs given at (x0,z0), (x1,z0), (x1,z1), (x0,z1).</summary>
        static void FloorQuad(CityMeshBuilder b, Material m, float x0, float z0, float x1, float z1, float y,
                              Vector2 uv00, Vector2 uv10, Vector2 uv11, Vector2 uv01)
        {
            b.AddQuad(m, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1),
                uv00, uv10, uv11, uv01);
        }

        /// <summary>Upward-facing quad with world-space UVs (1 tile per <paramref name="tile"/> metres).</summary>
        static void FloorQuad(CityMeshBuilder b, Material m, float x0, float z0, float x1, float z1, float y, float tile)
        {
            FloorQuad(b, m, x0, z0, x1, z1, y, new Vector2(x0, z0) / tile, new Vector2(x1, z0) / tile,
                new Vector2(x1, z1) / tile, new Vector2(x0, z1) / tile);
        }

        /// <summary>Is the intersection at road crossing (i, j) controlled by traffic lights?</summary>
        bool Signalized(int i, int j) =>
            i >= outskirtRings && i <= outskirtRings + blocksX && j >= outskirtRings && j <= outskirtRings + blocksZ;

        /// <summary>
        /// Painted lane markings as geometry: double yellow centre line, dashed lane dividers, solid edge lines, and
        /// stop bars where traffic lights control the end of the segment (<paramref name="stopAtEnd"/> for traffic
        /// heading a→c, <paramref name="stopAtStart"/> for traffic heading c→a).
        /// </summary>
        void LaneMarkings(CityMeshBuilder b, Vector3 a, Vector3 c, bool stopAtEnd = false, bool stopAtStart = false)
        {
            var dir = (c - a).normalized;
            var side = Vector3.Cross(Vector3.up, dir);
            float len = Vector3.Distance(a, c);
            const float y = 0.012f, lw = 0.12f;
            void Strip(Material m, float offset, float s0, float s1)
            {
                var p0 = a + side * (offset - lw * 0.5f) + dir * s0;
                var p1 = a + side * (offset + lw * 0.5f) + dir * s0;
                var p2 = a + side * (offset + lw * 0.5f) + dir * s1;
                var p3 = a + side * (offset - lw * 0.5f) + dir * s1;
                p0.y = p1.y = p2.y = p3.y = y;
                // Up-facing regardless of direction.
                if (Vector3.Cross(p3 - p0, p1 - p0).y > 0f) b.AddQuad(m, p0, p1, p2, p3); else b.AddQuad(m, p0, p3, p2, p1);
            }
            float start = 4.2f, end = len - 4.2f;          // stop short of the crosswalks
            if (end <= start) return;
            Strip(PaintYellowMat, -0.12f, start, end);
            Strip(PaintYellowMat, 0.12f, start, end);
            float div = roadWidth * 0.23f;
            for (float s = start; s < end - 3f; s += 6f)
            {
                Strip(PaintMat, -div, s, s + 3f);
                Strip(PaintMat, div, s, s + 3f);
            }
            Strip(PaintMat, -(roadWidth * 0.5f - 0.35f), start, end);
            Strip(PaintMat, roadWidth * 0.5f - 0.35f, start, end);

            // Stop bars across the approach lanes (traffic keeps right).
            void Bar(float o0, float o1, float s0, float s1)
            {
                var p0 = a + side * o0 + dir * s0; var p1 = a + side * o1 + dir * s0;
                var p2 = a + side * o1 + dir * s1; var p3 = a + side * o0 + dir * s1;
                p0.y = p1.y = p2.y = p3.y = y + 0.002f;
                if (Vector3.Cross(p3 - p0, p1 - p0).y > 0f) b.AddQuad(PaintMat, p0, p1, p2, p3); else b.AddQuad(PaintMat, p0, p3, p2, p1);
            }
            float edge = roadWidth * 0.5f - 0.45f;
            if (stopAtEnd) Bar(0.25f, edge, len - 4.3f, len - 3.8f);
            if (stopAtStart) Bar(-edge, -0.25f, 3.8f, 4.3f);
        }

        void Crosswalk(CityMeshBuilder b, Vector3 c, bool roadAlongZ)
        {
            float hw = roadWidth * 0.5f - 0.8f;
            for (float s = -hw; s < hw; s += 1.3f)
            {
                Vector3 p = roadAlongZ ? c + new Vector3(s, 0.015f, 0) : c + new Vector3(0, 0.015f, s);
                Vector3 ext = roadAlongZ ? new Vector3(0.3f, 0, 1.6f) : new Vector3(1.6f, 0, 0.3f);
                FloorQuad(b, PaintMat, p.x - ext.x, p.z - ext.z, p.x + ext.x, p.z + ext.z, p.y, 1f);
            }
        }

        /// <summary>A neon sign gantry spanning the road.</summary>
        void StreetBanner(CityMeshBuilder b, Vector3 c, bool roadAlongZ)
        {
            Vector3 across = roadAlongZ ? Vector3.right : Vector3.forward;
            Vector3 along = roadAlongZ ? Vector3.forward : Vector3.right;
            float half = roadWidth * 0.5f + 0.9f;
            float h = Rand(7.5f, 10f);
            foreach (float s in new[] { -half, half })
            {
                b.AddBox(c + across * s + Vector3.up * (h * 0.5f), new Vector3(0.35f, h, 0.35f), DarkMetal);
                _streetSolid.AddBox(c + across * s + Vector3.up * (h * 0.5f), new Vector3(0.37f, h, 0.37f));
            }
            foreach (float s in new[] { -half, half }) _curbObstacles.Add(c + across * s);   // garage driveways keep clear
            b.AddBox(c + Vector3.up * (h + 0.3f), roadAlongZ ? new Vector3(half * 2 + 0.6f, 0.5f, 0.5f) : new Vector3(0.5f, 0.5f, half * 2 + 0.6f), DarkMetal);
            int glyphs = RandInt(5, 10);
            float gh = Rand(1.4f, 2.0f);
            float w = Mathf.Min(glyphs * gh, roadWidth - 1f);
            glyphs = Mathf.Max(3, Mathf.FloorToInt(w / gh));
            w = glyphs * gh;
            var signMat = Pick(_lib.signs);
            var uv = GlyphRow(glyphs);
            var center = c + Vector3.up * (h - gh * 0.5f - 0.2f);
            b.AddBox(center, roadAlongZ ? new Vector3(w + 0.4f, gh + 0.4f, 0.3f) : new Vector3(0.3f, gh + 0.4f, w + 0.4f), DarkMetal);
            AddPanel(b, signMat, center + along * 0.17f, along, w, gh, uv.min, uv.max);
            AddPanel(b, signMat, center - along * 0.17f, -along, w, gh, uv.min, uv.max);
            var neon = Pick(_lib.neon);
            AddFrame(b, Trim(neon), center + along * 0.18f, along, w + 0.3f, gh + 0.3f, 0.08f);
            AddFrame(b, Trim(neon), center - along * 0.18f, -along, w + 0.3f, gh + 0.3f, 0.08f);
            if (Chance(0.5f)) AddPointLight(center + Vector3.down * 1.5f, SignColor(signMat), 6f, 14f, "Banner Light");
        }

        // =====================================================================================
        //  Blocks
        // =====================================================================================

        void BuildBlocks()
        {
            // Choose which core blocks hold megatowers / plazas (closest to the centre).
            var core = new List<Vector2Int>();
            for (int i = outskirtRings; i < outskirtRings + blocksX; i++)
                for (int j = outskirtRings; j < outskirtRings + blocksZ; j++)
                    core.Add(new Vector2Int(i, j));
            Vector2 mid = new Vector2(outskirtRings + (blocksX - 1) * 0.5f, outskirtRings + (blocksZ - 1) * 0.5f);
            core.Sort((a, c) => (Vector2.Distance(a, mid) + Hash01(a) * 1.5f).CompareTo(Vector2.Distance(c, mid) + Hash01(c) * 1.5f));
            var mega = new HashSet<Vector2Int>();
            var plaza = new HashSet<Vector2Int>();
            for (int k = 0; k < core.Count && mega.Count < megaTowers; k++) mega.Add(core[k]);
            // The mega tower nearest the centre is HSC headquarters.
            _hscBlock = megaTowers > 0 && core.Count > 0 ? core[0] : new Vector2Int(-1, -1);
            for (int k = megaTowers + 2; k < core.Count && plaza.Count < plazas; k += 3) plaza.Add(core[k]);
            PlanZones();
            ChooseInteriorBlocks(core, mega, plaza);
            ResetPosters();

            float coreRadius = Mathf.Max(blocksX, blocksZ) * _pitch * 0.5f;

            for (int i = 0; i < _nx; i++)
                for (int j = 0; j < _nz; j++)
                {
                    var id = new Vector2Int(i, j);
                    BeginBlock(id);
                    bool isCore = IsCoreX(i) && IsCoreZ(j);
                    float x0 = RoadX(i) + roadWidth * 0.5f, x1 = RoadX(i + 1) - roadWidth * 0.5f;
                    float z0 = RoadZ(j) + roadWidth * 0.5f, z1 = RoadZ(j + 1) - roadWidth * 0.5f;
                    var blockRect = Rect.MinMaxRect(x0, z0, x1, z1);
                    var lotRect = Rect.MinMaxRect(x0 + sidewalkWidth, z0 + sidewalkWidth, x1 - sidewalkWidth, z1 - sidewalkWidth);

                    float dist = blockRect.center.magnitude / coreRadius;
                    var props = new CityMeshBuilder();

                    if (plaza.Contains(id)) BuildPlaza(props, lotRect);
                    else if (mega.Contains(id)) BuildMegaTower(lotRect, blockRect, id == _hscBlock);
                    else if (apartmentTower && id == _spawnBlock) BuildTowerBlock(lotRect, isCore, dist);
                    else if (BuildDistrictBlock(id, blockRect, lotRect, isCore, dist, props)) { }
                    else
                    {
                        foreach (var lot in SplitLots(lotRect, isCore, dist))
                        {
                            float h = isCore ? CoreHeight(dist) : OutskirtHeight(i, j);
                            BuildBuilding(lot, lotRect, h, isCore);
                        }
                    }

                    // Curb / sidewalk slab (with a hole where a garage's car lift goes down).
                    var slabUv = SidewalkMat == _lib.sidewalkHD && SidewalkMat != null ? new Vector2(3.2f, 3.2f)
                        : SidewalkMat != _lib.sidewalk ? new Vector2(2.5f, 2.5f) : new Vector2(8f, 8f);
                    foreach (var piece in Pieces(blockRect, _blockHole.HasValue ? new List<Rect> { _blockHole.Value } : null))
                        props.AddBox(new Vector3(piece.center.x, Curb * 0.5f, piece.center.y),
                            new Vector3(piece.width, Curb, piece.height), 0f, ConcreteMat, SidewalkMat, null, slabUv, Vector2.zero);

                    // Kiosks, shelters, wanted boards and street trees first: the rest of the street furniture keeps clear of them.
                    var sites = PlanPosterSites(blockRect, id, isCore);
                    if (isCore) StreetProps(props, blockRect, lotRect);
                    ZoneDressing(props, blockRect, lotRect, id, isCore);
                    BuildPosterSites(props, sites, id);
                    EndBlock(id);
                    var blockPivot = new Vector3(blockRect.center.x, 0, blockRect.center.y);
                    var go = Commit(props, $"Block_{i}_{j}", _streets, blockPivot);
                    if (go != null && addColliders)
                    {
                        var bc = go.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0, Curb * 0.5f, 0);
                        bc.size = new Vector3(blockRect.width, Curb, blockRect.height);
                        // Street lights, vending machines, bollards, crates, pillars, planters, rooftop gear.
                        var cm = _solid.Apply(go, blockPivot, go.name);
                        if (cm != null) { if (!saveGeneratedObjects) cm.hideFlags = HideFlags.DontSave; _generatedAssets.Add(cm); }
                    }
                    _solid.Clear();
                }
        }

        const float Curb = 0.2f;

        static float Hash01(Vector2Int v)
        {
            unchecked
            {
                uint h = (uint)(v.x * 73856093 ^ v.y * 19349663);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h & 0xFFFF) / 65535f;
            }
        }

        float CoreHeight(float dist)
        {
            float t = Mathf.Pow(1f - Mathf.Clamp01(dist), downtownFalloff);
            float h = Mathf.Lerp(minHeight, maxHeight, t) * Rand(0.45f, 1.05f);
            if (Chance(0.07f)) h *= 1.5f;                    // occasional spike
            if (Chance(0.25f)) h = Mathf.Min(h, Rand(minHeight, minHeight * 2.2f)); // low-rise gaps
            return Mathf.Max(minHeight, h);
        }

        float OutskirtHeight(int i, int j)
        {
            int ring = Mathf.Max(
                Mathf.Max(outskirtRings - i, i - (outskirtRings + blocksX - 1)),
                Mathf.Max(outskirtRings - j, j - (outskirtRings + blocksZ - 1)));
            float fade = 1f - 0.15f * (ring - 1);
            return Rand(minHeight * 1.5f, maxHeight * 0.55f) * fade * (Chance(0.1f) ? 1.6f : 1f);
        }

        List<Rect> SplitLots(Rect r, bool isCore, float dist)
        {
            var result = new List<Rect>();
            float maxLot = isCore ? Mathf.Lerp(44f, 24f, Mathf.Clamp01(dist)) : 34f;
            Split(r, maxLot, 0, result);
            return result;
        }

        void Split(Rect r, float maxLot, int depth, List<Rect> outList)
        {
            bool big = r.width > maxLot || r.height > maxLot;
            if (depth > 5 || (!big && (r.width < maxLot * 0.7f || Chance(0.5f))) || r.width < 14f && r.height < 14f)
            {
                outList.Add(r);
                return;
            }
            bool splitX = r.width >= r.height;
            float t = Rand(0.35f, 0.65f);
            if (splitX && r.width >= 14f)
            {
                float m = r.xMin + r.width * t;
                Split(Rect.MinMaxRect(r.xMin, r.yMin, m, r.yMax), maxLot, depth + 1, outList);
                Split(Rect.MinMaxRect(m, r.yMin, r.xMax, r.yMax), maxLot, depth + 1, outList);
            }
            else if (r.height >= 14f)
            {
                float m = r.yMin + r.height * t;
                Split(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, m), maxLot, depth + 1, outList);
                Split(Rect.MinMaxRect(r.xMin, m, r.xMax, r.yMax), maxLot, depth + 1, outList);
            }
            else outList.Add(r);
        }
    }
}
