using System;
using System.Collections;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>The local hunter's body bits other district scripts need.</summary>
    public static class LocalPlayer
    {
        public static GameObject Go => CityPlayerSpawner.Player;
        public static PlayerHealth Health => Go != null ? Go.GetComponent<PlayerHealth>() : null;
        public static CityPlayerController Controller => Go != null ? Go.GetComponent<CityPlayerController>() : null;
        public static Vector3 Position => Go != null ? Go.transform.position : Vector3.zero;
    }

    /// <summary>
    /// A full-screen black fade over everything (sleeping, being carried off by the EMTs, waking up in hospital).
    /// <see cref="Run"/> fades to black, calls the middle step, holds, and fades back in.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        static ScreenFade _instance;
        Image _black;
        Text _caption;
        float _alpha;

        public static bool Busy { get; private set; }
        public static float Alpha => _instance != null ? _instance._alpha : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; Busy = false; }

        static ScreenFade Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("Screen Fade");
                DontDestroyOnLoad(go);
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 95;
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                _instance = go.AddComponent<ScreenFade>();
                var root = (RectTransform)go.transform;
                _instance._black = Devices.DeviceUI.Img(root, Color.black, null, "Black");
                _instance._black.rectTransform.FillParent();
                _instance._black.raycastTarget = false;
                _instance._caption = Devices.DeviceUI.Text(root, "", Devices.DeviceFonts.Heavy, 34, Color.white, TextAnchor.MiddleCenter, false, "Caption");
                _instance._caption.rectTransform.FillParent(200f, 0f, 200f, 0f);
                _instance._caption.supportRichText = true;
                _instance.Apply(0f);
                return _instance;
            }
        }

        void Apply(float a)
        {
            _alpha = a;
            _black.color = new Color(0f, 0f, 0f, a);
            _caption.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 2f - 1f));
            _black.enabled = a > 0.001f;
            _caption.enabled = a > 0.5f && !string.IsNullOrEmpty(_caption.text);
        }

        // The sequence in flight: its steps that haven't run yet. Another Run (or this object going away) must
        // still run them, or whoever waits on them (the EMT carry-off, a mission's way in or out) waits forever
        // and the hunter is stuck where they are.
        Action _pendingMiddle, _pendingDone;

        /// <summary>Fade out, do <paramref name="middle"/> while it's black (with an optional caption), then fade back in.</summary>
        public static void Run(float fadeOut, float hold, float fadeIn, Action middle, string caption = null, Action done = null)
        {
            var f = Instance;
            f.StopAllCoroutines();
            // A flushed step may itself start a fade: finish that one too before this one takes over.
            for (int guard = 0; guard < 4 && (f._pendingMiddle != null || f._pendingDone != null); guard++)
            {
                f.Flush();
                f.StopAllCoroutines();
            }
            f.StartCoroutine(f.Sequence(fadeOut, hold, fadeIn, middle, caption, done));
        }

        static bool _quitting;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HookQuit() { _quitting = false; Application.quitting -= OnQuit; Application.quitting += OnQuit; }
        static void OnQuit() => _quitting = true;

        /// <summary>Runs whatever an interrupted sequence still owed (its middle step, then its done step).</summary>
        void Flush()
        {
            var m = _pendingMiddle;
            var d = _pendingDone;
            _pendingMiddle = null;
            _pendingDone = null;
            Busy = false;
            if (m != null)
            {
                try { m(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (d != null)
            {
                try { d(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        void OnDisable()
        {
            // Destroyed or switched off mid-fade (leaving the game): finish the owed steps, clear the screen.
            StopAllCoroutines();
            if (_quitting) { _pendingMiddle = null; _pendingDone = null; Busy = false; return; }
            Flush();
            if (_black != null && _caption != null) Apply(0f);
        }

        /// <summary>Snaps to a level of black (0 = clear) without a sequence (the downed screen dims with this).</summary>
        public static void Set(float alpha, string caption = null)
        {
            if (Busy) return;
            var f = Instance;
            f._caption.text = caption ?? "";
            f.Apply(Mathf.Clamp01(alpha));
        }

        IEnumerator Sequence(float fadeOut, float hold, float fadeIn, Action middle, string caption, Action done)
        {
            Busy = true;
            _pendingMiddle = middle;
            _pendingDone = done;
            _caption.text = caption ?? "";
            float start = _alpha;
            for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
            {
                Apply(Mathf.Lerp(start, 1f, t / fadeOut));
                yield return null;
            }
            Apply(1f);
            _pendingMiddle = null;
            try { middle?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            float until = Time.unscaledTime + hold;
            while (Time.unscaledTime < until) yield return null;
            for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
            {
                Apply(Mathf.Lerp(1f, 0f, t / fadeIn));
                yield return null;
            }
            Apply(0f);
            _caption.text = "";
            Busy = false;
            _pendingDone = null;
            try { done?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>
    /// A bed you can sleep in (the apartment, your houses, your hotel room): fades out, heals you fully, makes it
    /// your home, and saves the game.
    /// </summary>
    public class RestBed : CityInteractable
    {
        public string facilityId = "";
        public string place = "";

        /// <summary>Every RestBed in the world (the city is DontSave, so FindObjectsByType can't see them).</summary>
        public static readonly System.Collections.Generic.List<RestBed> All = new System.Collections.Generic.List<RestBed>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => All.Clear();

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        /// <summary>The apartment's bed (no facility: always yours), or null.</summary>
        public static RestBed Apartment
        {
            get
            {
                foreach (var b in All) if (b != null && string.IsNullOrEmpty(b.facilityId)) return b;
                return null;
            }
        }

        /// <param name="bedCentre">Where the bed itself is from <paramref name="mattressTop"/> (in the bed's own frame), when
        /// the spot isn't over its middle: the E trigger goes over the bed, not half over whatever stands at its foot.</param>
        public static RestBed Create(Transform parent, Vector3 mattressTop, Quaternion rotation, string facilityId, string place, Vector3 bedCentre = default)
        {
            var go = new GameObject("Bed (" + (string.IsNullOrEmpty(place) ? "home" : place) + ")");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(mattressTop, rotation);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = new Vector3(bedCentre.x, 0.15f, bedCentre.z);
            bc.size = new Vector3(1.5f, 0.6f, 2.1f);
            var b = go.AddComponent<RestBed>();
            b.facilityId = facilityId ?? "";
            b.place = place ?? "";
            return b;
        }

        string Denied
        {
            get
            {
                var f = CityFacilities.Find(facilityId);
                if (f == null) return null;
                if (f.kind == FacilityKind.House && !DistrictState.OwnsHouse(facilityId)) return "Not your bed (this house isn't yours)";
                if (f.kind == FacilityKind.Hotel && !DistrictState.HasHotelRoom(facilityId)) return "Not your room (book one at the front desk)";
                return null;
            }
        }

        public override string Prompt => Denied ?? (DistrictState.Home == facilityId ? "Sleep (heal + save)" : "Sleep here (heal, save + make it home)");

        public override void Interact()
        {
            if (ScreenFade.Busy || OverlayWindow.IsOpen) return;
            var why = Denied;
            if (why != null) { HUDAudio.Play(HUDAudio.Deny); HUDMessages.Show(why, HUDTheme.Hot); return; }
            var hp = LocalPlayer.Health;
            if (hp != null && !hp.IsAlive) return;
            if (Downed.IsDown) return;
            ScreenFade.Run(0.7f, 1.1f, 0.9f, () =>
            {
                if (hp != null && hp.IsAlive) hp.Heal(hp.Max);
                bool newHome = DistrictState.Home != facilityId;
                DistrictState.SetHome(facilityId);
                bool saved = GameMenu.GameFlow.Save(true);
                string where = string.IsNullOrEmpty(place) ? "your apartment" : place;
                HUDMessages.Show((newHome ? "Home is now " + where + ".  " : "Rested.  ") + (saved ? "Game saved." : "Couldn't save right now."), HUDTheme.Accent);
            }, "<size=22>Z  z  z</size>");
        }
    }

    /// <summary>
    /// Looking at a locked door (a house that isn't yours, hotel rooms you haven't booked) tells you why it won't open.
    /// </summary>
    public class LockedDoorPrompt : CityInteractable
    {
        public CitySlidingDoor door;
        public string facilityId;

        public static LockedDoorPrompt Add(CitySlidingDoor door, string facilityId)
        {
            if (door == null) return null;
            var p = door.gameObject.AddComponent<LockedDoorPrompt>();
            p.door = door;
            p.facilityId = facilityId ?? "";
            return p;
        }

        bool Allowed => door == null || door.allowOpen == null || door.allowOpen();

        public override string Prompt
        {
            get
            {
                var f = CityFacilities.Find(facilityId);
                if (Allowed)
                    return f != null && f.kind == FacilityKind.Hotel ? "Your room (walk up to open)" : "Home (walk up to open)";
                if (f == null) return "Locked";
                if (f.kind == FacilityKind.House) return $"Locked: {f.name} ({(f.price > 0 ? "for sale, " + Devices.Bank.Format(f.price) : "private")})";
                if (f.kind == FacilityKind.Hotel) return "Guests only (book a room at the front desk)";
                return "Locked";
            }
        }

        public override void Interact()
        {
            if (Allowed) return;
            HUDAudio.Play(HUDAudio.Deny);
            var f = CityFacilities.Find(facilityId);
            HUDMessages.Show(f != null && f.kind == FacilityKind.House
                ? "Locked. Buy the house at the FOR SALE sign out front."
                : "Locked. Book a room with the front desk clerk.", HUDTheme.Hot);
        }
    }
}
