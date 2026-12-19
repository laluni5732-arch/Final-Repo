using System;
using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Vehicles
{
    /// <summary>
    /// A car dealership (built by the city generator in a ground-floor showroom): display cars turning on
    /// turntables, a salesperson you talk to (opens the <see cref="DealershipWindow"/>), a lit sign and a loading zone
    /// on the road outside where bought cars are delivered. Shown on the map.
    /// </summary>
    public class CarDealership : MonoBehaviour
    {
        public static readonly List<CarDealership> All = new List<CarDealership>();

        /// <summary>A car was bought here: the car, what was paid.</summary>
        public static event Action<OwnedCarData, long> Sold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Sold = null; }

        static readonly (string name, string tagline, string dealer, bool female, Color accent)[] Profiles =
        {
            ("Neon Mile Motors", "New wheels. No questions.", "Rico Vance", false, new Color(1f, 0.78f, 0.2f)),
            ("Kestrel Auto Exchange", "Drive away tonight.", "Nadia Okafor", true, new Color(0.3f, 0.85f, 1f)),
            ("Chrome Coast Cars", "Every ride, street legal. Mostly.", "Tobias Lund", false, new Color(1f, 0.35f, 0.6f)),
            ("Midnight Motor Co.", "Built for the night shift.", "Sana Ibarra", true, new Color(0.55f, 1f, 0.5f)),
        };

        public int index;
        public string DealerName { get; private set; }
        public bool DealerFemale { get; private set; }
        public string DisplayName { get; private set; }
        public string Tagline { get; private set; }
        public Color Accent { get; private set; }
        public Vector3 DeliveryPosition { get; private set; }
        public Quaternion DeliveryRotation { get; private set; }
        public CarDealer Dealer { get; private set; }

        /// <summary>Builds the dealership's world objects (called by the city generator).</summary>
        public static CarDealership Create(Transform parent, int index, int seed, Vector3 keeperFloor, Vector3 keeperFacing,
            Vector3 door, Vector3 outward, float signWidth, Vector3 deliveryPos, Quaternion deliveryRot, List<Vector3> displaySpots, float displayYaw)
        {
            var p = Profiles[(index + seed) % Profiles.Length];
            var go = new GameObject("Car Dealership (" + p.name + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = door;
            var d = go.AddComponent<CarDealership>();
            d.index = index;
            d.DisplayName = p.name;
            d.Tagline = p.tagline;
            d.DealerName = p.dealer;
            d.DealerFemale = p.female;
            d.Accent = p.accent;
            d.DeliveryPosition = deliveryPos;
            d.DeliveryRotation = deliveryRot;

            VehicleSigns.Sign(go.transform, door + Vector3.up * 4.35f, outward, signWidth, p.name, "CAR DEALERSHIP", p.accent);
            d.Dealer = CarDealer.Create(go.transform, keeperFloor, keeperFacing, d, index + seed);

            // Cars on display, slowly turning. Different models and bright paints per dealership.
            for (int i = 0; i < displaySpots.Count; i++)
            {
                var models = CarCatalog.Models;
                int mi = ((models.Length - 1 - (i * 2 + index * 3)) % models.Length + models.Length) % models.Length;
                var model = models[mi];
                var paint = CarCatalog.Paints[(4 + i * 5 + index * 3) % CarCatalog.Paints.Length];
                var table = new GameObject("Turntable " + i);
                table.transform.SetParent(go.transform, false);
                table.transform.SetPositionAndRotation(displaySpots[i], Quaternion.Euler(0f, displayYaw + 35f + i * 50f, 0f));
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Disc";
                UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(table.transform, false);
                disc.transform.localPosition = new Vector3(0f, -0.012f, 0f);
                disc.transform.localScale = new Vector3(5.5f, 0.012f, 5.5f);
                CityRuntimeMaterials.Ensure();
                disc.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
                var car = CarDisplay.Build(table.transform, model.kind, paint.Material, true, "Display " + model.name);
                car.transform.localPosition = Vector3.zero;
                var spin = table.AddComponent<CitySpinner>();
                spin.spinSpeed = (i % 2 == 0 ? 7f : -6f);
                // Price stand in front of it, on the aisle side.
                var plate = new GameObject("Price Tag");
                plate.transform.SetParent(go.transform, false);
                var o = new Vector3(outward.x, 0f, outward.z).normalized;
                var right = Vector3.Cross(Vector3.up, o);
                float side = Mathf.Sign(Vector3.Dot(door - displaySpots[i], right));
                var stand = displaySpots[i] + o * 3.2f + right * (side * 1.4f);
                stand.y = displaySpots[i].y - 0.12f;
                VehicleSigns.PriceTag(plate.transform, stand, Quaternion.LookRotation(o, Vector3.up), model, p.accent);
            }

            MinimapMarker.Add(go, MinimapIcon.Car, p.accent, "", p.name, size: 22f, priority: 12).category = MapCategory.Dealership;
            return d;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        /// <summary>Every salesperson's voice (one per dealership profile: the name and gender are fixed), for baking their lines.</summary>
        internal static IEnumerable<Voices.VoiceProfile> DealerVoices()
        {
            foreach (var p in Profiles) yield return Voices.VoiceCast.Staff(p.dealer, p.female, Voices.StaffRole.Sales);
        }

        /// <summary>Where a car bought here would be delivered (the loading zone, or along the curb if it's blocked).</summary>
        public bool FindDeliverySpot(CarModelInfo model, out Vector3 position, out Quaternion rotation)
        {
            position = DeliveryPosition;
            rotation = DeliveryRotation;
            return OwnedCars.FindClearSpot(model, ref position, rotation, 6.8f, 5);
        }

        /// <summary>
        /// Buys a car: takes the money (with the player's discount), then delivers it to the loading zone or sends it
        /// to storage (any public garage). Returns the new car, or null with the reason.
        /// </summary>
        public OwnedCarData Buy(CarModelInfo model, CarPaint paint, bool toGarage, out string message)
        {
            var acc = NetAccounts.Current;
            long price = Shop.ShopService.Discounted(model.price);
            if (acc == null) { message = "Sign in to " + Bank.BankName + " on your armband or laptop to pay."; return null; }
            if (acc.balance < price) { message = "Insufficient funds: you need " + Bank.Format(price - acc.balance) + " more."; return null; }
            Vector3 pos = default;
            Quaternion rot = default;
            if (!toGarage && !FindDeliverySpot(model, out pos, out rot))
            {
                message = "The loading zone outside is blocked. Clear it, or send the car to a garage.";
                return null;
            }
            if (!Bank.TryWithdraw(acc, price, DisplayName + ": " + model.name + " (" + paint.name + ")", out message)) return null;
            var car = OwnedCars.Add(model, paint);
            if (toGarage)
            {
                car.garage = "Any public garage";
                message = $"{model.name} bought for {Bank.Format(price)}. It's waiting at every public garage: pick it up at any terminal.";
            }
            else
            {
                OwnedCars.Spawn(car, pos, rot);
                message = $"{model.name} bought for {Bank.Format(price)}. It's parked in the loading zone outside.";
            }
            try { Sold?.Invoke(car, price); } catch (Exception e) { Debug.LogException(e); }
            DeviceSounds.Cash();
            HUDMessages.Show("NEW CAR  " + model.name.ToUpperInvariant() + "  [" + car.plate + "]", HUDTheme.Heal);
            return car;
        }
    }

    /// <summary>The salesperson in a dealership. Talk to them to browse and buy cars.</summary>
    public class CarDealer : CityInteractable
    {
        public CarDealership Dealership { get; private set; }
        public BountyRig Rig { get; private set; }
        public bool female;
        float _lookW;
        Voices.VoiceProfile _voice;
        /// <summary>The salesperson's voice (smooth, upbeat).</summary>
        public Voices.VoiceProfile Voice => _voice ??= Voices.VoiceCast.Staff(Dealership != null ? Dealership.DealerName : "Dealer", female, Voices.StaffRole.Sales);
        /// <summary>Where their voice comes from.</summary>
        public Transform Mouth => Rig != null && Rig.Head != null ? Rig.Head : transform;

        public override string Prompt => "Talk to " + (Dealership != null ? Dealership.DealerName : "the dealer");

        public static CarDealer Create(Transform parent, Vector3 floor, Vector3 facing, CarDealership d, int variant)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var go = new GameObject("Car Dealer (" + d.DealerName + ")");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(facing.normalized, Vector3.up));
            var k = go.AddComponent<CarDealer>();
            k.Dealership = d;
            // A real salesperson (human body that matches the name), not one of the playable characters.
            k.female = d.DealerFemale;
            var look = Districts.HumanFactory.Staff(Districts.Outfit.Suit, 4100 + variant * 17);
            for (int i = 0; i < 12 && (look.build == Districts.HumanBuild.Female) != k.female; i++)
                look = Districts.HumanFactory.Staff(Districts.Outfit.Suit, 4100 + variant * 17 + (i + 1) * 101);
            look.build = k.female ? Districts.HumanBuild.Female : (look.build == Districts.HumanBuild.Heavy ? Districts.HumanBuild.Heavy : Districts.HumanBuild.Male);
            look.accent = d.Accent;
            k.Rig = Districts.HumanFactory.Create(look, go.transform);
            if (k.Rig != null) k.Rig.ApplyNow();
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.height = 1.9f;
            col.radius = 0.3f;
            return k;
        }

        void Update()
        {
            if (Rig == null) return;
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
            if (DealershipWindow.CurrentDealer == this) near = true;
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
            if (OverlayWindow.IsOpen || DeviceScreen.IsOpen || Time.frameCount - OverlayWindow.LastClosedFrame <= 1) return;
            DealershipWindow.Open(Dealership);
        }
    }

    /// <summary>World-space signs for dealerships and garages.</summary>
    public static class VehicleSigns
    {
        /// <summary>A backlit name sign facing <paramref name="outward"/> (centre on the wall).</summary>
        public static GameObject Sign(Transform parent, Vector3 center, Vector3 outward, float width, string title, string line, Color accent)
        {
            outward.y = 0f;
            outward.Normalize();
            float height = 1.1f;
            var go = new GameObject("Sign (" + title + ")", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center + outward * 0.14f, Quaternion.LookRotation(-outward, Vector3.up));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width * 100f, height * 100f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            var bg = DeviceUI.Img(rt, new Color(0.015f, 0.02f, 0.03f, 0.96f), null, "Back");
            bg.rectTransform.FillParent();
            DeviceUI.Img(rt, accent, DeviceUI.Border2, "Frame").rectTransform.FillParent();
            var t = DeviceUI.Text(rt, title, DeviceFonts.Heavy, 46, Color.Lerp(accent, Color.white, 0.55f), TextAnchor.MiddleCenter, false, "Name");
            t.rectTransform.FillParent(10f, 6f, 10f, 42f);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 16;
            t.resizeTextMaxSize = 46;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            DeviceUI.AddGlow(t, accent, 1f);
            var sub = DeviceUI.Text(rt, DeviceUI.Track(line), DeviceFonts.Display, 20, accent, TextAnchor.MiddleCenter, false, "Line");
            sub.rectTransform.FillParent(10f, 70f, 10f, 8f);
            var l = new GameObject("Sign Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = center + outward * 0.9f;
            l.type = LightType.Point;
            l.color = accent;
            l.intensity = 2.4f;
            l.range = 5.5f;
            l.shadows = LightShadows.None;
            return go;
        }

        /// <summary>A little stand (on the floor at <paramref name="pos"/>) with a display car's name and price, read from <paramref name="facing"/>'s side.</summary>
        public static void PriceTag(Transform holder, Vector3 pos, Quaternion facing, CarModelInfo m, Color accent)
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Stand";
            UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
            post.transform.SetParent(holder, false);
            post.transform.SetPositionAndRotation(pos + Vector3.up * 0.5f, facing);
            post.transform.localScale = new Vector3(0.06f, 1f, 0.06f);
            CityRuntimeMaterials.Ensure();
            post.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.Chrome;

            var cardRot = facing * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-15f, 0f, 0f);
            // A solid back so the card doesn't read mirrored from behind.
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Card Back";
            UnityEngine.Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(holder, false);
            back.transform.SetPositionAndRotation(pos + Vector3.up * 1.15f + cardRot * new Vector3(0f, 0f, 0.012f), cardRot);
            back.transform.localScale = new Vector3(0.72f, 0.42f, 0.012f);
            back.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;

            var go = new GameObject("Price Card", typeof(RectTransform));
            go.transform.SetParent(holder, false);
            go.transform.SetPositionAndRotation(pos + Vector3.up * 1.15f, cardRot);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(70f, 40f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            DeviceUI.Img(rt, new Color(0.02f, 0.025f, 0.035f, 0.96f), null, "Back").rectTransform.FillParent();
            DeviceUI.Img(rt, accent.Alpha(0.8f), DeviceUI.Border, "Frame").rectTransform.FillParent();
            var n = DeviceUI.Text(rt, m.name.ToUpperInvariant(), DeviceFonts.Display, 6, Color.white, TextAnchor.MiddleCenter, false, "Name");
            n.rectTransform.FillParent(3f, 4f, 3f, 22f);
            n.resizeTextForBestFit = true;
            n.resizeTextMinSize = 3;
            n.resizeTextMaxSize = 6;
            var pr = DeviceUI.Text(rt, Bank.Format(m.price), DeviceFonts.Heavy, 11, accent, TextAnchor.MiddleCenter, false, "Price");
            pr.rectTransform.FillParent(3f, 18f, 3f, 4f);
        }
    }
}
