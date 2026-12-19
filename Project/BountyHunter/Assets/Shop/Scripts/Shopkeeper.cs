using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Shop
{
    /// <summary>
    /// The person behind a shop counter. Look at them and press Interact to talk: they greet you and you can
    /// browse their stock (the <see cref="ShopWindow"/>, paid from your bank), ask what's good, ask about work or
    /// leave. They glance at you when you come close. Created by the city generator in every staffed shop.
    /// They're holograms (<see cref="ShopHologram"/>): beamed in from a projector above the counter as you walk up.
    /// </summary>
    public class Shopkeeper : CityInteractable
    {
        public ShopKind kind;
        public int index;
        [Tooltip("Stock tier (the city zone: 0 Downtown .. 3 Rich; -1 = everything).")]
        public int tier = -1;
        public ShopDirectory.Profile Profile { get; private set; }
        public BountyRig Rig { get; private set; }
        /// <summary>The hologram projection (null for an old-style flesh-and-blood shopkeeper).</summary>
        public ShopHologram Hologram { get; private set; }

        /// <summary>Head height (for the look-at and the dialog camera hint).</summary>
        public Vector3 HeadPosition => Rig != null && Rig.Head != null ? Rig.Head.position : transform.position + Vector3.up * 1.6f;
        /// <summary>Where their voice comes from.</summary>
        public Transform Mouth => Rig != null && Rig.Head != null ? Rig.Head : transform;
        Voices.VoiceProfile _voice;
        /// <summary>Their voice (a hologram: it shimmers a little).</summary>
        public Voices.VoiceProfile Voice => _voice ??= Voices.VoiceCast.Shopkeeper(Profile != null ? Profile.keeperName : name, Profile != null ? Profile.keeperTitle : "");

        public override string Prompt => "Talk to " + (Profile != null ? Profile.keeperName : "shopkeeper");

        int _greet;
        float _lookW;

        /// <param name="ceiling">Room height above <paramref name="floorPosition"/> (the hologram projector hangs from it).</param>
        /// <param name="deviceMaterial">The projector's casing (null: a plain dark metal).</param>
        public static Shopkeeper Create(Transform parent, Vector3 floorPosition, Vector3 facing, ShopKind kind, int index,
            float ceiling = 3.2f, Material deviceMaterial = null)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var go = new GameObject("Shopkeeper");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floorPosition, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var k = go.AddComponent<Shopkeeper>();
            k.kind = kind;
            k.index = index;
            k.tier = ShopDirectory.TierAt(floorPosition);   // shops further out stock heavier gear
            k.Profile = ShopDirectory.Get(kind, index, k.tier);
            go.name = "Shopkeeper (" + k.Profile.keeperName + ")";

            var holder = new GameObject("Body").transform;
            holder.SetParent(go.transform, false);
            var holo = ShopHologram.Model;
            if (holo != null)
            {
                // A hologram of the businessman, beamed down from the projector above the counter.
                k.Rig = CharacterModels.Spawn(holo, float.NaN, holder, 0.6f, ShopHologram.FigureHeight);
            }
            else
            {
                // Body: one of the character models, standing behind the counter.
                var roster = CharacterRoster.All;
                CharacterDefinition def = null;
                if (roster != null && roster.Count > 0) def = roster[(index + (int)kind) % roster.Count];
                // Grown-up height whatever the model (some hunters are small), a little different per person.
                float height = 1.72f + ((index * 37 + (int)kind * 11) % 9) * 0.015f;
                k.Rig = CharacterModels.Spawn(def, holder, 0.6f, height);
            }
            if (k.Rig != null)
            {
                k.Rig.Hunch = 3f;
                k.Rig.ApplyNow();   // arms down straight away (also in the editor, where Update doesn't run)
            }
            if (holo != null) k.Hologram = ShopHologram.Attach(k, k.Rig, ceiling, deviceMaterial);

            // What the crosshair hits: the upper body above the counter.
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.height = 1.9f;
            col.radius = 0.3f;

            MinimapMarker.Add(go, MinimapIcon.Dot, k.Profile.accent, "$", k.Profile.shopName, size: 20f, priority: 10).category = MapCategory.Shop;
            return k;
        }

        static readonly List<Shopkeeper> _all = new List<Shopkeeper>();
        /// <summary>Every shopkeeper in the city (the city is generated DontSave, so FindObjectsByType can't see them).</summary>
        public static IReadOnlyList<Shopkeeper> All => _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _all.Clear();

        void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
        void OnDisable() => _all.Remove(this);

        void Awake()
        {
            if (Profile == null) Profile = ShopDirectory.Get(kind, index, tier);
        }

        void Update()
        {
            if (Rig == null) return;
            // Watch customers who come close.
            var pc = CityPlayerController.Active;
            bool near = false;
            Vector3 target = Vector3.zero;
            if (pc != null && pc.playerCamera != null)
            {
                target = pc.playerCamera.transform.position;
                var to = target - transform.position;
                to.y = 0f;
                near = to.magnitude < 7f && Vector3.Dot(to.normalized, transform.forward) > -0.2f;
            }
            if (ShopDialog.Current != null && ShopDialog.Current.Keeper == this) near = true;
            _lookW = Mathf.MoveTowards(_lookW, near ? 1f : 0f, Time.deltaTime * 2f);
            Rig.HasLookTarget = _lookW > 0.05f;
            if (Rig.HasLookTarget)
            {
                var rest = Rig.Head != null ? Rig.Head.position + transform.forward * 2f : transform.position + transform.forward * 2f;
                Rig.LookTarget = Vector3.Lerp(rest, target, _lookW);
            }
        }

        public override void Interact()
        {
            if (ShopWindow.IsOpen || ShopDialog.Current != null || DeviceScreen.IsOpen) return;
            if (ShopWindow.LastClosedFrame == Time.frameCount || ShopDialog.LastClosedFrame == Time.frameCount) return;
            ShopDialog.Open(this);
        }

        /// <summary>The next greeting (they don't say the same thing twice in a row).</summary>
        public string NextGreeting()
        {
            var g = Profile.greetings;
            string line = g[(index + _greet) % g.Length];
            _greet++;
            return line;
        }

        public string Pick(string[] lines) => lines == null || lines.Length == 0 ? "" : lines[Random.Range(0, lines.Length)];
    }
}
