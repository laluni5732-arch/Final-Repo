using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;

namespace Vehicles
{
    /// <summary>
    /// A public garage (built by the city generator): an automated car park behind a roll-up door. Drive your car
    /// in onto the lift, get out and use the terminal: the lift takes it down into storage. Any of your stored cars
    /// can be brought back up at any garage, and cars left out in the city can be towed in for a fee.
    /// </summary>
    public class PublicGarage : MonoBehaviour
    {
        public static readonly List<PublicGarage> All = new List<PublicGarage>();
        public static readonly Color Accent = new Color(0.32f, 0.58f, 1f);
        /// <summary>Fee to tow one of your cars from anywhere in the city into storage.</summary>
        public static long TowFee = 750;

        /// <summary>One of your cars went into storage / came out of a garage.</summary>
        public static event Action<OwnedCarData> CarStored, CarRetrieved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); CarStored = null; CarRetrieved = null; }

        static readonly string[] Names =
        {
            "Park-Tek Central", "SkyStack Parking", "Undercroft Garage", "Neon Row Parking", "Gridlock Garage", "Park-Tek Eastside",
            "Low Level Parking", "Harbor Stack", "Blue Line Garage", "Park-Tek West",
        };

        public int index;
        public string DisplayName { get; private set; }
        /// <summary>
        /// A house's own garage: only that house's owner may use the terminal (<c>Districts.DistrictState</c>).
        /// "" = a public car park anyone can use.
        /// </summary>
        public string privateOwner = "";
        /// <summary>Is the local player allowed to use this garage? (Set by the Districts module for house garages.)</summary>
        public static Func<PublicGarage, string> AccessCheck;
        public bool IsPrivate => !string.IsNullOrEmpty(privateOwner);
        public bool Busy { get; private set; }
        /// <summary>What the lift is doing ("Storing your Orbis Zip..."), for the terminal.</summary>
        public string BusyText { get; private set; }
        /// <summary>The middle of the entrance at floor level.</summary>
        public Vector3 DoorPosition => _doorPos;
        /// <summary>Out of the door, towards the street.</summary>
        public Vector3 Outward => _liftRot * Vector3.forward;
        /// <summary>Where a car stands on the lift when it's up.</summary>
        public Vector3 LiftTop => _liftUp;

        Transform _lift, _door;
        Vector3 _liftUp, _doorClosed, _doorPos;
        Quaternion _liftRot;
        float _pitDepth, _doorH, _doorT;
        Vector2 _liftSize;

        public static PublicGarage Create(Transform parent, int index, int seed, Transform lift, float pitDepth, Vector2 liftSize,
            Transform rollDoor, float doorH, Vector3 terminalPos, Quaternion terminalRot, Vector3 door, Vector3 outward, float signWidth,
            string privateOwner = null, string privateName = null)
        {
            bool priv = !string.IsNullOrEmpty(privateOwner);
            string name = priv ? (privateName ?? "Private Garage") : Names[(index + seed) % Names.Length];
            var go = new GameObject((priv ? "Private Garage (" : "Public Garage (") + name + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = door;
            var g = go.AddComponent<PublicGarage>();
            g.index = index;
            g.DisplayName = name;
            g._lift = lift;
            g._liftUp = lift.position;
            g._liftRot = lift.rotation;
            g._pitDepth = pitDepth;
            g._liftSize = liftSize;
            g._door = rollDoor;
            g._doorClosed = rollDoor.localPosition;
            g._doorH = doorH;
            g._doorPos = door;
            g.privateOwner = privateOwner ?? "";

            if (!priv)
            {
                VehicleSigns.Sign(go.transform, door + Vector3.up * (doorH + 1.15f), outward, signWidth, name, "PUBLIC PARKING  ·  P", Accent);
                BladeSign(go.transform, door + outward * 0.1f + Vector3.Cross(Vector3.up, outward) * (signWidth * 0.5f + 0.9f) + Vector3.up * (doorH + 1.0f), outward);
            }

            var term = new GameObject("Parking Terminal");
            term.transform.SetParent(go.transform, false);
            term.transform.SetPositionAndRotation(terminalPos, terminalRot);
            var bc = term.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.8f, 0f);
            bc.size = new Vector3(0.6f, 1.6f, 0.6f);
            term.AddComponent<GarageTerminal>().Garage = g;

            if (!priv) MinimapMarker.Add(go, MinimapIcon.Square, Accent, "P", name, size: 21f, priority: 11).category = MapCategory.Garage;
            return g;
        }

        /// <summary>The classic blue "P" hanging off the wall beside the entrance.</summary>
        static void BladeSign(Transform parent, Vector3 pos, Vector3 outward)
        {
            var go = new GameObject("P Sign", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            // Side-on to the street so people walking along see it: a blade with a face on each side.
            var along = Vector3.Cross(Vector3.up, outward);
            var center = pos + outward * 0.55f;
            var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blade.name = "P Blade";
            UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
            blade.transform.SetParent(parent, false);
            blade.transform.SetPositionAndRotation(center, Quaternion.LookRotation(along, Vector3.up));
            blade.transform.localScale = new Vector3(0.94f, 0.94f, 0.05f);
            CityRuntimeMaterials.Ensure();
            blade.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
            var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "P Arm";
            UnityEngine.Object.DestroyImmediate(arm.GetComponent<Collider>());
            arm.transform.SetParent(parent, false);
            arm.transform.SetPositionAndRotation(pos + outward * 0.05f + Vector3.up * 0.5f, Quaternion.LookRotation(outward, Vector3.up));
            arm.transform.localScale = new Vector3(0.06f, 0.06f, 1.1f);
            arm.GetComponent<Renderer>().sharedMaterial = CityRuntimeMaterials.TrimBlack;
            go.transform.SetPositionAndRotation(center - along * 0.03f, Quaternion.LookRotation(along, Vector3.up));
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(90f, 90f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            DeviceUI.Img(rt, new Color(0.06f, 0.18f, 0.55f, 1f), DeviceUI.Round, "Back").rectTransform.FillParent();
            DeviceUI.Img(rt, Color.white, DeviceUI.RoundBorder, "Frame").rectTransform.FillParent(4f, 4f, 4f, 4f);
            var t = DeviceUI.Text(rt, "P", DeviceFonts.Heavy, 64, Color.white, TextAnchor.MiddleCenter, false, "P");
            t.rectTransform.FillParent();
            DeviceUI.AddGlow(t, Accent, 0.8f);
            // Two-sided: a second face for the other direction.
            var back = UnityEngine.Object.Instantiate(go, parent);
            back.name = "P Sign (back)";
            back.transform.SetPositionAndRotation(center + along * 0.03f, Quaternion.LookRotation(-along, Vector3.up));
        }

        /// <summary>Private garage: the door only opens for its owner (the local player, when they own the house).</summary>
        bool OwnerNear()
        {
            if (AccessCheck != null && AccessCheck(this) != null) return false;
            var pc = CityPlayerController.Active;
            return pc != null && (pc.transform.position - _doorPos).sqrMagnitude < 7.5f * 7.5f;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        // ================================================================== door

        void Update()
        {
            if (_door == null) return;
            bool open = Busy || (IsPrivate ? OwnerNear() : CityNet.AnyoneNear(_doorPos, 7.5f)) || CarNearDoor(11f);
            _doorT = Mathf.MoveTowards(_doorT, open ? 1f : 0f, Time.deltaTime * (open ? 0.9f : 0.6f));
            float e = Mathf.SmoothStep(0f, 1f, _doorT);
            _door.localPosition = _doorClosed + Vector3.up * ((_doorH - 0.15f) * e);
        }

        bool CarNearDoor(float r)
        {
            if (IsPrivate && AccessCheck != null && AccessCheck(this) != null) return false;   // a stranger's car doesn't open it
            float r2 = r * r;
            foreach (var v in CityVehicle.All)
            {
                if (v == null || v.State == CityVehicle.Mode.Traffic) continue;
                if ((v.transform.position - _doorPos).sqrMagnitude < r2) return true;
            }
            return false;
        }

        // ================================================================== the lift

        Vector3 LiftLocal(Vector3 world) => Quaternion.Inverse(_liftRot) * (world - _liftUp);

        bool OnLift(Vector3 world, float margin)
        {
            var l = LiftLocal(world);
            return Mathf.Abs(l.x) < _liftSize.x * 0.5f + margin && Mathf.Abs(l.z) < _liftSize.y * 0.5f + margin && Mathf.Abs(l.y) < 1.5f;
        }

        /// <summary>The car standing on the lift (anyone's), or null.</summary>
        public CityVehicle CarOnLift()
        {
            foreach (var v in CityVehicle.All)
                if (v != null && v.State != CityVehicle.Mode.Traffic && OnLift(v.transform.position, 0.6f)) return v;
            return null;
        }

        /// <summary>Someone is standing on the lift (it won't move).</summary>
        public bool PersonOnLift()
        {
            var me = CityPlayerController.Active;
            if (me != null && !me.InVehicle && OnLift(me.transform.position, 0.3f)) return true;
            foreach (var t in CityNet.OtherPlayers) if (t != null && OnLift(t.position, 0.3f)) return true;
            return false;
        }

        /// <summary>Why <paramref name="c"/> can't be stored right now (null = it can).</summary>
        public string CheckStore(OwnedCarData c)
        {
            if (Busy) return "The lift is busy.";
            var v = OwnedCars.VehicleOf(c);
            if (v == null) return "That car is already in storage.";
            if (CarOnLift() != v) return "Park it on the lift first.";
            if (v.Driven || v.HasPassengers) return "Everyone has to get out first.";
            if (PersonOnLift()) return "Step off the lift.";
            return null;
        }

        public string CheckRetrieve(OwnedCarData c)
        {
            if (Busy) return "The lift is busy.";
            if (c == null || !c.stored) return "That car isn't in storage.";
            if (CarOnLift() != null) return "The lift is occupied. Move that car off it first.";
            if (PersonOnLift()) return "Step off the lift.";
            return null;
        }

        public string CheckTow(OwnedCarData c)
        {
            var v = OwnedCars.VehicleOf(c);
            if (v == null) return "That car is already in storage.";
            if (v.Driven || v.HasPassengers) return "Someone's in it.";
            var acc = NetAccounts.Current;
            long fee = Shop.ShopService.Discounted(TowFee);
            if (acc == null) return "Sign in to " + Bank.BankName + " to pay the tow fee.";
            if (acc.balance < fee) return "The tow costs " + Bank.Format(fee) + ".";
            return null;
        }

        public bool Store(OwnedCarData c, out string message)
        {
            message = CheckStore(c);
            if (message != null) return false;
            StartCoroutine(StoreRoutine(c, OwnedCars.VehicleOf(c)));
            message = "Storing your " + c.DisplayName + "...";
            return true;
        }

        public bool Retrieve(OwnedCarData c, out string message)
        {
            message = CheckRetrieve(c);
            if (message != null) return false;
            StartCoroutine(RetrieveRoutine(c));
            message = "Bringing up your " + c.DisplayName + "...";
            return true;
        }

        /// <summary>Tows one of your cars from wherever it is into storage (paid).</summary>
        public bool Tow(OwnedCarData c, out string message)
        {
            message = CheckTow(c);
            if (message != null) return false;
            long fee = Shop.ShopService.Discounted(TowFee);
            if (!Bank.TryWithdraw(NetAccounts.Current, fee, DisplayName + ": tow " + c.DisplayName + " [" + c.plate + "]", out message)) return false;
            OwnedCars.Store(c, DisplayName);
            message = "Your " + c.DisplayName + " was towed into storage for " + Bank.Format(fee) + ".";
            DeviceSounds.Cash();
            Raise(CarStored, c);
            return true;
        }

        static void Raise(Action<OwnedCarData> e, OwnedCarData c)
        {
            try { e?.Invoke(c); } catch (Exception ex) { Debug.LogException(ex); }
        }

        void Hold(CityVehicle v, Vector3 pos, Quaternion rot)
        {
            if (v == null) return;
            v.transform.SetPositionAndRotation(pos, rot);
            if (v.Body != null) { v.Body.position = pos; v.Body.rotation = rot; }
        }

        static void Freeze(CityVehicle v)
        {
            v.scriptedPose = true;
            if (v.Body == null) return;
            if (!v.Body.isKinematic) { v.Body.linearVelocity = Vector3.zero; v.Body.angularVelocity = Vector3.zero; }
            v.Body.isKinematic = true;
            v.Body.interpolation = RigidbodyInterpolation.None;
        }

        static void Release(CityVehicle v)
        {
            if (v == null) return;
            v.scriptedPose = false;
            if (v.Body == null) return;
            v.Body.isKinematic = false;
            v.Body.interpolation = RigidbodyInterpolation.Interpolate;
            v.Body.WakeUp();
        }

        /// <summary>The lift pose to park a car on: facing out of the door, or the way it already faces if that's closer.</summary>
        Quaternion ParkRotation(Quaternion current)
        {
            var flip = _liftRot * Quaternion.Euler(0f, 180f, 0f);
            return Quaternion.Angle(current, _liftRot) <= Quaternion.Angle(current, flip) ? _liftRot : flip;
        }

        IEnumerator StoreRoutine(OwnedCarData c, CityVehicle v)
        {
            Busy = true;
            BusyText = "Storing your " + c.DisplayName + "...";
            Freeze(v);
            var p0 = v.transform.position;
            var r0 = v.transform.rotation;
            var r1 = ParkRotation(Quaternion.Euler(0f, r0.eulerAngles.y, 0f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
            {
                if (v == null) break;
                float e = Mathf.SmoothStep(0f, 1f, t);
                Hold(v, Vector3.Lerp(p0, _liftUp, e), Quaternion.Slerp(r0, r1, e));
                yield return null;
            }
            // Down it goes.
            for (float t = 0f; t < 1f; t += Time.deltaTime / 3.2f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                var p = _liftUp + Vector3.down * ((_pitDepth + 0.3f) * e);
                _lift.position = p;
                Hold(v, p, r1);
                yield return null;
            }
            OwnedCars.Store(c, DisplayName);
            Raise(CarStored, c);
            HUDMessages.Show(c.DisplayName.ToUpperInvariant() + " STORED AT " + DisplayName.ToUpperInvariant(), Accent);
            HUDAudio.Play(HUDAudio.Pickup, 0.6f, 0.9f);
            yield return RaiseLift(2.4f, null, Quaternion.identity);
            Busy = false;
            BusyText = null;
        }

        IEnumerator RetrieveRoutine(OwnedCarData c)
        {
            Busy = true;
            BusyText = "Bringing up your " + c.DisplayName + "...";
            var down = _liftUp + Vector3.down * (_pitDepth + 0.3f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.8f)
            {
                _lift.position = Vector3.Lerp(_liftUp, down, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            _lift.position = down;
            var v = OwnedCars.Spawn(c, down, _liftRot, scripted: true);
            if (v != null) Freeze(v);
            yield return RaiseLift(3.2f, v, _liftRot);
            Release(v);
            Busy = false;
            BusyText = null;
            Raise(CarRetrieved, c);
            HUDMessages.Show("YOUR " + c.DisplayName.ToUpperInvariant() + " IS READY", Accent);
            HUDAudio.Play(HUDAudio.Pickup, 0.7f, 1.2f);
        }

        IEnumerator RaiseLift(float seconds, CityVehicle carry, Quaternion carryRot)
        {
            var from = _lift.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                var p = Vector3.Lerp(from, _liftUp, Mathf.SmoothStep(0f, 1f, t));
                _lift.position = p;
                if (carry != null) Hold(carry, p, carryRot);
                yield return null;
            }
            _lift.position = _liftUp;
            if (carry != null) Hold(carry, _liftUp + Vector3.up * 0.02f, carryRot);
        }

        void OnDestroy()
        {
            // Leaving the world mid-animation: whatever was on the lift stays a normal car.
            if (Busy)
                foreach (var v in CityVehicle.All)
                    if (v != null && v.scriptedPose && OnLift(v.transform.position, 1f)) Release(v);
        }
    }

    /// <summary>The terminal in a public garage (store / take out / tow your cars).</summary>
    public class GarageTerminal : CityInteractable
    {
        public PublicGarage Garage;

        public override string Prompt => "Use parking terminal";

        public override void Interact()
        {
            if (Garage == null || OverlayWindow.IsOpen || DeviceScreen.IsOpen || Time.frameCount - OverlayWindow.LastClosedFrame <= 1) return;
            var why = Garage.IsPrivate && PublicGarage.AccessCheck != null ? PublicGarage.AccessCheck(Garage) : null;
            if (why != null)
            {
                HUDAudio.Play(HUDAudio.Deny);
                HUDMessages.Show(why, HUDTheme.Hot);
                return;
            }
            GarageWindow.Open(Garage);
        }
    }
}
