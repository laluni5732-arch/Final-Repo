using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CyberpunkCity
{
    /// <summary>
    /// Builds realistic, unbranded road cars procedurally: a body lofted from real-world proportions (hood, cowl,
    /// windshield, roof, backlight, trunk / hatch / bed), wheel arches with the wheels showing, a glass greenhouse
    /// with pillars and window seals, grille and intakes, wrap-around head and tail lights, plates (blank), door
    /// seams, handles and mirrors, plus separate wheels (tyre, multi-spoke alloy rim, brake disc) that can spin
    /// and steer. Seven body types. Meshes are built once per type and shared; each car only gets its own
    /// material array (paint colour, roof style, lights).
    /// Local space: +Z forward, origin on the ground under the middle of the car.
    /// </summary>
    public static partial class CityCarFactory
    {
        /// <summary>Body types. Motorcycle is baked from a model file (see CityCarFactory.Bike.cs) and only sold at dealerships.</summary>
        public enum Kind { Sedan, Hatchback, Suv, Pickup, Van, Coupe, Taxi, Motorcycle }

        /// <summary>Material slots used by the car meshes (each mesh lists which slot every submesh uses).</summary>
        public enum Slot { Paint, Roof, Glass, Trim, Chrome, Grille, Under, Head, Tail, Plate, Indicator, Sign, Tire, Rim, Disc, Barrel, Cabin, Seat, Screen }
        public const int SlotCount = 19;

        /// <summary>A built car type: shared meshes plus its measurements.</summary>
        public sealed class Model
        {
            public Kind kind;
            public Mesh body, lod, wheel, shadow, lightPool;
            public Slot[] bodySlots, lodSlots, wheelSlots;
            public float length, width, height, wheelRadius, wheelBase, frontAxleZ, rearAxleZ, wheelX, belt, bottom, mass;
            /// <summary>Lower body box and cabin box (local space) for colliders.</summary>
            public Bounds lowerBox, cabinBox;
            /// <summary>Driver's eye position (local), for the hood / driver camera.</summary>
            public Vector3 driverEye;
            /// <summary>Hip points of the seats (local). 0 = driver, 1 = front passenger, then the back seats.</summary>
            public Vector3[] seats;
            /// <summary>Steering wheel: centre, orientation (Z along the column, away from the driver), rim radius and mesh.</summary>
            public Vector3 wheelCenter;
            public Quaternion wheelRotation = Quaternion.identity;
            public float steeringRadius = 0.175f;
            public Mesh steeringWheel;
            public Slot[] steeringSlots;
            /// <summary>
            /// The driver's door (left front) as its own mesh, in hinge space (hinge at its front edge, swings open
            /// about +Y), and the dark opening that covers the painted door on the body while it's open.
            /// </summary>
            public Mesh door, doorOpening;
            public Slot[] doorSlots, doorOpeningSlots;
            /// <summary>Door hinge (local, on the outer skin at the front edge) and the outside handle (local, door shut).</summary>
            public Vector3 doorHinge, doorHandle;
            /// <summary>Hinge → rear edge of the door (metres).</summary>
            public float doorLength;
            /// <summary>
            /// Two wheels in line (a motorbike). Physics still rides on four contact points (narrow outriggers at
            /// <see cref="wheelX"/>, which keep it upright); only wheels 0 and 2 are shown, on the centre line, and the
            /// bike leans into turns visually. The "steering wheel" is the handlebars (hands on the grips).
            /// </summary>
            public bool twoWheeler;
            /// <summary>Optional separate front wheel mesh (wheels 0 and 1); null = <see cref="wheel"/> everywhere.</summary>
            public Mesh frontWheel;
            public Slot[] frontWheelSlots;
            /// <summary>Degrees the steering wheel (or handlebars) turns per degree of road-wheel steer.</summary>
            public float steerRatio = 7f;
            /// <summary>Physics relative to the standard car: drive / brake forces, top speed, and aero drag + downforce.</summary>
            public float driveScale = 1f, speedScale = 1f, aero = 1f;
            public int SeatCount => seats != null ? seats.Length : 1;
            public float HalfLength => length * 0.5f;
            public float HalfWidth => width * 0.5f;

            public Vector3 WheelPosition(int i) =>
                new Vector3(i % 2 == 0 ? -wheelX : wheelX, wheelRadius, i < 2 ? frontAxleZ : rearAxleZ);   // 0 FL, 1 FR, 2 RL, 3 RR

            /// <summary>Where wheel <paramref name="i"/> is drawn (a motorbike's two wheels sit on the centre line).</summary>
            public Vector3 WheelVisualPosition(int i) =>
                twoWheeler ? new Vector3(0f, wheelRadius, i < 2 ? frontAxleZ : rearAxleZ) : WheelPosition(i);

            /// <summary>Whether wheel <paramref name="i"/> has a visual (a motorbike only shows 0 = front and 2 = rear).</summary>
            public bool HasWheel(int i) => !twoWheeler || i % 2 == 0;

            /// <summary>Mesh and slots for wheel <paramref name="i"/>.</summary>
            public Mesh WheelMesh(int i, out Slot[] slots)
            {
                if (i < 2 && frontWheel != null) { slots = frontWheelSlots; return frontWheel; }
                slots = wheelSlots;
                return wheel;
            }

            /// <summary>Materials for one of this model's meshes, from a per-car slot table.</summary>
            public static Material[] Materials(Slot[] slots, Material[] slotMaterials)
            {
                var m = new Material[slots.Length];
                for (int i = 0; i < slots.Length; i++) m[i] = slotMaterials[(int)slots[i]];
                return m;
            }
        }

        /// <summary>Slot table for one car: its paint, roof finish and lights.</summary>
        public static Material[] SlotMaterials(Material paint, Material roof, bool lightsOn, bool darkRims)
        {
            CityRuntimeMaterials.Ensure();
            var s = new Material[SlotCount];
            s[(int)Slot.Paint] = paint;
            s[(int)Slot.Roof] = roof != null ? roof : paint;
            s[(int)Slot.Glass] = CityRuntimeMaterials.Glass;
            s[(int)Slot.Trim] = CityRuntimeMaterials.TrimBlack;
            s[(int)Slot.Chrome] = CityRuntimeMaterials.Chrome;
            s[(int)Slot.Grille] = CityRuntimeMaterials.Grille;
            s[(int)Slot.Under] = CityRuntimeMaterials.Underbody;
            s[(int)Slot.Head] = lightsOn ? CityRuntimeMaterials.HeadlightOn : CityRuntimeMaterials.HeadlightOff;
            s[(int)Slot.Tail] = lightsOn ? CityRuntimeMaterials.TailOn : CityRuntimeMaterials.TailOff;
            s[(int)Slot.Plate] = CityRuntimeMaterials.Plate;
            s[(int)Slot.Indicator] = CityRuntimeMaterials.Indicator;
            s[(int)Slot.Sign] = CityRuntimeMaterials.TaxiSign;
            s[(int)Slot.Tire] = CityRuntimeMaterials.Tire;
            s[(int)Slot.Rim] = darkRims ? CityRuntimeMaterials.RimDark : CityRuntimeMaterials.Rim;
            s[(int)Slot.Disc] = CityRuntimeMaterials.BrakeDisc;
            s[(int)Slot.Barrel] = CityRuntimeMaterials.RimDark;
            s[(int)Slot.Glass] = CityRuntimeMaterials.GlassClear;   // see the people inside (the far LOD swaps in tinted glass)
            s[(int)Slot.Cabin] = CityRuntimeMaterials.CabinPlastic;
            s[(int)Slot.Seat] = CityRuntimeMaterials.SeatFabric;
            s[(int)Slot.Screen] = CityRuntimeMaterials.DashScreen;
            return s;
        }

        static readonly Dictionary<Kind, Model> Cache = new Dictionary<Kind, Model>();

        /// <summary>The shared model for a body type (built on first use).</summary>
        public static Model Get(Kind kind)
        {
            if (Cache.TryGetValue(kind, out var m) && m != null && m.body != null && m.wheel != null) return m;
            m = BuildModel(kind);
            Cache[kind] = m;
            return m;
        }

        // =====================================================================================
        //  Proportions
        // =====================================================================================

        sealed class Spec
        {
            public Kind kind;
            public float L, W, R, tireW, WB, OF, rimScale = 0.64f;
            public float yBottom, yBelt, yHoodF, yTailTop, yRoof;
            public float zCowl, zWT, zRE, zDeck;            // windshield base / top, roof end, backlight base
            public float tumble = 0.76f, cornerR = 0.32f, tailCornerR = 0.26f, shoulderR = 0.07f, bottomR = 0.06f;
            public float noseLen = 0.16f, noseDrop = 0.1f, tailLen = 0.12f, tailDrop = 0.07f;
            public float tuck = 0.035f, tumbleIn = 0.03f, archGap = 0.07f;
            public float sideGlassRearZ, bPillarZ;
            public bool fourDoors = true, cladding, bed, roofRails, taxiSign, cargo;
            public float mass = 1450f;

            public float zNose => L * 0.5f;
            public float zTail => -L * 0.5f;
            public float FrontAxle => zNose - OF;
            public float RearAxle => FrontAxle - WB;
            public float ArchR => R + archGap;
            public float RimR => R * rimScale;
            public float WheelX => W * 0.5f - tireW * 0.5f - 0.035f;
        }

        static Spec SpecFor(Kind k)
        {
            Spec s;
            switch (k)
            {
                case Kind.Hatchback:
                    s = new Spec { L = 4.3f, W = 1.79f, R = 0.32f, tireW = 0.215f, WB = 2.64f, OF = 0.86f,
                        yBottom = 0.16f, yBelt = 0.96f, yHoodF = 0.74f, yTailTop = 0.98f, yRoof = 1.49f, mass = 1250f };
                    s.zCowl = s.zNose - 1.2f; s.zWT = s.zCowl - 0.78f; s.zRE = s.zTail + 0.42f; s.zDeck = s.zTail + 0.07f;
                    s.sideGlassRearZ = s.zTail + 0.62f; s.tailCornerR = 0.2f; s.tailLen = 0.08f; s.tailDrop = 0.04f;
                    break;
                case Kind.Suv:
                    s = new Spec { L = 4.78f, W = 1.93f, R = 0.38f, tireW = 0.25f, WB = 2.84f, OF = 0.92f,
                        yBottom = 0.24f, yBelt = 1.1f, yHoodF = 0.94f, yTailTop = 1.12f, yRoof = 1.74f, tumble = 0.8f,
                        cladding = true, roofRails = true, mass = 1950f, shoulderR = 0.08f, archGap = 0.08f };
                    s.zCowl = s.zNose - 1.3f; s.zWT = s.zCowl - 0.7f; s.zRE = s.zTail + 0.3f; s.zDeck = s.zTail + 0.05f;
                    s.sideGlassRearZ = s.zTail + 0.5f; s.tailCornerR = 0.22f; s.tailLen = 0.08f; s.tailDrop = 0.04f;
                    break;
                case Kind.Pickup:
                    s = new Spec { L = 5.35f, W = 1.99f, R = 0.39f, tireW = 0.26f, WB = 3.45f, OF = 0.98f,
                        yBottom = 0.28f, yBelt = 1.12f, yHoodF = 1.02f, yTailTop = 1.12f, yRoof = 1.86f, tumble = 0.82f,
                        cladding = true, bed = true, mass = 2150f, cornerR = 0.24f, tailCornerR = 0.1f, archGap = 0.09f };
                    s.zCowl = s.zNose - 1.45f; s.zWT = s.zCowl - 0.62f; s.zRE = s.zWT - 1.15f; s.zDeck = s.zRE - 0.1f;
                    s.sideGlassRearZ = s.zRE + 0.08f; s.tailLen = 0.05f; s.tailDrop = 0.02f; s.noseDrop = 0.07f;
                    break;
                case Kind.Van:
                    s = new Spec { L = 5.2f, W = 2.0f, R = 0.36f, tireW = 0.235f, WB = 3.2f, OF = 0.88f,
                        yBottom = 0.22f, yBelt = 1.12f, yHoodF = 0.98f, yTailTop = 1.14f, yRoof = 2.08f, tumble = 0.93f,
                        cargo = true, mass = 2250f, shoulderR = 0.05f, cornerR = 0.26f, tailCornerR = 0.12f };
                    s.zCowl = s.zNose - 0.98f; s.zWT = s.zCowl - 0.78f; s.zRE = s.zTail + 0.12f; s.zDeck = s.zTail + 0.02f;
                    s.sideGlassRearZ = s.zWT - 0.55f; s.tailLen = 0.04f; s.tailDrop = 0.02f;
                    break;
                case Kind.Coupe:
                    s = new Spec { L = 4.55f, W = 1.9f, R = 0.345f, tireW = 0.255f, WB = 2.62f, OF = 1.0f, rimScale = 0.72f,
                        yBottom = 0.12f, yBelt = 0.86f, yHoodF = 0.66f, yTailTop = 0.87f, yRoof = 1.28f, tumble = 0.7f,
                        fourDoors = false, mass = 1420f, archGap = 0.05f, cornerR = 0.36f, noseDrop = 0.09f };
                    s.zCowl = s.zNose - 1.58f; s.zWT = s.zCowl - 0.95f; s.zRE = s.zWT - 0.6f; s.zDeck = s.zRE - 0.95f;
                    s.sideGlassRearZ = s.zRE - 0.12f;
                    break;
                default: // Sedan, Taxi
                    s = new Spec { L = 4.78f, W = 1.84f, R = 0.335f, tireW = 0.225f, WB = 2.82f, OF = 0.93f,
                        yBottom = 0.16f, yBelt = 0.95f, yHoodF = 0.72f, yTailTop = 0.93f, yRoof = 1.45f, mass = 1480f };
                    s.zCowl = s.zNose - 1.42f; s.zWT = s.zCowl - 0.82f; s.zRE = s.zWT - 1.22f; s.zDeck = s.zRE - 0.58f;
                    s.sideGlassRearZ = s.zRE + 0.12f;
                    s.taxiSign = k == Kind.Taxi;
                    break;
            }
            s.kind = k;
            s.bPillarZ = s.fourDoors ? Mathf.Lerp(s.zWT, s.zRE, 0.42f) : Mathf.Lerp(s.zWT, s.zRE, 0.85f);
            if (s.cargo) s.bPillarZ = s.zWT - 0.6f;
            return s;
        }

        // =====================================================================================
        //  Surface functions
        // =====================================================================================

        static float TopY(Spec s, float z)
        {
            float y;
            if (z >= s.zCowl) y = Mathf.Lerp(s.yBelt, s.yHoodF, Mathf.Pow(Mathf.Clamp01((z - s.zCowl) / (s.zNose - s.zCowl)), 1.5f));
            else if (z >= s.zDeck) y = s.yBelt;
            else y = Mathf.Lerp(s.yBelt, s.yTailTop, Mathf.Pow(Mathf.Clamp01((s.zDeck - z) / (s.zDeck - s.zTail)), 1.3f));
            float dn = z - (s.zNose - s.noseLen);
            if (dn > 0f) { float k = Mathf.Clamp01(dn / s.noseLen); y -= s.noseDrop * (1f - Mathf.Sqrt(1f - k * k)); }
            float dt = (s.zTail + s.tailLen) - z;
            if (dt > 0f) { float k = Mathf.Clamp01(dt / s.tailLen); y -= s.tailDrop * (1f - Mathf.Sqrt(1f - k * k)); }
            return y;
        }

        static float BottomY(Spec s, float z)
        {
            float y = s.yBottom;
            float f = Mathf.InverseLerp(s.zNose - 0.55f, s.zNose, z);
            float r = Mathf.InverseLerp(s.zTail + 0.5f, s.zTail, z);
            y += 0.1f * f * f + 0.12f * r * r;
            float ra = s.ArchR;
            foreach (float za in new[] { s.FrontAxle, s.RearAxle })
            {
                float dz = z - za;
                if (Mathf.Abs(dz) < ra) y = Mathf.Max(y, s.R + Mathf.Sqrt(ra * ra - dz * dz));
            }
            return y;
        }

        static float HalfW(Spec s, float z)
        {
            float hw = s.W * 0.5f;
            float dn = z - (s.zNose - s.cornerR);
            if (dn > 0f) { float k = Mathf.Clamp01(dn / s.cornerR); hw -= s.cornerR * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - k * k))); }
            float dt = (s.zTail + s.tailCornerR) - z;
            if (dt > 0f) { float k = Mathf.Clamp01(dt / s.tailCornerR); hw -= s.tailCornerR * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - k * k))); }
            return hw;
        }

        static float SideX(Spec s, float hw, float yn) =>
            hw - s.tuck * Mathf.Pow(1f - Mathf.Clamp01(yn), 3f) - s.tumbleIn * Mathf.Pow(Mathf.Clamp01(yn), 2f);

        // Tub ring segments (right half): bottom flat, bottom corner, side, shoulder, top.
        const float U1 = 0.07f, U2 = 0.13f, U3 = 0.33f, U4 = 0.41f;

        /// <summary>Point on the lower body. u: 0 = bottom centre, 0.25 ≈ right side, 0.5 = top centre, 0.75 ≈ left side.</summary>
        static Vector3 Tub(Spec s, float z, float u)
        {
            u = Mathf.Repeat(u, 1f);
            bool left = u > 0.5f;
            if (left) u = 1f - u;
            float b = BottomY(s, z), t = TopY(s, z), hw = HalfW(s, z);
            float h = Mathf.Max(0.02f, t - b);
            float rb = Mathf.Min(s.bottomR, h * 0.3f), rs = Mathf.Min(s.shoulderR, h * 0.4f);
            float xLow = SideX(s, hw, rb / h), xHigh = SideX(s, hw, 1f - rs / h);
            float x, y;
            if (u <= U1) { float k = u / U1; x = Mathf.Lerp(0f, xLow - rb, k); y = b; }
            else if (u <= U2)
            {
                float a = Mathf.Lerp(-90f, 0f, (u - U1) / (U2 - U1)) * Mathf.Deg2Rad;
                x = xLow - rb + rb * Mathf.Cos(a); y = b + rb + rb * Mathf.Sin(a);
            }
            else if (u <= U3)
            {
                float k = (u - U2) / (U3 - U2);
                y = Mathf.Lerp(b + rb, t - rs, k);
                x = SideX(s, hw, (y - b) / h);
            }
            else if (u <= U4)
            {
                float a = Mathf.Lerp(0f, 90f, (u - U3) / (U4 - U3)) * Mathf.Deg2Rad;
                x = xHigh - rs + rs * Mathf.Cos(a); y = t - rs + rs * Mathf.Sin(a);
            }
            else
            {
                float k = (u - U4) / (0.5f - U4);
                x = Mathf.Lerp(xHigh - rs, 0f, k);
                y = t + 0.025f * Mathf.Clamp01(h / 0.3f) * (1f - (1f - k) * (1f - k));
            }
            return new Vector3(left ? -x : x, y, z);
        }

        /// <summary>Half width of the flat part of the tub top (where the cabin stands).</summary>
        static float TubTopHalf(Spec s, float z)
        {
            float b = BottomY(s, z), t = TopY(s, z), hw = HalfW(s, z);
            float h = Mathf.Max(0.02f, t - b);
            float rs = Mathf.Min(s.shoulderR, h * 0.4f);
            return SideX(s, hw, 1f - rs / h) - rs;
        }

        static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        static float RoofY(Spec s, float z)
        {
            float rise = s.yRoof - s.yBelt;
            float wind = s.yBelt + rise * (s.zCowl - z) / Mathf.Max(0.01f, s.zCowl - s.zWT);
            float back = s.yBelt + rise * (z - s.zDeck) / Mathf.Max(0.01f, s.zRE - s.zDeck);
            float mid = (s.zWT + s.zRE) * 0.5f, half = Mathf.Max(0.1f, (s.zWT - s.zRE) * 0.5f + 0.4f);
            float roof = s.yRoof + 0.025f * (1f - Mathf.Clamp01(Mathf.Pow((z - mid) / half, 2f)));
            float y = SmoothMin(SmoothMin(wind, back, 0.08f), roof, 0.1f);
            return Mathf.Max(y, TopY(s, z));
        }

        // Cabin ring segments (right half): side, corner, roof.
        const float C1 = 0.22f, C2 = 0.3f;

        /// <summary>Point on the greenhouse. u: 0 = right base, 0.5 = roof centre, 1 = left base.</summary>
        static Vector3 Cabin(Spec s, float z, float u)
        {
            bool left = u > 0.5f;
            if (left) u = 1f - u;
            float y0 = TopY(s, z) - 0.006f, y1 = Mathf.Max(RoofY(s, z), y0 + 0.002f);
            float h = y1 - y0;
            float wb = TubTopHalf(s, z) * 0.985f;
            float wt = Mathf.Min(wb, s.W * 0.5f * s.tumble);
            float rr = Mathf.Min(0.11f, h * 0.45f);
            float x, y;
            if (u <= C1)
            {
                float k = u / C1;
                y = Mathf.Lerp(y0, y1 - rr, k);
                x = Mathf.Lerp(wb, wt, k) + 0.012f * Mathf.Sin(k * Mathf.PI) * Mathf.Clamp01(h / 0.3f);
            }
            else if (u <= C2)
            {
                float a = Mathf.Lerp(0f, 90f, (u - C1) / (C2 - C1)) * Mathf.Deg2Rad;
                x = wt - rr + rr * Mathf.Cos(a); y = y1 - rr + rr * Mathf.Sin(a);
            }
            else
            {
                float k = (u - C2) / (0.5f - C2);
                x = Mathf.Lerp(wt - rr, 0f, k);
                y = y1 + 0.02f * Mathf.Clamp01(h / 0.3f) * (1f - (1f - k) * (1f - k));
            }
            return new Vector3(left ? -x : x, y, z);
        }

        // =====================================================================================
        //  Mesh builder (shared vertices = smooth shading, one submesh per slot)
        // =====================================================================================

        sealed class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(4096);
            public readonly List<Vector2> uv = new List<Vector2>(4096);
            readonly Dictionary<Slot, List<int>> _tris = new Dictionary<Slot, List<int>>();
            readonly List<Slot> _order = new List<Slot>();

            List<int> T(Slot s)
            {
                if (!_tris.TryGetValue(s, out var l)) { l = new List<int>(512); _tris[s] = l; _order.Add(s); }
                return l;
            }

            public int Add(Vector3 p, Vector2 u) { v.Add(p); uv.Add(u); return v.Count - 1; }
            public int Add(Vector3 p) => Add(p, new Vector2(p.x * 0.5f, p.z * 0.5f));

            /// <summary>Quad a-b-c-d counter-clockwise seen from outside.</summary>
            public void Quad(Slot s, int a, int b, int c, int d)
            {
                var t = T(s);
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(a); t.Add(d); t.Add(c);
            }

            /// <summary>Triangle counter-clockwise seen from outside.</summary>
            public void Tri(Slot s, int a, int b, int c) { var t = T(s); t.Add(a); t.Add(c); t.Add(b); }

            /// <summary>Flat quad with its own vertices (crisp edges), corners counter-clockwise seen from outside.</summary>
            public void FlatQuad(Slot s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = Add(a, new Vector2(0, 0)); Add(b, new Vector2(1, 0)); Add(c, new Vector2(1, 1)); Add(d, new Vector2(0, 1));
                Quad(s, i, i + 1, i + 2, i + 3);
            }

            /// <summary>Flat-shaded box, rotated by <paramref name="rot"/> about its centre.</summary>
            public void Box(Slot s, Vector3 center, Vector3 size, Quaternion rot)
            {
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => center + rot * new Vector3(x, y, z);
                Vector3[] lo = { P(-h.x, -h.y, -h.z), P(h.x, -h.y, -h.z), P(h.x, -h.y, h.z), P(-h.x, -h.y, h.z) };
                Vector3[] hi = { P(-h.x, h.y, -h.z), P(h.x, h.y, -h.z), P(h.x, h.y, h.z), P(-h.x, h.y, h.z) };
                for (int k = 0; k < 4; k++) { int n = (k + 1) % 4; FlatQuad(s, lo[k], lo[n], hi[n], hi[k]); }
                FlatQuad(s, hi[0], hi[1], hi[2], hi[3]);
                FlatQuad(s, lo[0], lo[3], lo[2], lo[1]);
            }

            public void Box(Slot s, Vector3 center, Vector3 size) => Box(s, center, size, Quaternion.identity);

            public Mesh ToMesh(string name, out Slot[] slots, bool recalcNormals = true)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = _order.Count;
                slots = new Slot[_order.Count];
                for (int i = 0; i < _order.Count; i++) { mesh.SetTriangles(_tris[_order[i]], i, false); slots[i] = _order[i]; }
                mesh.RecalculateBounds();
                if (recalcNormals) mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        // =====================================================================================
        //  Model
        // =====================================================================================

        static Model BuildModel(Kind kind, bool film = false)
        {
            if (kind == Kind.Motorcycle)
            {
                var bike = BuildBike();
                if (bike != null) return bike;
                kind = Kind.Coupe;   // the baked bike is missing: something drivable rather than nothing
            }
            var s = SpecFor(kind);
            var m = new Model
            {
                kind = kind, length = s.L, width = s.W, height = s.yRoof, wheelRadius = s.R, wheelBase = s.WB,
                frontAxleZ = s.FrontAxle, rearAxleZ = s.RearAxle, wheelX = s.WheelX, belt = s.yBelt, bottom = s.yBottom, mass = s.mass,
            };
            float lowerBottom = Mathf.Max(s.yBottom + 0.14f, s.R * 0.95f);
            m.lowerBox = new Bounds(new Vector3(0f, (lowerBottom + s.yBelt) * 0.5f, 0f), new Vector3(s.W, s.yBelt - lowerBottom, s.L - 0.04f));
            float cabFront = s.zCowl - 0.15f, cabRear = s.bed ? s.zDeck : s.zDeck + 0.1f;
            m.cabinBox = new Bounds(new Vector3(0f, (s.yBelt + s.yRoof) * 0.5f - 0.02f, (cabFront + cabRear) * 0.5f),
                new Vector3(s.W * s.tumble * 1.05f, s.yRoof - s.yBelt, cabFront - cabRear));
            m.driverEye = new Vector3(-0.36f, s.yBelt + 0.26f, Mathf.Lerp(s.zWT, s.bPillarZ, 0.85f));
            Layout(s, m);

            m.body = BuildBody(s, true, out m.bodySlots, film);
            m.steeringWheel = BuildSteeringWheel(m.steeringRadius, out m.steeringSlots);
            m.lod = BuildBody(s, false, out m.lodSlots);
            m.wheel = BuildWheel(s, out m.wheelSlots);
            m.shadow = BuildShadow(s);
            m.lightPool = BuildPool(s);
            BuildDoor(s, m);
            return m;
        }

        // =====================================================================================
        //  Driver's door
        // =====================================================================================

        /// <summary>
        /// The driver's door, sampled from the same surfaces as the body so it sits exactly over the painted door:
        /// outer skin (with its handle), the door card inside, the edges between them, and the window in its frame.
        /// Built in hinge space. Also the opening it leaves (a dark panel over the body's door, shown while open).
        /// </summary>
        static void BuildDoor(Spec s, Model m)
        {
            float zF = s.zCowl - 0.05f, zR = s.bPillarZ;
            const float uLo = U2 + 0.02f, uHi = U4;
            var hingeOnSkin = Tub(s, zF, 1f - (U2 + U3) * 0.5f);
            var hinge = new Vector3(hingeOnSkin.x, (s.yBottom + s.yBelt) * 0.5f, zF);
            m.doorHinge = hinge;
            m.doorLength = zF - zR;
            var hp = Tub(s, s.bPillarZ + 0.165f, 1f - 0.3115f);
            m.doorHandle = hp + Vector3.left * 0.03f;

            // Point on the left side of the tub, with its outward normal (u measured on the right half: 0.15 low .. 0.41 shoulder).
            Vector3 Side(float z, float uh, out Vector3 n)
            {
                float u = 1f - uh;
                var p = Tub(s, z, u);
                var e = Tub(s, z, u + 0.004f) - Tub(s, z, u - 0.004f);
                var f = Tub(s, z - 0.004f, u) - Tub(s, z + 0.004f, u);
                n = Vector3.Cross(f, e).normalized;
                if (Vector3.Dot(n, p - new Vector3(0f, (BottomY(s, z) + TopY(s, z)) * 0.5f, z)) < 0f) n = -n;
                return p;
            }

            var b = new MB();
            const int nz = 16, nu = 12;
            var outer = new int[nz + 1, nu + 1];
            var inner = new int[nz + 1, nu + 1];
            var op = new Vector3[nz + 1, nu + 1];
            var ip = new Vector3[nz + 1, nu + 1];
            var nrm = new Vector3[nz + 1, nu + 1];
            for (int i = 0; i <= nz; i++)
                for (int j = 0; j <= nu; j++)
                {
                    float z = Mathf.Lerp(zF, zR, i / (float)nz), uh = Mathf.Lerp(uLo, uHi, j / (float)nu);
                    var p = Side(z, uh, out var n);
                    nrm[i, j] = n;
                    op[i, j] = p + n * 0.0075f - hinge;
                    ip[i, j] = p - n * 0.07f - hinge;
                    outer[i, j] = b.Add(op[i, j]);
                    inner[i, j] = b.Add(ip[i, j]);
                }
            var center = op[nz / 2, nu / 2];
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nu; j++)
                {
                    var n = (nrm[i, j] + nrm[i + 1, j + 1]).normalized;
                    QuadFacing(b, Slot.Paint, outer[i, j], outer[i, j + 1], outer[i + 1, j + 1], outer[i + 1, j], op[i, j], op[i, j + 1], op[i + 1, j], n);
                    QuadFacing(b, Slot.Cabin, inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j], ip[i, j], ip[i, j + 1], ip[i + 1, j], -n);
                }
            // Edges: front and rear (along the ring), bottom and top (along the length). Own vertices, crisp.
            void Edge(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Vector3 away)
            {
                int i0 = b.Add(a0), i1 = b.Add(a1), i2 = b.Add(b1), i3 = b.Add(b0);
                QuadFacing(b, Slot.Trim, i0, i1, i2, i3, a0, a1, b0, away);
            }
            for (int j = 0; j < nu; j++)
            {
                Edge(op[0, j], op[0, j + 1], ip[0, j], ip[0, j + 1], Vector3.forward);
                Edge(op[nz, j], op[nz, j + 1], ip[nz, j], ip[nz, j + 1], Vector3.back);
            }
            for (int i = 0; i < nz; i++)
            {
                Edge(op[i, 0], op[i + 1, 0], ip[i, 0], ip[i + 1, 0], Vector3.down + nrm[i, 0] * 0.3f);
                Edge(op[i, nu], op[i + 1, nu], ip[i, nu], ip[i + 1, nu], Vector3.up);
            }
            // Handle (and its recess) on the outer skin near the rear edge, an armrest and pull inside.
            int hz = 3, hu = 1;
            for (int side = 0; side < 2; side++)
            {
                float lift = side == 0 ? 0.0135f : 0.0105f;
                float za = s.bPillarZ + (side == 0 ? 0.24f : 0.26f), zb = s.bPillarZ + (side == 0 ? 0.09f : 0.07f);
                float u0 = side == 0 ? 0.305f : 0.299f, u1 = side == 0 ? 0.318f : 0.324f;
                var ids = new int[hz + 1, hu + 1];
                var pts = new Vector3[hz + 1, hu + 1];
                Vector3 nn = Vector3.left;
                for (int i = 0; i <= hz; i++)
                    for (int j = 0; j <= hu; j++)
                    {
                        var p = Side(Mathf.Lerp(za, zb, i / (float)hz), Mathf.Lerp(u0, u1, j / (float)hu), out nn);
                        pts[i, j] = p + nn * lift - hinge;
                        ids[i, j] = b.Add(pts[i, j]);
                    }
                for (int i = 0; i < hz; i++)
                    QuadFacing(b, side == 0 ? Slot.Chrome : Slot.Trim, ids[i, 0], ids[i, 1], ids[i + 1, 1], ids[i + 1, 0], pts[i, 0], pts[i, 1], pts[i + 1, 0], nn);
            }
            {
                var arm = Side((zF + zR) * 0.5f - 0.05f, 0.33f, out var an);
                b.Box(Slot.Cabin, arm - an * 0.12f - hinge, new Vector3(0.1f, 0.06f, (zF - zR) * 0.55f));
                b.Box(Slot.Seat, Side((zF + zR) * 0.5f, 0.25f, out var cn) - cn * 0.075f - hinge, new Vector3(0.012f, 0.16f, (zF - zR) * 0.6f));
            }

            // Window: the side glass of the front door with its frame (seals top and bottom, B-pillar edge, front edge).
            float zgF = Mathf.Min(zF, s.zCowl - 0.04f);
            var gz = new List<float>();
            const int gn = 12;
            for (int i = 0; i <= gn; i++) gz.Add(Mathf.Lerp(zgF, zR, i / (float)gn));
            gz.Add(zR + 0.05f); gz.Add(zgF - 0.03f);
            gz.Sort((x, y) => y.CompareTo(x));
            float[] gu = { 0f, 0.012f, 0.06f, 0.11f, 0.16f, 0.208f, C1 };
            var gIdx = new int[gz.Count, gu.Length];
            var gPts = new Vector3[gz.Count, gu.Length];
            for (int i = 0; i < gz.Count; i++)
                for (int j = 0; j < gu.Length; j++)
                {
                    var p = Cabin(s, gz[i], 1f - gu[j]);
                    var n = new Vector3(-1f, 0.15f, 0f).normalized;
                    gPts[i, j] = p + n * 0.006f - hinge;
                    gIdx[i, j] = b.Add(gPts[i, j]);
                }
            for (int i = 0; i < gz.Count - 1; i++)
                for (int j = 0; j < gu.Length - 1; j++)
                {
                    float zm = (gz[i] + gz[i + 1]) * 0.5f, um = (gu[j] + gu[j + 1]) * 0.5f;
                    bool frame = um < 0.012f || um > 0.208f || zm < zR + 0.05f || zm > zgF - 0.03f;
                    var slot = frame ? Slot.Trim : Slot.Glass;
                    // Seen from both sides when the door stands open.
                    b.Quad(slot, gIdx[i, j], gIdx[i, j + 1], gIdx[i + 1, j + 1], gIdx[i + 1, j]);
                    b.Quad(slot, gIdx[i, j], gIdx[i + 1, j], gIdx[i + 1, j + 1], gIdx[i, j + 1]);
                }
            m.door = b.ToMesh("CarDoor_" + s.kind, out m.doorSlots);

            // The opening: a dark panel just over the painted door (and its seams / handle) on the body.
            var o = new MB();
            var oi = new int[nz + 1, nu + 1];
            var opts = new Vector3[nz + 1, nu + 1];
            for (int i = 0; i <= nz; i++)
                for (int j = 0; j <= nu; j++)
                {
                    var p = Side(Mathf.Lerp(zF, zR, i / (float)nz), Mathf.Lerp(uLo, uHi, j / (float)nu), out var n);
                    opts[i, j] = p + n * 0.0068f;
                    oi[i, j] = o.Add(opts[i, j]);
                }
            for (int i = 0; i < nz; i++)
                for (int j = 0; j < nu; j++)
                    QuadFacing(o, Slot.Cabin, oi[i, j], oi[i, j + 1], oi[i + 1, j + 1], oi[i + 1, j], opts[i, j], opts[i, j + 1], opts[i + 1, j], nrm[i, j]);
            m.doorOpening = o.ToMesh("CarDoorOpening_" + s.kind, out m.doorOpeningSlots);
        }

        /// <summary>
        /// Adds quad a-b-c-d facing <paramref name="outward"/> whichever way round its corners were given
        /// (<paramref name="pa"/>, <paramref name="pb"/>, <paramref name="pd"/> are the positions of a, b and d).
        /// </summary>
        static void QuadFacing(MB b, Slot slot, int a, int bb, int c, int d, Vector3 pa, Vector3 pb, Vector3 pd, Vector3 outward)
        {
            // MB.Quad wants the corners counter-clockwise seen from outside, i.e. Cross(b - a, d - a) pointing in.
            if (Vector3.Dot(Vector3.Cross(pb - pa, pd - pa), outward) <= 0f) b.Quad(slot, a, bb, c, d);
            else b.Quad(slot, a, d, c, bb);
        }

        // ---- sample tables ----
        static readonly float[] TubHi = { 0f, 0.035f, 0.07f, 0.09f, 0.11f, 0.13f, 0.17f, 0.21f, 0.25f, 0.29f, 0.33f, 0.35f, 0.37f, 0.39f, 0.41f, 0.435f, 0.46f, 0.48f, 0.5f };
        static readonly float[] TubLo = { 0f, 0.07f, 0.13f, 0.23f, 0.33f, 0.41f, 0.5f };
        static readonly float[] CabHi = { 0f, 0.012f, 0.06f, 0.11f, 0.16f, 0.208f, 0.22f, 0.24f, 0.26f, 0.28f, 0.3f, 0.35f, 0.4f, 0.45f, 0.5f };
        static readonly float[] CabLo = { 0f, 0.22f, 0.3f, 0.4f, 0.5f };

        static List<float> FullRing(float[] half, bool closed)
        {
            var l = new List<float>(half);
            for (int i = half.Length - 2; i >= (closed ? 1 : 0); i--) l.Add(1f - half[i]);
            return l;
        }

        static List<float> TubSlices(Spec s, int n)
        {
            var z = new List<float>();
            for (int i = 0; i <= n; i++) z.Add(Mathf.Lerp(s.zNose, s.zTail, i / (float)n));
            foreach (float d in new[] { 0.012f, 0.03f, 0.06f })
            {
                z.Add(s.zNose - d);
                z.Add(s.zTail + d);
            }
            foreach (float za in new[] { s.FrontAxle, s.RearAxle })
            {
                z.Add(za + s.ArchR - 0.003f); z.Add(za + s.ArchR + 0.003f);
                z.Add(za - s.ArchR + 0.003f); z.Add(za - s.ArchR - 0.003f);
            }
            z.Sort((a, b) => b.CompareTo(a));
            for (int i = z.Count - 1; i > 0; i--) if (z[i - 1] - z[i] < 0.0015f) z.RemoveAt(i);
            return z;
        }

        static List<float> CabinSlices(Spec s, int n)
        {
            var z = new List<float>();
            for (int i = 0; i <= n; i++) z.Add(Mathf.Lerp(s.zCowl, s.zDeck, i / (float)n));
            if (n > 12)
                foreach (float e in new[] { s.bPillarZ + 0.05f, s.bPillarZ - 0.05f, s.sideGlassRearZ, s.zWT, s.zRE, s.zCowl - 0.05f, s.zDeck + 0.04f })
                    if (e < s.zCowl && e > s.zDeck) z.Add(e);
            z.Sort((a, b) => b.CompareTo(a));
            for (int i = z.Count - 1; i > 0; i--) if (z[i - 1] - z[i] < 0.004f) z.RemoveAt(i);
            return z;
        }

        static Slot TubSlot(Spec s, float z, float u)
        {
            float uh = u > 0.5f ? 1f - u : u;
            if (uh < U1) return Slot.Under;
            if (uh < U2) return s.cladding ? Slot.Trim : Slot.Under;
            if (s.cladding && uh < 0.19f) return Slot.Trim;
            if (s.bed && uh > 0.415f && z < s.zDeck - 0.06f && z > s.zTail + 0.12f) return Slot.Trim;   // tonneau cover
            return Slot.Paint;
        }

        static Slot CabinSlot(Spec s, float z, float u)
        {
            float uh = u > 0.5f ? 1f - u : u;
            if (uh >= C2)
            {
                if (z > s.zWT - 0.01f) return z < s.zCowl - 0.025f ? Slot.Glass : Slot.Trim;          // windshield
                if (z < s.zRE + 0.01f) return z > s.zDeck + 0.03f && uh >= 0.32f ? Slot.Glass : Slot.Paint; // backlight
                return Slot.Roof;
            }
            if (uh >= C1) return Slot.Paint;                                                             // A-pillars / roof rails
            // side windows
            bool inGlassZ = z < s.zCowl - 0.04f && z > s.sideGlassRearZ;
            if (!inGlassZ) return Slot.Paint;
            if (uh < 0.012f || uh > 0.208f) return Slot.Trim;                                            // seals / frame
            if (Mathf.Abs(z - s.bPillarZ) < 0.05f) return Slot.Trim;                                     // B-pillar
            return Slot.Glass;
        }

        static Mesh BuildBody(Spec s, bool hi, out Slot[] slots, bool film = false)
        {
            var b = new MB();

            // ---- lower body (tub) ----
            var zs = TubSlices(s, hi ? 84 : 18);
            if (film) AddSlices(zs, HoleFrontZ(s), HoleRearZ(s));   // the open cabin's edges fall on slices
            var ring = FullRing(hi ? TubHi : TubLo, true);
            int nr = ring.Count;
            var idx = new int[zs.Count, nr];
            for (int i = 0; i < zs.Count; i++)
                for (int j = 0; j < nr; j++)
                    idx[i, j] = b.Add(Tub(s, zs[i], ring[j]), new Vector2(ring[j], zs[i] / s.L));
            for (int i = 0; i < zs.Count - 1; i++)
                for (int j = 0; j < nr; j++)
                {
                    int jn = (j + 1) % nr;
                    float um = j == nr - 1 ? (ring[j] + 1f) * 0.5f : (ring[j] + ring[jn]) * 0.5f;
                    if (film && InHole(s, (zs[i] + zs[i + 1]) * 0.5f, um)) continue;   // the film car's cabin is open below the windows
                    b.Quad(TubSlot(s, (zs[i] + zs[i + 1]) * 0.5f, um), idx[i, j], idx[i, jn], idx[i + 1, jn], idx[i + 1, j]);
                }
            // End caps (own vertices = crisp edge)
            for (int end = 0; end < 2; end++)
            {
                float z = end == 0 ? zs[0] : zs[zs.Count - 1];
                var c = Vector3.zero;
                var pts = new int[nr];
                for (int j = 0; j < nr; j++) { var p = Tub(s, z, ring[j]); c += p; pts[j] = b.Add(p); }
                c /= nr;
                int ci = b.Add(c);
                for (int j = 0; j < nr; j++)
                {
                    int jn = (j + 1) % nr;
                    if (end == 0) b.Tri(Slot.Paint, ci, pts[jn], pts[j]); else b.Tri(Slot.Paint, ci, pts[j], pts[jn]);
                }
            }

            // ---- greenhouse ----
            var cz = CabinSlices(s, hi ? 48 : 8);
            var cring = FullRing(hi ? CabHi : CabLo, false);
            int nc = cring.Count;
            var cidx = new int[cz.Count, nc];
            for (int i = 0; i < cz.Count; i++)
                for (int j = 0; j < nc; j++)
                    cidx[i, j] = b.Add(Cabin(s, cz[i], cring[j]), new Vector2(cring[j], cz[i] / s.L));
            for (int i = 0; i < cz.Count - 1; i++)
                for (int j = 0; j < nc - 1; j++)
                {
                    float zm = (cz[i] + cz[i + 1]) * 0.5f, um = (cring[j] + cring[j + 1]) * 0.5f;
                    var slot = hi ? CabinSlot(s, zm, um) : LowCabinSlot(s, zm, um);
                    b.Quad(slot, cidx[i, j], cidx[i, j + 1], cidx[i + 1, j + 1], cidx[i + 1, j]);
                }

            // ---- fascias ----
            Fascia(b, s, true, hi);
            Fascia(b, s, false, hi);

            if (hi)
            {
                Details(b, s);
                Interior(b, s, film);
                if (film) FilmInterior(b, s);
            }
            else
            {
                // Wheels baked into the far LOD.
                for (int w = 0; w < 4; w++)
                {
                    var c = new Vector3(w % 2 == 0 ? -s.WheelX : s.WheelX, s.R, w < 2 ? s.FrontAxle : s.RearAxle);
                    SimpleWheel(b, c, w % 2 == 0 ? -1 : 1, s.R, s.tireW, s.RimR);
                }
            }
            return b.ToMesh((film ? "CarFilm_" : hi ? "Car_" : "CarLOD_") + s.kind, out slots);
        }

        static Slot LowCabinSlot(Spec s, float z, float u)
        {
            float uh = u > 0.5f ? 1f - u : u;
            if (uh >= C2) return z > s.zWT - 0.01f || z < s.zRE + 0.01f ? Slot.Glass : Slot.Roof;
            if (uh >= C1) return Slot.Paint;
            return z < s.zCowl - 0.04f && z > s.sideGlassRearZ ? Slot.Glass : Slot.Paint;
        }

        /// <summary>A strip that follows the tub surface (lights, seams, handles), lifted off it a little. Mirrored when <paramref name="both"/>.</summary>
        static void Patch(MB b, Spec s, Slot slot, float zA, float zB, float u0, float u1, float lift, int nz, int nu, bool both = true)
        {
            for (int side = 0; side < (both ? 2 : 1); side++)
            {
                float a0 = side == 0 ? u0 : 1f - u1, a1 = side == 0 ? u1 : 1f - u0;
                var ids = new int[nz + 1, nu + 1];
                for (int i = 0; i <= nz; i++)
                    for (int j = 0; j <= nu; j++)
                    {
                        float z = Mathf.Lerp(zA, zB, i / (float)nz), u = Mathf.Lerp(a0, a1, j / (float)nu);
                        var p = Tub(s, z, u);
                        var e = Tub(s, z, u + 0.004f) - Tub(s, z, u - 0.004f);                 // along the ring
                        var f = Tub(s, z - 0.004f, u) - Tub(s, z + 0.004f, u);                 // toward the rear
                        var n = Vector3.Cross(f, e).normalized;
                        if (Vector3.Dot(n, p - new Vector3(0f, (BottomY(s, z) + TopY(s, z)) * 0.5f, z)) < 0f) n = -n;
                        ids[i, j] = b.Add(p + n * lift);
                    }
                for (int i = 0; i < nz; i++)
                    for (int j = 0; j < nu; j++)
                        b.Quad(slot, ids[i, j], ids[i, j + 1], ids[i + 1, j + 1], ids[i + 1, j]);
            }
        }

        /// <summary>Grille, intakes, lamps and plate on the flat front / rear faces, plus the lamps wrapping round the corners.</summary>
        static void Fascia(MB b, Spec s, bool front, bool hi)
        {
            float z = front ? s.zNose : s.zTail;
            float zo = z + (front ? 0.004f : -0.004f);
            float bt = BottomY(s, z), tp = TopY(s, z), h = tp - bt;
            float hw = HalfW(s, z) - 0.045f;
            // Quad on the face, corners given in face space (x0 < x1, y0 < y1).
            void Q(Slot slot, float x0, float x1, float y0, float y1)
            {
                if (front) b.FlatQuad(slot, new Vector3(x1, y0, zo), new Vector3(x0, y0, zo), new Vector3(x0, y1, zo), new Vector3(x1, y1, zo));
                else b.FlatQuad(slot, new Vector3(x0, y0, zo), new Vector3(x1, y0, zo), new Vector3(x1, y1, zo), new Vector3(x0, y1, zo));
            }
            if (front)
            {
                float lampIn = Mathf.Min(hw - 0.06f, s.W * 0.19f);
                Q(Slot.Head, lampIn, hw, bt + h * 0.66f, bt + h * 0.88f);
                Q(Slot.Head, -hw, -lampIn, bt + h * 0.66f, bt + h * 0.88f);
                float gw = lampIn - 0.04f;
                Q(Slot.Grille, -gw, gw, bt + h * 0.46f, bt + h * 0.84f);
                if (hi)
                {
                    // chrome surround on the grille
                    Q(Slot.Chrome, -gw - 0.015f, gw + 0.015f, bt + h * 0.84f, bt + h * 0.84f + 0.015f);
                    Q(Slot.Chrome, -gw - 0.015f, gw + 0.015f, bt + h * 0.46f - 0.015f, bt + h * 0.46f);
                    Q(Slot.Grille, -hw + 0.05f, hw - 0.05f, bt + h * 0.08f, bt + h * 0.3f);
                    float plateH = Mathf.Min(0.11f, h * 0.13f);
                    Q(Slot.Plate, -0.26f, 0.26f, bt + h * 0.315f, bt + h * 0.315f + plateH);
                    Q(Slot.Indicator, lampIn - 0.0f, hw, bt + h * 0.6f, bt + h * 0.65f);
                    Q(Slot.Indicator, -hw, -lampIn, bt + h * 0.6f, bt + h * 0.65f);
                    // lamps wrap round the front corners
                    Patch(b, s, Slot.Head, s.zNose - 0.004f, s.zNose - s.cornerR * 0.95f, 0.275f, 0.325f, 0.004f, 5, 2);
                }
            }
            else
            {
                float lampIn = Mathf.Min(hw - 0.07f, s.W * 0.21f);
                float ly0 = s.cargo || s.bed ? bt + h * 0.4f : bt + h * 0.66f, ly1 = s.cargo || s.bed ? bt + h * 0.92f : bt + h * 0.9f;
                if (s.cargo || s.bed)
                {
                    // vertical tail lamps on the rear pillars
                    Q(Slot.Tail, hw - 0.12f, hw, ly0, ly1);
                    Q(Slot.Tail, -hw, -hw + 0.12f, ly0, ly1);
                }
                else
                {
                    Q(Slot.Tail, lampIn, hw, ly0, ly1);
                    Q(Slot.Tail, -hw, -lampIn, ly0, ly1);
                }
                if (hi)
                {
                    Q(Slot.Trim, -0.3f, 0.3f, bt + h * 0.38f - 0.015f, bt + h * 0.38f + 0.145f);
                    Q(Slot.Plate, -0.26f, 0.26f, bt + h * 0.38f, bt + h * 0.38f + 0.12f);
                    Q(Slot.Trim, -hw + 0.04f, hw - 0.04f, bt + h * 0.03f, bt + h * 0.2f);
                    if (!s.cargo && !s.bed)
                    {
                        Patch(b, s, Slot.Tail, s.zTail + s.tailCornerR * 0.95f, s.zTail + 0.004f, 0.262f, 0.322f, 0.004f, 4, 2);
                        Q(Slot.Chrome, -lampIn + 0.03f, lampIn - 0.03f, ly1 - 0.03f, ly1 - 0.015f);   // trunk trim strip
                    }
                    else if (s.cargo)
                    {
                        // rear door split line
                        Q(Slot.Trim, -0.006f, 0.006f, bt + h * 0.22f, s.yRoof - 0.1f);
                    }
                }
            }
        }

        // =====================================================================================
        //  Interior (seen through the glass): seats, dashboard, steering column; seat positions
        // =====================================================================================

        static float EyeZ(Spec s) => Mathf.Lerp(s.zWT, s.bPillarZ, 0.85f);
        static bool HasRearSeats(Spec s) => !s.bed && !s.cargo;
        static float RearSeatZ(Spec s) => EyeZ(s) + 0.18f - (s.fourDoors ? 0.86f : 0.76f);

        static float DashRearZ(Spec s)
        {
            float rise = s.yRoof - s.yBelt;
            float front = s.zCowl - 0.13f * (s.zCowl - s.zWT) / Mathf.Max(0.1f, rise) - 0.03f;
            return front - 0.28f;
        }

        static Vector3 WheelCentre(Spec s) => new Vector3(-0.36f, s.yBelt - 0.05f, Mathf.Min(EyeZ(s) + 0.5f, DashRearZ(s) - 0.06f));
        static readonly Vector3 ColumnDir = new Vector3(0f, -0.4067f, 0.9135f);   // 24 degrees down from level

        static void Layout(Spec s, Model m)
        {
            float yB = s.yBelt;
            float hipY = yB - 0.42f, hipZ = EyeZ(s) + 0.18f;
            var seats = new List<Vector3> { new Vector3(-0.36f, hipY, hipZ), new Vector3(0.36f, hipY, hipZ) };
            if (HasRearSeats(s))
            {
                float rz = RearSeatZ(s);
                seats.Add(new Vector3(-0.36f, hipY + 0.02f, rz));
                seats.Add(new Vector3(0.36f, hipY + 0.02f, rz));
            }
            m.seats = seats.ToArray();
            m.steeringRadius = 0.175f;
            m.wheelCenter = WheelCentre(s);
            m.wheelRotation = Quaternion.LookRotation(ColumnDir, Vector3.Cross(ColumnDir, Vector3.right));
        }

        static void Interior(MB b, Spec s, bool film = false)
        {
            float yB = s.yBelt;
            float zF = s.zCowl - 0.05f, zR = (s.bed || s.cargo ? s.zRE : s.zDeck) + 0.06f;
            // Dark cabin floor over the painted tub top (door cards / seat cushions as seen from outside). The film
            // car keeps it only in front of and behind its open cabin (under the dash, the parcel shelf).
            void Floor(float za, float zb, int n)
            {
                for (int i = 0; i < n; i++)
                {
                    float z0 = Mathf.Lerp(za, zb, i / (float)n), z1 = Mathf.Lerp(za, zb, (i + 1) / (float)n);
                    float w0 = TubTopHalf(s, z0) * 0.97f - 0.02f, w1 = TubTopHalf(s, z1) * 0.97f - 0.02f;
                    float y = yB + 0.028f;
                    b.FlatQuad(Slot.Cabin, new Vector3(-w0, y, z0), new Vector3(-w1, y, z1), new Vector3(w1, y, z1), new Vector3(w0, y, z0));   // CCW from above
                }
            }
            if (!film) Floor(zF, zR, 8);
            else
            {
                if (zF > HoleFrontZ(s)) Floor(zF, HoleFrontZ(s), 3);
                float shelf = ShelfFrontZ(s);
                if (shelf > zR) Floor(shelf, zR, 4);
            }

            // Dashboard with gauge hood and centre screen.
            float dashR = DashRearZ(s), dashF = dashR + 0.28f;
            float hwD = TubTopHalf(s, dashR) * 0.9f;
            b.Box(Slot.Cabin, new Vector3(0f, yB + 0.06f, (dashF + dashR) * 0.5f), new Vector3(hwD * 2f, 0.1f, dashF - dashR));
            b.Box(Slot.Cabin, new Vector3(0f, yB + 0.1f, dashR + 0.06f), new Vector3(hwD * 2f - 0.04f, 0.035f, 0.14f), Quaternion.Euler(-8f, 0f, 0f));
            b.Box(Slot.Cabin, new Vector3(-0.36f, yB + 0.135f, dashR + 0.05f), new Vector3(0.32f, 0.05f, 0.12f), Quaternion.Euler(-12f, 0f, 0f));
            b.Box(Slot.Screen, new Vector3(-0.36f, yB + 0.122f, dashR - 0.003f), new Vector3(0.26f, 0.05f, 0.004f), Quaternion.Euler(-18f, 0f, 0f));
            b.Box(Slot.Screen, new Vector3(0.02f, yB + 0.128f, dashR + 0.004f), new Vector3(0.2f, 0.11f, 0.008f), Quaternion.Euler(-22f, 0f, 0f));
            // Steering column.
            var wc = WheelCentre(s);
            b.Box(Slot.Cabin, wc + ColumnDir * 0.13f, new Vector3(0.07f, 0.07f, 0.2f), Quaternion.LookRotation(ColumnDir));
            // Headliner: the roof seen from inside (the shell is one-sided, so from a seat you'd look straight up
            // through it, at the sky or the underside of a taxi sign).
            {
                float zA = s.zWT - 0.04f, zB = s.zRE + 0.04f;
                if (zA > zB + 0.1f)
                {
                    const int m = 8;
                    for (int i = 0; i < m; i++)
                    {
                        float z0 = Mathf.Lerp(zA, zB, i / (float)m), z1 = Mathf.Lerp(zA, zB, (i + 1) / (float)m);
                        float w0 = Mathf.Min(TubTopHalf(s, z0) * 0.985f, s.W * 0.5f * s.tumble) * 0.97f;
                        float w1 = Mathf.Min(TubTopHalf(s, z1) * 0.985f, s.W * 0.5f * s.tumble) * 0.97f;
                        float y0 = RoofY(s, z0) - 0.03f, y1 = RoofY(s, z1) - 0.03f;
                        // Reverse of the floor's winding: faces down, into the cabin.
                        b.FlatQuad(Slot.Cabin, new Vector3(w0, y0, z0), new Vector3(w1, y1, z1), new Vector3(-w1, y1, z1), new Vector3(-w0, y0, z0));
                    }
                }
            }
            // Rear-view mirror.
            b.Box(Slot.Cabin, new Vector3(0f, s.yRoof - 0.11f, s.zWT - 0.12f), new Vector3(0.22f, 0.06f, 0.025f), Quaternion.Euler(10f, 0f, 0f));
            b.Box(Slot.Cabin, new Vector3(0f, s.yRoof - 0.06f, s.zWT - 0.1f), new Vector3(0.02f, 0.06f, 0.02f));

            // Seats: backs and headrests (the cushions are below the window line).
            float hipY = yB - 0.42f, hipZ = EyeZ(s) + 0.18f;
            SeatBack(b, s, -0.36f, 0.5f, hipY, hipZ, 18f, false);
            SeatBack(b, s, 0.36f, 0.5f, hipY, hipZ, 18f, false);
            if (HasRearSeats(s))
            {
                float rz = RearSeatZ(s);
                SeatBack(b, s, 0f, Mathf.Min(1.3f, TubTopHalf(s, rz) * 1.8f), hipY + 0.02f, rz, 22f, true);
            }
            // Centre console between the front seats (the film car builds a full one down to the floor).
            if (!film) b.Box(Slot.Cabin, new Vector3(0f, yB - 0.02f, (dashR + hipZ) * 0.5f), new Vector3(0.18f, 0.1f, Mathf.Max(0.2f, dashR - hipZ + 0.1f)));
        }

        static void SeatBack(MB b, Spec s, float x, float width, float hy, float hz, float recline, bool bench)
        {
            float rad = recline * Mathf.Deg2Rad;
            var up = new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad));
            var rot = Quaternion.LookRotation(Vector3.Cross(Vector3.right, up), up);
            var hip = new Vector3(x, hy, hz - 0.12f);
            float roof = RoofY(s, hz - 0.3f);
            float len = Mathf.Clamp((roof - 0.2f - hy) / Mathf.Max(0.5f, up.y), 0.4f, 0.64f);
            b.Box(Slot.Seat, hip + up * (len * 0.5f + 0.02f) + rot * new Vector3(0f, 0f, -0.04f), new Vector3(width, len, 0.11f), rot);
            if (!bench)
                for (int k = -1; k <= 1; k += 2)
                    b.Box(Slot.Seat, hip + up * (len * 0.45f) + rot * new Vector3(k * (width * 0.5f - 0.03f), 0f, 0f), new Vector3(0.07f, len * 0.8f, 0.14f), rot);
            float headTop = Mathf.Min(hip.y + up.y * (len + 0.2f), RoofY(s, hz - 0.25f) - 0.05f);
            float along = (headTop - 0.085f - hip.y) / Mathf.Max(0.3f, up.y);
            foreach (float cx in bench ? new[] { -0.36f, 0.36f } : new[] { 0f })
            {
                var c = new Vector3(cx, 0f, 0f);
                b.Box(Slot.Seat, hip + c + up * along + rot * new Vector3(0f, 0f, -0.05f), new Vector3(0.25f, 0.15f, 0.09f), rot);
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Slot.Chrome, hip + c + up * (along - 0.1f) + rot * new Vector3(side * 0.07f, 0f, -0.05f), new Vector3(0.012f, 0.06f, 0.012f), rot);
            }
        }

        /// <summary>Steering wheel (separate so it turns): rim, three spokes and a hub. Its Z axis points along the column.</summary>
        static Mesh BuildSteeringWheel(float radius, out Slot[] slots)
        {
            var b = new MB();
            const int seg = 28, sides = 8;
            const float tube = 0.017f;
            var ids = new int[seg + 1, sides + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int k = 0; k <= sides; k++)
                {
                    float t = k / (float)sides * Mathf.PI * 2f;
                    var nrm = dir * Mathf.Cos(t) + Vector3.forward * Mathf.Sin(t);
                    ids[i, k] = b.Add(dir * radius + nrm * tube, new Vector2(i / (float)seg, k / (float)sides));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int k = 0; k < sides; k++)
                    b.Quad(Slot.Cabin, ids[i, k], ids[i, k + 1], ids[i + 1, k + 1], ids[i + 1, k]);
            foreach (float deg in new[] { 0f, 180f, 270f })
            {
                var d = Quaternion.Euler(0f, 0f, deg) * Vector3.right;
                b.Box(Slot.Cabin, d * radius * 0.5f + Vector3.forward * 0.012f, new Vector3(radius * 0.95f, 0.035f, 0.014f), Quaternion.Euler(0f, 0f, deg));
            }
            b.Box(Slot.Cabin, new Vector3(0f, 0f, 0.02f), new Vector3(0.11f, 0.09f, 0.045f));
            b.Box(Slot.Chrome, new Vector3(0f, 0f, -0.0035f), new Vector3(0.03f, 0.02f, 0.003f));
            return b.ToMesh("SteeringWheel", out slots);
        }


        static void Details(MB b, Spec s)
        {
            // Door seams and handles.
            var seams = new List<float> { s.zCowl - 0.05f, s.bPillarZ };
            float rearDoorEnd = s.RearAxle + s.ArchR + 0.06f;
            if (s.fourDoors && !s.cargo) seams.Add(rearDoorEnd);
            if (s.cargo) seams.Add(s.bPillarZ - 1.1f);   // sliding side door
            foreach (float zs in seams)
                if (zs < s.zCowl && zs > s.zTail + 0.3f)
                    Patch(b, s, Slot.Trim, zs + 0.004f, zs - 0.004f, U2 + 0.02f, U3 + 0.004f, 0.0015f, 1, 4);
            Patch(b, s, Slot.Chrome, s.bPillarZ + 0.24f, s.bPillarZ + 0.09f, 0.305f, 0.318f, 0.006f, 2, 1);
            if (s.fourDoors && !s.cargo) Patch(b, s, Slot.Chrome, rearDoorEnd + 0.24f, rearDoorEnd + 0.09f, 0.305f, 0.318f, 0.006f, 2, 1);

            // Hood and trunk shut lines.
            float hoodFront = s.zNose - 0.13f;
            Patch(b, s, Slot.Trim, hoodFront, s.zCowl + 0.02f, U4 - 0.006f, U4 + 0.002f, 0.0015f, 8, 1);
            Patch(b, s, Slot.Trim, hoodFront + 0.004f, hoodFront - 0.004f, U4, 0.5f, 0.0015f, 1, 4);
            if (!s.cargo && !s.bed && s.zDeck - s.zTail > 0.3f)
            {
                float trunkRear = s.zTail + 0.1f;
                Patch(b, s, Slot.Trim, s.zDeck - 0.02f, trunkRear, U4 - 0.006f, U4 + 0.002f, 0.0015f, 4, 1);
            }
            // Side indicator repeaters on the front fenders.
            float zi = s.FrontAxle - s.ArchR - 0.12f;
            Patch(b, s, Slot.Indicator, zi + 0.05f, zi - 0.05f, 0.27f, 0.285f, 0.004f, 1, 1);

            // Side mirrors, on the doors at the front corner of the side glass.
            float mz = s.zCowl - 0.26f;
            float sideX = Tub(s, mz, U3).x;                      // body side just under the shoulder
            for (int side = -1; side <= 1; side += 2)
            {
                var yaw = Quaternion.Euler(0f, side * 6f, 0f);
                b.Box(Slot.Trim, new Vector3(side * (sideX - 0.02f), s.yBelt + 0.02f, mz), new Vector3(0.06f, 0.1f, 0.16f));
                b.Box(Slot.Trim, new Vector3(side * (sideX + 0.06f), s.yBelt + 0.07f, mz - 0.01f), new Vector3(0.12f, 0.04f, 0.06f), yaw);
                b.Box(Slot.Paint, new Vector3(side * (sideX + 0.15f), s.yBelt + 0.1f, mz - 0.01f), new Vector3(0.2f, 0.13f, 0.1f), yaw);
                b.Box(Slot.Glass, new Vector3(side * (sideX + 0.15f), s.yBelt + 0.1f, mz - 0.063f), new Vector3(0.17f, 0.1f, 0.006f), yaw);
            }

            // Roof rails, taxi sign, pickup bed rails, wipers.
            float roofMid = (s.zWT + s.zRE) * 0.5f;
            if (s.roofRails)
                for (int side = -1; side <= 1; side += 2)
                {
                    float rx = side * s.W * s.tumble * 0.4f, len = (s.zWT - s.zRE) * 0.78f;
                    b.Box(Slot.Trim, new Vector3(rx, s.yRoof + 0.045f, roofMid), new Vector3(0.04f, 0.035f, len));
                    foreach (float fz in new[] { roofMid + len * 0.46f, roofMid - len * 0.46f })
                        b.Box(Slot.Trim, new Vector3(rx, s.yRoof + 0.02f, fz), new Vector3(0.05f, 0.05f, 0.08f));
                }
            if (s.taxiSign)
            {
                b.Box(Slot.Trim, new Vector3(0f, s.yRoof + 0.035f, roofMid), new Vector3(0.6f, 0.04f, 0.22f));
                b.Box(Slot.Sign, new Vector3(0f, s.yRoof + 0.15f, roofMid), new Vector3(0.72f, 0.2f, 0.26f));
            }
            if (s.bed)
            {
                float bz0 = s.zDeck - 0.06f, bz1 = s.zTail + 0.04f;
                float bw = HalfW(s, (bz0 + bz1) * 0.5f);
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Slot.Trim, new Vector3(side * (bw - 0.06f), s.yBelt + 0.03f, (bz0 + bz1) * 0.5f), new Vector3(0.08f, 0.05f, bz0 - bz1));
                b.Box(Slot.Trim, new Vector3(0f, s.yBelt + 0.03f, bz1 + 0.04f), new Vector3(bw * 2f - 0.1f, 0.05f, 0.08f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var wz = s.zCowl - 0.06f;
                var wp = new Vector3(side * s.W * 0.18f, TopY(s, wz) + 0.03f, wz);
                b.Box(Slot.Trim, wp, new Vector3(0.62f, 0.018f, 0.025f), Quaternion.Euler(0f, side * -6f, 0f));
            }
            // Exhaust tip.
            b.Box(Slot.Chrome, new Vector3(s.W * 0.28f, BottomY(s, s.zTail) + 0.05f, s.zTail + 0.05f), new Vector3(0.08f, 0.07f, 0.16f));
        }

        // =====================================================================================
        //  Wheels
        // =====================================================================================

        static Mesh BuildWheel(Spec s, out Slot[] slots)
        {
            var b = new MB();
            float R = s.R, w = s.tireW, rr = s.RimR;
            const int seg = 28;
            // Tyre profile (radius, x) from the outer bead over the tread to the inner bead.
            var prof = new List<Vector2>
            {
                new Vector2(rr + 0.01f, 0.44f * w), new Vector2(rr + 0.035f, 0.5f * w),
                new Vector2(Mathf.Lerp(rr, R, 0.55f), 0.53f * w), new Vector2(R * 0.975f, 0.5f * w),
                new Vector2(R, 0.42f * w), new Vector2(R, 0f), new Vector2(R, -0.42f * w), new Vector2(R * 0.975f, -0.5f * w),
                new Vector2(Mathf.Lerp(rr, R, 0.55f), -0.53f * w), new Vector2(rr + 0.035f, -0.5f * w), new Vector2(rr + 0.01f, -0.44f * w),
            };
            var ids = new int[prof.Count, seg];
            for (int k = 0; k < prof.Count; k++)
                for (int a = 0; a < seg; a++)
                {
                    float ang = a * Mathf.PI * 2f / seg;
                    ids[k, a] = b.Add(new Vector3(prof[k].y, Mathf.Sin(ang) * prof[k].x, Mathf.Cos(ang) * prof[k].x), new Vector2(k / (float)prof.Count, a / (float)seg));
                }
            for (int k = 0; k < prof.Count - 1; k++)
                for (int a = 0; a < seg; a++)
                {
                    int an = (a + 1) % seg;
                    b.Quad(Slot.Tire, ids[k, a], ids[k + 1, a], ids[k + 1, an], ids[k, an]);
                }

            float xFace = 0.4f * w;
            // Rim lip (annulus) on the outer face.
            Ring(b, Slot.Rim, xFace + 0.012f, rr - 0.03f, rr + 0.012f, seg, true);
            // Barrel seen through the spokes (faces inward).
            var bar = new int[2, seg];
            for (int a = 0; a < seg; a++)
            {
                float ang = a * Mathf.PI * 2f / seg;
                var o = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang)) * (rr - 0.028f);
                bar[0, a] = b.Add(new Vector3(xFace + 0.012f, o.y, o.z));
                bar[1, a] = b.Add(new Vector3(-0.3f * w, o.y, o.z));
            }
            for (int a = 0; a < seg; a++)
            {
                int an = (a + 1) % seg;
                b.Quad(Slot.Barrel, bar[0, a], bar[0, an], bar[1, an], bar[1, a]);
            }
            // Brake disc behind the spokes, and a caliper.
            Disc(b, Slot.Disc, -0.02f * w, rr * 0.8f, seg);
            b.Box(Slot.Barrel, new Vector3(0.02f * w, rr * 0.55f, -rr * 0.35f), new Vector3(0.05f, rr * 0.4f, rr * 0.25f), Quaternion.Euler(-30f, 0f, 0f));
            // Spokes (5, or 6 twin-spokes on the bigger wheels) and the hub.
            int spokes = s.R > 0.37f ? 6 : 5;
            for (int i = 0; i < spokes; i++)
            {
                float deg = i * 360f / spokes;
                var rot = Quaternion.AngleAxis(deg, Vector3.right);
                float len = rr - 0.045f, mid = 0.045f + len * 0.5f;
                b.Box(Slot.Rim, rot * new Vector3(xFace - 0.005f, mid, 0f), new Vector3(0.035f, len, rr * 0.2f), rot);
            }
            Disc(b, Slot.Rim, xFace + 0.012f, 0.075f, 12);
            Disc(b, Slot.Chrome, xFace + 0.02f, 0.03f, 8);
            return b.ToMesh("CarWheel_" + s.kind, out slots);
        }

        /// <summary>Disc facing +X at <paramref name="x"/>.</summary>
        static void Disc(MB b, Slot slot, float x, float r, int seg)
        {
            int c = b.Add(new Vector3(x, 0f, 0f));
            var ring = new int[seg];
            for (int a = 0; a < seg; a++)
            {
                float ang = a * Mathf.PI * 2f / seg;
                ring[a] = b.Add(new Vector3(x, Mathf.Sin(ang) * r, Mathf.Cos(ang) * r));
            }
            for (int a = 0; a < seg; a++) b.Tri(slot, c, ring[a], ring[(a + 1) % seg]);
        }

        /// <summary>Flat annulus facing +X (or -X).</summary>
        static void Ring(MB b, Slot slot, float x, float r0, float r1, int seg, bool facePlusX)
        {
            var inner = new int[seg];
            var outer = new int[seg];
            for (int a = 0; a < seg; a++)
            {
                float ang = a * Mathf.PI * 2f / seg;
                var d = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang));
                inner[a] = b.Add(new Vector3(x, 0f, 0f) + d * r0);
                outer[a] = b.Add(new Vector3(x, 0f, 0f) + d * r1);
            }
            for (int a = 0; a < seg; a++)
            {
                int an = (a + 1) % seg;
                if (facePlusX) b.Quad(slot, inner[a], outer[a], outer[an], inner[an]);
                else b.Quad(slot, inner[a], inner[an], outer[an], outer[a]);
            }
        }

        /// <summary>Low-detail wheel baked into the far LOD body (side = -1 left, +1 right).</summary>
        static void SimpleWheel(MB b, Vector3 c, int side, float R, float w, float rr)
        {
            const int seg = 10;
            var o = new int[seg];
            var i = new int[seg];
            for (int a = 0; a < seg; a++)
            {
                float ang = a * Mathf.PI * 2f / seg;
                var d = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang)) * R;
                o[a] = b.Add(c + new Vector3(side * w * 0.5f, d.y, d.z));
                i[a] = b.Add(c + new Vector3(-side * w * 0.5f, d.y, d.z));
            }
            for (int a = 0; a < seg; a++)
            {
                int an = (a + 1) % seg;
                if (side > 0) b.Quad(Slot.Tire, o[a], i[a], i[an], o[an]);
                else b.Quad(Slot.Tire, i[a], o[a], o[an], i[an]);
            }
            int ci = b.Add(c + new Vector3(side * w * 0.5f, 0f, 0f));
            var rim = new int[seg];
            for (int a = 0; a < seg; a++)
            {
                float ang = a * Mathf.PI * 2f / seg;
                rim[a] = b.Add(c + new Vector3(side * w * 0.5f, Mathf.Sin(ang) * rr, Mathf.Cos(ang) * rr));
            }
            for (int a = 0; a < seg; a++)
            {
                int an = (a + 1) % seg;
                if (side > 0) b.Tri(Slot.Rim, ci, rim[a], rim[an]); else b.Tri(Slot.Rim, ci, rim[an], rim[a]);
            }
        }

        // =====================================================================================
        //  Ground effects
        // =====================================================================================

        static Mesh BuildShadow(Spec s)
        {
            var b = new MB();
            float hx = s.W * 0.5f + 0.22f, hz = s.L * 0.5f + 0.25f, y = 0.018f;
            int a = b.Add(new Vector3(-hx, y, -hz), new Vector2(0, 0)), c = b.Add(new Vector3(hx, y, -hz), new Vector2(1, 0));
            int d = b.Add(new Vector3(hx, y, hz), new Vector2(1, 1)), e = b.Add(new Vector3(-hx, y, hz), new Vector2(0, 1));
            b.Quad(Slot.Under, a, c, d, e);
            var m = b.ToMesh("CarShadow_" + s.kind, out _, false);
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            return m;
        }

        static Mesh BuildPool(Spec s)
        {
            var b = new MB();
            float z0 = s.zNose + 0.2f, z1 = s.zNose + 11f, y = 0.025f;
            // The texture's bright centre sits a few metres ahead of the bumper and fades out on every side.
            int a = b.Add(new Vector3(-1.0f, y, z0), new Vector2(0f, 0.22f)), c = b.Add(new Vector3(1.0f, y, z0), new Vector2(1f, 0.22f));
            int d = b.Add(new Vector3(3.6f, y, z1), new Vector2(1f, 1f)), e = b.Add(new Vector3(-3.6f, y, z1), new Vector2(0f, 1f));
            b.Quad(Slot.Head, a, c, d, e);
            var m = b.ToMesh("CarLightPool_" + s.kind, out _, false);
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            return m;
        }
    }
}
