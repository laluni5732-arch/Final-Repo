using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Devices
{
    /// <summary>
    /// The holo armband every hunter wears on their left wrist (it replaced the old HSC tablet). Press the Armband key
    /// (B by default; Options ▸ Controls) and the wrist comes up into view: the band projects a hologram of the NEXUS
    /// OS with every installed app (HSC bounties, VaultLine bank, Police, Notes and whatever you add). Press the key
    /// again, or Esc on the home screen, to put it away. It works on foot and in cars (the car brakes while you look).
    ///
    /// From code:
    /// <code>
    /// Armband.Open();                 // home screen
    /// Armband.Open("Police");         // straight into an app (its Name or class name)
    /// Armband.Close();
    /// if (Armband.IsOpen) ...
    /// </code>
    /// Apps are ordinary <see cref="DeviceApp"/> classes (see Devices/README.md); they show up on the armband by default.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class Armband : MonoBehaviour
    {
        /// <summary>Where the band sits on the forearm (0 = elbow, 1 = wrist).</summary>
        public const float Along = 0.8f;

        static Armband _instance;

        WeaponViewmodel _vm;
        ArmbandModel _fp;
        int _fpVersion = -1, _openedFrame = -10;
        Camera _cam;

        /// <summary>The hologram is up (not counting one that is folding away).</summary>
        public static bool IsOpen
        {
            get
            {
                var d = DeviceScreen.Current;
                return d != null && d.IsHologram && !d.IsClosing;
            }
        }

        /// <summary>Raises the armband and opens the hologram (on its home screen, or straight into <paramref name="app"/>).</summary>
        public static DeviceScreen Open(string app = null, string argument = null) => DeviceScreen.Open(DeviceKind.Armband, app, argument);

        public static void Close()
        {
            if (IsOpen) DeviceScreen.CloseCurrent();
        }

        /// <summary>Is the hunter free to raise the armband right now (in the world, alive, no other screen up)?</summary>
        public static bool CanOpen
        {
            get
            {
                var pc = CityPlayerController.Active;
                if (pc == null || !pc.isActiveAndEnabled || Time.timeScale <= 0f) return false;
                if (CityPlayerController.UIWantsKeyboard || CityPlayerController.UIWantsCursor || DeviceScreen.IsOpen) return false;
                if (Keybinds.CaptureBusy) return false;
                var hp = pc.GetComponent<PlayerHealth>();
                return hp == null || hp.IsAlive;
            }
        }

        /// <summary>
        /// The projector lens on screen (pixels) while the raised wrist is in view, and how far it's raised (0..1).
        /// False when the arm isn't drawn (driving, scoped, third-person cameras).
        /// </summary>
        public static bool TryGetEmitterScreen(out Vector2 screen, out float raised)
        {
            screen = default;
            raised = 0f;
            var a = _instance;
            if (a == null || a._fp == null || a._vm == null || !a._vm.ArmsShown) return false;
            raised = a._vm.WristBlend;
            if (raised <= 0.001f) return false;
            if (a._cam == null) return false;
            var sp = a._cam.WorldToScreenPoint(a._fp.Emitter.position);
            if (sp.z <= 0.01f) return false;
            screen = sp;
            return true;
        }

        /// <summary>The first-person band (null until the arms have been seen). For effects that need its position.</summary>
        public static ArmbandModel FirstPersonModel => _instance != null ? _instance._fp : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("Holo Armband");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<Armband>();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            Detach();
            WeaponViewmodel.WristUp = false;
        }

        // ================================================================== per frame

        void Update()
        {
            var pc = CityPlayerController.Active;
            if (pc != null && !Keybinds.CaptureBusy)
            {
                if (IsOpen)
                {
                    // The same key puts it away (unless it's being typed into a text field; mouse buttons click apps).
                    if (Time.frameCount != _openedFrame && Keybinds.Down(GameAction.Armband, false) && !Typing() && !PhoneCall.HandleArmbandKey()) Close();
                }
                else if (Keybinds.Down(GameAction.Armband) && PhoneCall.HandleArmbandKey())
                {
                    // Answered a ringing call instead of opening the hologram.
                }
                else if (Keybinds.Down(GameAction.Armband) && CanOpen)
                {
                    Open();
                    _openedFrame = Time.frameCount;
                }
            }
            WeaponViewmodel.WristUp = IsOpen;
            Track(pc);
        }

        static bool Typing()
        {
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            if (sel == null) return false;
            var f = sel.GetComponent<InputField>();
            return f != null && f.isFocused;
        }

        /// <summary>Follows the player's first-person arms (they're rebuilt when the character changes).</summary>
        void Track(CityPlayerController pc)
        {
            WeaponViewmodel vm = null;
            if (pc != null)
            {
                var held = pc.GetComponent<HeldItemController>();
                if (held != null) vm = held.Viewmodel;
                _cam = pc.playerCamera != null ? pc.playerCamera : Camera.main;
            }
            if (vm == _vm) return;
            Detach();
            _vm = vm;
            if (_vm != null) _vm.Posed += OnPosed;
        }

        void Detach()
        {
            if (_vm != null) _vm.Posed -= OnPosed;
            _vm = null;
            _fp?.Destroy();
            _fp = null;
            _fpVersion = -1;
        }

        /// <summary>The viewmodel just posed the arms: put the band on the left forearm.</summary>
        void OnPosed()
        {
            if (_vm == null) return;
            var arm = _vm.LeftArm;
            if (arm == null || !_vm.ArmsShown)
            {
                _fp?.SetVisible(false);
                return;
            }
            if (_fp == null || _fpVersion != _vm.ArmsVersion)
            {
                _fp?.Destroy();
                _fpVersion = _vm.ArmsVersion;
                _fp = ArmbandModel.Create(_vm.transform, _vm.gameObject.layer, FitRadius(arm, _vm.ArmRenderers), false, "Holo Armband (first person)");
            }
            _fp.SetVisible(true);
            _fp.Place(arm.Lower.position, arm.Hand.position, arm.HandFrame * Vector3.up, Along);
            _fp.SetActivity(Mathf.Max(IsOpen ? _vm.WristBlend : 0f, _vm.ChipGlow));
        }

        /// <summary>The band's inner radius for an arm: measured off the arm's mesh, or a typical wrist if that fails.</summary>
        static float FitRadius(HumanArm arm, System.Collections.Generic.IReadOnlyList<Renderer> renderers)
        {
            float palm = arm.PalmLength > 0.01f ? arm.PalmLength : 0.084f;
            float r = ArmbandModel.MeasureForearm(renderers, arm.Lower.position, arm.Hand.position, Along);
            if (r < palm * 0.22f || r > palm * 0.85f) r = palm * 0.42f;
            return r;
        }

        // ================================================================== other bodies

        /// <summary>
        /// Puts an armband on a character model's left forearm (other players in co-op, your own body in a car). The
        /// model must be in its bind (T) pose, palms down. Returns null if it has no left arm.
        /// </summary>
        public static ArmbandModel AttachTo(Transform modelRoot, Transform forearm, Transform hand)
        {
            if (modelRoot == null || forearm == null || hand == null) return null;
            try
            {
                float len = Vector3.Distance(forearm.position, hand.position);
                if (len < 0.02f) return null;
                float r = ArmbandModel.MeasureForearm(modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(), forearm.position, hand.position, Along);
                if (r < len * 0.05f || r > len * 0.3f) r = len * 0.12f;
                var band = ArmbandModel.Create(forearm, forearm.gameObject.layer, r, true);
                float s = forearm.lossyScale.x;
                if (Mathf.Abs(s) > 1e-5f) band.Root.localScale = Vector3.one / s;
                band.Place(forearm.position, hand.position, modelRoot.up, Along);
                return band;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Devices] Couldn't fit an armband on " + modelRoot.name + ": " + e.Message);
                return null;
            }
        }
    }
}
