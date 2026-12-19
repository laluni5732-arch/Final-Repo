using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.UI;

namespace Coop
{
    /// <summary>
    /// Another player in your world: their character's model (or a hunter built from shapes in their colour, or
    /// your own humanoid model at Resources/Coop/PlayerModel), smoothly following their network position, with a
    /// name tag (HSC handle + Hunter ID), and their held item really in their hands: the arms hold its grips, the
    /// upper body aims where they look, and shots (recoil, slide / pump, tracers from the muzzle), blade swings,
    /// reloads and stims / med cases play. In a car they sit in their seat (hands on the wheel when driving).
    /// Bounties your game runs can fight them too (<see cref="IBountyHunter"/>): their hits are sent to that player.
    /// </summary>
    [DefaultExecutionOrder(-100)]   // seat placement runs before the body's procedural pose
    public class RemotePlayer : MonoBehaviour, IBountyHunter
    {
        const float RenderDelay = 0.12f;
        public const string CustomModelPath = "Coop/PlayerModel";

        struct Snap { public float t; public Vector3 pos; public float yaw, pitch, speed; }

        public CoopPlayer Player { get; private set; }
        /// <summary>The item in their hands (null = empty-handed).</summary>
        public ItemDefinition HeldItem => _hold != null ? _hold.Item : _shapeItem?.Item;
        /// <summary>Their character's hands (null for the shape-built stand-in).</summary>
        public HeldItemPose Hands => _hold;
        /// <summary>Sitting in a car seat right now.</summary>
        public bool Seated => _seated;

        // ------------------------------------------------------------------ IBountyHunter

        /// <summary>Fightable: in the world, not away, not hidden (e.g. their character's Vanish).</summary>
        public bool Targetable => this != null && isActiveAndEnabled && _snaps.Count > 0 && (_flags & (CoopPlayer.FlagAway | CoopPlayer.FlagHidden)) == 0 &&
                                  !InUnseenCar;

        /// <summary>In another place than us (a story arena we're not in, or the streets while we're in one): not shown.</summary>
        public bool Elsewhere => Player != null && Player.space != BountyHunters.LocalSpace;

        /// <summary>In a car only their game has (a taxi, a police cruiser): nothing of them to see or shoot here.</summary>
        bool InUnseenCar => (_flags & CoopPlayer.FlagDriving) != 0 && !_seated && !CityVehicles.SeatOf(Player != null ? Player.id : (byte)255, out _, out _);
        public bool Alive => (_flags & CoopPlayer.FlagAlive) != 0;
        /// <summary>From their character's passives (small, quiet characters are noticed from closer).</summary>
        public float Noticeability => _notice;
        public Transform Root => this != null ? transform : null;
        public Vector3 EyePosition => transform.position + Vector3.up * _eye;
        public Vector3 Velocity => _velocity;

        public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
        {
            if (!Targetable || !Alive || Player == null) return false;
            CoopSession.SendHunterDamage(Player.id, damage, point, knockback);
            return true;
        }

        void OnEnable()
        {
            BountyHunters.Register(this);
            CityNet.RegisterPlayer(transform);     // doors, elevator sensors and traffic see them
        }

        void OnDisable()
        {
            BountyHunters.Unregister(this);
            CityNet.UnregisterPlayer(transform);
        }

        Vector3 _velocity;
        string _builtCharacter = "";
        float _height = 1.8f, _eye = 1.62f, _notice = 1f;
        readonly List<Snap> _snaps = new List<Snap>();
        Transform _body, _torso, _head, _lLeg, _rLeg, _lArm, _rArm, _gun;
        BountyRig _rig;
        HeldItemPose _hold;
        Devices.ArmbandModel _band;
        ItemInstance _shapeItem;          // the shape-built hunter (no humanoid rig) holds it on its arm
        Light _flashlight, _muzzle;
        Canvas _tag;
        Text _name, _id;
        Material _suit, _accent, _visor;
        float _phase, _speed, _pitch, _muzzleT, _deadT;
        byte _flags = CoopPlayer.FlagAlive;
        string _heldKey = "";
        bool _seated;
        readonly List<(LineRenderer line, float t)> _tracers = new List<(LineRenderer, float)>();
        static Material _tracerMat;

        public static RemotePlayer Create(CoopPlayer p)
        {
            var go = new GameObject("Co-op Player - " + p.profile.DisplayName);
            var rp = go.AddComponent<RemotePlayer>();
            rp.Player = p;
            go.transform.SetPositionAndRotation(p.hasState ? p.position : Vector3.zero, Quaternion.Euler(0f, p.yaw, 0f));
            rp.Build();
            rp.SetProfile(p);
            rp.SetHeld(p.heldItem, p.heldKind, p.heldColor);
            if (p.hasState) rp.PushState(p.position, p.yaw, p.pitch, p.speed, p.flags);
            return rp;
        }

        // ================================================================== building

        static Material NewMat(Color c, float smooth = 0.4f, Color? emission = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(shader) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        Transform Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());   // no friendly collisions or friendly fire
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        static Transform Pivot(Transform parent, Vector3 localPos, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        void Build()
        {
            var color = Player.Color;
            _suit = NewMat(new Color(0.07f, 0.08f, 0.1f), 0.55f);
            _accent = NewMat(color * 0.5f, 0.6f, color * 2.2f);
            _visor = NewMat(Color.black, 0.9f, color * 4f);
            BuildBody();
            BuildTag();
        }

        /// <summary>The body: their character's model (or the default hunter), hands for the held item, flashlight. Rebuilt if their character changes.</summary>
        void BuildBody()
        {
            if (_rig != null) _rig.Posed -= OnPosed;
            _hold?.Destroy();
            _hold = null;
            _band?.Destroy();
            _band = null;
            _shapeItem?.Destroy();
            _shapeItem = null;
            if (_body != null) Destroy(_body.gameObject);
            _torso = _head = _lLeg = _rLeg = _lArm = _rArm = _gun = null;
            _rig = null;
            _builtCharacter = Player.profile.character ?? "";
            var character = Characters.CharacterRoster.Find(_builtCharacter);
            _height = character != null ? character.height : 1.8f;
            _eye = character != null ? character.eyeHeight : 1.62f;
            _notice = character != null ? character.PassiveStats.noticeDistance : 1f;

            _body = Pivot(transform, Vector3.zero, "Body");
            if (character != null && character.model != null)
            {
                // The character they picked for this playthrough.
                _rig = Characters.CharacterModels.Spawn(character, _body, 0.65f);   // walks procedurally, like the bounties
                _head = _rig != null ? _rig.Head : null;
            }
            else
            {
                var custom = Resources.Load<GameObject>(CustomModelPath);
                if (custom != null) BuildCustom(custom);
                else BuildHunter();
            }
            if (_tag != null) _tag.transform.localPosition = new Vector3(0f, _height + 0.45f, 0f);

            // Hands for held items (the model is still in its T-pose here, which the arms calibrate from).
            if (_rig != null && _rig.IsHumanoid)
            {
                _hold = new HeldItemPose(transform, _rig.transform, _height, _rig.Spine, _rig.Chest, _rig.LThigh, _rig.LShin, _rig.RThigh, _rig.RShin);
                if (_hold.Valid) _rig.Posed += OnPosed;
                else _hold = null;
                // Their holo armband on the left forearm, like everyone's.
                _band = Devices.Armband.AttachTo(_rig.transform, _rig.LForeArm, _rig.LHand);
            }
            if (_hold == null)
            {
                // No usable arms: the item sits on the right arm (shape hunter) or in front of the chest.
                var gunParent = _rArm != null ? _rArm : _body;
                _gun = Pivot(gunParent, _rArm != null ? new Vector3(0f, -0.62f, 0f) : new Vector3(0.25f, _height * 0.62f, 0.25f), "Held Item");
                if (_rArm != null) _gun.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            var head = _head != null ? _head : _body;
            var fl = new GameObject("Flashlight");
            fl.transform.SetParent(head, false);
            fl.transform.localPosition = new Vector3(0.12f, 0f, 0.2f);
            _flashlight = fl.AddComponent<Light>();
            _flashlight.type = LightType.Spot;
            _flashlight.range = 24f;
            _flashlight.spotAngle = 55f;
            _flashlight.intensity = 10f;
            _flashlight.color = new Color(0.9f, 0.95f, 1f);
            _flashlight.shadows = LightShadows.None;
            _flashlight.enabled = false;

            if (_muzzle == null)
            {
                var mz = new GameObject("Muzzle Flash");
                mz.transform.SetParent(transform, false);
                _muzzle = mz.AddComponent<Light>();
                _muzzle.type = LightType.Point;
                _muzzle.range = 7f;
                _muzzle.intensity = 0f;
                _muzzle.shadows = LightShadows.None;
            }
        }

        void BuildHunter()
        {
            // ~1.8 m tall, feet at the origin.
            _torso = Pivot(_body, new Vector3(0f, 1.0f, 0f), "Torso");
            Part(_torso, PrimitiveType.Capsule, new Vector3(0f, 0.25f, 0f), new Vector3(0.48f, 0.38f, 0.3f), _suit, "Chest");
            Part(_torso, PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.155f), new Vector3(0.3f, 0.05f, 0.02f), _accent, "Chest Light");
            Part(_torso, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.42f, 0.08f, 0.28f), _accent, "Belt");

            _head = Pivot(_torso, new Vector3(0f, 0.7f, 0f), "Head");
            Part(_head, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.26f, 0.29f, 0.27f), _suit, "Helmet");
            Part(_head, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.115f), new Vector3(0.22f, 0.07f, 0.06f), _visor, "Visor");

            _lArm = Pivot(_torso, new Vector3(-0.3f, 0.5f, 0f), "Left Arm");
            Part(_lArm, PrimitiveType.Capsule, new Vector3(0f, -0.33f, 0f), new Vector3(0.13f, 0.34f, 0.13f), _suit, "Arm");
            _rArm = Pivot(_torso, new Vector3(0.3f, 0.5f, 0f), "Right Arm");
            Part(_rArm, PrimitiveType.Capsule, new Vector3(0f, -0.33f, 0f), new Vector3(0.13f, 0.34f, 0.13f), _suit, "Arm");

            _lLeg = Pivot(_body, new Vector3(-0.13f, 0.92f, 0f), "Left Leg");
            Part(_lLeg, PrimitiveType.Capsule, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.46f, 0.17f), _suit, "Leg");
            Part(_lLeg, PrimitiveType.Cube, new Vector3(0f, -0.5f, 0.09f), new Vector3(0.1f, 0.06f, 0.02f), _accent, "Knee Light");
            _rLeg = Pivot(_body, new Vector3(0.13f, 0.92f, 0f), "Right Leg");
            Part(_rLeg, PrimitiveType.Capsule, new Vector3(0f, -0.45f, 0f), new Vector3(0.17f, 0.46f, 0.17f), _suit, "Leg");
            Part(_rLeg, PrimitiveType.Cube, new Vector3(0f, -0.5f, 0.09f), new Vector3(0.1f, 0.06f, 0.02f), _accent, "Knee Light");
        }

        void BuildCustom(GameObject prefab)
        {
            var model = Instantiate(prefab, _body);
            model.name = "Model";
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            var rs = model.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.size.y > 0.01f) model.transform.localScale *= 1.8f / b.size.y;
                b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                model.transform.position += Vector3.up * (transform.position.y - b.min.y);
            }
            // Mixamo / humanoid rigs walk procedurally (same rig as the bounties).
            _rig = model.AddComponent<BountyRig>();
            _rig.Stride = 0.65f;
            _rig.Hunch = 0f;
            _rig.Init(transform, null);
            _head = _rig.Head;
            _rArm = null;
        }

        void BuildTag()
        {
            var go = new GameObject("Name Tag", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, _height + 0.45f, 0f);
            _tag = go.AddComponent<Canvas>();
            _tag.renderMode = RenderMode.WorldSpace;
            _tag.sortingOrder = 5;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(600f, 120f);
            rt.localScale = Vector3.one * 0.004f;

            var bg = DeviceUI.Img(rt, new Color(0.01f, 0.02f, 0.03f, 0.6f), DeviceUI.Chamfer, "Bg");
            bg.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 104f));
            _name = DeviceUI.Text(rt, "", DeviceFonts.Display, 40, Color.white, TextAnchor.MiddleCenter, false, "Name");
            _name.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(600f, 56f));
            _id = DeviceUI.Text(rt, "", DeviceFonts.BodyBold, 30, new Color(0.75f, 0.85f, 0.95f), TextAnchor.MiddleCenter, false, "Id");
            _id.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(600f, 40f));
        }

        // ================================================================== network input

        public void SetProfile(CoopPlayer p)
        {
            Player = p;
            if (_name == null) return;
            if (_body != null && (p.profile.character ?? "") != _builtCharacter)
            {
                BuildBody();   // they're playing someone else now (e.g. their character loaded after joining)
                _heldKey = null;
                SetHeld(p.heldItem, p.heldKind, p.heldColor);
            }
            _name.text = p.profile.DisplayName;
            _name.color = Color.Lerp(p.Color, Color.white, 0.25f);
            var character = Characters.CharacterRoster.Find(p.profile.character);
            string who = character != null ? character.displayName.ToUpperInvariant() : "HUNTER";
            _id.text = who + (p.isHost ? "   //   HOST" : "");
            gameObject.name = "Co-op Player - " + p.profile.DisplayName;
        }

        /// <summary>What they hold: the item (by save key) so we build the same model, plus its kind and colour.</summary>
        public void SetHeld(string itemKey, byte kind, Color color)
        {
            itemKey ??= "";
            if (itemKey == _heldKey) return;
            _heldKey = itemKey;
            var item = kind == 0 || itemKey.Length == 0 ? null : SaveSystem.FindItem(itemKey);
            if (_muzzle != null) _muzzle.color = color;
            if (_hold != null) { _hold.SetItem(item); return; }
            _shapeItem?.Destroy();
            _shapeItem = null;
            if (item != null && _gun != null)
            {
                _shapeItem = ItemInstance.Create(item, _gun, gameObject.layer, true);
                _shapeItem.Root.localPosition = -_shapeItem.Model.right.point;
            }
        }

        public void PushState(Vector3 pos, float yaw, float pitch, float speed, byte flags)
        {
            float now = Time.unscaledTime;
            if (_snaps.Count > 0 && (pos - _snaps[_snaps.Count - 1].pos).sqrMagnitude > 400f) _snaps.Clear();   // teleported
            _snaps.Add(new Snap { t = now, pos = pos, yaw = yaw, pitch = pitch, speed = speed });
            while (_snaps.Count > 24) _snaps.RemoveAt(0);
            _flags = flags;
            if (_snaps.Count == 1) transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        Vector3 MuzzlePoint => _hold != null ? _hold.MuzzlePosition
            : _shapeItem != null && _shapeItem.Root.gameObject.activeInHierarchy ? _shapeItem.MuzzlePosition
            : transform.position + Vector3.up * _height * 0.78f;

        public void PlayShot(byte kind, Color color, List<(Vector3 from, Vector3 to)> segments)
        {
            var origin = MuzzlePoint;
            if (kind == 3)
            {
                _hold?.Swung();
                BountyFX.Sound(HUDAudio.Swing, origin, 0.8f, Random.Range(0.9f, 1.1f));
                return;
            }
            _hold?.Fired();
            BountyFX.Sound(kind == 2 ? HUDAudio.Shotgun : HUDAudio.Shot, origin, 0.9f, Random.Range(0.94f, 1.06f));
            _muzzleT = 0.06f;
            _muzzle.color = color;
            _muzzle.transform.position = origin;
            foreach (var (from, to) in segments) Tracer(origin, to, color);
        }

        void Tracer(Vector3 from, Vector3 to, Color color)
        {
            if (_tracerMat == null)
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _tracerMat = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            var go = new GameObject("Co-op Tracer");
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _tracerMat;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.025f;
            line.endWidth = 0.01f;
            line.startColor = Color.Lerp(color, Color.white, 0.5f);
            line.endColor = new Color(color.r, color.g, color.b, 0.2f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracers.Add((line, 0.08f));
        }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Interpolate();

            bool alive = (_flags & CoopPlayer.FlagAlive) != 0;
            bool hidden = (_flags & CoopPlayer.FlagAway) != 0 || Elsewhere;
            bool inCar = (_flags & CoopPlayer.FlagDriving) != 0;
            UpdateRagdoll(alive, hidden, inCar);
            // In a car we know about: sit in the seat (placed in LateUpdate). Otherwise in a car: show nothing but the car.
            // Down: their ragdoll lies there instead.
            bool showBody = !hidden && (!inCar || (_seated && _rig != null)) && _ragdoll == null;
            if (_body.gameObject.activeSelf != showBody) _body.gameObject.SetActive(showBody);
            _flashlight.enabled = !hidden && alive && !inCar && (_flags & CoopPlayer.FlagFlashlight) != 0;

            // Walk cycle.
            _phase += dt * Mathf.Clamp(_speed, 0f, 9f) * 1.6f;
            float swing = Mathf.Sin(_phase * Mathf.PI) * Mathf.Clamp01(_speed / 4.5f) * 32f;
            if (_rig != null)
            {
                _rig.MoveSpeed = alive && !_seated ? _speed : 0f;
                // The head follows where they look.
                var aim = transform.rotation * Quaternion.Euler(_pitch, 0f, 0f) * Vector3.forward;
                _rig.HasLookTarget = alive && !_seated;
                _rig.LookTarget = EyePosition + aim * 10f;
            }
            else
            {
                if (_lLeg != null) _lLeg.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_rLeg != null) _rLeg.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_lArm != null) _lArm.localRotation = Quaternion.Euler(-swing * 0.6f, 0f, -4f);
                // The right arm aims where they look.
                if (_rArm != null) _rArm.localRotation = Quaternion.Euler(-80f + _pitch, 0f, 0f);
                if (_head != null) _head.localRotation = Quaternion.Euler(_pitch * 0.6f, 0f, 0f);
                if (_torso != null) _torso.localPosition = new Vector3(0f, 1.0f + Mathf.Abs(Mathf.Sin(_phase * Mathf.PI)) * 0.03f * Mathf.Clamp01(_speed / 4.5f), 0f);
            }
            if (_hold != null)
            {
                _hold.Pitch = _pitch;
                _hold.Alive = alive;
                _hold.HideItem = hidden || inCar;
                _hold.Reloading = alive && (_flags & CoopPlayer.FlagReloading) != 0;
                _hold.Using = alive && (_flags & CoopPlayer.FlagUsing) != 0;
                _hold.Tick(dt);
            }
            if (_shapeItem != null) _shapeItem.Root.gameObject.SetActive(alive && !inCar);

            // Down: tip over. Back up: stand.
            _deadT = Mathf.MoveTowards(_deadT, alive ? 0f : 1f, dt * 3f);
            _body.localRotation = Quaternion.Euler(-85f * _deadT * _deadT, 0f, 0f);
            _body.localPosition = new Vector3(0f, 0.15f * _deadT, 0f);

            // Muzzle flash and tracers.
            _muzzleT = Mathf.Max(0f, _muzzleT - dt);
            _muzzle.intensity = _muzzleT > 0f ? 6f : 0f;
            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                var (line, t) = _tracers[i];
                t -= dt;
                if (t <= 0f || line == null) { if (line != null) Destroy(line.gameObject); _tracers.RemoveAt(i); continue; }
                _tracers[i] = (line, t);
            }

            // Name tag: face the camera, keep a readable size.
            var cam = Camera.main;
            if (cam != null && _tag != null)
            {
                var tt = _tag.transform;
                float d = Vector3.Distance(cam.transform.position, tt.position);
                _tag.enabled = !hidden && !(inCar && !_seated) && d < 250f;
                tt.rotation = Quaternion.LookRotation(tt.position - cam.transform.position, Vector3.up);
                tt.localScale = Vector3.one * 0.004f * Mathf.Clamp(d / 8f, 1f, 6f);
            }
        }

        bool _onBike;
        Districts.RagdollDouble _ragdoll;
        bool _ragdollTried;

        /// <summary>Down: their character drops as a ragdoll (thrown the way they were moving). Back up: it goes.</summary>
        void UpdateRagdoll(bool alive, bool hidden, bool inCar)
        {
            bool want = !alive && !hidden && !inCar && _rig != null;
            if (!want)
            {
                if (_ragdoll != null) { _ragdoll.Destroy(); _ragdoll = null; }
                _ragdollTried = false;
                return;
            }
            if (_ragdoll != null && !_ragdoll.Alive) _ragdoll = null;
            if (_ragdoll != null || _ragdollTried) return;
            _ragdollTried = true;
            var def = Characters.CharacterRoster.Find(_builtCharacter);
            var vel = _velocity;
            if (vel.sqrMagnitude > 30f * 30f) vel = Vector3.zero;
            _ragdoll = Districts.RagdollDouble.Spawn(def, transform.position, transform.rotation, vel * 0.8f + Vector3.up * 0.3f, "Ragdoll - " + name);
        }

        void LateUpdate()
        {
            // In a car: sit in our seat (the car has already moved this frame), hands on the wheel when driving.
            _seated = false;
            if (Player != null && (_flags & CoopPlayer.FlagDriving) != 0 && CityVehicles.SeatOf(Player.id, out var v, out int seat) && v.Model != null && v.Model.seats != null)
            {
                _seated = true;
                _onBike = v.Model.twoWheeler;
                var frame = v.RideFrame;   // a motorbike's riders lean with it
                var up = frame.up;
                float hip = _rig != null ? _rig.HipHeight : _height * 0.5f;
                transform.SetPositionAndRotation(v.SeatPosition(seat) - up * hip, Quaternion.LookRotation(frame.forward, up));
                if (_hold != null)
                {
                    _hold.Seat = seat == 0 ? HeldItemPose.SeatMode.Driver : HeldItemPose.SeatMode.Passenger;
                    _hold.Wheel = v.SteeringWheel;
                    _hold.Handlebar = _onBike;
                    _hold.WheelRadius = v.Model.steeringRadius;
                }
            }
            else if (_hold != null) _hold.Seat = HeldItemPose.SeatMode.None;
            if (_rig != null)
            {
                _rig.Sit = _seated && !_onBike ? 1f : 0f;
                _rig.Straddle = _seated && _onBike ? 1f : 0f;
            }
        }

        void OnPosed()
        {
            _hold?.Apply();
            if (_muzzle != null && _muzzleT > 0f) _muzzle.transform.position = MuzzlePoint;
        }

        void Interpolate()
        {
            if (_snaps.Count == 0) return;
            float t = Time.unscaledTime - RenderDelay;
            Snap a = _snaps[0], b = a;
            for (int i = 0; i < _snaps.Count - 1; i++)
            {
                if (_snaps[i + 1].t >= t) { a = _snaps[i]; b = _snaps[i + 1]; break; }
                a = b = _snaps[i + 1];
            }
            float k = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 1f;
            _velocity = b.t > a.t + 0.001f ? (b.pos - a.pos) / (b.t - a.t) : Vector3.zero;
            if (!_seated)   // in a car the seat places the body (LateUpdate)
            {
                transform.position = Vector3.Lerp(a.pos, b.pos, k);
                transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(a.yaw, b.yaw, k), 0f);
            }
            _pitch = Mathf.Lerp(a.pitch, b.pitch, k);
            _speed = Mathf.Lerp(a.speed, b.speed, k);
            // Drop snapshots we're past (keep one behind).
            while (_snaps.Count > 2 && _snaps[1].t < t) _snaps.RemoveAt(0);
        }

        void OnDestroy()
        {
            if (_ragdoll != null) { _ragdoll.Destroy(); _ragdoll = null; }
            if (_rig != null) _rig.Posed -= OnPosed;
            _hold?.Destroy();
            _band?.Destroy();
            _shapeItem?.Destroy();
            foreach (var (line, _) in _tracers) if (line != null) Destroy(line.gameObject);
            foreach (var m in new[] { _suit, _accent, _visor }) if (m != null) Destroy(m);
        }
    }
}
