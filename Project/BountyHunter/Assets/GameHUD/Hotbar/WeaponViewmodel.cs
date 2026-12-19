using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD
{
    /// <summary>
    /// First-person view of the held item, in your character's own hands: the character model's arms (cut out of
    /// the model) reach for the item's grips with IK and close their fingers round it. Animates equipping, sway and
    /// walk bob, recoil (pistol slide, shotgun pump), magazine changes (the left hand pulls the old one out and
    /// pushes a new one in), loading shotgun shells, blade swings, injecting a stim into your arm and using a med
    /// case. The weapon lifts when you walk up against a wall.
    /// </summary>
    public class WeaponViewmodel : MonoBehaviour
    {
        /// <summary>
        /// Lower the item out of view (e.g. while talking to someone), the same way it moves when you switch items.
        /// </summary>
        public static bool Lowered;

        /// <summary>
        /// Raise the left wrist into view to look at what's worn on it (the armband): the held item goes down out of
        /// sight and the left forearm comes up across the bottom of the screen, back of the hand up.
        /// </summary>
        public static bool WristUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLowered() { Lowered = false; WristUp = false; }

        float _lower, _wrist;
        bool _armsShown;
        Camera _cam;

        /// <summary>Raised at the end of every frame's posing (arms and item are in place): attach things to the arms here.</summary>
        public event System.Action Posed;
        /// <summary>The left arm (null until the arms are built).</summary>
        public HumanArm LeftArm => _armL;
        public HumanArm RightArm => _armR;
        /// <summary>The arms' renderers (the character's arm cut, or the stand-in gloved arms).</summary>
        public IReadOnlyList<Renderer> ArmRenderers => _armRenderers;
        /// <summary>Bumped every time the arms are rebuilt (new character).</summary>
        public int ArmsVersion { get; private set; }
        /// <summary>The arms are drawn this frame.</summary>
        public bool ArmsShown => _armsShown;
        /// <summary>0..1: how far the left wrist is raised (see <see cref="WristUp"/>).</summary>
        public float WristBlend => Mathf.SmoothStep(0f, 1f, _wrist);

        const float TargetReach = 0.6f, TargetPalm = 0.084f;
        static readonly RaycastHit[] WallHits = new RaycastHit[12];
        static readonly Vector3 AnchorR = new Vector3(0.155f, -0.25f, -0.07f), AnchorL = new Vector3(-0.155f, -0.25f, -0.07f);

        ItemDefinition _shown;
        bool _hasShown, _hidden, _visibleSet;
        ItemInstance _item;
        HoldStyle _style;
        Light _flash;
        float _equip, _kick, _swing = 1f, _flashT, _bobPhase, _bobWeight, _slideT, _pumpT = 1f, _wall, _breath;
        Vector3 _lastCamPos;
        Quaternion _lastCamRot;
        Vector2 _sway;

        // arms
        GameObject _armsModel;
        float _armsHeight = 1.7f, _armsYaw;
        bool _armsDirty = true;
        Transform _armsRoot;
        HumanArm _armL, _armR;
        readonly List<Renderer> _armRenderers = new List<Renderer>();

        /// <summary>
        /// Aiming down sights, 0 (hip) .. 1 (the sight line on the centre of the screen). Set every frame by
        /// <see cref="HeldItemController"/>.
        /// </summary>
        public float Aim { get; set; }
        /// <summary>The full-screen scope view is up: the gun and arms are hidden.</summary>
        public bool ScopeView { get; set; }
        /// <summary>Colliders under this (e.g. the car you're riding in) don't count as walls.</summary>
        public Transform IgnoreRoot { get; set; }
        /// <summary>Your own walking speed for the bob (m/s); negative = work it out from the camera's movement.</summary>
        public float BobSpeed { get; set; } = -1f;
        /// <summary>0..1: how far the gun is lifted because you're up against a wall (no aiming then).</summary>
        public float WallBlend => _wall;

        /// <summary>Kept for older callers; <see cref="ReloadProgress"/> / <see cref="UseProgress"/> drive the animation now.</summary>
        public float ReloadBlend { get; set; }
        public float UseBlend { get; set; }
        /// <summary>0..1 through a reload, -1 when not reloading.</summary>
        public float ReloadProgress { get; set; } = -1f;
        /// <summary>0..1 through using a consumable, -1 when not.</summary>
        public float UseProgress { get; set; } = -1f;
        /// <summary>0..1 while a memory chip sits in the armband during its use animation (the band lights up).</summary>
        public float ChipGlow { get; private set; }

        public Vector3 MuzzlePosition => _item != null ? _item.MuzzlePosition : transform.position + transform.forward * 0.5f - transform.up * 0.15f;
        /// <summary>The item model currently in your hands (null when empty-handed).</summary>
        public ItemInstance Item => _item;
        public bool ArmsFromModel { get; private set; }
        /// <summary>How far each wrist is from its grip after the last frame (metres, for checks).</summary>
        public float RightError => _armR != null ? _armR.LastError : 0f;
        public float LeftError => _armL != null ? _armL.LastError : 0f;

        void Awake()
        {
            var flashGo = new GameObject("Muzzle Flash");
            flashGo.transform.SetParent(transform, false);
            _flash = flashGo.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.range = 7f;
            _flash.intensity = 0f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;
            _lastCamPos = transform.parent != null ? transform.parent.position : Vector3.zero;
            _lastCamRot = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        }

        /// <summary>Your character's model: its arms are the ones you see. Null = plain gloved arms.</summary>
        public void SetArms(GameObject characterModel, float height, float modelYaw)
        {
            if (characterModel == _armsModel && Mathf.Approximately(height, _armsHeight) && !_armsDirty) return;
            _armsModel = characterModel;
            _armsHeight = height > 0.1f ? height : 1.7f;
            _armsYaw = modelYaw;
            _armsDirty = true;
        }

        public void Show(ItemDefinition item)
        {
            if (_hasShown && item == _shown) return;
            _hasShown = true;
            _shown = item;
            _item?.Destroy();
            _item = null;
            _equip = 0f;
            _swing = 1f;
            _pumpT = 1f;
            _slideT = 0f;
            _visibleSet = false;
            if (item == null) { SetArmsVisible(false); return; }
            _item = ItemInstance.Create(item, transform, gameObject.layer, false, "Model: " + item.DisplayName);
            _style = _item.Model.style;
        }

        public void Kick(float strength, Color flashColor)
        {
            _kick = Mathf.Min(1.5f, _kick + 0.6f * strength);
            _flashT = 1f;
            _flash.color = flashColor;
            _slideT = 1f;
            if (_item != null && _item.Model.pumpAction) _pumpT = -0.12f;   // pump after a short pause
            if (_item != null) _flash.transform.position = _item.MuzzlePosition;
        }

        public void Swing() => _swing = 0f;

        // ================================================================== arms

        void BuildArms()
        {
            _armsDirty = false;
            ArmsVersion++;
            if (_armsRoot != null) Destroy(_armsRoot.gameObject);
            _armsRoot = null;
            _armL = _armR = null;
            _armRenderers.Clear();
            ArmsFromModel = false;
            if (_armsModel != null)
            {
                try { ArmsFromModel = BuildModelArms(); }
                catch (System.Exception e) { Debug.LogWarning("[GameHUD] Couldn't build first-person arms from the character model: " + e.Message); ArmsFromModel = false; }
            }
            if (!ArmsFromModel)
            {
                if (_armsRoot != null) Destroy(_armsRoot.gameObject);
                _armsRoot = HumanArm.BuildStandIn(transform, gameObject.layer, new Color(0.06f, 0.065f, 0.075f), new Color(0.025f, 0.025f, 0.028f), out _armL, out _armR);
                float reach = _armR.Reach;
                if (reach > 0.01f) _armsRoot.localScale = Vector3.one * (TargetReach / reach);
                _armRenderers.AddRange(_armsRoot.GetComponentsInChildren<Renderer>(true));
            }
            SetArmsVisible(_item != null);
        }

        bool BuildModelArms()
        {
            var go = Instantiate(_armsModel, transform);
            go.name = "Arms (" + _armsModel.name + ")";
            _armsRoot = go.transform;
            _armsRoot.localPosition = Vector3.zero;
            _armsRoot.localRotation = Quaternion.Euler(0f, _armsYaw, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            var anim = go.GetComponentInChildren<Animator>();

            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length == 0) return false;
            var right = HumanArm.Create(_armsRoot, false);
            var left = HumanArm.Create(_armsRoot, true);
            if (right == null || left == null || !right.HasFingers) return false;
            if (anim != null) anim.enabled = false;

            var keep = new HashSet<Transform>();
            HumanArm.Collect(right.Upper, keep);
            HumanArm.Collect(left.Upper, keep);
            // Solid (unbendable) hands: cut them off at the wrists; jointed ones go on the bones below.
            var jointed = go.GetComponentInChildren<FirstPersonHands>(true);
            if (jointed != null)
            {
                var hands = new HashSet<Transform>();
                HumanArm.Collect(right.Hand, hands);
                HumanArm.Collect(left.Hand, hands);
                keep.ExceptWith(hands);
            }
            foreach (var smr in smrs)
            {
                System.Func<int, bool> drop = null;
                if (jointed != null)
                {
                    // Much of a solid hand is skinned to the forearm: cut by position too, at the wrists (bind pose).
                    var baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    var bv = baked.vertices;
                    Destroy(baked);
                    var cut = new bool[bv.Length];
                    foreach (var arm in new[] { right, left })
                    {
                        var h = arm.Hand.position;
                        var d = (h - arm.Lower.position).normalized;
                        float margin = arm.PalmLength * Mathf.Max(0.05f, jointed.cutBack);
                        for (int i = 0; i < bv.Length; i++)
                        {
                            if (cut[i]) continue;
                            var p = smr.transform.TransformPoint(bv[i]) - h;
                            if (Vector3.Dot(p, d) > -margin && Vector3.ProjectOnPlane(p, d).magnitude < arm.PalmLength * 2.5f) cut[i] = true;
                        }
                    }
                    drop = i => i < cut.Length && cut[i];
                }
                var arms = HumanArm.ArmsOnly(smr, keep, drop);
                if (arms == null) { smr.enabled = false; continue; }
                smr.sharedMesh = arms;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                smr.skinnedMotionVectors = false;
                _armRenderers.Add(smr);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (!(r is SkinnedMeshRenderer)) r.enabled = false;   // props / accessories off the arms
            if (_armRenderers.Count == 0) return false;

            // Same-size hands for everyone (a cartoon mouse's mitts would fill the screen otherwise); short arms
            // reach the grips by moving the (hidden) shoulders in.
            float reach = right.Reach, palm = right.PalmLength;
            if (reach < 1e-4f || palm < 1e-4f) return false;
            float k = TargetPalm / palm;
            k = Mathf.Min(k, 0.78f / reach);
            if (jointed != null)
            {
                k = Mathf.Clamp(k, 0.8f, Mathf.Max(0.8f, jointed.maxArmScale));
                var skin = ItemPickup.MakeMat(jointed.skin, Color.black, jointed.smoothness, 0f);
                right.AddJointedHand(skin, gameObject.layer, jointed.thickness, _armRenderers, jointed.cutBack);
                left.AddJointedHand(skin, gameObject.layer, jointed.thickness, _armRenderers, jointed.cutBack);
            }
            _armsRoot.localScale *= k;
            // Put the (invisible) body roughly where yours is, so nothing odd shows before the arms are posed.
            var mid = transform.InverseTransformPoint((right.Upper.position + left.Upper.position) * 0.5f);
            _armsRoot.localPosition += (AnchorR + AnchorL) * 0.5f - mid;
            _armR = right;
            _armL = left;
            return true;
        }

        void SetArmsVisible(bool on)
        {
            _armsShown = on && _armRenderers.Count > 0;
            foreach (var r in _armRenderers) if (r != null) r.enabled = on;
        }

        // ================================================================== animation

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        static float Window(float a, float b, float c, float d, float x) => Smooth(a, b, x) * (1f - Smooth(c, d, x));

        /// <summary>Camera-space pose of the right hand's grip point (or the item's centre for two-handed cases).</summary>
        void BasePose(out Vector3 pos, out Quaternion rot)
        {
            switch (_style)
            {
                // A touch further out and canted top-out, so the side of the slide shows over the grip hand.
                case HoldStyle.Pistol: pos = new Vector3(0.105f, -0.138f, 0.35f); rot = Quaternion.Euler(-2f, -5f, -8f); break;
                case HoldStyle.Rifle: pos = new Vector3(0.11f, -0.16f, 0.235f); rot = Quaternion.Euler(0f, -4f, 0f); break;
                case HoldStyle.Shotgun: pos = new Vector3(0.12f, -0.165f, 0.215f); rot = Quaternion.Euler(0f, -5f, 0f); break;
                case HoldStyle.Blade: pos = new Vector3(0.14f, -0.215f, 0.3f); rot = Quaternion.Euler(-52f, -14f, -18f); break;
                case HoldStyle.Injector: pos = new Vector3(0.12f, -0.15f, 0.3f); rot = Quaternion.Euler(22f, -20f, 0f); break;
                case HoldStyle.Case: pos = new Vector3(0.0f, -0.165f, 0.34f); rot = Quaternion.Euler(14f, 0f, 0f); break;
                case HoldStyle.Tablet: pos = new Vector3(0.0f, -0.18f, 0.3f); rot = Quaternion.Euler(40f, 0f, 0f); break;
                case HoldStyle.Bag: pos = new Vector3(0.16f, -0.1f, 0.42f); rot = Quaternion.Euler(0f, -25f, 0f); break;
                default: pos = new Vector3(0.12f, -0.17f, 0.3f); rot = Quaternion.Euler(-10f, -20f, 0f); break;
            }
        }

        /// <summary>The model point that <see cref="BasePose"/> places.</summary>
        Vector3 Pivot => _style == HoldStyle.Case || _style == HoldStyle.Tablet ? Vector3.zero : _item.Model.right.point;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_armsDirty) BuildArms();
            var cam = transform.parent;

            // Sway: the model lags a little behind camera rotation; bob while moving.
            if (cam != null)
            {
                var delta = Quaternion.Inverse(_lastCamRot) * cam.rotation;
                var e = delta.eulerAngles;
                float yaw = Mathf.DeltaAngle(0f, e.y), pitch = Mathf.DeltaAngle(0f, e.x);
                _sway = Vector2.Lerp(_sway, new Vector2(Mathf.Clamp(-yaw * 0.004f, -0.03f, 0.03f), Mathf.Clamp(pitch * 0.004f, -0.03f, 0.03f)), dt * 10f);
                float speed = BobSpeed >= 0f ? BobSpeed : dt > 0f ? Vector3.ProjectOnPlane(cam.position - _lastCamPos, Vector3.up).magnitude / dt : 0f;
                if (speed > 30f) speed = 0f;   // teleport / vehicle
                _bobPhase += dt * Mathf.Clamp(speed, 0f, 9f) * 1.6f;
                _bobWeight = Mathf.Lerp(_bobWeight, Mathf.Clamp01(speed / 4f), dt * 6f);
                _lastCamPos = cam.position;
                _lastCamRot = cam.rotation;
            }

            _flashT = Mathf.MoveTowards(_flashT, 0f, dt * 22f);
            _flash.enabled = _flashT > 0f;
            _flash.intensity = _flashT * 6f;
            _wrist = Mathf.MoveTowards(_wrist, WristUp && !ScopeView ? 1f : 0f, dt * 4.2f);

            if (_item == null)
            {
                _hidden = false;
                // Empty-handed: the arms only show to raise the wrist.
                bool raise = _wrist > 0.001f && _armL != null && _armR != null;
                SetArmsVisible(raise);
                if (raise) PoseEmptyHanded();
                Posed?.Invoke();
                return;
            }
            if (ScopeView != _hidden || !_visibleSet)
            {
                // Behind the scope view you'd only see the inside of the eyepiece.
                _hidden = ScopeView;
                _visibleSet = true;
                _item.SetVisible(!_hidden);
            }
            SetArmsVisible(!_hidden);

            _breath += dt;
            _equip = Mathf.MoveTowards(_equip, 1f, dt * 4.5f);
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 7f);
            _swing = Mathf.MoveTowards(_swing, 1f, dt * 2.6f);
            _slideT = Mathf.MoveTowards(_slideT, 0f, dt * 14f);
            _pumpT = Mathf.MoveTowards(_pumpT, 1f, dt * 2.4f);

            // Up against a wall: lift the muzzle and pull the item in.
            float wallWant = 0f;
            if (cam != null && (_style == HoldStyle.Pistol || _style == HoldStyle.Rifle || _style == HoldStyle.Shotgun || _style == HoldStyle.Blade))
            {
                float len = _style == HoldStyle.Pistol ? 0.55f : 0.75f;
                int n = Physics.SphereCastNonAlloc(cam.position, 0.06f, cam.forward, WallHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var c = WallHits[i].collider;
                    if (c == null || WallHits[i].distance <= 0f || c.transform.IsChildOf(cam.root)) continue;
                    if (IgnoreRoot != null && c.transform.IsChildOf(IgnoreRoot)) continue;
                    nearest = Mathf.Min(nearest, WallHits[i].distance);
                }
                if (nearest < len) wallWant = Mathf.Clamp01(1f - nearest / len) * 1.4f;
            }
            _wall = Mathf.MoveTowards(_wall, Mathf.Clamp01(wallWant), dt * 4f);

            // Aiming down sights quiets the bob, sway and breathing and turns the kick into a short muzzle climb.
            float aim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Aim));
            float loose = 1f - aim * 0.85f;
            BasePose(out var pos, out var rot);
            var bob = new Vector3(Mathf.Cos(_bobPhase) * 0.007f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.009f, 0f) * _bobWeight;
            float breathe = Mathf.Sin(_breath * 1.6f) * 0.0025f;
            _lower = Mathf.MoveTowards(_lower, Lowered || WristUp ? 1f : 0f, dt * 3.5f);
            float equip = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, _equip), Mathf.SmoothStep(0f, 1f, _lower) * 1.3f);
            pos += (bob + new Vector3(_sway.x, _sway.y + breathe, 0f)) * loose;
            pos += new Vector3(0.02f * equip, -0.22f * equip, -0.05f * equip - _kick * 0.045f);
            rot = Quaternion.Euler(-_kick * Mathf.Lerp(8f, 2.6f, aim) + equip * 55f, equip * -10f, 0f) * rot;
            rot = Quaternion.Euler(-38f * _wall, 8f * _wall, 0f) * rot;
            pos += new Vector3(-0.02f, 0.03f, -0.08f) * _wall;

            float reload = ReloadProgress;
            if (reload < 0f && ReloadBlend > 0f) reload = 0.5f;
            bool shotgunLoad = reload >= 0f && _item.Model.pumpAction;
            if (reload >= 0f)
            {
                // Tilt the weapon to see the magazine well / loading port.
                float tilt = Window(0.02f, 0.14f, 0.86f, 0.98f, reload);
                rot = rot * Quaternion.Euler(shotgunLoad ? -6f * tilt : -14f * tilt, 0f, shotgunLoad ? 35f * tilt : -28f * tilt);
                pos += new Vector3(-0.03f, 0.02f, 0.0f) * tilt;
            }

            if (_swing < 1f && _style == HoldStyle.Blade)
            {
                // Wind up over the right shoulder, slash down across, recover.
                float s = _swing;
                float wind = Smooth(0f, 0.22f, s) * (1f - Smooth(0.22f, 0.42f, s));
                float cut = Smooth(0.2f, 0.45f, s) * (1f - Smooth(0.55f, 1f, s));
                pos += new Vector3(0.05f, 0.09f, -0.04f) * wind + new Vector3(-0.2f, -0.05f, 0.12f) * cut;
                rot = Quaternion.Euler(-25f * wind + 55f * cut, 25f * wind - 60f * cut, 20f * wind - 45f * cut) * rot;
            }
            else if (_swing < 1f)
            {
                // Anything else: a quick shove.
                float s = Mathf.Sin(_swing * Mathf.PI);
                pos += new Vector3(-0.05f, 0.02f, 0.12f) * s;
            }

            float use = UseProgress >= 0f ? UseProgress : UseBlend > 0f ? 0.5f : -1f;
            if (use >= 0f && _style == HoldStyle.Case)
            {
                float w = Window(0f, 0.15f, 0.85f, 1f, use);
                pos += new Vector3(0f, 0.04f, -0.08f) * w + new Vector3(0f, Mathf.Sin(use * 40f) * 0.004f, 0f) * w;
                rot = Quaternion.Euler(-25f * w, 0f, 0f) * rot;
            }

            // Place the item: the pivot (right-hand grip) at pos.
            var itemRot = rot;
            var itemPos = pos - itemRot * Pivot;
            if (aim > 0.0001f)
            {
                // Down the sights: the sight line on the camera's axis, the reticle / front post at the centre of
                // the screen. Recoil rocks the gun about the rear sight, so the front sight climbs and settles.
                var adsRot = Quaternion.Euler(-_kick * 2.6f - _sway.y * 8f, _sway.x * 8f, 0f);
                var eye = new Vector3(0f, 0f, _item.SightRelief) + (bob * 0.12f) + new Vector3(0f, breathe * 0.15f, -_kick * 0.028f);
                var adsPos = eye - adsRot * _item.SightLocal;
                itemPos = Vector3.Lerp(itemPos, adsPos, aim);
                itemRot = Quaternion.Slerp(itemRot, adsRot, aim);
            }
            _item.Root.localPosition = itemPos;
            _item.Root.localRotation = itemRot;
            _item.Root.localScale = Vector3.one;

            // Moving parts.
            if (_item.Model.pumpAction)
            {
                float pump = _pumpT < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(_pumpT) * Mathf.PI);
                if (reload >= 0f) pump = Mathf.Max(pump, Mathf.Sin(Mathf.Clamp01((reload - 0.86f) / 0.12f) * Mathf.PI));
                _item.SetSlide(pump);
            }
            else
            {
                float rack = reload >= 0f ? Mathf.Sin(Mathf.Clamp01((reload - 0.84f) / 0.12f) * Mathf.PI) : 0f;
                _item.SetSlide(Mathf.Max(_slideT, rack));
            }
            float magOut = 0f;
            if (reload >= 0f && !shotgunLoad && _item.Mag != null)
            {
                float outA = Smooth(0.16f, 0.38f, reload), inB = Smooth(0.6f, 0.8f, reload);
                magOut = 0.32f * outA * (1f - inB);
            }
            _item.SetMag(magOut, magOut * 25f);

            PoseArms(reload, use, shotgunLoad);
            if (_wrist > 0.001f && _armL != null) PoseWrist(WristBlend);
            _flash.transform.position = _item.MuzzlePosition;
            Posed?.Invoke();
        }

        // ================================================================== wrist (armband)

        /// <summary>Nothing in the hands: the right arm hangs out of sight, the left one comes up to show the wrist.</summary>
        void PoseEmptyHanded()
        {
            _armR.Upper.position = transform.TransformPoint(AnchorR);
            _armL.Upper.position = transform.TransformPoint(AnchorL);
            var down = Quaternion.LookRotation(-transform.up, transform.forward);
            var restR = transform.TransformPoint(new Vector3(0.3f, -0.85f, 0.05f));
            FitReach(_armR, restR, AnchorR);
            _armR.Reach2(restR, down, transform.TransformDirection(new Vector3(0.55f, -1f, -0.15f)));
            _armR.Curl(0.3f, 0.25f, 0.2f);
            var restL = transform.TransformPoint(new Vector3(-0.3f, -0.85f, 0.05f));
            FitReach(_armL, restL, AnchorL);
            _armL.Reach2(restL, down, transform.TransformDirection(new Vector3(-0.55f, -1f, -0.15f)));
            _armL.Curl(0.3f, 0.25f, 0.2f);
            PoseWrist(WristBlend);
        }

        /// <summary>
        /// Where the middle of the forearm just behind the wrist goes on screen while it's raised (0..1 viewport;
        /// x left → right, y bottom → top) and how far in front of the eye.
        /// </summary>
        public static Vector2 WristScreenPoint = new Vector2(0.455f, 0.165f);
        public const float WristDepth = 0.32f;

        /// <summary>Left forearm across the bottom of the view, back of the hand up and tipped towards the eye.</summary>
        void PoseWrist(float w)
        {
            if (w <= 0.001f || _armL == null) return;
            if (_cam == null && transform.parent != null) _cam = transform.parent.GetComponent<Camera>();
            float fov = _cam != null ? _cam.fieldOfView : 70f, aspect = _cam != null ? _cam.aspect : 16f / 9f;
            float tanHalf = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var p = WristScreenPoint;
            var band = new Vector3((p.x - 0.5f) * 2f * tanHalf * aspect * WristDepth, (p.y - 0.5f) * 2f * tanHalf * WristDepth, WristDepth);
            // Rise in from below.
            band += new Vector3(-0.04f, -0.16f, -0.02f) * (1f - w);
            var fingers = new Vector3(0.9f, 0.1f, 0.42f).normalized;
            var back = Vector3.ProjectOnPlane(new Vector3(0.05f, 1f, -0.62f), fingers).normalized;
            float palm = _armL.PalmLength > 0.01f ? _armL.PalmLength : TargetPalm;
            var wrist = transform.TransformPoint(band + fingers * palm * 0.55f);
            var frame = Quaternion.LookRotation(transform.TransformDirection(fingers), transform.TransformDirection(back));
            var pole = transform.TransformDirection(new Vector3(-0.45f, -1f, -0.25f));
            FitReach(_armL, wrist, AnchorL);
            _armL.Reach2(wrist, frame, pole, w);
            _armL.Curl(0.32f, 0.22f, 0.18f, w);
        }

        void PoseArms(float reload, float use, bool shotgunLoad)
        {
            if (_armR == null || _armL == null) return;
            _armR.Upper.position = transform.TransformPoint(AnchorR);
            _armL.Upper.position = transform.TransformPoint(AnchorL);
            var down = -transform.up;
            var poleR = transform.TransformDirection(new Vector3(0.55f, -1f, -0.15f));
            var poleL = transform.TransformDirection(new Vector3(-0.55f, -1f, -0.15f));
            var m = _item.Model;

            // Right hand: always on its grip.
            var right = _item.RightGrip;
            FitReach(_armR, right.point, AnchorR);
            _armR.Hold(right, poleR);

            // Left arm starts hanging out of sight every frame; whatever it does below blends from there.
            var rest = transform.TransformPoint(new Vector3(-0.3f, -0.85f, 0.05f));
            FitReach(_armL, rest, AnchorL);
            _armL.Reach2(rest, Quaternion.LookRotation(down, transform.forward), poleL);
            _armL.Curl(0.3f, 0.25f, 0.2f);

            // Left hand: support grip, the magazine, shells, your own forearm for a stim, or out of sight.
            HandGrip left = default;
            if (m.TwoHanded) left = _item.LeftGrip;
            float leftW = 1f;
            if (reload >= 0f && !shotgunLoad && m.mag != null)
            {
                float onMag = Window(0.08f, 0.16f, 0.82f, 0.92f, reload);
                var mag = _item.MagGrip;
                if (!m.TwoHanded) { left = mag; leftW = onMag; }
                else if (onMag > 0.001f) left = Blend(left, mag, onMag);
            }
            else if (shotgunLoad)
            {
                // Three shells into the loading port, then pump.
                float p = Mathf.InverseLerp(0.1f, 0.84f, reload);
                float cycle = Mathf.Repeat(p * 3f, 1f);
                float push = p >= 1f ? 0f : Mathf.Sin(cycle * Mathf.PI);
                var port = _item.Root.TransformPoint(m.loadPort);
                var below = port + _item.Root.TransformDirection(new Vector3(-0.03f, -0.14f, -0.02f));
                var pt = Vector3.Lerp(below, port + _item.Root.TransformDirection(new Vector3(0f, -0.035f, 0f)), push);
                var shell = HandGrip.Palm(pt, _item.Root.TransformDirection(new Vector3(0f, 0.6f, 1f)), _item.Root.TransformDirection(new Vector3(-0.3f, -1f, 0f)), 0.55f, 0.6f);
                float onPort = Window(0.06f, 0.12f, 0.84f, 0.9f, reload);
                left = Blend(left, shell, onPort);
            }
            if (use >= 0f && _style == HoldStyle.Injector)
            {
                // Raise the left forearm across the view; jab the injector into it.
                float raise = Window(0f, 0.18f, 0.85f, 1f, use);
                var armPose = HandGrip.Palm(transform.TransformPoint(new Vector3(-0.02f, -0.2f, 0.36f)), transform.TransformDirection(new Vector3(0.9f, 0.05f, 0.35f)), transform.TransformDirection(Vector3.up), 0.35f, 0.3f);
                left = armPose;
                leftW = raise;
                FitReach(_armL, armPose.point, AnchorL);
                _armL.Hold(armPose, poleL, raise);
                if (raise > 0.01f)
                {
                    // Needle onto the forearm.
                    float jab = Window(0.25f, 0.42f, 0.7f, 0.85f, use);
                    var forearm = Vector3.Lerp(_armL.Lower.position, _armL.Hand.position, 0.55f) + transform.up * 0.035f;
                    var needleDir = (forearm - _item.MuzzlePosition).normalized;
                    if (jab > 0.001f)
                    {
                        var aim = Quaternion.FromToRotation(_item.Root.forward, needleDir) * _item.Root.rotation;
                        var tipLocal = m.muzzle;
                        var targetTip = Vector3.Lerp(forearm + transform.up * 0.08f, forearm, jab);
                        _item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, aim, raise);
                        var tipNow = _item.Root.TransformPoint(tipLocal);
                        _item.Root.position += (targetTip - tipNow) * raise * jab;
                        right = _item.RightGrip;
                        FitReach(_armR, right.point, AnchorR);
                        _armR.Hold(right, poleR);
                    }
                }
                _armL.Curl(0.35f, 0.3f, 0.3f, raise);
                left.valid = false;
            }
            ChipGlow = 0f;
            if (use >= 0f && _item.Item != null && _item.Item.iconShape == ItemIconShape.Chip)
            {
                // A memory chip into the armband: the left wrist comes up, the chip goes into the band's slot (the end
                // with the contacts first), the band lights up while it reads, then the chip comes back out.
                float raise = Window(0f, 0.16f, 0.86f, 1f, use);
                PoseWrist(raise);
                float bring = Window(0.1f, 0.4f, 0.76f, 0.95f, use);
                if (bring > 0.001f)
                {
                    var top = _armL.HandFrame * Vector3.up;   // the back of the forearm: the band's face
                    var slot = Vector3.Lerp(_armL.Lower.position, _armL.Hand.position, 0.8f) + top * 0.03f;
                    float push = Smooth(0.4f, 0.54f, use) * (1f - Smooth(0.74f, 0.86f, use));
                    var tipTarget = slot + top * Mathf.Lerp(0.045f, -0.006f, push);
                    var tipLocal = m.muzzle.sqrMagnitude > 1e-8f ? m.muzzle : Vector3.up * 0.02f;
                    var aim = Quaternion.FromToRotation(_item.Root.TransformDirection(tipLocal.normalized), -top) * _item.Root.rotation;
                    _item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, aim, bring);
                    var tipNow = _item.Root.TransformPoint(tipLocal);
                    _item.Root.position += (tipTarget - tipNow) * bring;
                    right = _item.RightGrip;
                    FitReach(_armR, right.point, AnchorR);
                    _armR.Hold(right, poleR);
                }
                ChipGlow = Smooth(0.5f, 0.6f, use) * (1f - Smooth(0.86f, 1f, use));
                left.valid = false;
            }
            if (left.valid && leftW > 0.001f)
            {
                FitReach(_armL, left.point, AnchorL);
                _armL.Hold(left, poleL, leftW);
            }
        }

        /// <summary>Lets a too-short arm reach: slides its shoulder towards the target (the body isn't drawn).</summary>
        void FitReach(HumanArm arm, Vector3 target, Vector3 anchorLocal)
        {
            var s = transform.TransformPoint(anchorLocal);
            float reach = arm.GripReach * 0.97f;
            var to = target - s;
            float d = to.magnitude;
            if (d > reach && d > 1e-4f) arm.Upper.position = s + to / d * (d - reach);
            else arm.Upper.position = s;
        }

        static HandGrip Blend(HandGrip a, HandGrip b, float t)
        {
            if (!a.valid) return b;
            if (!b.valid || t <= 0f) return a;
            if (t >= 1f) return b;
            var g = t < 0.5f ? a : b;
            g.point = Vector3.Lerp(a.point, b.point, t);
            g.axis = Vector3.Slerp(a.axis, b.axis, t);
            g.back = Vector3.Slerp(a.back, b.back, t);
            g.fingers = Mathf.Lerp(a.fingers, b.fingers, t);
            g.index = Mathf.Lerp(a.index, b.index, t);
            g.thumb = Mathf.Lerp(a.thumb, b.thumb, t);
            if (a.kind != b.kind)
            {
                // Different grip types: approximate with whichever dominates.
                g.kind = t < 0.5f ? a.kind : b.kind;
                g.axis = t < 0.5f ? a.axis : b.axis;
            }
            return g;
        }

        void OnDestroy()
        {
            _item?.Destroy();
            if (_armsRoot != null) Destroy(_armsRoot.gameObject);
        }
    }
}
