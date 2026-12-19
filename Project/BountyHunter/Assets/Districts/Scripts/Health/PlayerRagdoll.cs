using System.Collections.Generic;
using Characters;
using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Districts
{
    /// <summary>
    /// The local hunter's own body going limp: when they go down (or die) their character drops as a ragdoll, thrown
    /// the way the hit sent them, and the view pulls out to a third-person camera looking at it until they're revived,
    /// carried off by the EMTs or respawn. A car hitting them hard on foot knocks them flat for a couple of seconds
    /// too; they get up where they landed.
    /// </summary>
    [DefaultExecutionOrder(10001)]   // after DownedController's camera pose
    public class PlayerRagdoll : MonoBehaviour
    {
        /// <summary>A car at least this fast (m/s) knocks the hunter off their feet.</summary>
        public float knockdownSpeed = 7f;
        public float knockdownSeconds = 2.2f;

        public static PlayerRagdoll Instance { get; private set; }
        /// <summary>The hunter's body is a ragdoll right now (down, dead or knocked flat).</summary>
        public static bool Active => Instance != null && Instance._double != null && Instance._double.Alive;
        /// <summary>Knocked flat but alive: no control until they get up.</summary>
        public static bool KnockedDown => Active && Instance._knocked;

        RagdollDouble _double;
        GameObject _player;
        bool _knocked, _wasAlive = true;
        float _knockSince, _hitAt = -99f;
        Vector3 _hitVel, _lastPos, _vel;
        bool _hasLast;

        // The view while the body lies there.
        Camera _cam, _playerCam;
        readonly List<AudioListener> _listeners = new List<AudioListener>();
        readonly List<Renderer> _hidden = new List<Renderer>();
        CityPlayerController _pc;
        HeldItemController _held;
        bool _heldWas;
        float _yaw, _pitch = 18f, _dist = 3.4f, _settledAt = -1f;

        void Awake() => Instance = this;

        void OnEnable() => CityTrafficSystem.PlayerRunOver += OnRunOver;

        void OnDisable()
        {
            CityTrafficSystem.PlayerRunOver -= OnRunOver;
            End();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnRunOver(Vector3 throwVel, float speed)
        {
            _hitAt = Time.time;
            _hitVel = throwVel;
            if (speed < knockdownSpeed || _double != null) return;
            var hp = LocalPlayer.Health;
            if (hp == null || !hp.IsAlive) return;   // the death path takes it (with this throw)
            if (CityPlayerDriver.LocalVehicle != null || IntroCinematicPlaying()) return;
            Begin(throwVel * 1.15f, knocked: true);
        }

        static bool IntroCinematicPlaying() => Story.IntroCinematic.Playing;

        void Update()
        {
            var player = CityPlayerSpawner.Player;
            if (player != _player)
            {
                End();
                _player = player;
                _hasLast = false;
                _wasAlive = true;
            }
            if (player == null) return;
            var hp = LocalPlayer.Health;
            bool alive = hp == null || hp.IsAlive;

            // How fast the body is moving (the throw for a death that wasn't a car).
            var pos = player.transform.position;
            if (_hasLast && Time.deltaTime > 0f) _vel = Vector3.Lerp(_vel, (pos - _lastPos) / Time.deltaTime, 0.5f);
            _lastPos = pos;
            _hasLast = true;
            if (!HumanRagdoll.IsFinite(_vel) || _vel.sqrMagnitude > 60f * 60f) _vel = Vector3.zero;

            if (!alive && _wasAlive && _double == null && CanRagdoll())
            {
                // Down: the body drops (or flies, when a car did it).
                var v = Time.time - _hitAt < 0.5f ? _hitVel * 1.15f : _vel * 0.8f + Vector3.up * 0.3f;
                Begin(v, knocked: false);
            }
            else if (!alive && _knocked && _double != null)
            {
                _knocked = false;   // knocked flat and then died there: stays down
                RestoreHeld();
            }
            _wasAlive = alive;

            if (_double == null) return;
            if (!_double.Alive) { End(); return; }

            if (_knocked)
            {
                _knockSince += Time.deltaTime;
                if (_knockSince >= knockdownSeconds && (_double.Settled || _knockSince > knockdownSeconds + 3f)) GetUp();
                return;
            }
            // Revived, respawned, in the hospital bed, in a film: the body goes.
            if (alive || Downed.Controller != null && Downed.Controller.Phase == DownPhase.Hospital || IntroCinematicPlaying())
            {
                End();
                return;
            }
            // Crewmates and the EMTs come to where the body lies, not where the hit was.
            if (_double.Settled)
            {
                if (_settledAt < 0f) _settledAt = Time.time;
                if (Time.time - _settledAt < 0.5f) MovePlayerToBody(player);
            }
            else _settledAt = -1f;
        }

        bool CanRagdoll()
        {
            if (IntroCinematicPlaying() || ScreenFade.Busy) return false;
            if (CityPlayerDriver.LocalVehicle != null) return false;   // dies in a seat: the car HUD / exit handle it
            var pc = LocalPlayer.Controller;
            return pc != null && pc.playerCamera != null;
        }

        void Begin(Vector3 velocity, bool knocked)
        {
            var player = CityPlayerSpawner.Player;
            if (player == null) return;
            var character = PlayerCharacter.Local != null ? PlayerCharacter.Local.Definition : null;
            _double = RagdollDouble.Spawn(character, player.transform.position, player.transform.rotation, velocity, "Player Ragdoll");
            if (_double == null) return;
            _knocked = knocked;
            _knockSince = 0f;
            _settledAt = -1f;
            _pc = player.GetComponent<CityPlayerController>();
            _yaw = player.transform.eulerAngles.y;
            _pitch = 20f;
            _dist = 3.4f;
            if (knocked)
            {
                if (_pc != null) _pc.enabled = false;
                _held = player.GetComponent<HeldItemController>();
                _heldWas = _held != null && _held.enabled;
                if (_held != null) _held.enabled = false;
            }
            TakeCamera(player);
        }

        void GetUp()
        {
            var player = _player;
            var hips = _double != null ? _double.Hips : null;
            var hp = LocalPlayer.Health;
            if (player != null && hips != null && (hp == null || hp.IsAlive))
            {
                var at = HumanRagdoll.GroundUnder(hips.position);
                var cc = player.GetComponent<CharacterController>();
                float r = cc != null ? cc.radius : 0.35f, h = cc != null ? cc.height : 1.8f;
                if (SafeSpot.Find(at, r, h, 4f, player.transform, out var free)) at = free;
                else at = player.transform.position;   // nowhere better: back where the hit happened
                var face = Quaternion.Euler(0f, _yaw, 0f);
                if (_pc != null)
                {
                    _pc.enabled = true;
                    _pc.Teleport(at, face);
                }
            }
            else if (_pc != null && (hp == null || hp.IsAlive)) _pc.enabled = true;
            End();
        }

        /// <summary>Takes the body away and gives the first-person view back.</summary>
        void End()
        {
            if (_double != null) _double.Destroy();
            _double = null;
            if (_knocked && _pc != null)
            {
                var hp = _pc.GetComponent<PlayerHealth>();
                if (hp == null || hp.IsAlive) _pc.enabled = true;
            }
            _knocked = false;
            RestoreHeld();
            GiveCameraBack();
        }

        void RestoreHeld()
        {
            if (_held != null && _heldWas) _held.enabled = true;
            _held = null;
            _heldWas = false;
        }

        void MovePlayerToBody(GameObject player)
        {
            var hips = _double.Hips;
            if (hips == null) return;
            var at = HumanRagdoll.GroundUnder(hips.position);
            if ((at - player.transform.position).sqrMagnitude < 0.25f) return;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null && SafeSpot.Find(at, cc.radius, cc.height, 2.5f, player.transform, out var free)) at = free;
            if (cc != null) cc.enabled = false;
            player.transform.position = at;
            if (cc != null) cc.enabled = true;
        }

        // ================================================================== the third-person view

        void TakeCamera(GameObject player)
        {
            if (_cam != null) return;
            _playerCam = _pc != null ? _pc.playerCamera : null;
            if (_playerCam == null) return;
            var go = new GameObject("Ragdoll Camera") { tag = "MainCamera" };
            _cam = go.AddComponent<Camera>();
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = _playerCam.farClipPlane;
            _cam.fieldOfView = Mathf.Clamp(_playerCam.fieldOfView, 55f, 80f);
            _cam.cullingMask = _playerCam.cullingMask;
            _cam.allowHDR = _playerCam.allowHDR;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            var pd = _playerCam.GetUniversalAdditionalCameraData();
            if (pd != null)
            {
                data.renderPostProcessing = pd.renderPostProcessing;
                data.antialiasing = pd.antialiasing;
                data.antialiasingQuality = pd.antialiasingQuality;
                data.volumeLayerMask = pd.volumeLayerMask;
                data.renderShadows = pd.renderShadows;
            }
            go.transform.SetPositionAndRotation(_playerCam.transform.position, _playerCam.transform.rotation);
            foreach (var l in player.GetComponentsInChildren<AudioListener>())
                if (l.enabled) { l.enabled = false; _listeners.Add(l); }
            go.AddComponent<AudioListener>();
            _playerCam.enabled = false;
            // First-person arms, the held item and the armband would float where the head was.
            foreach (var r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; _hidden.Add(r); }
        }

        void GiveCameraBack()
        {
            if (_cam != null) Destroy(_cam.gameObject);
            _cam = null;
            if (_playerCam != null) _playerCam.enabled = true;
            _playerCam = null;
            foreach (var l in _listeners) if (l != null) l.enabled = true;
            _listeners.Clear();
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
        }

        void LateUpdate()
        {
            if (_cam == null || _double == null || !_double.Alive) return;
            var hips = _double.Hips;
            if (hips == null) return;
            float dt = Time.unscaledDeltaTime;
            // Look around the body with the mouse (when the cursor is captured), else drift slowly round it.
            var mouse = Mouse.current;
            bool looked = false;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f)
            {
                var d = mouse.delta.ReadValue() * 0.12f * CityPlayerController.LookSensitivityScale;
                if (d.sqrMagnitude > 0.0001f) looked = true;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y * (CityPlayerController.InvertLookY ? -1f : 1f), -5f, 70f);
            }
            var pad = Gamepad.current;
            if (pad != null && !CityPlayerController.UIWantsCursor && Time.timeScale > 0f)
            {
                var s = pad.rightStick.ReadValue();
                if (s.sqrMagnitude > 0.04f)
                {
                    looked = true;
                    _yaw += s.x * 120f * dt;
                    _pitch = Mathf.Clamp(_pitch - s.y * 80f * dt * (CityPlayerController.InvertLookY ? -1f : 1f), -5f, 70f);
                }
            }
            if (!looked) _yaw += dt * 6f;
            var target = hips.position + Vector3.up * 0.25f;
            var dir = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.back;
            float dist = _dist;
            int mask = Physics.DefaultRaycastLayers & ~(1 << CityLayers.Pedestrian);
            if (Physics.SphereCast(target, 0.2f, dir, out var hit, dist, mask, QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(0.6f, hit.distance - 0.1f);
            var want = target + dir * dist;
            var t = _cam.transform;
            float k = 1f - Mathf.Exp(-dt * 6f);
            t.position = Vector3.Lerp(t.position, want, k);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(target - t.position, Vector3.up), k * 1.5f);
        }
    }
}
