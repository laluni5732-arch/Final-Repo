using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD
{
    /// <summary>Material slots of the item models (one submesh each).</summary>
    public enum ItemSlot { Polymer, Metal, Steel, Rubber, Bore, Panel, Glow, Lens, White, Brass, Shell, Screen, Cloth, Strap, LensClear, Reticle }

    /// <summary>How an item is held (decides where it sits in first person and in other players' hands).</summary>
    public enum HoldStyle { Pistol, Rifle, Shotgun, Blade, Injector, Case, Tablet, Small, Bag }

    public enum GripKind { Rod, Palm }

    /// <summary>
    /// Where a hand goes on an item. Rod: the fist closes round a handle (<see cref="axis"/> runs along it towards
    /// the thumb). Palm: the palm lies flat on a surface (<see cref="axis"/> = wrist → fingers).
    /// <see cref="back"/> is the way the back of the hand faces. Positions / directions are in item space.
    /// </summary>
    public struct HandGrip
    {
        public bool valid;
        public GripKind kind;
        public Vector3 point, axis, back;
        /// <summary>Finger curl (0 open, 1 fist), index finger curl (trigger finger) and thumb wrap.</summary>
        public float fingers, index, thumb;

        public static HandGrip Rod(Vector3 point, Vector3 thumbAxis, Vector3 back, float fingers = 0.92f, float index = -1f, float thumb = 0.8f) =>
            new HandGrip { valid = true, kind = GripKind.Rod, point = point, axis = thumbAxis.normalized, back = back.normalized, fingers = fingers, index = index < 0f ? fingers : index, thumb = thumb };

        public static HandGrip Palm(Vector3 point, Vector3 fingerDir, Vector3 back, float fingers = 0.3f, float thumb = 0.35f) =>
            new HandGrip { valid = true, kind = GripKind.Palm, point = point, axis = fingerDir.normalized, back = back.normalized, fingers = fingers, index = fingers, thumb = thumb };

        /// <summary>The same grip in world space (through <paramref name="t"/>).</summary>
        public HandGrip World(Transform t)
        {
            var g = this;
            g.point = t.TransformPoint(point);
            g.axis = t.TransformDirection(axis);
            g.back = t.TransformDirection(back);
            return g;
        }
    }

    /// <summary>One item's shape: meshes (body + moving slide / pump + magazine), grips and key points.</summary>
    public sealed class ItemModel
    {
        public HoldStyle style;
        public Mesh body, slide, mag;
        public int[] bodySlots, slideSlots, magSlots;
        /// <summary>Slide / pump offset when fully back.</summary>
        public Vector3 slideTravel;
        /// <summary>The left hand rides on the slide part (pump-action forend).</summary>
        public bool pumpAction;
        /// <summary>Direction the magazine leaves the gun in.</summary>
        public Vector3 magEject;
        /// <summary>Left hand on the magazine while changing it (magazine space = item space at rest).</summary>
        public HandGrip magGrip;
        public Vector3 muzzle, stock, loadPort;
        public HandGrip right, left;
        public bool TwoHanded => left.valid;
        public Bounds bounds;

        /// <summary>Fold-down iron sights (hidden when an optic is mounted).</summary>
        public Mesh irons;
        public int[] ironSlots;
        /// <summary>The gun has its own sights: a point on their sight line (item space; the line runs along +Z).</summary>
        public bool hasIrons;
        public Vector3 ironSight;
        /// <summary>Distance from the eye to <see cref="ironSight"/> when aiming.</summary>
        public float ironRelief = 0.22f;
        /// <summary>Top rail: where an optic sits (item space, on top of the rail).</summary>
        public bool hasRail;
        public Vector3 opticMount;
        /// <summary>The optic rides on the slide (pistols).</summary>
        public bool opticOnSlide;
    }

    /// <summary>
    /// Item models built in code (no imported art): a polymer pistol, an SMG with a holo sight, a pump breaching
    /// shotgun, a mono-edged blade, an auto-injector, a trauma case, a tablet, bags, ammo, shards and scrap.
    /// Each has hand grips so first-person arms and other players' characters can hold it properly.
    /// </summary>
    public static partial class ItemModels
    {
        static readonly Dictionary<ItemIconShape, ItemModel> Cache = new Dictionary<ItemIconShape, ItemModel>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Cache.Clear(); Tinted.Clear(); Reticles.Clear(); CustomBounds.Clear(); _base = null; _clearLens = null; }

        public static ItemModel Get(ItemIconShape shape)
        {
            if (Cache.TryGetValue(shape, out var m) && m != null && m.body != null) return m;
            m = Build(shape);
            Cache[shape] = m;
            return m;
        }

        public static HoldStyle StyleOf(ItemDefinition item) => item == null ? HoldStyle.Small : Get(item.iconShape).style;

        static readonly Dictionary<GameObject, Bounds> CustomBounds = new Dictionary<GameObject, Bounds>();

        /// <summary>Item-space bounds of what the item looks like: its own model if it has one, else its shape's.</summary>
        public static Bounds BoundsOf(ItemDefinition item)
        {
            if (item == null) return Get(ItemIconShape.Crate).bounds;
            if (item.model == null) return Get(item.iconShape).bounds;
            if (CustomBounds.TryGetValue(item.model, out var b)) return b;
            var root = item.model.transform;
            bool any = false;
            b = new Bounds();
            foreach (var mf in item.model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var mtx = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = mtx.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            if (!any) b = Get(item.iconShape).bounds;
            CustomBounds[item.model] = b;
            return b;
        }

        // ================================================================== materials

        static Material[] _base;
        static readonly Dictionary<Color, Material[]> Tinted = new Dictionary<Color, Material[]>();

        static void EnsureBase()
        {
            if (_base != null && _base[0] != null) return;
            _base = new Material[System.Enum.GetValues(typeof(ItemSlot)).Length];
            _base[(int)ItemSlot.Polymer] = ItemPickup.MakeMat(new Color(0.05f, 0.052f, 0.058f), Color.black, 0.34f, 0f);
            _base[(int)ItemSlot.Metal] = ItemPickup.MakeMat(new Color(0.13f, 0.135f, 0.145f), Color.black, 0.6f, 0.85f);
            _base[(int)ItemSlot.Steel] = ItemPickup.MakeMat(new Color(0.55f, 0.57f, 0.6f), Color.black, 0.8f, 1f);
            _base[(int)ItemSlot.Rubber] = ItemPickup.MakeMat(new Color(0.022f, 0.022f, 0.025f), Color.black, 0.12f, 0f);
            _base[(int)ItemSlot.Bore] = ItemPickup.MakeMat(new Color(0.006f, 0.006f, 0.007f), Color.black, 0.25f, 0f);
            _base[(int)ItemSlot.Lens] = ItemPickup.MakeMat(new Color(0.02f, 0.045f, 0.055f), new Color(0.01f, 0.03f, 0.04f), 0.96f, 0.3f);
            _base[(int)ItemSlot.White] = ItemPickup.MakeMat(new Color(0.8f, 0.82f, 0.84f), Color.black, 0.55f, 0f);
            _base[(int)ItemSlot.Brass] = ItemPickup.MakeMat(new Color(0.66f, 0.48f, 0.2f), Color.black, 0.72f, 1f);
            _base[(int)ItemSlot.Shell] = ItemPickup.MakeMat(new Color(0.5f, 0.06f, 0.05f), Color.black, 0.45f, 0f);
            _base[(int)ItemSlot.Cloth] = ItemPickup.MakeMat(new Color(0.075f, 0.08f, 0.085f), Color.black, 0.18f, 0f);
            _base[(int)ItemSlot.Strap] = ItemPickup.MakeMat(new Color(0.03f, 0.03f, 0.032f), Color.black, 0.25f, 0f);
        }

        /// <summary>Materials for an item's mesh (accent panels, glow and screen take the item's colour).</summary>
        public static Material[] Materials(ItemDefinition item, int[] slots)
        {
            EnsureBase();
            var tint = item != null ? item.iconTint : new Color(0.2f, 0.9f, 1f);
            if (item is WeaponDefinition w) tint = Color.Lerp(item.iconTint, w.muzzleColor, 0.3f);
            if (!Tinted.TryGetValue(tint, out var t) || t[0] == null)
            {
                Color.RGBToHSV(tint, out float h, out float s, out float v);
                var panel = Color.HSVToRGB(h, Mathf.Min(s, 0.55f), 0.3f);
                Tinted[tint] = t = new[]
                {
                    ItemPickup.MakeMat(panel, Color.black, 0.5f, 0.35f),
                    ItemPickup.MakeMat(tint * 0.35f, tint * 2.4f, 0.6f, 0f),
                    ItemPickup.MakeMat(new Color(0.01f, 0.012f, 0.016f), tint * 0.55f, 0.92f, 0f),
                };
            }
            var mats = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var s = (ItemSlot)slots[i];
                mats[i] = s switch
                {
                    ItemSlot.Panel => t[0],
                    ItemSlot.Glow => t[1],
                    ItemSlot.Screen => t[2],
                    ItemSlot.LensClear => ClearLens,
                    ItemSlot.Reticle => ReticleMat(GameColors.Reticle(item is WeaponDefinition rw ? rw.reticleColor : new Color(1f, 0.12f, 0.08f))),
                    _ => _base[slots[i]],
                };
            }
            return mats;
        }

        static Material _clearLens;
        static readonly Dictionary<Color, Material> Reticles = new Dictionary<Color, Material>();

        /// <summary>See-through optic glass: faint blue-green tint and reflections, premultiplied so it stays clear.</summary>
        static Material ClearLens
        {
            get
            {
                if (_clearLens != null) return _clearLens;
                // A faint tint and nothing else: mirror-like reflections on two panes washed the window out
                // (you saw the room instead of the reticle).
                var m = ItemPickup.MakeMat(new Color(0.22f, 0.3f, 0.32f, 0.045f), Color.black, 0.35f, 0f);
                CyberpunkCity.CityMaterialLibrary.Transparent(m, false, true);
                m.SetFloat("_Blend", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                m.name = "Optic Lens";
                return _clearLens = m;
            }
        }

        /// <summary>Bright, self-lit reticle (red dot, holo ring, scope dot).</summary>
        static Material ReticleMat(Color c)
        {
            c.a = 1f;
            if (Reticles.TryGetValue(c, out var m) && m != null) return m;
            m = ItemPickup.MakeMat(c * 0.3f, c * 9f, 0.4f, 0f);
            m.name = "Reticle";
            Reticles[c] = m;
            return m;
        }

        // ================================================================== building

        const int Polymer = (int)ItemSlot.Polymer, Metal = (int)ItemSlot.Metal, Steel = (int)ItemSlot.Steel, Rubber = (int)ItemSlot.Rubber,
                  Bore = (int)ItemSlot.Bore, Panel = (int)ItemSlot.Panel, Glow = (int)ItemSlot.Glow, Lens = (int)ItemSlot.Lens,
                  White = (int)ItemSlot.White, Brass = (int)ItemSlot.Brass, Shell = (int)ItemSlot.Shell, Screen = (int)ItemSlot.Screen,
                  Cloth = (int)ItemSlot.Cloth, Strap = (int)ItemSlot.Strap;

        static Vector2 P(float z, float y) => new Vector2(z, y);

        static ItemModel Build(ItemIconShape shape)
        {
            var m = new ItemModel();
            var b = new ItemMeshBuilder();
            var s = new ItemMeshBuilder();
            var g = new ItemMeshBuilder();
            var ir = new ItemMeshBuilder();
            switch (shape)
            {
                case ItemIconShape.Pistol: Pistol(m, b, s, g); break;
                case ItemIconShape.SMG: Smg(m, b, g, ir); break;
                case ItemIconShape.Shotgun: Shotgun(m, b, s, ir); break;
                case ItemIconShape.Rifle: Rifle(m, b, s, g, ir, false); break;
                case ItemIconShape.Marksman: Rifle(m, b, s, g, ir, true); break;
                case ItemIconShape.Blade: Blade(m, b); break;
                case ItemIconShape.Stim: Stim(m, b); break;
                case ItemIconShape.Medkit: Medkit(m, b); break;
                case ItemIconShape.Tablet: Tablet(m, b); break;
                case ItemIconShape.Backpack: Bag(m, b); break;
                case ItemIconShape.Rounds: AmmoBox(m, b, false); break;
                case ItemIconShape.Shells: AmmoBox(m, b, true); break;
                case ItemIconShape.Shard: Shard(m, b); break;
                case ItemIconShape.Gear: Scrap(m, b); break;
                case ItemIconShape.Tag: Tag(m, b); break;
                case ItemIconShape.Chip: Chip(m, b); break;
                case ItemIconShape.Tie: Tie(m, b); break;
                case ItemIconShape.TeddyBear: TeddyBear(m, b); break;
                default: if (!BuildGun(shape, m, b, s, g, ir)) Crate(m, b); break;
            }
            m.body = b.ToMesh("Item_" + shape, out m.bodySlots);
            if (!s.IsEmpty) m.slide = s.ToMesh("Item_" + shape + "_Slide", out m.slideSlots);
            if (!g.IsEmpty) m.mag = g.ToMesh("Item_" + shape + "_Mag", out m.magSlots);
            if (!ir.IsEmpty) m.irons = ir.ToMesh("Item_" + shape + "_Irons", out m.ironSlots);
            var bounds = m.body.bounds;
            if (m.slide != null) bounds.Encapsulate(m.slide.bounds);
            if (m.mag != null) bounds.Encapsulate(m.mag.bounds);
            if (m.irons != null) bounds.Encapsulate(m.irons.bounds);
            m.bounds = bounds;
            return m;
        }

        // ------------------------------------------------------------------ shared gun parts

        static void Grip(ItemMeshBuilder b, float dz, float dy)
        {
            Vector2 O(float z, float y) => new Vector2(z + dz, y + dy);
            b.Extrude(Polymer, new[] { O(0.002f, 0.014f), O(-0.046f, 0.014f), O(-0.06f, 0.006f), O(-0.054f, -0.006f), O(-0.074f, -0.092f), O(-0.07f, -0.101f),
                                       O(-0.03f, -0.104f), O(-0.025f, -0.098f), O(-0.008f, -0.03f), O(-0.003f, -0.012f), O(0.002f, 0f) }, -0.0148f, 0.0148f, 0.004f);
            b.Extrude(Rubber, new[] { O(-0.012f, -0.008f), O(-0.046f, -0.008f), O(-0.066f, -0.088f), O(-0.035f, -0.094f), O(-0.017f, -0.03f) }, -0.0154f, 0.0154f, 0.0015f);
        }

        static void TriggerGuard(ItemMeshBuilder b, float dz, float dy)
        {
            Vector2 O(float z, float y) => new Vector2(z + dz, y + dy);
            b.Extrude(Polymer, new[] { O(-0.001f, -0.008f), O(0.012f, -0.024f), O(0.052f, -0.026f), O(0.071f, -0.002f), O(0.073f, 0.0135f),
                                       O(0.064f, 0.0135f), O(0.062f, 0f), O(0.048f, -0.0185f), O(0.016f, -0.017f), O(0.006f, -0.004f) }, -0.0062f, 0.0062f, 0.0015f);
            b.Extrude(Metal, new[] { O(0.024f, 0.0125f), O(0.031f, 0.0125f), O(0.0325f, 0f), O(0.0285f, -0.0115f), O(0.0245f, -0.0125f), O(0.0265f, -0.002f) }, -0.0032f, 0.0032f, 0.0008f);
        }

        /// <summary>The raked grip's axis (bottom → top) and the point the right fist closes on.</summary>
        static HandGrip RightOnGrip(float dz, float dy)
        {
            var axis = new Vector3(0f, 0.974f, 0.227f);
            return HandGrip.Rod(new Vector3(0f, -0.036f + dy, -0.034f + dz), axis, new Vector3(1f, 0.2f, 0f), 0.92f, 0.4f, 0.78f);
        }

        /// <summary>
        /// Flip-up iron sights on a rail whose top is at <paramref name="railTop"/>: a rear aperture ring at
        /// <paramref name="rearZ"/> and a front post with protective ears at <paramref name="frontZ"/>. The ring's
        /// centre and the post's tip sit on the sight line at height <paramref name="line"/>.
        /// </summary>
        static void IronSights(ItemMeshBuilder ir, float railTop, float line, float rearZ, float frontZ)
        {
            // Rear: clamp, ears, aperture ring on a short post.
            ir.Box(Metal, new Vector3(0f, railTop + 0.0035f, rearZ), new Vector3(0.022f, 0.007f, 0.016f), 0.001f);
            float earTop = line + 0.0055f;
            for (int side = -1; side <= 1; side += 2)
                ir.Box(Metal, new Vector3(side * 0.0088f, (railTop + earTop) * 0.5f, rearZ), new Vector3(0.0036f, earTop - railTop, 0.011f), 0.0008f);
            float ringR = 0.0036f, tube = 0.0013f;
            float postTop = line - ringR - tube * 0.6f;
            ir.Box(Metal, new Vector3(0f, (railTop + 0.006f + postTop) * 0.5f, rearZ), new Vector3(0.006f, postTop - railTop - 0.006f, 0.006f));
            ir.Torus(Metal, new Vector3(0f, line, rearZ), Vector3.forward, ringR, tube, 22, 6);
            ir.Torus(Glow, new Vector3(0f, line, rearZ - 0.0035f), Vector3.forward, ringR + tube + 0.0004f, 0.00035f, 22, 4);

            // Front: clamp, two ears, the post with a glowing tip.
            ir.Box(Metal, new Vector3(0f, railTop + 0.0035f, frontZ), new Vector3(0.02f, 0.007f, 0.014f), 0.001f);
            for (int side = -1; side <= 1; side += 2)
                ir.Box(Metal, new Vector3(side * 0.0078f, (railTop + earTop) * 0.5f, frontZ), new Vector3(0.003f, earTop - railTop, 0.008f), 0.0006f);
            float postBase = railTop + 0.007f;
            ir.Box(Metal, new Vector3(0f, (postBase + line) * 0.5f, frontZ), new Vector3(0.0026f, line - postBase, 0.003f));
            ir.Box(Glow, new Vector3(0f, line - 0.0011f, frontZ - 0.0017f), new Vector3(0.0018f, 0.0018f, 0.0008f));
        }

        // ------------------------------------------------------------------ pistol

        static void Pistol(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g)
        {
            m.style = HoldStyle.Pistol;
            // Slide (moves back when firing).
            s.Extrude(Metal, new[] { P(-0.046f, 0.036f), P(0.156f, 0.036f), P(0.159f, 0.046f), P(0.156f, 0.061f), P(0.15f, 0.067f), P(-0.04f, 0.068f), P(-0.046f, 0.062f) }, -0.0135f, 0.0135f, 0.0025f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 6; k++) s.Box(Polymer, new Vector3(side * 0.0138f, 0.051f, -0.039f + k * 0.0052f), new Vector3(0.0008f, 0.021f, 0.0021f));
                for (int k = 0; k < 3; k++) s.Box(Polymer, new Vector3(side * 0.0138f, 0.051f, 0.112f + k * 0.0052f), new Vector3(0.0008f, 0.021f, 0.0021f));
                s.Box(Glow, new Vector3(side * 0.0139f, 0.0445f, 0.085f), new Vector3(0.0008f, 0.0028f, 0.11f));
                s.Box(Glow, new Vector3(side * 0.0055f, 0.0735f, -0.0392f), new Vector3(0.0022f, 0.0022f, 0.0012f));
            }
            s.Box(Bore, new Vector3(0.006f, 0.0683f, 0.045f), new Vector3(0.012f, 0.0012f, 0.038f));
            // Rear sight: a low bar with two ears, leaving a square notch for the front post.
            s.Box(Polymer, new Vector3(0f, 0.06925f, -0.035f), new Vector3(0.02f, 0.0025f, 0.008f), 0.0006f);
            for (int side = -1; side <= 1; side += 2)
                s.Box(Polymer, new Vector3(side * 0.0066f, 0.0717f, -0.035f), new Vector3(0.0068f, 0.0076f, 0.008f), 0.001f);
            s.Box(Polymer, new Vector3(0f, 0.0712f, 0.146f), new Vector3(0.0042f, 0.0075f, 0.0065f), 0.0008f);
            s.Box(Glow, new Vector3(0f, 0.0728f, 0.1424f), new Vector3(0.0024f, 0.0024f, 0.0012f));
            s.Tube(Steel, Bore, new Vector3(0f, 0.05f, 0.15f), new Vector3(0f, 0.05f, 0.1598f), 0.0068f, 0.0046f, 16, 0.01f);
            m.slideTravel = new Vector3(0f, 0f, -0.032f);

            // Frame.
            b.Extrude(Polymer, new[] { P(-0.044f, 0.013f), P(0.15f, 0.013f), P(0.153f, 0.02f), P(0.15f, 0.0358f), P(-0.044f, 0.0358f) }, -0.0125f, 0.0125f, 0.002f);
            for (int k = 0; k < 3; k++) b.Box(Bore, new Vector3(0f, 0.0126f, 0.092f + k * 0.016f), new Vector3(0.02f, 0.0009f, 0.0045f));
            Grip(b, 0f, 0f);
            TriggerGuard(b, 0f, 0f);
            b.Box(Metal, new Vector3(-0.0133f, 0.03f, 0.01f), new Vector3(0.0016f, 0.004f, 0.025f), 0.0005f);
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0127f, 0.024f, 0.11f), new Vector3(0.0008f, 0.0022f, 0.06f));

            // Magazine (inside the grip; only the base plate shows until it's pulled).
            g.Extrude(Metal, new[] { P(-0.0725f, -0.1015f), P(-0.029f, -0.1045f), P(-0.0278f, -0.1115f), P(-0.0738f, -0.1085f) }, -0.0142f, 0.0142f, 0.0015f);
            g.Extrude(Metal, new[] { P(-0.069f, -0.102f), P(-0.031f, -0.104f), P(-0.008f, -0.002f), P(-0.044f, 0.004f) }, -0.0105f, 0.0105f, 0.001f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0108f, -0.05f, -0.04f), new Vector3(0.0006f, 0.004f, 0.004f));
            m.magEject = new Vector3(0f, -0.974f, -0.227f);
            m.magGrip = HandGrip.Palm(new Vector3(0f, -0.121f, -0.05f), new Vector3(0f, 0.15f, 1f), new Vector3(0f, -1f, 0.1f), 0.35f, 0.4f);

            m.muzzle = new Vector3(0f, 0.05f, 0.161f);
            m.stock = new Vector3(0f, -0.01f, -0.06f);
            // Sight picture: the front post's top level with the top of the rear notch.
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, 0.075f, -0.035f);
            m.ironRelief = 0.27f;
            m.hasRail = true;
            m.opticOnSlide = true;
            m.opticMount = new Vector3(0f, 0.068f, 0.012f);
            m.right = RightOnGrip(0f, 0f);
            m.left = HandGrip.Rod(new Vector3(-0.022f, -0.05f, -0.017f), new Vector3(0f, 0.85f, 0.53f), new Vector3(-1f, -0.25f, 0.35f), 0.86f, -1f, 0.55f);
        }

        // ------------------------------------------------------------------ SMG

        static void Smg(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder g, ItemMeshBuilder ir)
        {
            m.style = HoldStyle.Rifle;
            b.Extrude(Metal, new[] { P(-0.13f, 0.03f), P(0.17f, 0.03f), P(0.19f, 0.045f), P(0.19f, 0.072f), P(0.175f, 0.078f), P(-0.12f, 0.078f), P(-0.13f, 0.07f) }, -0.021f, 0.021f, 0.003f);
            b.Extrude(Panel, new[] { P(-0.11f, -0.006f), P(0.13f, -0.006f), P(0.15f, 0.01f), P(0.15f, 0.0305f), P(-0.13f, 0.0305f), P(-0.13f, 0.012f) }, -0.0195f, 0.0195f, 0.003f);
            // Top rail (an optic from the weapon's Sight setting goes on it; otherwise flip-up irons).
            b.Box(Metal, new Vector3(0f, 0.081f, 0.025f), new Vector3(0.022f, 0.006f, 0.25f), 0.001f);
            for (int k = 0; k < 12; k++) b.Box(Metal, new Vector3(0f, 0.0855f, -0.085f + k * 0.02f), new Vector3(0.022f, 0.004f, 0.007f), 0.0008f);
            IronSights(ir, 0.0875f, 0.1075f, -0.093f, 0.14f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, 0.1075f, -0.093f);
            m.ironRelief = 0.125f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, 0.0875f, 0.03f);
            // Barrel shroud, coils, muzzle brake.
            b.Cyl(Metal, new Vector3(0f, 0.052f, 0.19f), new Vector3(0f, 0.052f, 0.3f), 0.0185f, 20, false, true, 0.003f);
            for (int k = 0; k < 3; k++)
                for (int side = -1; side <= 1; side += 2)
                    b.Box(Bore, new Vector3(side * 0.0182f, 0.052f, 0.215f + k * 0.03f), new Vector3(0.0018f, 0.008f, 0.018f));
            b.Cyl(Glow, new Vector3(0f, 0.052f, 0.2f), new Vector3(0f, 0.052f, 0.204f), 0.0189f, 20, false, false);
            b.Cyl(Glow, new Vector3(0f, 0.052f, 0.284f), new Vector3(0f, 0.052f, 0.288f), 0.0189f, 20, false, false);
            b.Tube(Steel, Bore, new Vector3(0f, 0.052f, 0.296f), new Vector3(0f, 0.052f, 0.335f), 0.0135f, 0.0058f, 16, 0.02f);
            b.Box(Bore, new Vector3(0f, 0.0648f, 0.322f), new Vector3(0.006f, 0.0012f, 0.012f));
            // Grip, guard, trigger.
            Grip(b, 0f, -0.018f);
            TriggerGuard(b, 0f, -0.019f);
            b.Box(Polymer, new Vector3(0f, -0.022f, 0.106f), new Vector3(0.032f, 0.034f, 0.052f), 0.003f);
            // Vertical foregrip under the shroud.
            b.Box(Polymer, new Vector3(0f, 0.012f, 0.168f), new Vector3(0.03f, 0.04f, 0.05f), 0.003f);
            b.Extrude(Polymer, new[] { P(0.148f, -0.006f), P(0.186f, -0.006f), P(0.183f, -0.094f), P(0.176f, -0.104f), P(0.155f, -0.104f), P(0.149f, -0.094f) }, -0.0135f, 0.0135f, 0.0045f);
            for (int k = 0; k < 3; k++) b.Box(Rubber, new Vector3(0f, -0.03f - k * 0.022f, 0.166f), new Vector3(0.028f, 0.006f, 0.04f), 0.002f);
            // Compact solid stock, flush with the back of the receiver (no exposed rods), rubber butt pad.
            // Full-length solid stock: comb in line with the receiver top, a sling slot, rubber butt pad.
            b.Extrude(Polymer, new[] { P(-0.126f, 0.076f), P(-0.205f, 0.073f), P(-0.236f, 0.07f), P(-0.25f, 0.06f), P(-0.253f, -0.006f),
                                       P(-0.246f, -0.02f), P(-0.214f, -0.02f), P(-0.17f, 0.002f), P(-0.126f, 0.012f) }, -0.0135f, 0.0135f, 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.027f, -0.2565f), new Vector3(0.029f, 0.092f, 0.009f), 0.003f);
            b.Box(Metal, new Vector3(0f, 0.004f, -0.226f), new Vector3(0.03f, 0.006f, 0.02f), 0.001f);   // sling mount
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(Bore, new Vector3(side * 0.0136f, 0.034f, -0.19f), new Vector3(0.0008f, 0.03f, 0.07f));    // recessed side panel
                b.Box(Glow, new Vector3(side * 0.0137f, 0.06f, -0.18f), new Vector3(0.0008f, 0.0025f, 0.09f));   // accent line, like the receiver's
            }
            b.Box(Steel, new Vector3(-0.0235f, 0.066f, -0.085f), new Vector3(0.007f, 0.01f, 0.02f), 0.0015f);
            b.Box(Bore, new Vector3(0.0213f, 0.054f, 0.04f), new Vector3(0.001f, 0.016f, 0.05f));
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0213f, 0.039f, 0.02f), new Vector3(0.0008f, 0.0035f, 0.22f));

            // Curved magazine.
            g.Extrude(Metal, new[] { P(0.088f, -0.002f), P(0.124f, -0.002f), P(0.136f, -0.168f), P(0.1f, -0.172f) }, -0.0115f, 0.0115f, 0.0018f);
            g.Extrude(Polymer, new[] { P(0.097f, -0.171f), P(0.139f, -0.167f), P(0.141f, -0.178f), P(0.096f, -0.182f) }, -0.013f, 0.013f, 0.002f);
            for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0117f, -0.09f, 0.115f), new Vector3(0.0008f, 0.05f, 0.006f));
            m.magEject = new Vector3(0f, -1f, 0.07f).normalized;
            m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.13f, 0.117f), new Vector3(0f, 1f, 0.07f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);

            m.muzzle = new Vector3(0f, 0.052f, 0.336f);
            m.stock = new Vector3(0f, 0.03f, -0.261f);
            m.right = RightOnGrip(0f, -0.018f);
            m.left = HandGrip.Rod(new Vector3(0f, -0.058f, 0.167f), Vector3.up, new Vector3(-1f, 0f, 0.15f), 0.9f, -1f, 0.8f);
        }

        // ------------------------------------------------------------------ shotgun

        static void Shotgun(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder pump, ItemMeshBuilder ir)
        {
            // Ghost-ring rear sight on the receiver, post on the rib.
            IronSights(ir, 0.077f, 0.094f, -0.06f, 0.43f);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, 0.094f, -0.06f);
            m.ironRelief = 0.15f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, 0.078f, 0.02f);
            m.style = HoldStyle.Shotgun;
            b.Extrude(Metal, new[] { P(-0.1f, 0f), P(0.12f, 0f), P(0.13f, 0.014f), P(0.13f, 0.072f), P(0.12f, 0.078f), P(-0.09f, 0.078f), P(-0.1f, 0.07f) }, -0.0215f, 0.0215f, 0.003f);
            b.Box(Bore, new Vector3(0.0212f, 0.052f, 0.035f), new Vector3(0.001f, 0.02f, 0.055f));
            b.Box(Glow, new Vector3(-0.0212f, 0.026f, 0.04f), new Vector3(0.001f, 0.012f, 0.05f));
            b.Box(Bore, new Vector3(0f, -0.0005f, 0.06f), new Vector3(0.024f, 0.001f, 0.06f));
            // Barrel, breaching standoff, heat shield, bead, magazine tube.
            b.Cyl(Steel, new Vector3(0f, 0.055f, 0.125f), new Vector3(0f, 0.055f, 0.455f), 0.0125f, 18, false, false);
            b.Tube(Metal, Bore, new Vector3(0f, 0.055f, 0.448f), new Vector3(0f, 0.055f, 0.485f), 0.0165f, 0.0108f, 18, 0.03f);
            for (int k = 0; k < 4; k++)
            {
                float a = (45f + k * 90f) * Mathf.Deg2Rad;
                b.Box(Metal, new Vector3(Mathf.Cos(a) * 0.0137f, 0.055f + Mathf.Sin(a) * 0.0137f, 0.4885f), new Vector3(0.006f, 0.006f, 0.008f), 0.001f);
            }
            b.Box(Polymer, new Vector3(0f, 0.0715f, 0.3f), new Vector3(0.026f, 0.01f, 0.29f), 0.003f);
            for (int k = 0; k < 5; k++) b.Box(Glow, new Vector3(0f, 0.0768f, 0.19f + k * 0.055f), new Vector3(0.012f, 0.0008f, 0.026f));
            b.Cyl(Steel, new Vector3(0f, 0.0765f, 0.442f), new Vector3(0f, 0.081f, 0.442f), 0.0022f, 8);
            b.Cyl(Metal, new Vector3(0f, 0.021f, 0.125f), new Vector3(0f, 0.021f, 0.43f), 0.0115f, 16, false, false);
            b.Cyl(Steel, new Vector3(0f, 0.021f, 0.43f), new Vector3(0f, 0.021f, 0.442f), 0.0122f, 16, false, true, 0.002f);
            b.Box(Metal, new Vector3(0f, 0.038f, 0.415f), new Vector3(0.024f, 0.05f, 0.014f), 0.002f);
            // Grip, guard, trigger, stock.
            Grip(b, -0.02f, -0.012f);
            TriggerGuard(b, -0.02f, -0.013f);
            b.Extrude(Panel, new[] { P(-0.098f, 0.072f), P(-0.098f, 0.006f), P(-0.16f, -0.004f), P(-0.355f, -0.046f), P(-0.375f, -0.046f), P(-0.375f, 0.074f), P(-0.355f, 0.074f), P(-0.2f, 0.068f) }, -0.017f, 0.017f, 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.014f, -0.383f), new Vector3(0.036f, 0.124f, 0.016f), 0.004f);
            // Side saddle with four shells.
            b.Box(Polymer, new Vector3(-0.0228f, 0.042f, -0.04f), new Vector3(0.003f, 0.05f, 0.1f), 0.001f);
            for (int k = 0; k < 4; k++)
            {
                float z = -0.077f + k * 0.025f;
                b.Cyl(Shell, new Vector3(-0.0335f, 0.022f, z), new Vector3(-0.0335f, 0.058f, z), 0.0098f, 12, true, false);
                b.Cyl(Brass, new Vector3(-0.0335f, 0.058f, z), new Vector3(-0.0335f, 0.066f, z), 0.0102f, 12, false, true, 0.001f);
            }

            // Pump forend (slides back and forward after each shot).
            pump.Extrude(Polymer, new[] { P(0.2f, 0f), P(0.34f, 0f), P(0.345f, 0.008f), P(0.345f, 0.04f), P(0.335f, 0.046f), P(0.205f, 0.046f), P(0.198f, 0.039f), P(0.198f, 0.006f) }, -0.024f, 0.024f, 0.007f);
            for (int k = 0; k < 6; k++)
                for (int side = -1; side <= 1; side += 2)
                    pump.Box(Rubber, new Vector3(side * 0.0242f, 0.023f, 0.216f + k * 0.022f), new Vector3(0.0012f, 0.026f, 0.008f));
            m.slideTravel = new Vector3(0f, 0f, -0.07f);
            m.pumpAction = true;

            m.muzzle = new Vector3(0f, 0.055f, 0.49f);
            m.stock = new Vector3(0f, 0.014f, -0.391f);
            m.loadPort = new Vector3(0f, -0.004f, 0.06f);
            m.right = RightOnGrip(-0.02f, -0.012f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.01f, 0.272f), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.7f);
        }

        // ------------------------------------------------------------------ carbine / marksman rifle

        /// <summary>
        /// Rail-topped rifle: upper and lower receiver, long free-float handguard with vents, a moving bolt behind
        /// the ejection port, curved magazine, buffer-tube stock and flip-up irons. The marksman version has a
        /// longer barrel with a suppressor, a short 10-round magazine and a cheek riser.
        /// </summary>
        static void Rifle(ItemModel m, ItemMeshBuilder b, ItemMeshBuilder s, ItemMeshBuilder g, ItemMeshBuilder ir, bool marksman)
        {
            m.style = HoldStyle.Rifle;
            const float railTop = 0.0875f, bore = 0.044f;
            float hgEnd = marksman ? 0.45f : 0.36f;      // handguard front
            float barrelEnd = marksman ? 0.6f : 0.47f;

            // Upper receiver.
            b.Extrude(Metal, new[] { P(-0.13f, 0.024f), P(0.15f, 0.024f), P(0.15f, 0.078f), P(-0.12f, 0.078f), P(-0.13f, 0.07f) }, -0.0205f, 0.0205f, 0.003f);
            b.Box(Bore, new Vector3(0.0207f, 0.05f, 0.025f), new Vector3(0.0012f, 0.018f, 0.062f));                 // ejection port
            b.Box(Metal, new Vector3(0.0215f, 0.05f, -0.03f), new Vector3(0.003f, 0.012f, 0.03f), 0.001f);           // brass deflector
            for (int side = -1; side <= 1; side += 2) b.Box(Glow, new Vector3(side * 0.0208f, 0.066f, 0.02f), new Vector3(0.0008f, 0.0025f, 0.22f));
            // Lower receiver with the magazine well.
            b.Extrude(Polymer, new[] { P(-0.122f, -0.004f), P(-0.035f, -0.012f), P(0.035f, -0.012f), P(0.035f, -0.046f), P(0.096f, -0.046f),
                                       P(0.1f, -0.012f), P(0.108f, 0f), P(0.108f, 0.025f), P(-0.128f, 0.025f) }, -0.019f, 0.019f, 0.003f);
            b.Box(Metal, new Vector3(-0.0195f, 0.012f, -0.055f), new Vector3(0.002f, 0.008f, 0.016f), 0.0008f);   // selector
            Grip(b, -0.045f, -0.022f);
            TriggerGuard(b, -0.045f, -0.023f);

            // Handguard: long octagonal tube with glowing vents; the rail runs its whole length.
            b.Extrude(Panel, new[] { P(0.15f, 0.004f), P(hgEnd, 0.004f), P(hgEnd + 0.008f, 0.014f), P(hgEnd + 0.008f, 0.068f), P(hgEnd, 0.078f), P(0.15f, 0.078f) }, -0.0225f, 0.0225f, 0.006f);
            int vents = Mathf.FloorToInt((hgEnd - 0.19f) / 0.042f);
            for (int k = 0; k < vents; k++)
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(Bore, new Vector3(side * 0.0226f, 0.04f, 0.19f + k * 0.042f), new Vector3(0.0012f, 0.022f, 0.026f));
                    b.Box(Glow, new Vector3(side * 0.0229f, 0.04f, 0.19f + k * 0.042f), new Vector3(0.0006f, 0.016f, 0.004f));
                }
            float railLen = hgEnd + 0.125f;
            b.Box(Metal, new Vector3(0f, railTop - 0.0065f, (hgEnd - 0.125f) * 0.5f), new Vector3(0.022f, 0.006f, railLen), 0.001f);
            int teeth = Mathf.FloorToInt(railLen / 0.02f);
            for (int k = 0; k < teeth; k++) b.Box(Metal, new Vector3(0f, railTop - 0.002f, -0.115f + k * 0.02f), new Vector3(0.022f, 0.004f, 0.007f), 0.0008f);

            // Barrel, gas block, muzzle device (marksman: a suppressor).
            b.Cyl(Steel, new Vector3(0f, bore, hgEnd), new Vector3(0f, bore, barrelEnd), marksman ? 0.0105f : 0.0095f, 18, false, false);
            b.Box(Metal, new Vector3(0f, bore + 0.006f, hgEnd + 0.03f), new Vector3(0.022f, 0.032f, 0.022f), 0.002f);
            if (marksman)
            {
                b.Cyl(Metal, new Vector3(0f, bore, barrelEnd), new Vector3(0f, bore, barrelEnd + 0.17f), 0.0185f, 24, true, false, 0.003f);
                for (int k = 0; k < 3; k++) b.Cyl(Glow, new Vector3(0f, bore, barrelEnd + 0.03f + k * 0.05f), new Vector3(0f, bore, barrelEnd + 0.034f + k * 0.05f), 0.0189f, 24, false, false);
                b.Tube(Metal, Bore, new Vector3(0f, bore, barrelEnd + 0.17f), new Vector3(0f, bore, barrelEnd + 0.178f), 0.0185f, 0.006f, 24, 0.02f);
                m.muzzle = new Vector3(0f, bore, barrelEnd + 0.18f);
            }
            else
            {
                b.Tube(Metal, Bore, new Vector3(0f, bore, barrelEnd), new Vector3(0f, bore, barrelEnd + 0.05f), 0.0145f, 0.0065f, 18, 0.02f);
                for (int k = 0; k < 3; k++)
                    for (int side = -1; side <= 1; side += 2)
                        b.Box(Bore, new Vector3(side * 0.0142f, bore, barrelEnd + 0.012f + k * 0.013f), new Vector3(0.002f, 0.008f, 0.006f));
                m.muzzle = new Vector3(0f, bore, barrelEnd + 0.052f);
            }

            // Buffer tube and stock (marksman: cheek riser).
            b.Cyl(Metal, new Vector3(0f, 0.05f, -0.128f), new Vector3(0f, 0.05f, -0.29f), 0.0145f, 16, false, true, 0.002f);
            b.Extrude(Polymer, new[] { P(-0.2f, 0.07f), P(-0.2f, 0.036f), P(-0.3f, -0.036f), P(-0.334f, -0.046f), P(-0.334f, 0.076f), P(-0.215f, 0.076f) }, -0.018f, 0.018f, 0.004f);
            b.Box(Rubber, new Vector3(0f, 0.015f, -0.341f), new Vector3(0.037f, 0.126f, 0.014f), 0.004f);
            b.Box(Glow, new Vector3(0f, 0.0765f, -0.27f), new Vector3(0.012f, 0.0008f, 0.09f));
            if (marksman) b.Box(Panel, new Vector3(0f, 0.088f, -0.27f), new Vector3(0.03f, 0.022f, 0.1f), 0.004f);

            // Bolt (seen through the ejection port) and charging handle: kick back with every shot.
            s.Box(Steel, new Vector3(0.0188f, 0.05f, 0.025f), new Vector3(0.0035f, 0.014f, 0.056f), 0.001f);
            s.Box(Polymer, new Vector3(0f, 0.074f, -0.136f), new Vector3(0.032f, 0.007f, 0.012f), 0.0015f);
            m.slideTravel = new Vector3(0f, 0f, -0.032f);

            // Magazine: curved 30 (carbine) or straight 10 (marksman).
            if (marksman)
            {
                g.Extrude(Metal, new[] { P(0.04f, -0.008f), P(0.09f, -0.008f), P(0.096f, -0.118f), P(0.046f, -0.122f) }, -0.0115f, 0.0115f, 0.0018f);
                g.Extrude(Polymer, new[] { P(0.042f, -0.12f), P(0.1f, -0.116f), P(0.101f, -0.128f), P(0.041f, -0.132f) }, -0.013f, 0.013f, 0.002f);
                for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0117f, -0.07f, 0.068f), new Vector3(0.0008f, 0.04f, 0.005f));
                m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.1f, 0.07f), new Vector3(0f, 1f, 0.05f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
            }
            else
            {
                g.Extrude(Metal, new[] { P(0.04f, -0.008f), P(0.09f, -0.008f), P(0.112f, -0.186f), P(0.064f, -0.193f) }, -0.0115f, 0.0115f, 0.0018f);
                g.Extrude(Polymer, new[] { P(0.06f, -0.19f), P(0.117f, -0.183f), P(0.119f, -0.195f), P(0.059f, -0.203f) }, -0.013f, 0.013f, 0.002f);
                for (int side = -1; side <= 1; side += 2) g.Box(Glow, new Vector3(side * 0.0117f, -0.1f, 0.08f), new Vector3(0.0008f, 0.06f, 0.006f));
                m.magGrip = HandGrip.Rod(new Vector3(-0.004f, -0.14f, 0.088f), new Vector3(0f, 1f, 0.11f), new Vector3(-1f, 0f, -0.2f), 0.85f, -1f, 0.7f);
            }
            m.magEject = new Vector3(0f, -1f, 0.1f).normalized;

            // Flip-up irons at both ends of the rail; an optic (from the weapon's Sight) replaces them.
            float line = railTop + 0.021f, rearZ = -0.105f, frontZ = hgEnd - 0.012f;
            IronSights(ir, railTop, line, rearZ, frontZ);
            m.hasIrons = true;
            m.ironSight = new Vector3(0f, line, rearZ);
            m.ironRelief = 0.12f;
            m.hasRail = true;
            m.opticMount = new Vector3(0f, railTop, marksman ? -0.005f : 0.01f);

            m.stock = new Vector3(0f, 0.015f, -0.348f);
            m.right = RightOnGrip(-0.045f, -0.022f);
            m.left = HandGrip.Rod(new Vector3(0f, 0.014f, hgEnd - (marksman ? 0.16f : 0.11f)), Vector3.forward, new Vector3(-0.4f, -1f, 0f), 0.86f, -1f, 0.72f);
        }

        // ------------------------------------------------------------------ blade

        static void Blade(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Blade;
            // Handle (oval), wrap rings, pommel, guard, collar.
            b.Push(Vector3.zero, Quaternion.identity, new Vector3(1f, 1.18f, 1f));
            b.Cyl(Rubber, new Vector3(0f, 0f, -0.118f), new Vector3(0f, 0f, 0.108f), 0.0145f, 14, false, false);
            for (int k = 0; k < 7; k++) b.Cyl(Metal, new Vector3(0f, 0f, -0.1f + k * 0.032f), new Vector3(0f, 0f, -0.094f + k * 0.032f), 0.0152f, 14, false, false);
            b.Cyl(Metal, new Vector3(0f, 0f, -0.134f), new Vector3(0f, 0f, -0.116f), 0.0165f, 14, true, false, 0.003f);
            b.Pop();
            b.Push(new Vector3(0f, 0f, 0.112f), Quaternion.identity, new Vector3(1f, 1.25f, 1f));
            b.Cyl(Metal, Vector3.zero, new Vector3(0f, 0f, 0.009f), 0.034f, 28, true, true, 0.002f);
            b.Torus(Glow, new Vector3(0f, 0f, 0.0045f), Vector3.forward, 0.0345f, 0.0016f, 28, 6);
            b.Pop();
            b.Box(Steel, new Vector3(0f, 0.001f, 0.132f), new Vector3(0.011f, 0.03f, 0.026f), 0.002f);

            // Blade: lofted cross-sections (spine, ridge, glowing edge) with a slight curve and an angled tip.
            const int N = 18;
            float z0 = 0.14f, z1 = 0.84f;
            var sL = new Vector3[N + 1]; var sR = new Vector3[N + 1]; var rL = new Vector3[N + 1]; var rR = new Vector3[N + 1];
            var hL = new Vector3[N + 1]; var hR = new Vector3[N + 1]; var e = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N;
                float z = Mathf.Lerp(z0, z1, t);
                float c = 0.022f * t * t;
                float ys = 0.0135f + c - 0.003f * t, ye = -0.0155f + c + 0.004f * t;
                float yr = ys - 0.32f * (ys - ye), yh = ye + 0.28f * (ys - ye);
                float ts = 0.0032f - 0.0014f * t, tr = 0.0038f - 0.0016f * t, th = 0.0018f - 0.0008f * t;
                sL[i] = new Vector3(-ts, ys, z); sR[i] = new Vector3(ts, ys, z);
                rL[i] = new Vector3(-tr, yr, z); rR[i] = new Vector3(tr, yr, z);
                hL[i] = new Vector3(-th, yh, z); hR[i] = new Vector3(th, yh, z);
                e[i] = new Vector3(0f, ye, z);
            }
            void Strip(int slot, Vector3[] a, Vector3[] c, Vector3 hint)
            {
                for (int i = 0; i < N; i++)
                {
                    var q = new[] { a[i], a[i + 1], c[i + 1], c[i] };
                    var n = Vector3.Cross(q[1] - q[0], q[3] - q[0]).normalized;
                    if (Vector3.Dot(n, hint) < 0f) n = -n;
                    b.Face(slot, q, n);
                }
            }
            Strip(Steel, sL, sR, Vector3.up);
            Strip(Steel, sL, rL, new Vector3(-1f, 0.3f, 0f));
            Strip(Steel, sR, rR, new Vector3(1f, 0.3f, 0f));
            Strip(Steel, rL, hL, new Vector3(-1f, -0.2f, 0f));
            Strip(Steel, rR, hR, new Vector3(1f, -0.2f, 0f));
            Strip(Glow, hL, e, new Vector3(-1f, -0.6f, 0f));
            Strip(Glow, hR, e, new Vector3(1f, -0.6f, 0f));
            // Tip: every outline point of the last section runs to one point.
            var tip = new Vector3(0f, sL[N].y - 0.006f, z1 + 0.045f);
            var ring = new[] { sL[N], rL[N], hL[N], e[N], hR[N], rR[N], sR[N] };
            for (int k = 0; k < ring.Length; k++)
            {
                var a = ring[k]; var c = ring[(k + 1) % ring.Length];
                var n = Vector3.Cross(c - a, tip - a).normalized;
                var mid = (a + c) * 0.5f;
                if (Vector3.Dot(n, new Vector3(mid.x * 50f, mid.y - (sL[N].y + e[N].y) * 0.5f, 0.3f)) < 0f) n = -n;
                b.Face(k == 2 || k == 3 ? Glow : Steel, new[] { a, c, tip }, n);
            }

            m.muzzle = tip;
            m.stock = new Vector3(0f, 0f, -0.13f);
            m.right = HandGrip.Rod(new Vector3(0f, 0f, 0.074f), Vector3.forward, new Vector3(1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
            m.left = HandGrip.Rod(new Vector3(0f, 0f, -0.074f), Vector3.forward, new Vector3(-1f, 0.35f, 0f), 0.95f, -1f, 0.85f);
        }

        // ------------------------------------------------------------------ consumables and other things

        static void Stim(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Injector;
            b.Cyl(Panel, new Vector3(0f, 0f, -0.078f), new Vector3(0f, 0f, -0.066f), 0.0068f, 14, true, false, 0.0015f);
            b.Cyl(White, new Vector3(0f, 0f, -0.066f), new Vector3(0f, 0f, -0.03f), 0.0118f, 18, true, false, 0.002f);
            b.Cyl(Rubber, new Vector3(0f, 0f, -0.03f), new Vector3(0f, 0f, 0.002f), 0.0121f, 18, false, false);
            for (int k = 0; k < 4; k++) b.Cyl(Rubber, new Vector3(0f, 0f, -0.026f + k * 0.008f), new Vector3(0f, 0f, -0.023f + k * 0.008f), 0.0128f, 18, false, false);
            b.Cyl(Glow, new Vector3(0f, 0f, 0.002f), new Vector3(0f, 0f, 0.04f), 0.0116f, 18, false, false);
            b.Cyl(Bore, new Vector3(0f, 0f, 0.002f), new Vector3(0f, 0f, 0.0045f), 0.0119f, 18, false, false);
            b.Cyl(Bore, new Vector3(0f, 0f, 0.0375f), new Vector3(0f, 0f, 0.04f), 0.0119f, 18, false, false);
            b.Cyl(White, new Vector3(0f, 0f, 0.04f), new Vector3(0f, 0f, 0.062f), 0.0118f, 18, false, false);
            b.Lathe(Panel, new Vector3(0f, 0f, 0.062f), new Vector3(0f, 0f, 0.09f), new[] { P(0f, 0.0118f), P(0.012f, 0.0095f), P(0.02f, 0.006f), P(0.024f, 0.0042f) }, 16, false, true);
            b.Cyl(Bore, new Vector3(0f, 0f, 0.0858f), new Vector3(0f, 0f, 0.0864f), 0.0021f, 10);
            m.muzzle = new Vector3(0f, 0f, 0.087f);
            m.right = HandGrip.Rod(new Vector3(0f, 0f, -0.014f), Vector3.back, new Vector3(1f, 0.3f, 0f), 0.95f, -1f, 0.95f);
        }

        static void Medkit(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Case;
            b.Box(White, Vector3.zero, new Vector3(0.17f, 0.12f, 0.055f), 0.008f);
            b.Box(Bore, Vector3.zero, new Vector3(0.1712f, 0.1212f, 0.002f));
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    b.Box(Rubber, new Vector3(x * 0.08f, y * 0.055f, 0f), new Vector3(0.016f, 0.016f, 0.058f), 0.004f);
            for (int z = -1; z <= 1; z += 2)
            {
                b.Box(Glow, new Vector3(0f, 0f, z * 0.0282f), new Vector3(0.016f, 0.05f, 0.0015f));
                b.Box(Glow, new Vector3(0f, 0f, z * 0.0282f), new Vector3(0.05f, 0.016f, 0.0015f));
            }
            for (int x = -1; x <= 1; x += 2) b.Box(Metal, new Vector3(x * 0.05f, 0.0605f, 0f), new Vector3(0.016f, 0.004f, 0.02f), 0.001f);
            for (int x = -1; x <= 1; x += 2) b.Box(Polymer, new Vector3(x * 0.035f, 0.067f, 0f), new Vector3(0.008f, 0.014f, 0.014f), 0.002f);
            b.Cyl(Rubber, new Vector3(-0.04f, 0.077f, 0f), new Vector3(0.04f, 0.077f, 0f), 0.0065f, 10, true, true, 0.002f);
            m.muzzle = new Vector3(0f, 0f, 0.03f);
            m.right = HandGrip.Palm(new Vector3(0.097f, -0.01f, 0.005f), new Vector3(0f, -0.25f, 1f), Vector3.right, 0.35f, 0.25f);
            m.left = HandGrip.Palm(new Vector3(-0.097f, -0.01f, 0.005f), new Vector3(0f, -0.25f, 1f), Vector3.left, 0.35f, 0.25f);
        }

        static void Tablet(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Tablet;
            b.Box(Polymer, Vector3.zero, new Vector3(0.25f, 0.17f, 0.011f), 0.003f);
            b.Box(Screen, new Vector3(0f, 0f, -0.0056f), new Vector3(0.232f, 0.152f, 0.0008f));
            b.Box(Glow, new Vector3(0f, 0.0815f, 0f), new Vector3(0.18f, 0.0012f, 0.006f));
            b.Box(Bore, new Vector3(0f, 0.079f, -0.0058f), new Vector3(0.004f, 0.004f, 0.0006f));
            m.muzzle = new Vector3(0f, 0f, -0.01f);
            m.right = HandGrip.Palm(new Vector3(0.108f, -0.02f, 0.03f), new Vector3(-0.25f, 1f, 0f), Vector3.forward, 0.3f, 0.75f);
            m.left = HandGrip.Palm(new Vector3(-0.108f, -0.02f, 0.03f), new Vector3(0.25f, 1f, 0f), Vector3.forward, 0.3f, 0.75f);
        }

        static void Bag(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Bag;
            b.Box(Cloth, Vector3.zero, new Vector3(0.28f, 0.36f, 0.14f), 0.04f);
            b.Box(Cloth, new Vector3(0f, -0.08f, -0.075f), new Vector3(0.2f, 0.14f, 0.03f), 0.012f);
            b.Box(Strap, new Vector3(0f, -0.012f, -0.0905f), new Vector3(0.16f, 0.006f, 0.002f));
            for (int x = -1; x <= 1; x += 2) b.Box(Strap, new Vector3(x * 0.07f, 0f, 0.0735f), new Vector3(0.04f, 0.3f, 0.01f), 0.003f);
            b.Torus(Strap, new Vector3(0f, 0.18f, 0f), Vector3.forward, 0.032f, 0.0065f, 16, 6, 180f, 0f);
            b.Box(Glow, new Vector3(0f, 0.05f, -0.0705f), new Vector3(0.18f, 0.006f, 0.002f));
            m.muzzle = new Vector3(0f, 0f, 0.08f);
            m.right = HandGrip.Rod(new Vector3(0f, 0.212f, 0f), Vector3.left, new Vector3(0f, 0.6f, -1f), 0.95f, -1f, 0.85f);
        }

        static void AmmoBox(ItemModel m, ItemMeshBuilder b, bool shells)
        {
            m.style = HoldStyle.Small;
            if (shells)
            {
                b.Box(Shell, new Vector3(0f, 0f, 0f), new Vector3(0.075f, 0.05f, 0.1f), 0.004f);
                b.Box(Panel, new Vector3(0f, 0f, -0.0505f), new Vector3(0.05f, 0.03f, 0.002f));
                for (int k = 0; k < 4; k++)
                {
                    float x = -0.025f + k * 0.0167f;
                    b.Cyl(Shell, new Vector3(x, 0.025f, 0.02f), new Vector3(x, 0.045f, 0.02f), 0.0085f, 10, false, false);
                    b.Cyl(Brass, new Vector3(x, 0.045f, 0.02f), new Vector3(x, 0.052f, 0.02f), 0.0088f, 10, false, true, 0.001f);
                }
            }
            else
            {
                b.Box(Polymer, Vector3.zero, new Vector3(0.06f, 0.042f, 0.09f), 0.004f);
                b.Box(Panel, new Vector3(0f, 0f, -0.0455f), new Vector3(0.045f, 0.026f, 0.002f));
                for (int k = 0; k < 5; k++)
                {
                    float x = -0.02f + k * 0.01f;
                    b.Cyl(Brass, new Vector3(x, 0.021f, 0.022f), new Vector3(x, 0.036f, 0.022f), 0.0042f, 8, false, false);
                    b.Lathe(Metal, new Vector3(x, 0.036f, 0.022f), new Vector3(x, 0.046f, 0.022f), new[] { P(0f, 0.0042f), P(0.006f, 0.0032f), P(0.01f, 0.0008f) }, 8, false, true);
                }
            }
            b.Box(Glow, new Vector3(0f, -0.016f, -0.0452f), new Vector3(0.04f, 0.0025f, 0.0012f));
            m.muzzle = new Vector3(0f, 0f, 0.05f);
            m.right = HandGrip.Rod(new Vector3(0.0f, -0.012f, 0.0f), Vector3.left, new Vector3(0.3f, 0.5f, -1f), 0.7f, -1f, 0.6f);
        }

        static void Shard(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Box(Metal, new Vector3(0f, -0.012f, 0f), new Vector3(0.024f, 0.03f, 0.012f), 0.002f);
            b.Lathe(Glow, new Vector3(0f, 0.003f, 0f), new Vector3(0f, 0.07f, 0f), new[] { P(0f, 0.008f), P(0.035f, 0.011f), P(0.067f, 0.0005f) }, 6, true, false);
            m.muzzle = new Vector3(0f, 0.07f, 0f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.018f, 0f), Vector3.up, new Vector3(1f, 0f, -0.3f), 0.85f, -1f, 0.75f);
        }

        static void Scrap(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Cyl(Metal, new Vector3(0f, 0f, -0.006f), new Vector3(0f, 0f, 0.006f), 0.026f, 20, true, true, 0.0015f);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 36f;
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                b.Box(Metal, dir * 0.03f, new Vector3(0.01f, 0.01f, 0.012f), 0.001f, Quaternion.Euler(0f, 0f, a));
            }
            b.Cyl(Bore, new Vector3(0f, 0f, -0.0062f), new Vector3(0f, 0f, 0.0062f), 0.008f, 12, true, true);
            b.Cyl(Glow, new Vector3(0f, 0f, -0.0064f), new Vector3(0f, 0f, -0.0062f), 0.018f, 20, true, false);
            m.muzzle = new Vector3(0f, 0f, 0.02f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.3f), 0.7f, -1f, 0.7f);
        }

        static void Tag(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Box(Metal, Vector3.zero, new Vector3(0.036f, 0.056f, 0.004f), 0.0018f);
            b.Box(Glow, new Vector3(0f, -0.006f, -0.0022f), new Vector3(0.02f, 0.02f, 0.0008f));
            b.Box(Bore, new Vector3(0f, 0.021f, -0.0021f), new Vector3(0.006f, 0.006f, 0.0006f));
            b.Torus(Steel, new Vector3(0f, 0.033f, 0f), Vector3.forward, 0.006f, 0.0011f, 12, 5);
            m.muzzle = new Vector3(0f, 0f, 0.01f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
        }

        /// <summary>A memory chip: a small circuit card, gold contacts at the top (the end that goes in first).</summary>
        static void Chip(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Box(Polymer, Vector3.zero, new Vector3(0.03f, 0.046f, 0.0035f), 0.0012f);
            b.Box(Metal, new Vector3(0f, -0.004f, -0.0022f), new Vector3(0.016f, 0.016f, 0.0014f), 0.0006f);
            b.Box(Glow, new Vector3(0f, -0.004f, -0.003f), new Vector3(0.009f, 0.009f, 0.0006f));
            for (int i = 0; i < 6; i++)
                b.Box(Brass, new Vector3(-0.0115f + i * 0.0046f, 0.0195f, 0f), new Vector3(0.0028f, 0.006f, 0.0042f));
            b.Box(Glow, new Vector3(0f, -0.019f, -0.0019f), new Vector3(0.022f, 0.0012f, 0.0006f));
            m.muzzle = new Vector3(0f, 0.023f, 0f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.026f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
        }

        /// <summary>
        /// The father's tie from the story: a knot and a tapering blade in the item's colour, the lower half charred
        /// away to a ragged black edge. Hangs from y = 0 down, facing +Z.
        /// </summary>
        static void Tie(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Box(Panel, new Vector3(0f, -0.012f, 0f), new Vector3(0.026f, 0.022f, 0.012f), 0.004f);                                  // knot
            b.Box(Panel, new Vector3(0f, -0.034f, -0.001f), new Vector3(0.03f, 0.026f, 0.004f), 0.002f);                              // under the knot
            b.Box(Panel, new Vector3(0f, -0.07f, -0.001f), new Vector3(0.042f, 0.05f, 0.004f), 0.002f);                               // blade
            b.Box(Panel, new Vector3(0.004f, -0.106f, -0.001f), new Vector3(0.046f, 0.026f, 0.004f), 0.002f, Quaternion.Euler(0f, 0f, 6f));
            b.Box(Rubber, new Vector3(0.006f, -0.124f, -0.0005f), new Vector3(0.05f, 0.018f, 0.005f), 0.002f, Quaternion.Euler(0f, 0f, 14f));   // charred edge
            b.Box(Rubber, new Vector3(-0.012f, -0.118f, 0f), new Vector3(0.022f, 0.012f, 0.0052f), 0.002f, Quaternion.Euler(0f, 0f, -24f));
            b.Box(Rubber, new Vector3(0.016f, -0.094f, 0.0005f), new Vector3(0.012f, 0.02f, 0.0048f), 0.002f, Quaternion.Euler(0f, 0f, 30f));
            b.Box(Glow, new Vector3(0.01f, -0.131f, 0f), new Vector3(0.022f, 0.0016f, 0.0052f), 0f, Quaternion.Euler(0f, 0f, 14f));  // an ember
            for (int s = -1; s <= 1; s += 2)
                b.Box(Cloth, new Vector3(s * 0.02f, -0.002f, -0.006f), new Vector3(0.022f, 0.008f, 0.004f), 0.002f, Quaternion.Euler(0f, 0f, s * 28f));   // the collar loop
            m.muzzle = new Vector3(0f, 0.004f, 0f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.06f, -0.01f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
        }

        /// <summary>
        /// The daughter's bear from the story: a small sitting bear in the item's colour, button eyes, patches
        /// sewn on, and burn marks down its left side. Feet on y = 0, facing +Z.
        /// </summary>
        static void TeddyBear(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            void Blob(int slot, Vector3 c, Vector3 r, Quaternion? rot = null)
            {
                b.Push(c, rot ?? Quaternion.identity, r);
                var prof = new Vector2[9];
                for (int i = 0; i <= 8; i++)
                {
                    float a = i / 8f * Mathf.PI;
                    prof[i] = new Vector2(1f - Mathf.Cos(a), Mathf.Max(0.0001f, Mathf.Sin(a)));
                }
                b.Lathe(slot, Vector3.down, Vector3.up, prof, 14, false, false);
                b.Pop();
            }
            Blob(Panel, new Vector3(0f, 0.078f, 0f), new Vector3(0.058f, 0.07f, 0.05f));                       // body
            Blob(Panel, new Vector3(0f, 0.172f, 0.006f), new Vector3(0.05f, 0.047f, 0.046f));                  // head
            for (int s = -1; s <= 1; s += 2)
            {
                Blob(Panel, new Vector3(s * 0.037f, 0.212f, 0f), new Vector3(0.019f, 0.019f, 0.011f));          // ears
                Blob(Cloth, new Vector3(s * 0.037f, 0.212f, 0.007f), new Vector3(0.011f, 0.011f, 0.005f));      // inner ear
                Blob(Panel, new Vector3(s * 0.062f, 0.094f, 0.012f), new Vector3(0.019f, 0.046f, 0.019f),
                     Quaternion.Euler(-12f, 0f, s * 28f));                                                           // arms
                Blob(Panel, new Vector3(s * 0.034f, 0.024f, 0.038f), new Vector3(0.024f, 0.022f, 0.045f));     // legs
                Blob(Cloth, new Vector3(s * 0.034f, 0.024f, 0.082f), new Vector3(0.018f, 0.018f, 0.004f));     // foot pads
                b.Cyl(Bore, new Vector3(s * 0.018f, 0.184f, 0.041f), new Vector3(s * 0.019f, 0.185f, 0.046f), 0.0075f, 12);   // button eyes
            }
            Blob(White, new Vector3(0f, 0.16f, 0.042f), new Vector3(0.024f, 0.019f, 0.016f));                  // muzzle
            Blob(Bore, new Vector3(0f, 0.167f, 0.057f), new Vector3(0.008f, 0.0055f, 0.004f));                 // nose
            // Patches sewn over the tears, and the burns.
            b.Box(Shell, new Vector3(0.022f, 0.09f, 0.049f), new Vector3(0.028f, 0.026f, 0.003f), 0.001f, Quaternion.Euler(-8f, 10f, 14f));
            b.Box(Cloth, new Vector3(0.041f, 0.186f, 0.03f), new Vector3(0.018f, 0.02f, 0.003f), 0.001f, Quaternion.Euler(0f, 52f, -10f));
            b.Box(White, new Vector3(-0.02f, 0.045f, 0.047f), new Vector3(0.02f, 0.016f, 0.003f), 0.001f, Quaternion.Euler(10f, -8f, -20f));
            Blob(Rubber, new Vector3(-0.03f, 0.1f, 0.026f), new Vector3(0.033f, 0.04f, 0.028f));               // scorched side
            Blob(Rubber, new Vector3(-0.026f, 0.19f, 0.022f), new Vector3(0.025f, 0.02f, 0.026f));
            Blob(Rubber, new Vector3(-0.066f, 0.075f, 0.018f), new Vector3(0.013f, 0.03f, 0.016f), Quaternion.Euler(-12f, 0f, -28f));
            m.muzzle = new Vector3(0f, 0.1f, 0.06f);
            m.right = HandGrip.Rod(new Vector3(0f, 0.08f, -0.02f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.8f, -1f, 0.75f);
        }

        static void Crate(ItemModel m, ItemMeshBuilder b)
        {
            m.style = HoldStyle.Small;
            b.Box(Polymer, Vector3.zero, new Vector3(0.07f, 0.06f, 0.07f), 0.005f);
            b.Box(Glow, Vector3.zero, new Vector3(0.0715f, 0.008f, 0.0715f), 0.001f);
            m.muzzle = new Vector3(0f, 0f, 0.04f);
            m.right = HandGrip.Rod(new Vector3(0f, -0.03f, 0f), Vector3.up, new Vector3(1f, 0f, -0.4f), 0.75f, -1f, 0.7f);
        }
    }

    /// <summary>
    /// One item model placed in the world (in someone's hands, in first person, or lying on the ground): the body,
    /// the slide / pump and the magazine as moving parts, plus the muzzle.
    /// </summary>
    public sealed class ItemInstance
    {
        public readonly ItemDefinition Item;
        public readonly ItemModel Model;
        public readonly Transform Root, Slide, Mag, Muzzle;
        /// <summary>The mounted optic (red dot / holo / scope), or null for iron sights.</summary>
        public Transform Optic { get; private set; }
        /// <summary>What aiming looks through (an optic can only go on a gun with a rail).</summary>
        public SightType Sight { get; private set; } = SightType.IronSights;
        /// <summary>A point on the sight line in item space (the line runs along the item's +Z).</summary>
        public Vector3 SightLocal { get; private set; }
        /// <summary>Distance from the eye to <see cref="SightLocal"/> when aiming down sights.</summary>
        public float SightRelief { get; private set; } = 0.22f;
        readonly List<Renderer> _renderers = new List<Renderer>();

        ItemInstance(ItemDefinition item, ItemModel model, Transform root, Transform slide, Transform mag, Transform muzzle)
        {
            Item = item; Model = model; Root = root; Slide = slide; Mag = mag; Muzzle = muzzle;
            _renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
        }

        /// <summary>Builds <paramref name="item"/>'s model under <paramref name="parent"/>.</summary>
        public static ItemInstance Create(ItemDefinition item, Transform parent, int layer, bool castShadows, string name = "Held Item")
        {
            var model = ItemModels.Get(item != null ? item.iconShape : ItemIconShape.Crate);
            var root = new GameObject(name).transform;
            root.gameObject.layer = layer;
            root.SetParent(parent, false);
            if (item != null && item.model != null) return CreateCustom(item, model, root, layer, castShadows);
            Part(root, "Body", model.body, ItemModels.Materials(item, model.bodySlots), layer, castShadows);
            Transform slide = null, mag = null, optic = null;
            if (model.slide != null) slide = Part(root, "Slide", model.slide, ItemModels.Materials(item, model.slideSlots), layer, castShadows);
            if (model.mag != null) mag = Part(root, "Magazine", model.mag, ItemModels.Materials(item, model.magSlots), layer, castShadows);

            // Sights: the weapon's optic on the rail, or the gun's own (flip-up) irons.
            var sight = item is WeaponDefinition w && w.Aimable ? w.sight : SightType.IronSights;
            if (sight != SightType.IronSights && !model.hasRail) sight = SightType.IronSights;
            OpticModel om = null;
            if (sight != SightType.IronSights)
            {
                om = ItemOptics.Get(sight);
                var holder = model.opticOnSlide && slide != null ? slide : root;
                optic = Part(holder, "Optic (" + sight + ")", om.mesh, ItemModels.Materials(item, om.slots), layer, castShadows);
                optic.localPosition = model.opticMount;   // slide space = item space at rest
            }
            else if (model.irons != null)
                Part(root, "Iron Sights", model.irons, ItemModels.Materials(item, model.ironSlots), layer, castShadows);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = model.muzzle;
            var inst = new ItemInstance(item, model, root, slide, mag, muzzle) { Optic = optic, Sight = sight };
            if (om != null) { inst.SightLocal = model.opticMount + om.eyePoint; inst.SightRelief = om.relief; }
            else if (model.hasIrons) { inst.SightLocal = model.ironSight; inst.SightRelief = model.ironRelief; }
            else { inst.SightLocal = new Vector3(0f, model.bounds.max.y + 0.004f, model.right.point.z); inst.SightRelief = 0.25f; }
            return inst;
        }

        /// <summary>The item's own model (<see cref="ItemDefinition.model"/>) with grips from its marker children.</summary>
        static ItemInstance CreateCustom(ItemDefinition item, ItemModel shape, Transform root, int layer, bool shadows)
        {
            var go = Object.Instantiate(item.model, root);
            go.name = "Model";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs) r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            var m = new ItemModel
            {
                style = shape.style, muzzle = shape.muzzle, stock = shape.stock, loadPort = shape.loadPort,
                right = shape.right, left = shape.left, magEject = shape.magEject, magGrip = shape.magGrip, bounds = shape.bounds,
            };
            if (rs.Length > 0)
            {
                var b = new Bounds(root.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
                foreach (var r in rs)
                {
                    var rb = r.bounds;
                    b.Encapsulate(root.InverseTransformPoint(rb.min));
                    b.Encapsulate(root.InverseTransformPoint(rb.max));
                }
                m.bounds = b;
            }
            Transform Marker(string n)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) return t;
                return null;
            }
            HandGrip FromMarker(Transform t, HandGrip fallback)
            {
                if (t == null) return fallback;
                var g = fallback.valid ? fallback : HandGrip.Rod(Vector3.zero, Vector3.up, Vector3.right);
                g.valid = true;
                g.kind = fallback.valid ? fallback.kind : GripKind.Rod;
                var tune = t.GetComponent<ItemGripMarker>();
                if (tune != null)
                {
                    g.kind = tune.kind;
                    g.fingers = tune.fingers;
                    g.index = tune.index < 0f ? tune.fingers : tune.index;
                    g.thumb = tune.thumb;
                }
                g.point = root.InverseTransformPoint(t.position);
                g.axis = root.InverseTransformDirection(t.up).normalized;
                g.back = root.InverseTransformDirection(t.forward).normalized;
                return g;
            }
            m.right = FromMarker(Marker("RightHand"), shape.right);
            var leftMarker = Marker("LeftHand");
            m.left = leftMarker != null ? FromMarker(leftMarker, shape.left) : shape.left;
            var magMarker = Marker("MagGrip");
            if (magMarker != null) m.magGrip = FromMarker(magMarker, shape.magGrip);
            var muzzleMarker = Marker("Muzzle");
            if (muzzleMarker != null) m.muzzle = root.InverseTransformPoint(muzzleMarker.position);
            var stockMarker = Marker("Stock");
            if (stockMarker != null) m.stock = root.InverseTransformPoint(stockMarker.position);
            m.pumpAction = false;

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = m.muzzle;
            var inst = new ItemInstance(item, m, root, null, null, muzzle);

            // Sights: an optic on an "OpticMount" marker, else a "Sight" marker on the sight line, else the shape's irons.
            var sight = item is WeaponDefinition w && w.Aimable ? w.sight : SightType.IronSights;
            var mount = Marker("OpticMount");
            var sightMarker = Marker("Sight");
            if (sight != SightType.IronSights && mount != null)
            {
                var om = ItemOptics.Get(sight);
                var optic = Part(root, "Optic (" + sight + ")", om.mesh, ItemModels.Materials(item, om.slots), layer, shadows);
                var mountLocal = root.InverseTransformPoint(mount.position);
                optic.localPosition = mountLocal;
                inst.Optic = optic;
                inst.Sight = sight;
                inst.SightLocal = mountLocal + om.eyePoint;
                inst.SightRelief = om.relief;
                inst._renderers.AddRange(optic.GetComponentsInChildren<Renderer>(true));
            }
            else if (sightMarker != null)
            {
                // The model's own sights (or its own built-in optic: then the weapon's Sight type still applies,
                // e.g. a scope brings up the scope view).
                var info = go.GetComponent<ItemModelInfo>();
                inst.SightLocal = root.InverseTransformPoint(sightMarker.position);
                inst.SightRelief = info != null ? Mathf.Max(0.03f, info.sightRelief) : 0.2f;
                inst.Sight = sight;
            }
            else if (shape.hasIrons) { inst.SightLocal = shape.ironSight; inst.SightRelief = shape.ironRelief; }
            else { inst.SightLocal = new Vector3(0f, m.bounds.max.y + 0.004f, m.right.point.z); inst.SightRelief = 0.25f; }
            return inst;
        }

        static Transform Part(Transform root, string name, Mesh mesh, Material[] mats, int layer, bool shadows)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = shadows;
            mr.lightProbeUsage = LightProbeUsage.BlendProbes;
            return go.transform;
        }

        /// <summary>Slide / pump position (0 forward, 1 fully back).</summary>
        public void SetSlide(float t)
        {
            if (Slide != null) Slide.localPosition = Model.slideTravel * Mathf.Clamp01(t);
        }

        /// <summary>Moves the magazine out along its eject direction (metres) and tilts it (degrees about X).</summary>
        public void SetMag(float outBy, float tilt = 0f)
        {
            if (Mag == null) return;
            Mag.localPosition = Model.magEject * outBy;
            Mag.localRotation = Quaternion.Euler(tilt, 0f, 0f);
        }

        public void SetVisible(bool on)
        {
            foreach (var r in _renderers) if (r != null) r.enabled = on;
        }

        public void SetShadows(bool on)
        {
            foreach (var r in _renderers) if (r != null) r.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        /// <summary>The right hand's grip in world space.</summary>
        public HandGrip RightGrip => Model.right.World(Root);

        /// <summary>The left hand's grip in world space (on the pump for pump-actions).</summary>
        public HandGrip LeftGrip => Model.left.World(Model.pumpAction && Slide != null ? Slide : Root);

        /// <summary>The left hand on the magazine (follows the magazine out and back in).</summary>
        public HandGrip MagGrip => Model.magGrip.World(Mag != null ? Mag : Root);

        public Vector3 MuzzlePosition => Muzzle != null ? Muzzle.position : Root.position;

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
