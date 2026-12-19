using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CyberpunkCity
{
    /// <summary>
    /// First-person player: move, mouse look, sprint, jump and flashlight on the keys set in Options ▸ Controls
    /// (<see cref="Keybinds"/>). Esc frees the cursor, click to capture it again.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CityPlayerController : MonoBehaviour
    {
        public static CityPlayerController Active { get; private set; }

        /// <summary>
        /// Set by UI (e.g. the GameHUD inventory) while it needs a free mouse cursor:
        /// clicks then won't re-capture the cursor, and use / interact input is ignored.
        /// </summary>
        public static bool UIWantsCursor;

        /// <summary>
        /// Set by UI that takes keyboard input (e.g. the laptop / armband hologram with text fields): movement,
        /// jump, flashlight and the HUD hotkeys are ignored while it is true.
        /// </summary>
        public static bool UIWantsKeyboard;

        /// <summary>Multiplies <see cref="lookSensitivity"/> (Options ▸ Controls ▸ Mouse Sensitivity).</summary>
        public static float LookSensitivityScale = 1f;

        /// <summary>Inverts vertical mouse look (Options ▸ Controls ▸ Invert Mouse Y).</summary>
        public static bool InvertLookY;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off in this project, so statics survive between play sessions.
            UIWantsCursor = false;
            UIWantsKeyboard = false;
        }

        public Camera playerCamera;
        public Light flashlight;

        public float walkSpeed = 4.5f;
        public float sprintSpeed = 8.5f;
        public float jumpHeight = 1.1f;
        public float gravity = -22f;
        public float lookSensitivity = 0.12f;
        public float eyeHeight = 1.65f;

        [Header("Modifiers (set by the player's character and its abilities)")]
        [Tooltip("Multiplies walk and sprint speed.")]
        public float speedMultiplier = 1f;
        [Tooltip("Multiplies jump height.")]
        public float jumpMultiplier = 1f;
        [Tooltip("Multiplies knockback from hits and blasts.")]
        public float knockbackMultiplier = 1f;

        [Header("Aiming (set by the held weapon)")]
        [Tooltip("Multiplies movement speed while aiming down sights.")]
        public float aimMoveMultiplier = 1f;
        [Tooltip("No sprinting (aiming down sights; Shift holds your breath behind a scope instead).")]
        public bool sprintBlocked;
        [Tooltip("Multiplies mouse look so a zoomed-in view turns at the same speed on screen.")]
        public float lookZoomScale = 1f;

        /// <summary>How fast the player is walking (world space, m/s; zero in a car).</summary>
        public Vector3 MoveVelocity { get; private set; }
        public bool IsGrounded => _cc != null && _cc.enabled && _cc.isGrounded;

        CharacterController _cc;
        Vector2 _recoilPending;
        float _recoilRecover;
        CityPlayerDriver _driver;
        float _yaw, _pitch;
        Vector3 _velocity;
        Vector3 _push;                  // horizontal knockback, decays over time
        CityMovingPlatform _platform;   // what we're standing on (elevator car), if it moves
        int _airFrames;

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _driver = GetComponent<CityPlayerDriver>();
            _yaw = transform.eulerAngles.y;
        }

        /// <summary>The player is in a car, at the wheel or riding along (the walking controls are paused).</summary>
        public bool InVehicle => _driver != null && _driver.InVehicle;
        /// <summary>At the wheel: hands busy, no weapons or abilities.</summary>
        public bool IsDriving => _driver != null && _driver.InVehicle && !_driver.IsPassenger;
        /// <summary>In a passenger seat: weapons work, abilities don't.</summary>
        public bool IsPassenger => _driver != null && _driver.IsPassenger;

        /// <summary>
        /// Weapon recoil: the view kicks up by <paramref name="up"/> degrees (and sideways by <paramref name="side"/>)
        /// over a few frames, then about half of it settles back.
        /// </summary>
        public void AddRecoil(float up, float side)
        {
            if (_driver == null) _driver = GetComponent<CityPlayerDriver>();
            if (_driver != null && _driver.InVehicle) { _driver.AddLookKick(up, side); return; }
            _recoilPending += new Vector2(side, up);
        }

        void Start() => SetCursorLocked(true);

        /// <summary>Moves the player instantly (CharacterController must be disabled while teleporting).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (_driver == null) _driver = GetComponent<CityPlayerDriver>();
            if (_driver != null && _driver.InVehicle) _driver.Exit(true);   // respawns / co-op teleports get you out of the car first
            if (_cc == null) _cc = GetComponent<CharacterController>();
            _cc.enabled = false;
            transform.position = position;
            _yaw = rotation.eulerAngles.y;
            _pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (playerCamera != null) playerCamera.transform.localRotation = Quaternion.identity;
            _velocity = Vector3.zero;
            _push = Vector3.zero;
            _recoilPending = Vector2.zero;
            _recoilRecover = 0f;
            _cc.enabled = true;
        }

        /// <summary>Knocks the player back (blasts, charges). The horizontal part fades out; the vertical part launches.</summary>
        public void AddImpulse(Vector3 velocity)
        {
            velocity *= Mathf.Max(0f, knockbackMultiplier);
            _push += new Vector3(velocity.x, 0f, velocity.z);
            if (velocity.y > 0f) _velocity.y = Mathf.Max(_velocity.y, velocity.y);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (_driver == null) _driver = GetComponent<CityPlayerDriver>();
            if (_driver != null && _driver.InVehicle)
            {
                // CityPlayerDriver has the wheel; keep the cursor handling and the look angles in step with the car.
#if ENABLE_INPUT_SYSTEM
                var k = UIWantsKeyboard ? null : Keyboard.current;
                if (k != null && k.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
                var m = Mouse.current;
                if (m != null && m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !UIWantsCursor) SetCursorLocked(true);
#endif
                _yaw = transform.eulerAngles.y;
                _pitch = 0f;
                _velocity = Vector3.zero;
                _push = Vector3.zero;
                _platform = null;
                _recoilPending = Vector2.zero;
                _recoilRecover = 0f;
                MoveVelocity = Vector3.zero;
                return;
            }
            Vector2 move = Vector2.zero, look = Vector2.zero;
            bool sprint = false, jump = false;
#if ENABLE_INPUT_SYSTEM
            var kb = UIWantsKeyboard ? null : Keyboard.current;
            var mouse = Mouse.current;
            if (!UIWantsKeyboard)
            {
                if (Keybinds.KeyHeld(GameAction.MoveForward)) move.y += 1;
                if (Keybinds.KeyHeld(GameAction.MoveBack)) move.y -= 1;
                if (Keybinds.KeyHeld(GameAction.MoveRight)) move.x += 1;
                if (Keybinds.KeyHeld(GameAction.MoveLeft)) move.x -= 1;
                move += Keybinds.PadMove;   // left stick: walk as fast as it's pushed
                sprint = Keybinds.Held(GameAction.Sprint);
                jump = Keybinds.Down(GameAction.Jump);
                if (kb != null && kb.escapeKey.wasPressedThisFrame && !Keybinds.CaptureBusy) SetCursorLocked(false);
                if (Keybinds.Down(GameAction.Flashlight) && flashlight != null) flashlight.enabled = !flashlight.enabled;
            }
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !UIWantsCursor) SetCursorLocked(true);
                if (Cursor.lockState == CursorLockMode.Locked) look = mouse.delta.ReadValue();
            }
#endif
            float sens = lookSensitivity * LookSensitivityScale * Mathf.Max(0.01f, lookZoomScale);
            _yaw += look.x * sens;
            _pitch -= look.y * sens * (InvertLookY ? -1f : 1f);
            PadLook(Time.deltaTime);
            ApplyRecoil(Time.deltaTime);
            _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (playerCamera != null) playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            var wish = transform.right * move.x + transform.forward * move.y;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            if (sprintBlocked) sprint = false;
            float speed = (sprint ? sprintSpeed : walkSpeed) * Mathf.Max(0f, speedMultiplier) * Mathf.Clamp(aimMoveMultiplier, 0f, 1f);
            MoveVelocity = wish * speed + _push;

            // Ride moving platforms (elevator): apply the platform's movement this frame first.
            if (_platform != null && _platform.Frame == Time.frameCount && _platform.Delta.sqrMagnitude > 0f)
                _cc.Move(_platform.Delta);

            if (_cc.isGrounded && _velocity.y < 0f) _velocity.y = -2f;
            if (_cc.isGrounded && jump) _velocity.y = Mathf.Sqrt(jumpHeight * Mathf.Max(0f, jumpMultiplier) * -2f * gravity);
            _velocity.y += gravity * Time.deltaTime;
            _push = Vector3.MoveTowards(_push, Vector3.zero, (_cc.isGrounded ? 22f : 6f) * Time.deltaTime);
            _cc.Move((wish * speed + _push + Vector3.up * _velocity.y) * Time.deltaTime);
            if (_cc.isGrounded) _airFrames = 0;
            else if (++_airFrames > 8) _platform = null;
        }

        float _padTurnBoost;

        /// <summary>
        /// Right stick camera (Options ▸ Controls ▸ Gamepad): degrees per second, scaled like the mouse when zoomed
        /// in. Held hard left / right it speeds up after a moment so you can spin round, and it slows a little
        /// while the crosshair is on an enemy.
        /// </summary>
        void PadLook(float dt)
        {
            if (Cursor.lockState != CursorLockMode.Locked || UIWantsCursor) { _padTurnBoost = 0f; return; }
            var pl = Keybinds.PadLook;
            if (pl.sqrMagnitude < 1e-6f) { _padTurnBoost = 0f; return; }
            _padTurnBoost = Mathf.Abs(pl.x) > 0.92f ? Mathf.Min(1f, _padTurnBoost + dt * 2.2f) : Mathf.Max(0f, _padTurnBoost - dt * 6f);
            float rate = Mathf.Max(0.05f, Keybinds.PadLookSensitivity) * Mathf.Max(0.01f, lookZoomScale) * PadAimSlowdown();
            _yaw += pl.x * (210f + 150f * _padTurnBoost) * rate * dt;
            _pitch -= pl.y * 145f * rate * dt * (Keybinds.PadInvertY ? -1f : 1f);
        }

        /// <summary>0.55 while the crosshair is on something alive that can be shot (controller aim help), else 1.</summary>
        float PadAimSlowdown()
        {
            if (!Keybinds.PadAimAssist || playerCamera == null) return 1f;
            var t = playerCamera.transform;
            if (!Physics.Raycast(t.position, t.forward, out var hit, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return 1f;
            if (hit.collider.transform.IsChildOf(transform)) return 1f;
            var d = hit.collider.GetComponentInParent<GameHUD.IDamageable>();
            return d != null && d.IsAlive ? 0.55f : 1f;
        }

        /// <summary>Kicks the view up quickly, then lets part of it settle back down.</summary>
        void ApplyRecoil(float dt)
        {
            if (_recoilPending.sqrMagnitude > 1e-6f)
            {
                var step = _recoilPending * Mathf.Clamp01(dt * 24f);
                _recoilPending -= step;
                _yaw += step.x;
                _pitch -= step.y;
                _recoilRecover += step.y * 0.55f;
            }
            else if (_recoilRecover > 0f)
            {
                float r = Mathf.Min(_recoilRecover, dt * (1.5f + _recoilRecover * 7f));
                _recoilRecover -= r;
                _pitch += r;
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.6f) _platform = hit.collider.GetComponentInParent<CityMovingPlatform>();
        }

        /// <summary>Builds the default first-person player (used when no player prefab is assigned).</summary>
        public static CityPlayerController CreateDefault(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Player") { tag = "Player" };
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;

            var camGo = new GameObject("Player Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.AddComponent<Camera>();
            // Close enough that the gun in your hands (its stock is only a few cm away) never gets cut off.
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 3500f;
            cam.fieldOfView = 70f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CityInteractor>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.TemporalAntiAliasing;   // smooth, filmic edges on fine textures

            var flGo = new GameObject("Flashlight");
            flGo.transform.SetParent(camGo.transform, false);
            flGo.transform.localPosition = new Vector3(0.25f, -0.2f, 0.1f);
            var fl = flGo.AddComponent<Light>();
            fl.type = LightType.Spot;
            fl.range = 28f;
            fl.spotAngle = 55f;
            fl.innerSpotAngle = 30f;
            fl.intensity = 12f;
            fl.color = new Color(0.9f, 0.95f, 1f);
            fl.shadows = LightShadows.None;
            fl.enabled = false;

            var pc = go.AddComponent<CityPlayerController>();
            pc.playerCamera = cam;
            pc.flashlight = fl;
            // Steal and drive cars (E on a car).
            go.AddComponent<CityPlayerDriver>();

            // Health bar, hotbar (weapons / items) and inventory with backpacks. Also adds
            // PlayerHealth, PlayerInventory and HeldItemController.
            go.AddComponent<GameHUD.PlayerHUD>();
            // Circular minimap (top-right) with shop / home / bounty markers, and the full city map (M).
            go.AddComponent<GameHUD.Minimap>();
            go.AddComponent<GameHUD.WorldMap>();
            return pc;
        }
    }
}
