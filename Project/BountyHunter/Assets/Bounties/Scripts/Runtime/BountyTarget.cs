using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties
{
    /// <summary>
    /// A live bounty in the world: the character model, health (any weapon can hurt it through
    /// <see cref="IDamageable"/>; head hits deal extra), a simple chase / melee AI, and its special abilities.
    /// When it dies it reports to the <see cref="BountyManager"/>, which leaves its body (a <see cref="BountyBody"/>) for
    /// the hunter to carry to a police station.
    /// Spawned by the manager when a contract is accepted (<see cref="Create"/>).
    ///
    /// Co-op: it fights every hunter in the world (<see cref="BountyHunters"/>), going after whoever is closest or
    /// shooting it, and gets tougher the more hunters there are (the co-op scaling on its <see cref="BountyDefinition"/>).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class BountyTarget : MonoBehaviour, IDamageable
    {
        public BountyDefinition Definition { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public bool IsAlive => Health > 0f;
        public float HealthFraction => MaxHealth > 0f ? Health / MaxHealth : 0f;
        public BountyRig Rig { get; private set; }
        public CharacterController Controller { get; private set; }
        public Transform Model { get; private set; }

        /// <summary>True while fighting the player (the HUD shows the health bar).</summary>
        public bool Engaged { get; private set; }
        public bool Busy => _busy;
        /// <summary>Gravity off and no AI movement (leaps): move it with <see cref="MoveBy"/>.</summary>
        public bool Airborne { get; set; }

        /// <summary>The hunter it is fighting (the local player, or another co-op player). Null = nobody around.</summary>
        public IBountyHunter Target { get; private set; }
        public bool HasTarget => Target != null;
        /// <summary>The local player while it is the one being fought (null when fighting another co-op player: use <see cref="HasTarget"/>).</summary>
        public CityPlayerController Player => Target != null && Target == BountyHunters.Local ? CityPlayerController.Active : null;
        /// <summary>Distance to the hunter it is fighting.</summary>
        public float DistanceToPlayer { get; private set; } = float.MaxValue;
        public bool HasLineOfSight { get; private set; }
        public float TimeSinceDamaged => Time.time - _lastDamaged;
        public float Height => Definition != null ? Definition.height : 2f;
        public float Radius => Controller != null ? Controller.radius : 0.4f;
        public CollisionFlags LastMoveFlags { get; private set; }

        /// <summary>Hunters in the world its health and aggression are scaled for (1 = solo).</summary>
        public int ScaledForHunters => IsRemote ? Mathf.Max(1, PartyNow) : _scaledFor;

        int PartyNow
        {
            get
            {
                if (PartySource == null) return BountyHunters.PartySize;
                try { return PartySource(); }
                catch (Exception e) { Debug.LogException(e); PartySource = null; return BountyHunters.PartySize; }
            }
        }

        /// <summary>The target announced an ability ("GROUND SLAM").</summary>
        public static event Action<BountyTarget, string> Announced;
        /// <summary>The target died.</summary>
        public static event Action<BountyTarget> Killed;
        /// <summary>
        /// Co-op: a copy of a crewmate's bounty died (their game raised <see cref="Killed"/> for the real one). For credit
        /// in this game: kill XP, takedowns, the feed. The body left behind and contract state are the owner's business.
        /// </summary>
        public static event Action<BountyTarget> CopyKilled;

        /// <summary>A bounty this game simulates appeared / is going away (co-op shares these with other players).</summary>
        public static event Action<BountyTarget> Spawned, Removed;

        /// <summary>Co-op: a bounty this game simulates started a move (attack swing, slam, roar...): move, duration, impact.</summary>
        public static event Action<BountyTarget, BountyRig.Move, float, float> Animated;

        /// <summary>
        /// Co-op: this is a copy of another player's bounty. No AI or abilities run here: position, health and death
        /// come from the owner (<see cref="ApplyNetworkState"/>), and hits are passed on through <see cref="RemoteDamage"/>.
        /// </summary>
        public bool IsRemote { get; private set; }

        /// <summary>Co-op hook: a remote copy was hit (target, damage including any head-shot bonus, point, direction).</summary>
        public static Action<BountyTarget, float, Vector3, Vector3> RemoteDamage;
        /// <summary>Co-op hook: a remote copy was stunned (target, seconds): its owner stuns the real one.</summary>
        public static Action<BountyTarget, float> RemoteStun;

        /// <summary>Co-op: the ability glow on the model last frame (sent to the other players' copies).</summary>
        public Color NetGlow { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Announced = null; Killed = null; CopyKilled = null; Spawned = null; Removed = null; Animated = null; RemoteDamage = null; RemoteStun = null; }

        Vector3 _netPos;
        float _netYaw, _netSpeed;
        Color _netGlow;
        bool _hasNet, _copySawAlive;

        Vector3 _home, _wanderTarget, _steerDir, _abilityVelocity;
        float _vy, _lastDamaged = -999f, _lastSeen = -999f, _nextAttack, _nextAbilityCheck, _nextWander, _nextSteer, _nextSight, _nextPick;
        float _flash, _busySince, _deathTime, _nextRetreat, _retreatUntil;
        bool _busy, _everEngaged;
        int _scaledFor = 1;
        IBountyHunter _lastAttacker;
        Coroutine _routine;
        readonly Dictionary<BountyAbility, float> _ready = new Dictionary<BountyAbility, float>();
        readonly Dictionary<BountyAbility, object> _data = new Dictionary<BountyAbility, object>();
        readonly List<(Material m, Color baseEmission)> _mats = new List<(Material, Color)>();
        Color _glow, _lastGlow = new Color(-1f, 0f, 0f);
        static readonly List<IBountyHunter> Hunters = new List<IBountyHunter>();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Scales every ability glow (<see cref="AddGlow"/>) on the model.</summary>
        public static float GlowStrength = 0.22f;

        // ================================================================== spawning

        public static BountyTarget Create(BountyDefinition def, Vector3 position, Quaternion rotation) => Create(def, position, rotation, 0, null);

        /// <summary>
        /// A target that belongs to a place of its own (<paramref name="space"/>: a story arena; see <see cref="Space"/>),
        /// scaled for the hunters <paramref name="party"/> counts there instead of everyone in the world.
        /// </summary>
        public static BountyTarget Create(BountyDefinition def, Vector3 position, Quaternion rotation, int space, Func<int> party)
        {
            var go = new GameObject("Bounty - " + def.subjectName);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            go.AddComponent<CharacterController>();
            var t = go.AddComponent<BountyTarget>();
            t.Space = space;
            t.PartySource = party;
            t.Init(def);
            return t;
        }

        /// <summary>
        /// Where it is: 0 = the city streets, otherwise the story arena it was spawned in (see
        /// <see cref="BountyHunters.LocalSpace"/>). It only fights hunters in the same place: an arena over the city
        /// is another building as far as the people in it are concerned.
        /// </summary>
        public int Space { get; set; }
        /// <summary>How many hunters it's scaled for (null = everyone in the world, <see cref="BountyHunters.PartySize"/>).</summary>
        public Func<int> PartySource { get; set; }

        /// <summary>Co-op: a copy of another player's bounty, driven by the network (see <see cref="IsRemote"/>).</summary>
        public static BountyTarget CreateRemote(BountyDefinition def, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Bounty (co-op) - " + def.subjectName);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            go.AddComponent<CharacterController>();
            var t = go.AddComponent<BountyTarget>();
            t.IsRemote = true;
            t.Init(def);
            return t;
        }

        void Init(BountyDefinition def)
        {
            Definition = def;
            MaxHealth = Health = def.maxHealth;
            _home = transform.position;
            Model = SpawnModel(def, transform);
            Rig = Model.gameObject.AddComponent<BountyRig>();
            Rig.Expressive = true;   // bosses: fight stance, idle fidgets, attack variety, dramatic deaths
            Rig.Beastly = Beastly;
            Rig.Hunch = def.hunch;
            Rig.Stride = def.height * 0.36f;
            Rig.Init(transform, def.animatorController);

            Controller = GetComponent<CharacterController>();
            Controller.height = def.height * 0.94f;
            Controller.radius = Mathf.Clamp(def.height * 0.17f, 0.3f, 0.75f);
            Controller.center = new Vector3(0f, Controller.height * 0.5f + Controller.skinWidth, 0f);
            Controller.stepOffset = Mathf.Min(0.45f, Controller.height * 0.25f);
            Controller.slopeLimit = 50f;

            // Own material instances with emission enabled, for hit flashes and ability glows.
            foreach (var r in Model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m == null || !m.HasProperty(EmissionId)) continue;
                    var baseE = m.IsKeywordEnabled("_EMISSION") ? m.GetColor(EmissionId) : Color.black;
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetColor(EmissionId, baseE);
                    _mats.Add((m, baseE));
                }
            }

            if (IsRemote)
            {
                // Moved by the network, not physics: a plain collider so shots still hit it.
                Controller.enabled = false;
                var hit = gameObject.AddComponent<CapsuleCollider>();
                hit.height = Controller.height;
                hit.radius = Controller.radius;
                hit.center = Controller.center;
                _netPos = transform.position;
                _netYaw = transform.eulerAngles.y;
                return;
            }

            ApplyPartyScale();
            Rig.Played += (move, duration, impact) => Animated?.Invoke(this, move, duration, impact);
            var prev = BountyFX.Source;
            BountyFX.Source = this;
            try
            {
                foreach (var a in def.abilities)
                    if (a != null)
                    {
                        try { a.OnSpawned(this); }
                        catch (Exception e) { Debug.LogException(e); }
                    }
            }
            finally { BountyFX.Source = prev; }
            Spawned?.Invoke(this);
        }

        /// <summary>Rescales max health for the hunters in the world (keeping the same fraction of health left).</summary>
        void ApplyPartyScale()
        {
            int n = Mathf.Max(1, PartyNow);
            if (n == _scaledFor && MaxHealth > 0f) return;
            float frac = MaxHealth > 0f ? Health / MaxHealth : 1f;
            _scaledFor = n;
            MaxHealth = Definition.maxHealth * Definition.CoopHealthScale(n);
            if (Health > 0f) Health = Mathf.Max(0.01f, MaxHealth * frac);
        }

        float CooldownScale => Definition.CoopCooldownScale(_scaledFor);

        // ================================================================== co-op

        /// <summary>Co-op: latest state from the owner of a remote copy.</summary>
        public void ApplyNetworkState(Vector3 position, float yaw, float speed, float health, float maxHealth, bool dead, bool engaged, Color glow)
        {
            if (!IsRemote) return;
            _netPos = position;
            _netYaw = yaw;
            _netSpeed = speed;
            _netGlow = glow;
            if (!_hasNet) { transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f)); _hasNet = true; }
            if (!IsAlive) return;
            if (!dead && health > 0f) _copySawAlive = true;
            if (maxHealth > 0f) MaxHealth = maxHealth;
            if (health < Health - 0.01f) _flash = Mathf.Max(_flash, 0.6f);
            Health = Mathf.Clamp(health, 0f, MaxHealth);
            bool was = Engaged;
            Engaged = engaged && !dead;
            if (Engaged && !was && !_everEngaged) { _everEngaged = true; BossVoice.Engage(this); }
            if (dead || Health <= 0f) RemoteDie();
        }

        /// <summary>Co-op: another player hit this bounty (the head-shot bonus is already included).</summary>
        public void ApplyNetworkDamage(float amount, Vector3 point, Vector3 direction, IBountyHunter attacker = null)
        {
            if (IsRemote || !IsAlive || amount <= 0f) return;
            if (attacker != null) _lastAttacker = attacker;
            _lastHitDir = direction;
            ApplyDamage(amount);
        }

        /// <summary>Co-op: the owner's copy started a move; play it on this copy.</summary>
        public void PlayNetworkMove(BountyRig.Move move, float duration, float impact)
        {
            if (!IsRemote || !IsAlive || Rig == null) return;
            Rig.Play(move, duration, impact);
        }

        void UpdateRemote(float dt)
        {
            if (!IsAlive || !_hasNet) return;
            float k = 1f - Mathf.Exp(-dt * 12f);
            if ((transform.position - _netPos).sqrMagnitude > 25f) transform.position = _netPos;   // big jump: snap
            else transform.position = Vector3.Lerp(transform.position, _netPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _netYaw, 0f), k);
            Rig.MoveSpeed = _netSpeed;
            Rig.Combat = Engaged ? 1f : 0f;
            _glow += _netGlow;
        }

        void RemoteDie()
        {
            Health = 0f;
            Engaged = false;
            _deathTime = Time.time;
            Rig.MoveSpeed = 0f;
            Rig.Die(_lastHitDir);
            var hit = GetComponent<CapsuleCollider>();
            if (hit != null) hit.enabled = false;
            BountyFX.Sound(BountyFX.Roar, HeadPosition, 0.9f, 0.7f);
            BossVoice.Death(this);
            // Only a death we saw happen (not a body that was already down when we joined) counts.
            if (_copySawAlive)
                try { CopyKilled?.Invoke(this); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Runs <paramref name="routine"/> with this bounty as the <see cref="BountyFX.Source"/>, so co-op mirrors its effects.</summary>
        IEnumerator Scoped(IEnumerator routine)
        {
            while (true)
            {
                var prev = BountyFX.Source;
                BountyFX.Source = this;
                bool more;
                try { more = routine.MoveNext(); }
                finally { BountyFX.Source = prev; }
                if (!more) yield break;
                yield return routine.Current;
            }
        }

        /// <summary>Instantiates the bounty's model under <paramref name="parent"/>, scaled to its height, feet on the ground.</summary>
        public static Transform SpawnModel(BountyDefinition def, Transform parent)
        {
            GameObject go = null;
            if (def.buildModel != null)
            {
                try { go = def.buildModel(parent); }
                catch (Exception e) { Debug.LogException(e); }
                if (go != null) { go.transform.SetParent(parent, false); go.name = "Model"; }
            }
            if (go == null && def.model != null)
            {
                go = Instantiate(def.model, parent);
                go.name = "Model";
            }
            else if (go == null) go = Placeholder(parent);
            var tf = go.transform;
            tf.localPosition = Vector3.zero;
            tf.localRotation = Quaternion.Euler(0f, def.modelYaw, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = Bounds(rs);
                if (b.size.y > 0.01f) tf.localScale *= def.height / b.size.y;
                b = Bounds(rs);
                tf.position += Vector3.up * (parent.position.y - b.min.y);
            }
            return tf;
        }

        static Bounds Bounds(Renderer[] rs)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject Placeholder(Transform parent)
        {
            var go = new GameObject("Model (placeholder)");
            go.transform.SetParent(parent, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.85f, 0.45f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.82f, 0f);
            head.transform.localScale = Vector3.one * 0.32f;
            return go;
        }

        // ================================================================== helpers for abilities

        /// <summary>Per-target state for an ability (abilities are shared assets, so keep state here).</summary>
        public T Data<T>(BountyAbility ability) where T : class, new()
        {
            if (!_data.TryGetValue(ability, out var o) || !(o is T t))
            {
                t = new T();
                _data[ability] = t;
            }
            return t;
        }

        /// <summary>Feet of the hunter it is fighting.</summary>
        public Vector3 PlayerPosition => Target != null && Target.Root != null ? Target.Root.position : transform.position + transform.forward * 5f;
        /// <summary>Chest of the hunter it is fighting.</summary>
        public Vector3 PlayerChest => Target != null && Target.Root != null ? Target.EyePosition - Vector3.up * 0.45f : PlayerPosition + Vector3.up * 1.2f;
        public Vector3 PlayerVelocity => Target != null ? Target.Velocity : Vector3.zero;
        public Vector3 HeadPosition => Rig != null && Rig.Head != null ? Rig.Head.position : transform.position + Vector3.up * Height * 0.92f;
        public Vector3 ChestPosition => Rig != null && Rig.Chest != null ? Rig.Chest.position : transform.position + Vector3.up * Height * 0.7f;

        public Vector3 FlatDirectionToPlayer()
        {
            var d = PlayerPosition - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 1e-4f ? d.normalized : transform.forward;
        }

        /// <summary>Turns towards the player (degrees per second).</summary>
        public void FacePlayer(float degreesPerSecond = 360f) => Face(FlatDirectionToPlayer(), degreesPerSecond);

        public void Face(Vector3 direction, float degreesPerSecond = 360f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, degreesPerSecond * Time.deltaTime);
        }

        /// <summary>Horizontal velocity for this frame (abilities call it every frame while dashing etc.).</summary>
        public void Push(Vector3 velocity) => _abilityVelocity = new Vector3(velocity.x, 0f, velocity.z);

        /// <summary>Moves by a world offset right now (collides). Used for leaps with <see cref="Airborne"/> on.</summary>
        public CollisionFlags MoveBy(Vector3 delta)
        {
            if (Controller == null || !Controller.enabled) return CollisionFlags.None;
            LastMoveFlags = Controller.Move(delta);
            return LastMoveFlags;
        }

        public void Heal(float amount)
        {
            if (!IsAlive) return;
            Health = Mathf.Min(MaxHealth, Health + Mathf.Max(0f, amount));
        }

        /// <summary>Adds a glow to the model this frame (call every frame while it should glow).</summary>
        public void AddGlow(Color c) => _glow += c;

        /// <summary>Shows an ability name on the HUD.</summary>
        public void Announce(string text) => Announced?.Invoke(this, text);

        /// <summary>Damage multiplier from abilities (enrage...) and the number of hunters in the world.</summary>
        public float DamageMultiplier
        {
            get
            {
                float m = Definition.CoopDamageScale(_scaledFor);
                foreach (var a in Definition.abilities) if (a != null) m *= a.DamageMultiplier(this);
                return m;
            }
        }

        float SpeedMultiplier
        {
            get
            {
                float m = Definition.CoopSpeedScale(_scaledFor);
                foreach (var a in Definition.abilities) if (a != null) m *= a.SpeedMultiplier(this);
                return m;
            }
        }

        /// <summary>Damages the hunter it is fighting (scaled by <see cref="DamageMultiplier"/>) and knocks them back.</summary>
        public bool DamagePlayer(float amount, Vector3 knockback)
        {
            var h = Target;
            if (h == null || !h.Targetable || !h.Alive || !BountyHunters.InSpace(h, Space)) return false;
            bool landed = h.TakeHit(amount * DamageMultiplier * BossLevel.DamageDealt(Definition, BossLevel.LevelOf(h)), PlayerChest, knockback);
            if (landed && !h.Alive) OnHunterDowned();
            return landed;
        }

        /// <summary>It dropped a hunter: a jeer and a taunt.</summary>
        void OnHunterDowned()
        {
            BossVoice.Kill(this);
            if (!_busy && Rig != null) Rig.Play(BountyRig.Move.Taunt, 1.6f, 0.5f);
        }

        /// <summary>Area damage around a point (falls off towards the edge), knocking every hunter in it away from it.</summary>
        public bool DamagePlayerInRadius(Vector3 center, float radius, float damage, float knockback, float lift)
        {
            bool any = false;
            float mul = DamageMultiplier;
            BountyHunters.Collect(Hunters);
            foreach (var h in Hunters)
            {
                if (!h.Targetable || !h.Alive || h.Root == null || !BountyHunters.InSpace(h, Space)) continue;
                var d = h.Root.position - center;
                if (Mathf.Abs(d.y) > radius * 0.6f + 1f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > radius) continue;
                float k = Mathf.Lerp(1f, 0.45f, dist / radius);
                var dir = dist > 0.01f ? d / dist : transform.forward;
                float lv = BossLevel.DamageDealt(Definition, BossLevel.LevelOf(h));
                if (h.TakeHit(damage * k * mul * lv, h.EyePosition - Vector3.up * 0.45f, dir * knockback * k + Vector3.up * lift * k))
                {
                    any = true;
                    if (!h.Alive) OnHunterDowned();
                }
            }
            return any;
        }

        public void Stun(float seconds)
        {
            if (!IsAlive || seconds <= 0f) return;
            if (IsRemote)
            {
                // Someone else's bounty: its owner stuns the real one (and the stagger is mirrored back).
                RemoteStun?.Invoke(this, seconds);
                return;
            }
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(StunRoutine(seconds));
        }

        IEnumerator StunRoutine(float seconds)
        {
            Airborne = false;
            _busy = true;
            _busySince = Time.time;
            Rig.Play(BountyRig.Move.Stagger, seconds);
            yield return new WaitForSeconds(seconds);
            _busy = false;
            _routine = null;
        }

        // ================================================================== damage

        public void TakeDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!IsAlive || amount <= 0f) return;
            if (Rig != null && Rig.Head != null && Vector3.Distance(point, Rig.Head.position) < Height * 0.11f)
                amount *= Definition.headshotMultiplier;
            // Soft level gate: under the boss's level your gear barely scratches it (scaled here, by the shooter's level).
            amount *= BossLevel.DamageTaken(Definition, BossLevel.LocalLevel);
            // [balance] No single hit takes more than 45% of a boss's max health (no one-shot bosses; grunts can still drop).
            amount = CombatCurve.CapSingleHit(Definition, MaxHealth, amount);
            _lastHitDir = direction;
            if (IsRemote)
            {
                // Someone else's bounty: show the hit here, let its owner apply the damage.
                _flash = 1f;
                Rig.Hit(direction, HitStrength(amount));
                RemoteDamage?.Invoke(this, amount, point, direction);
                return;
            }
            var local = BountyHunters.Local;
            if (local != null) _lastAttacker = local;
            ApplyDamage(amount);
        }

        void ApplyDamage(float amount)
        {
            foreach (var a in Definition.abilities)
                if (a != null) amount = a.ModifyDamageTaken(this, amount);
            Health = Mathf.Max(0f, Health - amount);
            _lastDamaged = Time.time;
            _flash = 1f;
            Rig.Hit(_lastHitDir, _busy ? HitStrength(amount) * 0.4f : HitStrength(amount));
            if (!Engaged) Engage();
            if (Health <= 0f) { Die(); return; }
            if (!_saidHurt && HealthFraction <= 0.5f)
            {
                _saidHurt = true;
                BossVoice.Hurt(this);
            }
        }

        /// <summary>How hard a hit looks (0.3 a scratch .. 1 a big chunk of its health).</summary>
        float HitStrength(float amount) => Mathf.Clamp(0.3f + amount / Mathf.Max(1f, MaxHealth) * 14f, 0.3f, 1f);

        void Die()
        {
            if (_routine != null) StopCoroutine(_routine);
            StopAllCoroutines();
            _busy = false;
            Airborne = false;
            Engaged = false;
            _deathTime = Time.time;
            Rig.MoveSpeed = 0f;
            Rig.Die(_lastHitDir);
            Controller.enabled = false;
            BountyFX.Sound(BountyFX.Roar, HeadPosition, 0.9f, 0.7f);
            BossVoice.Death(this);
            Killed?.Invoke(this);
        }

        // ================================================================== AI

        void Engage()
        {
            Engaged = true;
            if (_everEngaged) return;
            _everEngaged = true;
            foreach (var a in Definition.abilities)
                if (a != null) _ready[a] = Time.time + a.firstUseDelay;
            // Spotted you: a roar or a taunt and a line, then the fight.
            BossVoice.Engage(this);
            if (!_busy) StartRoutine(Scoped(EngageRoutine()));
        }

        IEnumerator EngageRoutine()
        {
            float dur = Beastly ? 1.5f : 1.3f;
            Rig.Play(Beastly ? BountyRig.Move.Roar : BountyRig.Move.Taunt, dur, 0.4f);
            if (Beastly) BountyFX.Sound(BountyFX.Roar, HeadPosition, 0.8f, UnityEngine.Random.Range(0.85f, 1.05f));
            for (float t = 0f; t < dur * 0.85f; t += Time.deltaTime)
            {
                FacePlayer(240f);
                yield return null;
            }
            _busy = false;
            _routine = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            NetGlow = _glow;
            UpdateGlow(dt);
            if (IsRemote) { UpdateRemote(dt); return; }
            if (!IsAlive)
            {
                // Corpse clean-up; never while the contract's body is still taking over this corpse (its pose).
                if (Time.time - _deathTime > 180f && !BountyBody.Adopting(this)) Destroy(gameObject);
                return;
            }

            ApplyPartyScale();
            SenseHunters();
            var prevSource = BountyFX.Source;
            BountyFX.Source = this;
            try
            {
                foreach (var a in Definition.abilities)
                {
                    if (a == null) continue;
                    try { a.Tick(this, dt); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            }
            finally { BountyFX.Source = prevSource; }

            if (_busy && Time.time - _busySince > 20f) { _busy = false; Airborne = false; }   // failsafe if an ability broke

            Vector3 velocity = Vector3.zero;
            if (_busy) velocity = _abilityVelocity;
            else if (Engaged) velocity = Fight();
            else velocity = Wander();
            _abilityVelocity = Vector3.zero;

            if (!Airborne && Controller.enabled)
            {
                if (Controller.isGrounded && _vy < 0f) _vy = -2f;
                _vy += -22f * dt;
                LastMoveFlags = Controller.Move((velocity + Vector3.up * _vy) * dt);
            }
            var v = Controller.enabled ? Controller.velocity : Vector3.zero;
            Rig.MoveSpeed = Airborne ? 0f : new Vector2(v.x, v.z).magnitude;
            Rig.MoveSign = Vector3.Dot(v, transform.forward) < -0.2f ? -1f : 1f;
            Rig.HasLookTarget = Engaged && Target != null;
            Rig.LookTarget = PlayerChest + Vector3.up * 0.4f;
            Rig.Combat = Engaged ? 1f : 0f;

            // Fell out of the world (e.g. spawned over a gap): put it back home.
            if (transform.position.y < _home.y - 60f) Teleport(_home);
        }

        void Teleport(Vector3 p)
        {
            Controller.enabled = false;
            transform.position = p;
            Controller.enabled = true;
            _vy = 0f;
        }

        /// <summary>Picks who to fight: the closest hunter, preferring whoever is shooting it, without flip-flopping.</summary>
        void PickTarget()
        {
            _nextPick = Time.time + 0.6f;
            BountyHunters.Collect(Hunters);
            IBountyHunter best = null;
            float bestScore = float.MaxValue;
            foreach (var h in Hunters)
            {
                if (!h.Targetable || h.Root == null || !BountyHunters.InSpace(h, Space)) continue;
                float score = Vector3.Distance(transform.position, h.Root.position);
                if (!h.Alive) score += 1000f;                                    // only stand over a body if nobody else is around
                if (h == Target) score -= 4f;                                     // stick with the current one
                if (h == _lastAttacker && TimeSinceDamaged < 6f) score -= 12f;   // go after whoever is shooting it
                if (score < bestScore) { bestScore = score; best = h; }
            }
            if (best == Target) return;
            Target = best;
            _nextSight = 0f;
        }

        void SenseHunters()
        {
            if (!_busy && (Time.time >= _nextPick || Target == null || !Target.Targetable)) PickTarget();
            if (Target != null && (!Target.Targetable || Target.Root == null || !BountyHunters.InSpace(Target, Space))) Target = null;
            if (Target == null)
            {
                DistanceToPlayer = float.MaxValue;
                HasLineOfSight = false;
                if (Engaged && TimeSinceDamaged > 3f) Engaged = false;
                return;
            }
            DistanceToPlayer = Vector3.Distance(transform.position, Target.Root.position);
            if (Time.time >= _nextSight)
            {
                _nextSight = Time.time + 0.2f;
                HasLineOfSight = false;
                if (DistanceToPlayer < Definition.leashRange)
                {
                    // A few rays (eyes / chest → player head / chest) so one lamp post or bollard doesn't blind it.
                    var eye = transform.position + Vector3.up * Height * 0.88f;
                    var chest = transform.position + Vector3.up * Height * 0.6f;
                    var head = Target.EyePosition;
                    var side = Vector3.Cross(Vector3.up, (head - eye).normalized) * Radius;
                    HasLineOfSight = Visible(eye, head) || Visible(eye, PlayerChest) || Visible(chest + side, PlayerChest) || Visible(chest - side, PlayerChest);
                }
                if (HasLineOfSight) _lastSeen = Time.time;
            }

            bool recentlyHurt = TimeSinceDamaged < 10f;
            // Sneaky hunters (small, quiet characters) are noticed from closer.
            float notice = Definition.aggroRange * Mathf.Clamp(Target.Noticeability, 0.05f, 4f);
            if (!Engaged && ((HasLineOfSight && DistanceToPlayer <= notice) || recentlyHurt)) Engage();
            if (Engaged && (DistanceToPlayer > Definition.leashRange ||
                            (Time.time - _lastSeen > 14f && TimeSinceDamaged > 14f)))
                Engaged = false;
        }

        bool Visible(Vector3 from, Vector3 to)
        {
            if (!Physics.Linecast(from, to, out var hit, ~(1 << BountyStudio.Layer), QueryTriggerInteraction.Ignore)) return true;
            var t = hit.collider.transform;
            return (Target != null && Target.Root != null && t.IsChildOf(Target.Root)) || t.IsChildOf(transform);
        }

        Vector3 Fight()
        {
            if (Target == null) return Vector3.zero;
            float speedMul = SpeedMultiplier;

            // Special abilities
            if (Time.time >= _nextAbilityCheck)
            {
                _nextAbilityCheck = Time.time + 0.3f;
                if (TryAbility()) return Vector3.zero;
            }

            var dir = FlatDirectionToPlayer();
            float reach = Definition.meleeRange + Radius * 0.5f;

            // Back off for a moment to set up a ready ability that needs distance (pounce, charge, spit).
            if (DistanceToPlayer <= reach * 1.3f && Time.time >= _nextRetreat)
            {
                _nextRetreat = Time.time + UnityEngine.Random.Range(2.5f, 4.5f);
                if (WantsDistance()) _retreatUntil = Time.time + UnityEngine.Random.Range(0.8f, 1.3f);
            }
            if (Time.time < _retreatUntil)
            {
                FacePlayer(300f);
                return Steer(-dir) * Definition.walkSpeed * 1.6f * speedMul;
            }

            if (DistanceToPlayer > reach * 0.85f)
            {
                var steer = Steer(dir);
                Face(steer, 300f);
                float speed = DistanceToPlayer > 7f ? Definition.runSpeed : Mathf.Lerp(Definition.walkSpeed, Definition.runSpeed, 0.6f);
                return steer * speed * speedMul;
            }
            FacePlayer(420f);
            if (Time.time >= _nextAttack) StartRoutine(Scoped(MeleeAttack()));
            return Vector3.zero;
        }

        Vector3 Wander()
        {
            if (Time.time >= _nextWander)
            {
                _nextWander = Time.time + UnityEngine.Random.Range(4f, 9f);
                var r = UnityEngine.Random.insideUnitCircle * 9f;
                _wanderTarget = _home + new Vector3(r.x, 0f, r.y);
            }
            var to = _wanderTarget - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.8f) return Vector3.zero;
            var steer = Steer(to.normalized);
            Face(steer, 160f);
            return steer * Definition.walkSpeed;
        }

        /// <summary>Picks a free direction close to <paramref name="desired"/> (simple whisker avoidance).</summary>
        Vector3 Steer(Vector3 desired)
        {
            if (Time.time < _nextSteer && _steerDir.sqrMagnitude > 0.5f && Vector3.Angle(_steerDir, desired) < 100f) return _steerDir;
            _nextSteer = Time.time + 0.15f;
            var origin = transform.position + Vector3.up * Mathf.Max(0.6f, Controller.stepOffset + Radius + 0.05f);
            float look = 1.6f + Radius;
            var targetRoot = Target != null ? Target.Root : null;
            foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f, 95f, -95f })
            {
                var d = Quaternion.Euler(0f, a, 0f) * desired;
                if (!Physics.SphereCast(origin, Radius * 0.8f, d, out var hit, look, ~0, QueryTriggerInteraction.Ignore) ||
                    (targetRoot != null && hit.collider.transform.IsChildOf(targetRoot)) || hit.collider.transform.IsChildOf(transform))
                {
                    _steerDir = d;
                    return d;
                }
            }
            _steerDir = desired;
            return desired;
        }

        bool WantsDistance()
        {
            foreach (var a in Definition.abilities)
            {
                if (a == null || a.IsPassive) continue;
                if (_ready.TryGetValue(a, out float ready) && Time.time < ready) continue;
                if (a.minRange > DistanceToPlayer + 0.5f && a.minRange <= 9f) return true;
            }
            return false;
        }

        bool TryAbility()
        {
            foreach (var a in Definition.abilities)
            {
                if (a == null || a.IsPassive) continue;
                if (_ready.TryGetValue(a, out float ready) && Time.time < ready) continue;
                if (DistanceToPlayer < a.minRange || DistanceToPlayer > a.maxRange) continue;
                if (a.needsLineOfSight && !HasLineOfSight) continue;
                bool can;
                try { can = a.CanUse(this); }
                catch (Exception e) { Debug.LogException(e); can = false; }
                if (!can) continue;
                if (UnityEngine.Random.value > a.chance) { _ready[a] = Time.time + 0.9f; continue; }
                _ready[a] = Time.time + a.cooldown * CooldownScale;
                StartRoutine(RunAbility(a));
                return true;
            }
            return false;
        }

        void StartRoutine(IEnumerator routine)
        {
            _busy = true;
            _busySince = Time.time;
            _routine = StartCoroutine(routine);
        }

        IEnumerator RunAbility(BountyAbility a)
        {
            BossVoice.Ability(this);
            yield return Scoped(a.Use(this));
            Airborne = false;
            _busy = false;
            _routine = null;
        }

        /// <summary>Monsters (aliens, mutants, beast-hybrids) claw and stomp; people punch, hook, uppercut and kick.</summary>
        public bool Beastly
        {
            get
            {
                if (Definition == null) return false;
                if (Definition.hunch >= 8f) return true;
                string c = (Definition.classification ?? "").ToLowerInvariant();
                return c.Contains("mutant") || c.Contains("beast") || c.Contains("extraterrestrial");
            }
        }

        static readonly BountyRig.Move[] HumanMelee = { BountyRig.Move.Attack, BountyRig.Move.Hook, BountyRig.Move.Uppercut, BountyRig.Move.Kick, BountyRig.Move.Combo };
        static readonly BountyRig.Move[] BeastMelee = { BountyRig.Move.Swipe, BountyRig.Move.Attack, BountyRig.Move.Combo, BountyRig.Move.Swipe, BountyRig.Move.Stomp };
        BountyRig.Move _lastMelee;
        bool _saidHurt;
        Vector3 _lastHitDir;

        BountyRig.Move PickMelee()
        {
            var set = Beastly ? BeastMelee : HumanMelee;
            var m = set[UnityEngine.Random.Range(0, set.Length)];
            if (m == _lastMelee) m = set[UnityEngine.Random.Range(0, set.Length)];
            if (Definition.height >= 3f && UnityEngine.Random.value < 0.25f) m = BountyRig.Move.Stomp;   // big frames stomp
            _lastMelee = m;
            return m;
        }

        IEnumerator MeleeAttack()
        {
            float baseDur = Mathf.Clamp(Definition.attackInterval * 0.75f, 0.6f, 1.3f);
            _nextAttack = Time.time + Definition.attackInterval * CooldownScale;
            var move = PickMelee();
            float dur = baseDur, impact = 0.45f, damage = Definition.meleeDamage, second = -1f;
            Vector3 fwd = transform.forward;
            Vector3 knock = fwd * 5f + Vector3.up * 1.5f;
            switch (move)
            {
                case BountyRig.Move.Hook: dur = baseDur * 1.05f; impact = 0.5f; knock = (fwd + transform.right * 0.6f) * 5f + Vector3.up * 1.5f; break;
                case BountyRig.Move.Uppercut: dur = baseDur * 1.2f; impact = 0.55f; damage *= 1.2f; knock = fwd * 3f + Vector3.up * 6.5f; break;
                case BountyRig.Move.Kick: dur = baseDur * 1.15f; impact = 0.5f; damage *= 1.1f; knock = fwd * 9f + Vector3.up * 2f; break;
                case BountyRig.Move.Combo: dur = baseDur * 1.6f; impact = 0.32f; second = 0.74f; damage *= 0.65f; break;
                case BountyRig.Move.Swipe: impact = 0.48f; knock = (fwd - transform.right * 0.5f) * 5.5f + Vector3.up * 1.5f; break;
                case BountyRig.Move.Stomp: dur = baseDur * 1.3f; impact = 0.55f; damage *= 1.15f; break;
            }
            Rig.Play(move, dur, impact);
            BountyFX.Sound(BountyFX.Whoosh, ChestPosition, 0.7f, UnityEngine.Random.Range(0.8f, 1f));
            float t = 0f;
            while (t < dur * impact) { FacePlayer(300f); t += Time.deltaTime; yield return null; }
            if (move == BountyRig.Move.Stomp)
            {
                var foot = transform.position + transform.forward * (Radius + 0.6f);
                BountyFX.Sound(BountyFX.Thud, foot, 1f, 0.7f);
                BountyFX.Shake(0.35f, 0.3f, foot);
                DamagePlayerInRadius(foot, Definition.meleeRange + 1.2f, damage, 6f, 3f);
            }
            else MeleeStrike(damage, knock);
            if (second > 0f)
            {
                while (t < dur * second) { FacePlayer(300f); t += Time.deltaTime; yield return null; }
                BountyFX.Sound(BountyFX.Whoosh, ChestPosition, 0.7f, UnityEngine.Random.Range(0.9f, 1.1f));
                MeleeStrike(damage, transform.forward * 6f + Vector3.up * 2f);
            }
            float rest = dur * (1f - (second > 0f ? second : impact));
            yield return new WaitForSeconds(rest);
            _busy = false;
            _routine = null;
        }

        void MeleeStrike(float damage, Vector3 knockback)
        {
            float reach = Definition.meleeRange + Radius * 0.5f + 0.5f;
            if (Target == null || DistanceToPlayer >= reach || Vector3.Angle(transform.forward, FlatDirectionToPlayer()) >= 70f) return;
            if (DamagePlayer(damage, knockback))
            {
                BountyFX.Sound(BountyFX.Thud, PlayerChest, 0.9f, UnityEngine.Random.Range(0.85f, 1.1f));
                BountyFX.Shake(0.25f, 0.25f, transform.position);
            }
        }

        // ================================================================== look

        void UpdateGlow(float dt)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 7f);
            // Emission is uniform over the whole body (no emission map), so keep it a tint: strong values flatten the model.
            var c = _glow * GlowStrength + new Color(1f, 0.85f, 0.85f) * (_flash * 0.55f);
            _glow = Color.black;
            if (!IsAlive) c = Color.black;
            if (Mathf.Abs(c.r - _lastGlow.r) + Mathf.Abs(c.g - _lastGlow.g) + Mathf.Abs(c.b - _lastGlow.b) < 0.003f) return;
            _lastGlow = c;
            foreach (var (m, baseE) in _mats)
                if (m != null) m.SetColor(EmissionId, baseE + c);
        }

        void OnDestroy()
        {
            if (!IsRemote && Definition != null) Removed?.Invoke(this);
            BossVoice.Forget(this);
            foreach (var (m, _) in _mats) if (m != null) Destroy(m);
        }

        void OnDrawGizmosSelected()
        {
            if (Definition == null) return;
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, Definition.aggroRange);
        }
    }
}
