using CyberpunkCity;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// An item lying in the world. Look at it and press E (or click) to pick it up. Dropped items keep their
    /// state (rounds loaded, a backpack's contents). Place one in a scene and set <see cref="item"/>, or spawn
    /// one from code with <see cref="Spawn"/>.
    /// </summary>
    public class ItemPickup : CityInteractable
    {
        [Tooltip("Item placed from the editor (ignored for items dropped at runtime).")]
        public ItemDefinition item;
        [Min(1)] public int count = 1;

        ItemStack _stack;
        Transform _iconTf;
        SpriteRenderer _iconSr;
        float _bobSeed;
        static Material _crateMat;
        static readonly System.Collections.Generic.Dictionary<Color, Material> BandMats = new System.Collections.Generic.Dictionary<Color, Material>();

        public ItemStack Stack
        {
            get
            {
                if (_stack == null && item != null) _stack = new ItemStack(item, count);
                return _stack;
            }
        }

        public override string Prompt
        {
            get
            {
                var s = Stack;
                if (s == null) return "Empty";
                string extra = s.Count > 1 ? $" x{s.Count}" : "";
                if (s.Contents != null && s.Contents.UsedSlots > 0) extra = $" ({s.Contents.UsedSlots} items inside)";
                return $"Pick up {s.Item.DisplayName}{extra}";
            }
        }

        /// <summary>Co-op id (0 = this game's own, not shared).</summary>
        public int NetId { get; set; }

        /// <summary>An item was dropped / thrown into the world by this game (co-op shows it to everyone).</summary>
        public static event System.Action<ItemPickup> Dropped;

        /// <summary>
        /// Co-op: return true when the network takes care of the pickup (the host decides who gets it, so two
        /// players can't both take the same item); false = pick it up right now.
        /// </summary>
        public static System.Func<ItemPickup, bool> NetworkTake;

        /// <summary>Hides the floating icons over every pickup (cutscenes).</summary>
        public static bool IconsHidden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Dropped = null; NetworkTake = null; IconsHidden = false; }

        public override void Interact()
        {
            if (NetworkTake != null && NetworkTake(this)) return;
            GiveTo(PlayerInventory.Local);
        }

        /// <summary>
        /// Puts the stack into an inventory (with the pickup sound and message). Returns how many are left on the
        /// ground: 0 = all taken (the pickup is destroyed).
        /// </summary>
        public int GiveTo(PlayerInventory inv)
        {
            var s = Stack;
            if (inv == null || s == null) return s != null ? s.Count : 0;
            int before = s.Count;
            string label = s.ToString();
            if (inv.TryAdd(s))
            {
                HUDAudio.Play(HUDAudio.Pickup);
                HUDMessages.Show("+ " + label, HUDTheme.RarityColor(s.Item.rarity));
                Destroy(gameObject);
                return 0;
            }
            if (s.Count < before)
            {
                HUDAudio.Play(HUDAudio.Pickup);
                HUDMessages.Show($"+ {s.Item.DisplayName} x{before - s.Count} (inventory full)", HUDTheme.Warn);
                count = s.Count;
            }
            else
            {
                HUDAudio.Play(HUDAudio.Deny);
                HUDMessages.Show("Inventory full", HUDTheme.Hot);
            }
            return s.Count;
        }

        /// <summary>Throws a stack into the world.</summary>
        public static ItemPickup Spawn(ItemStack stack, Vector3 position, Vector3 velocity)
        {
            var p = Create(stack, position, velocity);
            Dropped?.Invoke(p);
            return p;
        }

        /// <summary>
        /// An item only this game has (not shared with a co-op crew): e.g. a bounty's proof tag, which every crew member
        /// gets their own of at the body.
        /// </summary>
        public static ItemPickup SpawnLocal(ItemStack stack, Vector3 position, Vector3 velocity) => Create(stack, position, velocity);

        /// <summary>Co-op: someone else's dropped item, shown in this game.</summary>
        public static ItemPickup SpawnNetworked(ItemStack stack, Vector3 position, Vector3 velocity, int netId)
        {
            var p = Create(stack, position, velocity);
            p.NetId = netId;
            return p;
        }

        static ItemPickup Create(ItemStack stack, Vector3 position, Vector3 velocity)
        {
            var go = new GameObject("Pickup - " + stack.Item.DisplayName);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var p = go.AddComponent<ItemPickup>();
            p._stack = stack;
            p.item = stack.Item;
            p.count = stack.Count;
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.34f;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 4f;
            return p;
        }

        void Start()
        {
            if (Stack == null) { Debug.LogWarning("[GameHUD] ItemPickup without an item.", this); return; }
            if (GetComponent<Collider>() == null)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.size = Vector3.one * 0.34f;
            }
            BuildVisual();
            _bobSeed = Random.value * 10f;
        }

        void BuildVisual()
        {
            // The item's own model lying on the ground (guns on their side); a crate for generic items.
            var shape = Stack.Item.iconShape;
            if (shape != ItemIconShape.Crate)
            {
                var inst = ItemInstance.Create(Stack.Item, transform, gameObject.layer, true, "Model");
                var b = inst.Model.bounds;
                bool lieFlat = b.size.z > b.size.y * 1.4f && b.size.z > b.size.x * 1.4f;   // long things lie on their side
                inst.Root.localRotation = lieFlat ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity;
                var size = inst.Root.localRotation * b.size;
                // (Not smaller than a hand's width across: a bounty's proof tag is a few centimetres and was a tiny target.)
                size = new Vector3(Mathf.Max(0.16f, Mathf.Abs(size.x)), Mathf.Max(0.08f, Mathf.Abs(size.y)), Mathf.Max(0.16f, Mathf.Abs(size.z)));
                inst.Root.localPosition = -(inst.Root.localRotation * b.center);
                var box = GetComponent<BoxCollider>();
                if (box != null) { box.center = Vector3.zero; box.size = size; }
                IconAbove(Mathf.Max(0.3f, size.y * 0.5f + 0.25f));
                return;
            }
            BuildCrate();
            IconAbove(0.45f);
        }

        float _iconHeight = 0.45f;

        void IconAbove(float height)
        {
            _iconHeight = height;
            var iconGo = new GameObject("Icon");
            _iconTf = iconGo.transform;
            _iconTf.position = transform.position + Vector3.up * height;
            _iconTf.localScale = Vector3.one * 0.36f;
            var sr = iconGo.AddComponent<SpriteRenderer>();
            sr.sprite = Stack.Item.Icon;
            sr.enabled = !IconsHidden;
            _iconSr = sr;
            iconGo.transform.SetParent(transform, true);
        }

        void BuildCrate()
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (_crateMat == null) _crateMat = MakeMat(new Color(0.08f, 0.09f, 0.11f), Color.black, 0.7f);
            var rarity = HUDTheme.RarityColor(Stack.Item.rarity);
            if (!BandMats.TryGetValue(rarity, out var band) || band == null)
                BandMats[rarity] = band = MakeMat(rarity * 0.3f, rarity * 1.3f, 0.4f);

            Part("Crate", cube, Vector3.zero, Vector3.one * 0.32f, _crateMat);
            Part("Band", cube, Vector3.zero, new Vector3(0.335f, 0.05f, 0.335f), band);
            Part("BandV", cube, Vector3.zero, new Vector3(0.05f, 0.335f, 0.335f), band);
        }

        void Part(string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal static Material MakeMat(Color baseColor, Color emission, float smoothness, float metallic = 0.6f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            var m = new Material(sh) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", baseColor);
            m.color = baseColor;
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        void LateUpdate()
        {
            if (_iconTf == null) return;
            if (_iconSr != null && _iconSr.enabled == IconsHidden) _iconSr.enabled = !IconsHidden;
            // The icon floats upright above the crate, facing the camera, whatever the crate does.
            _iconTf.position = transform.position + Vector3.up * (_iconHeight + Mathf.Sin(Time.time * 2f + _bobSeed) * 0.04f);
            var cam = Camera.main;
            if (cam != null)
            {
                var fwd = _iconTf.position - cam.transform.position;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f) _iconTf.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = item != null ? HUDTheme.RarityColor(item.rarity) : Color.gray;
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.34f);
        }
    }
}
