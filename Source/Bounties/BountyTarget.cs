using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Bounties;

[RequireComponent(typeof(CharacterController))]
public class BountyTarget : MonoBehaviour, IDamageable
{
	public static Action<BountyTarget, float, Vector3, Vector3> RemoteDamage;

	public static Action<BountyTarget, float> RemoteStun;

	private Vector3 _netPos;

	private float _netYaw;

	private float _netSpeed;

	private Color _netGlow;

	private bool _hasNet;

	private bool _copySawAlive;

	private Vector3 _home;

	private Vector3 _wanderTarget;

	private Vector3 _steerDir;

	private Vector3 _abilityVelocity;

	private float _vy;

	private float _lastDamaged = -999f;

	private float _lastSeen = -999f;

	private float _nextAttack;

	private float _nextAbilityCheck;

	private float _nextWander;

	private float _nextSteer;

	private float _nextSight;

	private float _nextPick;

	private float _flash;

	private float _busySince;

	private float _deathTime;

	private float _nextRetreat;

	private float _retreatUntil;

	private bool _busy;

	private bool _everEngaged;

	private int _scaledFor = 1;

	private IBountyHunter _lastAttacker;

	private Coroutine _routine;

	private readonly Dictionary<BountyAbility, float> _ready = new Dictionary<BountyAbility, float>();

	private readonly Dictionary<BountyAbility, object> _data = new Dictionary<BountyAbility, object>();

	private readonly List<(Material m, Color baseEmission)> _mats = new List<(Material, Color)>();

	private Color _glow;

	private Color _lastGlow = new Color(-1f, 0f, 0f);

	private static readonly List<IBountyHunter> Hunters = new List<IBountyHunter>();

	private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

	public static float GlowStrength = 0.22f;

	private static readonly BountyRig.Move[] HumanMelee = new BountyRig.Move[5]
	{
		BountyRig.Move.Attack,
		BountyRig.Move.Hook,
		BountyRig.Move.Uppercut,
		BountyRig.Move.Kick,
		BountyRig.Move.Combo
	};

	private static readonly BountyRig.Move[] BeastMelee = new BountyRig.Move[5]
	{
		BountyRig.Move.Swipe,
		BountyRig.Move.Attack,
		BountyRig.Move.Combo,
		BountyRig.Move.Swipe,
		BountyRig.Move.Stomp
	};

	private BountyRig.Move _lastMelee;

	private bool _saidHurt;

	private Vector3 _lastHitDir;

	public BountyDefinition Definition { get; private set; }

	public float Health { get; private set; }

	public float MaxHealth { get; private set; }

	public bool IsAlive => Health > 0f;

	public float HealthFraction
	{
		get
		{
			if (!(MaxHealth > 0f))
			{
				return 0f;
			}
			return Health / MaxHealth;
		}
	}

	public BountyRig Rig { get; private set; }

	public CharacterController Controller { get; private set; }

	public Transform Model { get; private set; }

	public bool Engaged { get; private set; }

	public bool Busy => _busy;

	public bool Airborne { get; set; }

	public IBountyHunter Target { get; private set; }

	public bool HasTarget => Target != null;

	public CityPlayerController Player
	{
		get
		{
			if (Target == null || Target != BountyHunters.Local)
			{
				return null;
			}
			return CityPlayerController.Active;
		}
	}

	public float DistanceToPlayer { get; private set; } = float.MaxValue;

	public bool HasLineOfSight { get; private set; }

	public float TimeSinceDamaged => Time.time - _lastDamaged;

	public float Height
	{
		get
		{
			if (!(Definition != null))
			{
				return 2f;
			}
			return Definition.height;
		}
	}

	public float Radius
	{
		get
		{
			if (!(Controller != null))
			{
				return 0.4f;
			}
			return Controller.radius;
		}
	}

	public CollisionFlags LastMoveFlags { get; private set; }

	public int ScaledForHunters
	{
		get
		{
			if (!IsRemote)
			{
				return _scaledFor;
			}
			return Mathf.Max(1, PartyNow);
		}
	}

	private int PartyNow
	{
		get
		{
			if (PartySource == null)
			{
				return BountyHunters.PartySize;
			}
			try
			{
				return PartySource();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				PartySource = null;
				return BountyHunters.PartySize;
			}
		}
	}

	public bool IsRemote { get; private set; }

	public Color NetGlow { get; private set; }

	public int Space { get; set; }

	public Func<int> PartySource { get; set; }

	private float CooldownScale => Definition.CoopCooldownScale(_scaledFor);

	public Vector3 PlayerPosition
	{
		get
		{
			if (Target == null || !(Target.Root != null))
			{
				return base.transform.position + base.transform.forward * 5f;
			}
			return Target.Root.position;
		}
	}

	public Vector3 PlayerChest
	{
		get
		{
			if (Target == null || !(Target.Root != null))
			{
				return PlayerPosition + Vector3.up * 1.2f;
			}
			return Target.EyePosition - Vector3.up * 0.45f;
		}
	}

	public Vector3 PlayerVelocity
	{
		get
		{
			if (Target == null)
			{
				return Vector3.zero;
			}
			return Target.Velocity;
		}
	}

	public Vector3 HeadPosition
	{
		get
		{
			if (!(Rig != null) || !(Rig.Head != null))
			{
				return base.transform.position + Vector3.up * Height * 0.92f;
			}
			return Rig.Head.position;
		}
	}

	public Vector3 ChestPosition
	{
		get
		{
			if (!(Rig != null) || !(Rig.Chest != null))
			{
				return base.transform.position + Vector3.up * Height * 0.7f;
			}
			return Rig.Chest.position;
		}
	}

	public float DamageMultiplier
	{
		get
		{
			float num = Definition.CoopDamageScale(_scaledFor);
			foreach (BountyAbility ability in Definition.abilities)
			{
				if (ability != null)
				{
					num *= ability.DamageMultiplier(this);
				}
			}
			return num;
		}
	}

	private float SpeedMultiplier
	{
		get
		{
			float num = Definition.CoopSpeedScale(_scaledFor);
			foreach (BountyAbility ability in Definition.abilities)
			{
				if (ability != null)
				{
					num *= ability.SpeedMultiplier(this);
				}
			}
			return num;
		}
	}

	public bool Beastly
	{
		get
		{
			if (Definition == null)
			{
				return false;
			}
			if (Definition.hunch >= 8f)
			{
				return true;
			}
			string text = (Definition.classification ?? "").ToLowerInvariant();
			if (!text.Contains("mutant") && !text.Contains("beast"))
			{
				return text.Contains("extraterrestrial");
			}
			return true;
		}
	}

	public static event Action<BountyTarget, string> Announced;

	public static event Action<BountyTarget> Killed;

	public static event Action<BountyTarget> CopyKilled;

	public static event Action<BountyTarget> Spawned;

	public static event Action<BountyTarget> Removed;

	public static event Action<BountyTarget, BountyRig.Move, float, float> Animated;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		BountyTarget.Announced = null;
		BountyTarget.Killed = null;
		BountyTarget.CopyKilled = null;
		BountyTarget.Spawned = null;
		BountyTarget.Removed = null;
		BountyTarget.Animated = null;
		RemoteDamage = null;
		RemoteStun = null;
	}

	public static BountyTarget Create(BountyDefinition def, Vector3 position, Quaternion rotation)
	{
		return Create(def, position, rotation, 0, null);
	}

	public static BountyTarget Create(BountyDefinition def, Vector3 position, Quaternion rotation, int space, Func<int> party)
	{
		GameObject obj = new GameObject("Bounty - " + def.subjectName);
		obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
		obj.AddComponent<CharacterController>();
		BountyTarget bountyTarget = obj.AddComponent<BountyTarget>();
		bountyTarget.Space = space;
		bountyTarget.PartySource = party;
		bountyTarget.Init(def);
		return bountyTarget;
	}

	public static BountyTarget CreateRemote(BountyDefinition def, Vector3 position, Quaternion rotation)
	{
		GameObject obj = new GameObject("Bounty (co-op) - " + def.subjectName);
		obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
		obj.AddComponent<CharacterController>();
		BountyTarget bountyTarget = obj.AddComponent<BountyTarget>();
		bountyTarget.IsRemote = true;
		bountyTarget.Init(def);
		return bountyTarget;
	}

	private void Init(BountyDefinition def)
	{
		Definition = def;
		float maxHealth = (Health = def.maxHealth);
		MaxHealth = maxHealth;
		_home = base.transform.position;
		Model = SpawnModel(def, base.transform);
		Rig = Model.gameObject.AddComponent<BountyRig>();
		Rig.Expressive = true;
		Rig.Beastly = Beastly;
		Rig.Hunch = def.hunch;
		Rig.Stride = def.height * 0.36f;
		Rig.Init(base.transform, def.animatorController);
		Controller = GetComponent<CharacterController>();
		Controller.height = def.height * 0.94f;
		Controller.radius = Mathf.Clamp(def.height * 0.17f, 0.3f, 0.75f);
		Controller.center = new Vector3(0f, Controller.height * 0.5f + Controller.skinWidth, 0f);
		Controller.stepOffset = Mathf.Min(0.45f, Controller.height * 0.25f);
		Controller.slopeLimit = 50f;
		Renderer[] componentsInChildren = Model.GetComponentsInChildren<Renderer>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Material[] materials = componentsInChildren[i].materials;
			foreach (Material material in materials)
			{
				if (!(material == null) && material.HasProperty(EmissionId))
				{
					Color color = (material.IsKeywordEnabled("_EMISSION") ? material.GetColor(EmissionId) : Color.black);
					material.EnableKeyword("_EMISSION");
					material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
					material.SetColor(EmissionId, color);
					_mats.Add((material, color));
				}
			}
		}
		if (IsRemote)
		{
			Controller.enabled = false;
			CapsuleCollider capsuleCollider = base.gameObject.AddComponent<CapsuleCollider>();
			capsuleCollider.height = Controller.height;
			capsuleCollider.radius = Controller.radius;
			capsuleCollider.center = Controller.center;
			_netPos = base.transform.position;
			_netYaw = base.transform.eulerAngles.y;
			return;
		}
		ApplyPartyScale();
		Rig.Played += delegate(BountyRig.Move move, float duration, float impact)
		{
			BountyTarget.Animated?.Invoke(this, move, duration, impact);
		};
		BountyTarget source = BountyFX.Source;
		BountyFX.Source = this;
		try
		{
			foreach (BountyAbility ability in def.abilities)
			{
				if (ability != null)
				{
					try
					{
						ability.OnSpawned(this);
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				}
			}
		}
		finally
		{
			BountyFX.Source = source;
		}
		BountyTarget.Spawned?.Invoke(this);
	}

	private void ApplyPartyScale()
	{
		int num = Mathf.Max(1, PartyNow);
		if (num != _scaledFor || !(MaxHealth > 0f))
		{
			float num2 = ((MaxHealth > 0f) ? (Health / MaxHealth) : 1f);
			_scaledFor = num;
			MaxHealth = Definition.maxHealth * Definition.CoopHealthScale(num);
			if (Health > 0f)
			{
				Health = Mathf.Max(0.01f, MaxHealth * num2);
			}
		}
	}

	public void ApplyNetworkState(Vector3 position, float yaw, float speed, float health, float maxHealth, bool dead, bool engaged, Color glow)
	{
		if (!IsRemote)
		{
			return;
		}
		_netPos = position;
		_netYaw = yaw;
		_netSpeed = speed;
		_netGlow = glow;
		if (!_hasNet)
		{
			base.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
			_hasNet = true;
		}
		if (IsAlive)
		{
			if (!dead && health > 0f)
			{
				_copySawAlive = true;
			}
			if (maxHealth > 0f)
			{
				MaxHealth = maxHealth;
			}
			if (health < Health - 0.01f)
			{
				_flash = Mathf.Max(_flash, 0.6f);
			}
			Health = Mathf.Clamp(health, 0f, MaxHealth);
			bool engaged2 = Engaged;
			Engaged = engaged && !dead;
			if (Engaged && !engaged2 && !_everEngaged)
			{
				_everEngaged = true;
				BossVoice.Engage(this);
			}
			if (dead || Health <= 0f)
			{
				RemoteDie();
			}
		}
	}

	public void ApplyNetworkDamage(float amount, Vector3 point, Vector3 direction, IBountyHunter attacker = null)
	{
		if (!IsRemote && IsAlive && !(amount <= 0f))
		{
			if (attacker != null)
			{
				_lastAttacker = attacker;
			}
			_lastHitDir = direction;
			ApplyDamage(amount);
		}
	}

	public void PlayNetworkMove(BountyRig.Move move, float duration, float impact)
	{
		if (IsRemote && IsAlive && !(Rig == null))
		{
			Rig.Play(move, duration, impact);
		}
	}

	private void UpdateRemote(float dt)
	{
		if (IsAlive && _hasNet)
		{
			float t = 1f - Mathf.Exp((0f - dt) * 12f);
			if ((base.transform.position - _netPos).sqrMagnitude > 25f)
			{
				base.transform.position = _netPos;
			}
			else
			{
				base.transform.position = Vector3.Lerp(base.transform.position, _netPos, t);
			}
			base.transform.rotation = Quaternion.Slerp(base.transform.rotation, Quaternion.Euler(0f, _netYaw, 0f), t);
			Rig.MoveSpeed = _netSpeed;
			Rig.Combat = (Engaged ? 1f : 0f);
			_glow += _netGlow;
		}
	}

	private void RemoteDie()
	{
		Health = 0f;
		Engaged = false;
		_deathTime = Time.time;
		Rig.MoveSpeed = 0f;
		Rig.Die(_lastHitDir);
		CapsuleCollider component = GetComponent<CapsuleCollider>();
		if (component != null)
		{
			component.enabled = false;
		}
		BountyFX.Sound(BountyFX.Roar, HeadPosition, 0.9f, 0.7f);
		BossVoice.Death(this);
		if (_copySawAlive)
		{
			try
			{
				BountyTarget.CopyKilled?.Invoke(this);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
	}

	private IEnumerator Scoped(IEnumerator routine)
	{
		while (true)
		{
			BountyTarget source = BountyFX.Source;
			BountyFX.Source = this;
			bool flag;
			try
			{
				flag = routine.MoveNext();
			}
			finally
			{
				BountyFX.Source = source;
			}
			if (!flag)
			{
				break;
			}
			yield return routine.Current;
		}
	}

	public static Transform SpawnModel(BountyDefinition def, Transform parent)
	{
		GameObject gameObject = null;
		if (def.buildModel != null)
		{
			try
			{
				gameObject = def.buildModel(parent);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
			if (gameObject != null)
			{
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				gameObject.name = "Model";
			}
		}
		if (gameObject == null && def.model != null)
		{
			gameObject = UnityEngine.Object.Instantiate(def.model, parent);
			gameObject.name = "Model";
		}
		else if (gameObject == null)
		{
			gameObject = Placeholder(parent);
		}
		Transform transform = gameObject.transform;
		transform.localPosition = Vector3.zero;
		transform.localRotation = Quaternion.Euler(0f, def.modelYaw, 0f);
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			UnityEngine.Object.Destroy(componentsInChildren[i]);
		}
		SkinnedMeshRenderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].updateWhenOffscreen = true;
		}
		Renderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<Renderer>();
		if (componentsInChildren3.Length != 0)
		{
			Bounds bounds = Bounds(componentsInChildren3);
			if (bounds.size.y > 0.01f)
			{
				transform.localScale *= def.height / bounds.size.y;
			}
			bounds = Bounds(componentsInChildren3);
			transform.position += Vector3.up * (parent.position.y - bounds.min.y);
		}
		return transform;
	}

	private static Bounds Bounds(Renderer[] rs)
	{
		Bounds bounds = rs[0].bounds;
		foreach (Renderer renderer in rs)
		{
			bounds.Encapsulate(renderer.bounds);
		}
		return bounds;
	}

	private static GameObject Placeholder(Transform parent)
	{
		GameObject gameObject = new GameObject("Model (placeholder)");
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
		obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj.transform.localPosition = new Vector3(0f, 0.85f, 0f);
		obj.transform.localScale = new Vector3(0.6f, 0.85f, 0.45f);
		GameObject obj2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
		obj2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		obj2.transform.localPosition = new Vector3(0f, 1.82f, 0f);
		obj2.transform.localScale = Vector3.one * 0.32f;
		return gameObject;
	}

	public T Data<T>(BountyAbility ability) where T : class, new()
	{
		T val;
		if (_data.TryGetValue(ability, out var value))
		{
			val = value as T;
			if (val != null)
			{
				goto IL_003c;
			}
		}
		val = new T();
		_data[ability] = val;
		goto IL_003c;
		IL_003c:
		return val;
	}

	public Vector3 FlatDirectionToPlayer()
	{
		Vector3 vector = PlayerPosition - base.transform.position;
		vector.y = 0f;
		if (!(vector.sqrMagnitude > 0.0001f))
		{
			return base.transform.forward;
		}
		return vector.normalized;
	}

	public void FacePlayer(float degreesPerSecond = 360f)
	{
		Face(FlatDirectionToPlayer(), degreesPerSecond);
	}

	public void Face(Vector3 direction, float degreesPerSecond = 360f)
	{
		direction.y = 0f;
		if (!(direction.sqrMagnitude < 0.0001f))
		{
			Quaternion to = Quaternion.LookRotation(direction.normalized, Vector3.up);
			base.transform.rotation = Quaternion.RotateTowards(base.transform.rotation, to, degreesPerSecond * Time.deltaTime);
		}
	}

	public void Push(Vector3 velocity)
	{
		_abilityVelocity = new Vector3(velocity.x, 0f, velocity.z);
	}

	public CollisionFlags MoveBy(Vector3 delta)
	{
		if (Controller == null || !Controller.enabled)
		{
			return CollisionFlags.None;
		}
		LastMoveFlags = Controller.Move(delta);
		return LastMoveFlags;
	}

	public void Heal(float amount)
	{
		if (IsAlive)
		{
			Health = Mathf.Min(MaxHealth, Health + Mathf.Max(0f, amount));
		}
	}

	public void AddGlow(Color c)
	{
		_glow += c;
	}

	public void Announce(string text)
	{
		BountyTarget.Announced?.Invoke(this, text);
	}

	public bool DamagePlayer(float amount, Vector3 knockback)
	{
		IBountyHunter target = Target;
		if (target == null || !target.Targetable || !target.Alive || !BountyHunters.InSpace(target, Space))
		{
			return false;
		}
		bool num = target.TakeHit(amount * DamageMultiplier * BossLevel.DamageDealt(Definition, BossLevel.LevelOf(target)), PlayerChest, knockback);
		if (num && !target.Alive)
		{
			OnHunterDowned();
		}
		return num;
	}

	private void OnHunterDowned()
	{
		BossVoice.Kill(this);
		if (!_busy && Rig != null)
		{
			Rig.Play(BountyRig.Move.Taunt, 1.6f);
		}
	}

	public bool DamagePlayerInRadius(Vector3 center, float radius, float damage, float knockback, float lift)
	{
		bool result = false;
		float damageMultiplier = DamageMultiplier;
		BountyHunters.Collect(Hunters);
		foreach (IBountyHunter hunter in Hunters)
		{
			if (!hunter.Targetable || !hunter.Alive || hunter.Root == null || !BountyHunters.InSpace(hunter, Space))
			{
				continue;
			}
			Vector3 vector = hunter.Root.position - center;
			if (Mathf.Abs(vector.y) > radius * 0.6f + 1f)
			{
				continue;
			}
			vector.y = 0f;
			float magnitude = vector.magnitude;
			if (magnitude > radius)
			{
				continue;
			}
			float num = Mathf.Lerp(1f, 0.45f, magnitude / radius);
			Vector3 vector2 = ((magnitude > 0.01f) ? (vector / magnitude) : base.transform.forward);
			float num2 = BossLevel.DamageDealt(Definition, BossLevel.LevelOf(hunter));
			if (hunter.TakeHit(damage * num * damageMultiplier * num2, hunter.EyePosition - Vector3.up * 0.45f, vector2 * knockback * num + Vector3.up * lift * num))
			{
				result = true;
				if (!hunter.Alive)
				{
					OnHunterDowned();
				}
			}
		}
		return result;
	}

	public void Stun(float seconds)
	{
		if (!IsAlive || seconds <= 0f)
		{
			return;
		}
		if (IsRemote)
		{
			RemoteStun?.Invoke(this, seconds);
			return;
		}
		if (_routine != null)
		{
			StopCoroutine(_routine);
		}
		_routine = StartCoroutine(StunRoutine(seconds));
	}

	private IEnumerator StunRoutine(float seconds)
	{
		Airborne = false;
		_busy = true;
		_busySince = Time.time;
		Rig.Play(BountyRig.Move.Stagger, seconds);
		yield return new WaitForSeconds(seconds);
		_busy = false;
		_routine = null;
	}

	public void TakeDamage(float amount, Vector3 point, Vector3 direction)
	{
		if (!IsAlive || amount <= 0f)
		{
			return;
		}
		if (Rig != null && Rig.Head != null && Vector3.Distance(point, Rig.Head.position) < Height * 0.11f)
		{
			amount *= Definition.headshotMultiplier;
		}
		amount *= BossLevel.DamageTaken(Definition, BossLevel.LocalLevel);
		amount = CombatCurve.CapSingleHit(Definition, MaxHealth, amount);
		_lastHitDir = direction;
		if (IsRemote)
		{
			_flash = 1f;
			Rig.Hit(direction, HitStrength(amount));
			RemoteDamage?.Invoke(this, amount, point, direction);
			return;
		}
		IBountyHunter local = BountyHunters.Local;
		if (local != null)
		{
			_lastAttacker = local;
		}
		ApplyDamage(amount);
	}

	private void ApplyDamage(float amount)
	{
		foreach (BountyAbility ability in Definition.abilities)
		{
			if (ability != null)
			{
				amount = ability.ModifyDamageTaken(this, amount);
			}
		}
		Health = Mathf.Max(0f, Health - amount);
		_lastDamaged = Time.time;
		_flash = 1f;
		Rig.Hit(_lastHitDir, _busy ? (HitStrength(amount) * 0.4f) : HitStrength(amount));
		if (!Engaged)
		{
			Engage();
		}
		if (Health <= 0f)
		{
			Die();
		}
		else if (!_saidHurt && HealthFraction <= 0.5f)
		{
			_saidHurt = true;
			BossVoice.Hurt(this);
		}
	}

	private float HitStrength(float amount)
	{
		return Mathf.Clamp(0.3f + amount / Mathf.Max(1f, MaxHealth) * 14f, 0.3f, 1f);
	}

	private void Die()
	{
		if (_routine != null)
		{
			StopCoroutine(_routine);
		}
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
		BountyTarget.Killed?.Invoke(this);
	}

	private void Engage()
	{
		Engaged = true;
		if (_everEngaged)
		{
			return;
		}
		_everEngaged = true;
		foreach (BountyAbility ability in Definition.abilities)
		{
			if (ability != null)
			{
				_ready[ability] = Time.time + ability.firstUseDelay;
			}
		}
		BossVoice.Engage(this);
		if (!_busy)
		{
			StartRoutine(Scoped(EngageRoutine()));
		}
	}

	private IEnumerator EngageRoutine()
	{
		float dur = (Beastly ? 1.5f : 1.3f);
		Rig.Play(Beastly ? BountyRig.Move.Roar : BountyRig.Move.Taunt, dur, 0.4f);
		if (Beastly)
		{
			BountyFX.Sound(BountyFX.Roar, HeadPosition, 0.8f, UnityEngine.Random.Range(0.85f, 1.05f));
		}
		for (float t = 0f; t < dur * 0.85f; t += Time.deltaTime)
		{
			FacePlayer(240f);
			yield return null;
		}
		_busy = false;
		_routine = null;
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		NetGlow = _glow;
		UpdateGlow(deltaTime);
		if (IsRemote)
		{
			UpdateRemote(deltaTime);
			return;
		}
		if (!IsAlive)
		{
			if (Time.time - _deathTime > 180f && !BountyBody.Adopting(this))
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
			return;
		}
		ApplyPartyScale();
		SenseHunters();
		BountyTarget source = BountyFX.Source;
		BountyFX.Source = this;
		try
		{
			foreach (BountyAbility ability in Definition.abilities)
			{
				if (!(ability == null))
				{
					try
					{
						ability.Tick(this, deltaTime);
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				}
			}
		}
		finally
		{
			BountyFX.Source = source;
		}
		if (_busy && Time.time - _busySince > 20f)
		{
			_busy = false;
			Airborne = false;
		}
		Vector3 zero = Vector3.zero;
		zero = (_busy ? _abilityVelocity : ((!Engaged) ? Wander() : Fight()));
		_abilityVelocity = Vector3.zero;
		if (!Airborne && Controller.enabled)
		{
			if (Controller.isGrounded && _vy < 0f)
			{
				_vy = -2f;
			}
			_vy += -22f * deltaTime;
			LastMoveFlags = Controller.Move((zero + Vector3.up * _vy) * deltaTime);
		}
		Vector3 lhs = (Controller.enabled ? Controller.velocity : Vector3.zero);
		Rig.MoveSpeed = (Airborne ? 0f : new Vector2(lhs.x, lhs.z).magnitude);
		Rig.MoveSign = ((Vector3.Dot(lhs, base.transform.forward) < -0.2f) ? (-1f) : 1f);
		Rig.HasLookTarget = Engaged && Target != null;
		Rig.LookTarget = PlayerChest + Vector3.up * 0.4f;
		Rig.Combat = (Engaged ? 1f : 0f);
		if (base.transform.position.y < _home.y - 60f)
		{
			Teleport(_home);
		}
	}

	private void Teleport(Vector3 p)
	{
		Controller.enabled = false;
		base.transform.position = p;
		Controller.enabled = true;
		_vy = 0f;
	}

	private void PickTarget()
	{
		_nextPick = Time.time + 0.6f;
		BountyHunters.Collect(Hunters);
		IBountyHunter bountyHunter = null;
		float num = float.MaxValue;
		foreach (IBountyHunter hunter in Hunters)
		{
			if (hunter.Targetable && !(hunter.Root == null) && BountyHunters.InSpace(hunter, Space))
			{
				float num2 = Vector3.Distance(base.transform.position, hunter.Root.position);
				if (!hunter.Alive)
				{
					num2 += 1000f;
				}
				if (hunter == Target)
				{
					num2 -= 4f;
				}
				if (hunter == _lastAttacker && TimeSinceDamaged < 6f)
				{
					num2 -= 12f;
				}
				if (num2 < num)
				{
					num = num2;
					bountyHunter = hunter;
				}
			}
		}
		if (bountyHunter != Target)
		{
			Target = bountyHunter;
			_nextSight = 0f;
		}
	}

	private void SenseHunters()
	{
		if (!_busy && (Time.time >= _nextPick || Target == null || !Target.Targetable))
		{
			PickTarget();
		}
		if (Target != null && (!Target.Targetable || Target.Root == null || !BountyHunters.InSpace(Target, Space)))
		{
			Target = null;
		}
		if (Target == null)
		{
			DistanceToPlayer = float.MaxValue;
			HasLineOfSight = false;
			if (Engaged && TimeSinceDamaged > 3f)
			{
				Engaged = false;
			}
			return;
		}
		DistanceToPlayer = Vector3.Distance(base.transform.position, Target.Root.position);
		if (Time.time >= _nextSight)
		{
			_nextSight = Time.time + 0.2f;
			HasLineOfSight = false;
			if (DistanceToPlayer < Definition.leashRange)
			{
				Vector3 vector = base.transform.position + Vector3.up * Height * 0.88f;
				Vector3 vector2 = base.transform.position + Vector3.up * Height * 0.6f;
				Vector3 eyePosition = Target.EyePosition;
				Vector3 vector3 = Vector3.Cross(Vector3.up, (eyePosition - vector).normalized) * Radius;
				HasLineOfSight = Visible(vector, eyePosition) || Visible(vector, PlayerChest) || Visible(vector2 + vector3, PlayerChest) || Visible(vector2 - vector3, PlayerChest);
			}
			if (HasLineOfSight)
			{
				_lastSeen = Time.time;
			}
		}
		bool flag = TimeSinceDamaged < 10f;
		float num = Definition.aggroRange * Mathf.Clamp(Target.Noticeability, 0.05f, 4f);
		if (!Engaged && ((HasLineOfSight && DistanceToPlayer <= num) || flag))
		{
			Engage();
		}
		if (Engaged && (DistanceToPlayer > Definition.leashRange || (Time.time - _lastSeen > 14f && TimeSinceDamaged > 14f)))
		{
			Engaged = false;
		}
	}

	private bool Visible(Vector3 from, Vector3 to)
	{
		if (!Physics.Linecast(from, to, out var hitInfo, int.MaxValue, QueryTriggerInteraction.Ignore))
		{
			return true;
		}
		Transform transform = hitInfo.collider.transform;
		if (Target == null || !(Target.Root != null) || !transform.IsChildOf(Target.Root))
		{
			return transform.IsChildOf(base.transform);
		}
		return true;
	}

	private Vector3 Fight()
	{
		if (Target == null)
		{
			return Vector3.zero;
		}
		float speedMultiplier = SpeedMultiplier;
		if (Time.time >= _nextAbilityCheck)
		{
			_nextAbilityCheck = Time.time + 0.3f;
			if (TryAbility())
			{
				return Vector3.zero;
			}
		}
		Vector3 vector = FlatDirectionToPlayer();
		float num = Definition.meleeRange + Radius * 0.5f;
		if (DistanceToPlayer <= num * 1.3f && Time.time >= _nextRetreat)
		{
			_nextRetreat = Time.time + UnityEngine.Random.Range(2.5f, 4.5f);
			if (WantsDistance())
			{
				_retreatUntil = Time.time + UnityEngine.Random.Range(0.8f, 1.3f);
			}
		}
		if (Time.time < _retreatUntil)
		{
			FacePlayer(300f);
			return Steer(-vector) * Definition.walkSpeed * 1.6f * speedMultiplier;
		}
		if (DistanceToPlayer > num * 0.85f)
		{
			Vector3 vector2 = Steer(vector);
			Face(vector2, 300f);
			float num2 = ((DistanceToPlayer > 7f) ? Definition.runSpeed : Mathf.Lerp(Definition.walkSpeed, Definition.runSpeed, 0.6f));
			return vector2 * num2 * speedMultiplier;
		}
		FacePlayer(420f);
		if (Time.time >= _nextAttack)
		{
			StartRoutine(Scoped(MeleeAttack()));
		}
		return Vector3.zero;
	}

	private Vector3 Wander()
	{
		if (Time.time >= _nextWander)
		{
			_nextWander = Time.time + UnityEngine.Random.Range(4f, 9f);
			Vector2 vector = UnityEngine.Random.insideUnitCircle * 9f;
			_wanderTarget = _home + new Vector3(vector.x, 0f, vector.y);
		}
		Vector3 vector2 = _wanderTarget - base.transform.position;
		vector2.y = 0f;
		if (vector2.magnitude < 0.8f)
		{
			return Vector3.zero;
		}
		Vector3 vector3 = Steer(vector2.normalized);
		Face(vector3, 160f);
		return vector3 * Definition.walkSpeed;
	}

	private Vector3 Steer(Vector3 desired)
	{
		if (Time.time < _nextSteer && _steerDir.sqrMagnitude > 0.5f && Vector3.Angle(_steerDir, desired) < 100f)
		{
			return _steerDir;
		}
		_nextSteer = Time.time + 0.15f;
		Vector3 origin = base.transform.position + Vector3.up * Mathf.Max(0.6f, Controller.stepOffset + Radius + 0.05f);
		float maxDistance = 1.6f + Radius;
		Transform transform = ((Target != null) ? Target.Root : null);
		float[] array = new float[7] { 0f, 30f, -30f, 60f, -60f, 95f, -95f };
		foreach (float y in array)
		{
			Vector3 vector = Quaternion.Euler(0f, y, 0f) * desired;
			if (!Physics.SphereCast(origin, Radius * 0.8f, vector, out var hitInfo, maxDistance, -1, QueryTriggerInteraction.Ignore) || (transform != null && hitInfo.collider.transform.IsChildOf(transform)) || hitInfo.collider.transform.IsChildOf(base.transform))
			{
				_steerDir = vector;
				return vector;
			}
		}
		_steerDir = desired;
		return desired;
	}

	private bool WantsDistance()
	{
		foreach (BountyAbility ability in Definition.abilities)
		{
			if (!(ability == null) && !ability.IsPassive && (!_ready.TryGetValue(ability, out var value) || !(Time.time < value)) && ability.minRange > DistanceToPlayer + 0.5f && ability.minRange <= 9f)
			{
				return true;
			}
		}
		return false;
	}

	private bool TryAbility()
	{
		foreach (BountyAbility ability in Definition.abilities)
		{
			if (ability == null || ability.IsPassive || (_ready.TryGetValue(ability, out var value) && Time.time < value) || DistanceToPlayer < ability.minRange || DistanceToPlayer > ability.maxRange || (ability.needsLineOfSight && !HasLineOfSight))
			{
				continue;
			}
			bool flag;
			try
			{
				flag = ability.CanUse(this);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
				flag = false;
			}
			if (flag)
			{
				if (!(UnityEngine.Random.value > ability.chance))
				{
					_ready[ability] = Time.time + ability.cooldown * CooldownScale;
					StartRoutine(RunAbility(ability));
					return true;
				}
				_ready[ability] = Time.time + 0.9f;
			}
		}
		return false;
	}

	private void StartRoutine(IEnumerator routine)
	{
		_busy = true;
		_busySince = Time.time;
		_routine = StartCoroutine(routine);
	}

	private IEnumerator RunAbility(BountyAbility a)
	{
		BossVoice.Ability(this);
		yield return Scoped(a.Use(this));
		Airborne = false;
		_busy = false;
		_routine = null;
	}

	private BountyRig.Move PickMelee()
	{
		BountyRig.Move[] array = (Beastly ? BeastMelee : HumanMelee);
		BountyRig.Move move = array[UnityEngine.Random.Range(0, array.Length)];
		if (move == _lastMelee)
		{
			move = array[UnityEngine.Random.Range(0, array.Length)];
		}
		if (Definition.height >= 3f && UnityEngine.Random.value < 0.25f)
		{
			move = BountyRig.Move.Stomp;
		}
		_lastMelee = move;
		return move;
	}

	private IEnumerator MeleeAttack()
	{
		float num = Mathf.Clamp(Definition.attackInterval * 0.75f, 0.6f, 1.3f);
		_nextAttack = Time.time + Definition.attackInterval * CooldownScale;
		BountyRig.Move move = PickMelee();
		float dur = num;
		float impact = 0.45f;
		float damage = Definition.meleeDamage;
		float second = -1f;
		Vector3 forward = base.transform.forward;
		Vector3 knock = forward * 5f + Vector3.up * 1.5f;
		switch (move)
		{
		case BountyRig.Move.Hook:
			dur = num * 1.05f;
			impact = 0.5f;
			knock = (forward + base.transform.right * 0.6f) * 5f + Vector3.up * 1.5f;
			break;
		case BountyRig.Move.Uppercut:
			dur = num * 1.2f;
			impact = 0.55f;
			damage *= 1.2f;
			knock = forward * 3f + Vector3.up * 6.5f;
			break;
		case BountyRig.Move.Kick:
			dur = num * 1.15f;
			impact = 0.5f;
			damage *= 1.1f;
			knock = forward * 9f + Vector3.up * 2f;
			break;
		case BountyRig.Move.Combo:
			dur = num * 1.6f;
			impact = 0.32f;
			second = 0.74f;
			damage *= 0.65f;
			break;
		case BountyRig.Move.Swipe:
			impact = 0.48f;
			knock = (forward - base.transform.right * 0.5f) * 5.5f + Vector3.up * 1.5f;
			break;
		case BountyRig.Move.Stomp:
			dur = num * 1.3f;
			impact = 0.55f;
			damage *= 1.15f;
			break;
		}
		Rig.Play(move, dur, impact);
		BountyFX.Sound(BountyFX.Whoosh, ChestPosition, 0.7f, UnityEngine.Random.Range(0.8f, 1f));
		float t = 0f;
		while (t < dur * impact)
		{
			FacePlayer(300f);
			t += Time.deltaTime;
			yield return null;
		}
		if (move == BountyRig.Move.Stomp)
		{
			Vector3 vector = base.transform.position + base.transform.forward * (Radius + 0.6f);
			BountyFX.Sound(BountyFX.Thud, vector, 1f, 0.7f);
			BountyFX.Shake(0.35f, 0.3f, vector);
			DamagePlayerInRadius(vector, Definition.meleeRange + 1.2f, damage, 6f, 3f);
		}
		else
		{
			MeleeStrike(damage, knock);
		}
		if (second > 0f)
		{
			while (t < dur * second)
			{
				FacePlayer(300f);
				t += Time.deltaTime;
				yield return null;
			}
			BountyFX.Sound(BountyFX.Whoosh, ChestPosition, 0.7f, UnityEngine.Random.Range(0.9f, 1.1f));
			MeleeStrike(damage, base.transform.forward * 6f + Vector3.up * 2f);
		}
		float seconds = dur * (1f - ((second > 0f) ? second : impact));
		yield return new WaitForSeconds(seconds);
		_busy = false;
		_routine = null;
	}

	private void MeleeStrike(float damage, Vector3 knockback)
	{
		float num = Definition.meleeRange + Radius * 0.5f + 0.5f;
		if (Target != null && !(DistanceToPlayer >= num) && !(Vector3.Angle(base.transform.forward, FlatDirectionToPlayer()) >= 70f) && DamagePlayer(damage, knockback))
		{
			BountyFX.Sound(BountyFX.Thud, PlayerChest, 0.9f, UnityEngine.Random.Range(0.85f, 1.1f));
			BountyFX.Shake(0.25f, 0.25f, base.transform.position);
		}
	}

	private void UpdateGlow(float dt)
	{
		_flash = Mathf.MoveTowards(_flash, 0f, dt * 7f);
		Color color = _glow * GlowStrength + new Color(1f, 0.85f, 0.85f) * (_flash * 0.55f);
		_glow = Color.black;
		if (!IsAlive)
		{
			color = Color.black;
		}
		if (Mathf.Abs(color.r - _lastGlow.r) + Mathf.Abs(color.g - _lastGlow.g) + Mathf.Abs(color.b - _lastGlow.b) < 0.003f)
		{
			return;
		}
		_lastGlow = color;
		foreach (var (material, color2) in _mats)
		{
			if (material != null)
			{
				material.SetColor(EmissionId, color2 + color);
			}
		}
	}

	private void OnDestroy()
	{
		if (!IsRemote && Definition != null)
		{
			BountyTarget.Removed?.Invoke(this);
		}
		BossVoice.Forget(this);
		foreach (var mat in _mats)
		{
			Material item = mat.m;
			if (item != null)
			{
				UnityEngine.Object.Destroy(item);
			}
		}
	}

	private void OnDrawGizmosSelected()
	{
		if (!(Definition == null))
		{
			Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
			Gizmos.DrawWireSphere(base.transform.position, Definition.aggroRange);
		}
	}
}
