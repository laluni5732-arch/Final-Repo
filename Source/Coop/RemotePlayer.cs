using System;
using System.Collections.Generic;
using Bounties;
using Characters;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using GameMenu;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Coop;

[DefaultExecutionOrder(-100)]
public class RemotePlayer : MonoBehaviour, IBountyHunter
{
	private struct Snap
	{
		public float t;

		public Vector3 pos;

		public float yaw;

		public float pitch;

		public float speed;
	}

	private const float RenderDelay = 0.12f;

	public const string CustomModelPath = "Coop/PlayerModel";

	private Vector3 _velocity;

	private string _builtCharacter = "";

	private float _height = 1.8f;

	private float _eye = 1.62f;

	private float _notice = 1f;

	private readonly List<Snap> _snaps = new List<Snap>();

	private Transform _body;

	private Transform _torso;

	private Transform _head;

	private Transform _lLeg;

	private Transform _rLeg;

	private Transform _lArm;

	private Transform _rArm;

	private Transform _gun;

	private BountyRig _rig;

	private HeldItemPose _hold;

	private ArmbandModel _band;

	private ItemInstance _shapeItem;

	private Light _flashlight;

	private Light _muzzle;

	private Canvas _tag;

	private Text _name;

	private Text _id;

	private Material _suit;

	private Material _accent;

	private Material _visor;

	private float _phase;

	private float _speed;

	private float _pitch;

	private float _muzzleT;

	private float _deadT;

	private byte _flags = 1;

	private string _heldKey = "";

	private bool _seated;

	private readonly List<(LineRenderer line, float t)> _tracers = new List<(LineRenderer, float)>();

	private static Material _tracerMat;

	private bool _onBike;

	private RagdollDouble _ragdoll;

	private bool _ragdollTried;

	public CoopPlayer Player { get; private set; }

	public ItemDefinition HeldItem
	{
		get
		{
			if (_hold == null)
			{
				return _shapeItem?.Item;
			}
			return _hold.Item;
		}
	}

	public HeldItemPose Hands => _hold;

	public bool Seated => _seated;

	public bool Targetable
	{
		get
		{
			if (this != null && base.isActiveAndEnabled && _snaps.Count > 0 && (_flags & 0x14) == 0)
			{
				return !InUnseenCar;
			}
			return false;
		}
	}

	public bool Elsewhere
	{
		get
		{
			if (Player != null)
			{
				return Player.space != BountyHunters.LocalSpace;
			}
			return false;
		}
	}

	private bool InUnseenCar
	{
		get
		{
			CityVehicle vehicle;
			int seat;
			if ((_flags & 0x20) != 0 && !_seated)
			{
				return !CityVehicles.SeatOf((Player != null) ? Player.id : byte.MaxValue, out vehicle, out seat);
			}
			return false;
		}
	}

	public bool Alive => (_flags & 1) != 0;

	public float Noticeability => _notice;

	public Transform Root
	{
		get
		{
			if (!(this != null))
			{
				return null;
			}
			return base.transform;
		}
	}

	public Vector3 EyePosition => base.transform.position + Vector3.up * _eye;

	public Vector3 Velocity => _velocity;

	private Vector3 MuzzlePoint
	{
		get
		{
			if (_hold == null)
			{
				if (_shapeItem == null || !_shapeItem.Root.gameObject.activeInHierarchy)
				{
					return base.transform.position + Vector3.up * _height * 0.78f;
				}
				return _shapeItem.MuzzlePosition;
			}
			return _hold.MuzzlePosition;
		}
	}

	public bool TakeHit(float damage, Vector3 point, Vector3 knockback)
	{
		if (!Targetable || !Alive || Player == null)
		{
			return false;
		}
		CoopSession.SendHunterDamage(Player.id, damage, point, knockback);
		return true;
	}

	private void OnEnable()
	{
		BountyHunters.Register(this);
		CityNet.RegisterPlayer(base.transform);
	}

	private void OnDisable()
	{
		BountyHunters.Unregister(this);
		CityNet.UnregisterPlayer(base.transform);
	}

	public static RemotePlayer Create(CoopPlayer p)
	{
		GameObject obj = new GameObject("Co-op Player - " + p.profile.DisplayName);
		RemotePlayer remotePlayer = obj.AddComponent<RemotePlayer>();
		remotePlayer.Player = p;
		obj.transform.SetPositionAndRotation(p.hasState ? p.position : Vector3.zero, Quaternion.Euler(0f, p.yaw, 0f));
		remotePlayer.Build();
		remotePlayer.SetProfile(p);
		remotePlayer.SetHeld(p.heldItem, p.heldKind, p.heldColor);
		if (p.hasState)
		{
			remotePlayer.PushState(p.position, p.yaw, p.pitch, p.speed, p.flags);
		}
		return remotePlayer;
	}

	private static Material NewMat(Color c, float smooth = 0.4f, Color? emission = null)
	{
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
		{
			hideFlags = HideFlags.DontSave
		};
		material.SetColor("_BaseColor", c);
		material.SetFloat("_Smoothness", smooth);
		if (emission.HasValue)
		{
			material.EnableKeyword("_EMISSION");
			material.SetColor("_EmissionColor", emission.Value);
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		}
		return material;
	}

	private Transform Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, string name)
	{
		GameObject obj = GameObject.CreatePrimitive(type);
		obj.name = name;
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(parent, worldPositionStays: false);
		obj.transform.localPosition = localPos;
		obj.transform.localScale = scale;
		Renderer component = obj.GetComponent<Renderer>();
		component.sharedMaterial = mat;
		component.shadowCastingMode = ShadowCastingMode.On;
		return obj.transform;
	}

	private static Transform Pivot(Transform parent, Vector3 localPos, string name)
	{
		Transform obj = new GameObject(name).transform;
		obj.SetParent(parent, worldPositionStays: false);
		obj.localPosition = localPos;
		return obj;
	}

	private void Build()
	{
		Color color = Player.Color;
		_suit = NewMat(new Color(0.07f, 0.08f, 0.1f), 0.55f);
		_accent = NewMat(color * 0.5f, 0.6f, color * 2.2f);
		_visor = NewMat(Color.black, 0.9f, color * 4f);
		BuildBody();
		BuildTag();
	}

	private void BuildBody()
	{
		if (_rig != null)
		{
			_rig.Posed -= OnPosed;
		}
		_hold?.Destroy();
		_hold = null;
		_band?.Destroy();
		_band = null;
		_shapeItem?.Destroy();
		_shapeItem = null;
		if (_body != null)
		{
			UnityEngine.Object.Destroy(_body.gameObject);
		}
		_torso = (_head = (_lLeg = (_rLeg = (_lArm = (_rArm = (_gun = null))))));
		_rig = null;
		_builtCharacter = Player.profile.character ?? "";
		CharacterDefinition characterDefinition = CharacterRoster.Find(_builtCharacter);
		_height = ((characterDefinition != null) ? characterDefinition.height : 1.8f);
		_eye = ((characterDefinition != null) ? characterDefinition.eyeHeight : 1.62f);
		_notice = ((characterDefinition != null) ? characterDefinition.PassiveStats.noticeDistance : 1f);
		_body = Pivot(base.transform, Vector3.zero, "Body");
		if (characterDefinition != null && characterDefinition.model != null)
		{
			_rig = CharacterModels.Spawn(characterDefinition, _body, 0.65f);
			_head = ((_rig != null) ? _rig.Head : null);
		}
		else
		{
			GameObject gameObject = Resources.Load<GameObject>("Coop/PlayerModel");
			if (gameObject != null)
			{
				BuildCustom(gameObject);
			}
			else
			{
				BuildHunter();
			}
		}
		if (_tag != null)
		{
			_tag.transform.localPosition = new Vector3(0f, _height + 0.45f, 0f);
		}
		if (_rig != null && _rig.IsHumanoid)
		{
			_hold = new HeldItemPose(base.transform, _rig.transform, _height, _rig.Spine, _rig.Chest, _rig.LThigh, _rig.LShin, _rig.RThigh, _rig.RShin);
			if (_hold.Valid)
			{
				_rig.Posed += OnPosed;
			}
			else
			{
				_hold = null;
			}
			_band = Armband.AttachTo(_rig.transform, _rig.LForeArm, _rig.LHand);
		}
		if (_hold == null)
		{
			Transform parent = ((_rArm != null) ? _rArm : _body);
			_gun = Pivot(parent, (_rArm != null) ? new Vector3(0f, -0.62f, 0f) : new Vector3(0.25f, _height * 0.62f, 0.25f), "Held Item");
			if (_rArm != null)
			{
				_gun.localRotation = Quaternion.Euler(90f, 0f, 0f);
			}
		}
		Transform parent2 = ((_head != null) ? _head : _body);
		GameObject gameObject2 = new GameObject("Flashlight");
		gameObject2.transform.SetParent(parent2, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0.12f, 0f, 0.2f);
		_flashlight = gameObject2.AddComponent<Light>();
		_flashlight.type = LightType.Spot;
		_flashlight.range = 24f;
		_flashlight.spotAngle = 55f;
		_flashlight.intensity = 10f;
		_flashlight.color = new Color(0.9f, 0.95f, 1f);
		_flashlight.shadows = LightShadows.None;
		_flashlight.enabled = false;
		if (_muzzle == null)
		{
			GameObject gameObject3 = new GameObject("Muzzle Flash");
			gameObject3.transform.SetParent(base.transform, worldPositionStays: false);
			_muzzle = gameObject3.AddComponent<Light>();
			_muzzle.type = LightType.Point;
			_muzzle.range = 7f;
			_muzzle.intensity = 0f;
			_muzzle.shadows = LightShadows.None;
		}
	}

	private void BuildHunter()
	{
		_torso = Pivot(_body, new Vector3(0f, 1f, 0f), "Torso");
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

	private void BuildCustom(GameObject prefab)
	{
		GameObject gameObject = UnityEngine.Object.Instantiate(prefab, _body);
		gameObject.name = "Model";
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			UnityEngine.Object.Destroy(componentsInChildren[i]);
		}
		Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>();
		if (componentsInChildren2.Length != 0)
		{
			Bounds bounds = componentsInChildren2[0].bounds;
			Renderer[] array = componentsInChildren2;
			foreach (Renderer renderer in array)
			{
				bounds.Encapsulate(renderer.bounds);
			}
			if (bounds.size.y > 0.01f)
			{
				gameObject.transform.localScale *= 1.8f / bounds.size.y;
			}
			bounds = componentsInChildren2[0].bounds;
			array = componentsInChildren2;
			foreach (Renderer renderer2 in array)
			{
				bounds.Encapsulate(renderer2.bounds);
			}
			gameObject.transform.position += Vector3.up * (base.transform.position.y - bounds.min.y);
		}
		_rig = gameObject.AddComponent<BountyRig>();
		_rig.Stride = 0.65f;
		_rig.Hunch = 0f;
		_rig.Init(base.transform, null);
		_head = _rig.Head;
		_rArm = null;
	}

	private void BuildTag()
	{
		GameObject gameObject = new GameObject("Name Tag", typeof(RectTransform));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject.transform.localPosition = new Vector3(0f, _height + 0.45f, 0f);
		_tag = gameObject.AddComponent<Canvas>();
		_tag.renderMode = RenderMode.WorldSpace;
		_tag.sortingOrder = 5;
		RectTransform rectTransform = (RectTransform)gameObject.transform;
		rectTransform.sizeDelta = new Vector2(600f, 120f);
		rectTransform.localScale = Vector3.one * 0.004f;
		DeviceUI.Img(rectTransform, new Color(0.01f, 0.02f, 0.03f, 0.6f), DeviceUI.Chamfer, "Bg").rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 104f));
		_name = DeviceUI.Text(rectTransform, "", DeviceFonts.Display, 40, Color.white, TextAnchor.MiddleCenter, wrap: false, "Name");
		_name.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(600f, 56f));
		_id = DeviceUI.Text(rectTransform, "", DeviceFonts.BodyBold, 30, new Color(0.75f, 0.85f, 0.95f), TextAnchor.MiddleCenter, wrap: false, "Id");
		_id.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(600f, 40f));
	}

	public void SetProfile(CoopPlayer p)
	{
		Player = p;
		if (!(_name == null))
		{
			if (_body != null && (p.profile.character ?? "") != _builtCharacter)
			{
				BuildBody();
				_heldKey = null;
				SetHeld(p.heldItem, p.heldKind, p.heldColor);
			}
			_name.text = p.profile.DisplayName;
			_name.color = Color.Lerp(p.Color, Color.white, 0.25f);
			CharacterDefinition characterDefinition = CharacterRoster.Find(p.profile.character);
			string text = ((characterDefinition != null) ? characterDefinition.displayName.ToUpperInvariant() : "HUNTER");
			_id.text = text + (p.isHost ? "   //   HOST" : "");
			base.gameObject.name = "Co-op Player - " + p.profile.DisplayName;
		}
	}

	public void SetHeld(string itemKey, byte kind, Color color)
	{
		if (itemKey == null)
		{
			itemKey = "";
		}
		if (itemKey == _heldKey)
		{
			return;
		}
		_heldKey = itemKey;
		ItemDefinition itemDefinition = ((kind == 0 || itemKey.Length == 0) ? null : SaveSystem.FindItem(itemKey));
		if (_muzzle != null)
		{
			_muzzle.color = color;
		}
		if (_hold != null)
		{
			_hold.SetItem(itemDefinition);
			return;
		}
		_shapeItem?.Destroy();
		_shapeItem = null;
		if (itemDefinition != null && _gun != null)
		{
			_shapeItem = ItemInstance.Create(itemDefinition, _gun, base.gameObject.layer, castShadows: true);
			_shapeItem.Root.localPosition = -_shapeItem.Model.right.point;
		}
	}

	public void PushState(Vector3 pos, float yaw, float pitch, float speed, byte flags)
	{
		float unscaledTime = Time.unscaledTime;
		if (_snaps.Count > 0 && (pos - _snaps[_snaps.Count - 1].pos).sqrMagnitude > 400f)
		{
			_snaps.Clear();
		}
		_snaps.Add(new Snap
		{
			t = unscaledTime,
			pos = pos,
			yaw = yaw,
			pitch = pitch,
			speed = speed
		});
		while (_snaps.Count > 24)
		{
			_snaps.RemoveAt(0);
		}
		_flags = flags;
		if (_snaps.Count == 1)
		{
			base.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
		}
	}

	public void PlayShot(byte kind, Color color, List<(Vector3 from, Vector3 to)> segments)
	{
		Vector3 muzzlePoint = MuzzlePoint;
		if (kind == 3)
		{
			_hold?.Swung();
			BountyFX.Sound(HUDAudio.Swing, muzzlePoint, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f));
			return;
		}
		_hold?.Fired();
		BountyFX.Sound((kind == 2) ? HUDAudio.Shotgun : HUDAudio.Shot, muzzlePoint, 0.9f, UnityEngine.Random.Range(0.94f, 1.06f));
		_muzzleT = 0.06f;
		_muzzle.color = color;
		_muzzle.transform.position = muzzlePoint;
		foreach (var segment in segments)
		{
			Vector3 item = segment.to;
			Tracer(muzzlePoint, item, color);
		}
	}

	private void Tracer(Vector3 from, Vector3 to, Color color)
	{
		if (_tracerMat == null)
		{
			_tracerMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"))
			{
				hideFlags = HideFlags.DontSave
			};
		}
		LineRenderer lineRenderer = new GameObject("Co-op Tracer").AddComponent<LineRenderer>();
		lineRenderer.sharedMaterial = _tracerMat;
		lineRenderer.positionCount = 2;
		lineRenderer.SetPosition(0, from);
		lineRenderer.SetPosition(1, to);
		lineRenderer.startWidth = 0.025f;
		lineRenderer.endWidth = 0.01f;
		lineRenderer.startColor = Color.Lerp(color, Color.white, 0.5f);
		lineRenderer.endColor = new Color(color.r, color.g, color.b, 0.2f);
		lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
		_tracers.Add((lineRenderer, 0.08f));
	}

	private void Update()
	{
		float unscaledDeltaTime = Time.unscaledDeltaTime;
		Interpolate();
		bool flag = (_flags & 1) != 0;
		bool flag2 = (_flags & 4) != 0 || Elsewhere;
		bool flag3 = (_flags & 0x20) != 0;
		UpdateRagdoll(flag, flag2, flag3);
		bool flag4 = !flag2 && (!flag3 || (_seated && _rig != null)) && _ragdoll == null;
		if (_body.gameObject.activeSelf != flag4)
		{
			_body.gameObject.SetActive(flag4);
		}
		_flashlight.enabled = !flag2 && flag && !flag3 && (_flags & 2) != 0;
		_phase += unscaledDeltaTime * Mathf.Clamp(_speed, 0f, 9f) * 1.6f;
		float num = Mathf.Sin(_phase * MathF.PI) * Mathf.Clamp01(_speed / 4.5f) * 32f;
		if (_rig != null)
		{
			_rig.MoveSpeed = ((flag && !_seated) ? _speed : 0f);
			Vector3 vector = base.transform.rotation * Quaternion.Euler(_pitch, 0f, 0f) * Vector3.forward;
			_rig.HasLookTarget = flag && !_seated;
			_rig.LookTarget = EyePosition + vector * 10f;
		}
		else
		{
			if (_lLeg != null)
			{
				_lLeg.localRotation = Quaternion.Euler(num, 0f, 0f);
			}
			if (_rLeg != null)
			{
				_rLeg.localRotation = Quaternion.Euler(0f - num, 0f, 0f);
			}
			if (_lArm != null)
			{
				_lArm.localRotation = Quaternion.Euler((0f - num) * 0.6f, 0f, -4f);
			}
			if (_rArm != null)
			{
				_rArm.localRotation = Quaternion.Euler(-80f + _pitch, 0f, 0f);
			}
			if (_head != null)
			{
				_head.localRotation = Quaternion.Euler(_pitch * 0.6f, 0f, 0f);
			}
			if (_torso != null)
			{
				_torso.localPosition = new Vector3(0f, 1f + Mathf.Abs(Mathf.Sin(_phase * MathF.PI)) * 0.03f * Mathf.Clamp01(_speed / 4.5f), 0f);
			}
		}
		if (_hold != null)
		{
			_hold.Pitch = _pitch;
			_hold.Alive = flag;
			_hold.HideItem = flag2 || flag3;
			_hold.Reloading = flag && (_flags & 0x40) != 0;
			_hold.Using = flag && (_flags & 0x80) != 0;
			_hold.Tick(unscaledDeltaTime);
		}
		if (_shapeItem != null)
		{
			_shapeItem.Root.gameObject.SetActive(flag && !flag3);
		}
		_deadT = Mathf.MoveTowards(_deadT, flag ? 0f : 1f, unscaledDeltaTime * 3f);
		_body.localRotation = Quaternion.Euler(-85f * _deadT * _deadT, 0f, 0f);
		_body.localPosition = new Vector3(0f, 0.15f * _deadT, 0f);
		_muzzleT = Mathf.Max(0f, _muzzleT - unscaledDeltaTime);
		_muzzle.intensity = ((_muzzleT > 0f) ? 6f : 0f);
		for (int num2 = _tracers.Count - 1; num2 >= 0; num2--)
		{
			(LineRenderer line, float t) tuple = _tracers[num2];
			LineRenderer item = tuple.line;
			float item2 = tuple.t;
			item2 -= unscaledDeltaTime;
			if (item2 <= 0f || item == null)
			{
				if (item != null)
				{
					UnityEngine.Object.Destroy(item.gameObject);
				}
				_tracers.RemoveAt(num2);
			}
			else
			{
				_tracers[num2] = (item, item2);
			}
		}
		Camera main = Camera.main;
		if (main != null && _tag != null)
		{
			Transform transform = _tag.transform;
			float num3 = Vector3.Distance(main.transform.position, transform.position);
			_tag.enabled = !flag2 && (!flag3 || _seated) && num3 < 250f;
			transform.rotation = Quaternion.LookRotation(transform.position - main.transform.position, Vector3.up);
			transform.localScale = Vector3.one * 0.004f * Mathf.Clamp(num3 / 8f, 1f, 6f);
		}
	}

	private void UpdateRagdoll(bool alive, bool hidden, bool inCar)
	{
		if (alive || hidden || inCar || !(_rig != null))
		{
			if (_ragdoll != null)
			{
				_ragdoll.Destroy();
				_ragdoll = null;
			}
			_ragdollTried = false;
			return;
		}
		if (_ragdoll != null && !_ragdoll.Alive)
		{
			_ragdoll = null;
		}
		if (_ragdoll == null && !_ragdollTried)
		{
			_ragdollTried = true;
			CharacterDefinition def = CharacterRoster.Find(_builtCharacter);
			Vector3 vector = _velocity;
			if (vector.sqrMagnitude > 900f)
			{
				vector = Vector3.zero;
			}
			_ragdoll = RagdollDouble.Spawn(def, base.transform.position, base.transform.rotation, vector * 0.8f + Vector3.up * 0.3f, "Ragdoll - " + base.name);
		}
	}

	private void LateUpdate()
	{
		_seated = false;
		if (Player != null && (_flags & 0x20) != 0 && CityVehicles.SeatOf(Player.id, out var vehicle, out var seat) && vehicle.Model != null && vehicle.Model.seats != null)
		{
			_seated = true;
			_onBike = vehicle.Model.twoWheeler;
			Transform rideFrame = vehicle.RideFrame;
			Vector3 up = rideFrame.up;
			float num = ((_rig != null) ? _rig.HipHeight : (_height * 0.5f));
			base.transform.SetPositionAndRotation(vehicle.SeatPosition(seat) - up * num, Quaternion.LookRotation(rideFrame.forward, up));
			if (_hold != null)
			{
				_hold.Seat = ((seat == 0) ? HeldItemPose.SeatMode.Driver : HeldItemPose.SeatMode.Passenger);
				_hold.Wheel = vehicle.SteeringWheel;
				_hold.Handlebar = _onBike;
				_hold.WheelRadius = vehicle.Model.steeringRadius;
			}
		}
		else if (_hold != null)
		{
			_hold.Seat = HeldItemPose.SeatMode.None;
		}
		if (_rig != null)
		{
			_rig.Sit = ((_seated && !_onBike) ? 1f : 0f);
			_rig.Straddle = ((_seated && _onBike) ? 1f : 0f);
		}
	}

	private void OnPosed()
	{
		_hold?.Apply();
		if (_muzzle != null && _muzzleT > 0f)
		{
			_muzzle.transform.position = MuzzlePoint;
		}
	}

	private void Interpolate()
	{
		if (_snaps.Count == 0)
		{
			return;
		}
		float num = Time.unscaledTime - 0.12f;
		Snap snap = _snaps[0];
		Snap snap2 = snap;
		for (int i = 0; i < _snaps.Count - 1; i++)
		{
			if (_snaps[i + 1].t >= num)
			{
				snap = _snaps[i];
				snap2 = _snaps[i + 1];
				break;
			}
			snap = (snap2 = _snaps[i + 1]);
		}
		float t = ((snap2.t > snap.t) ? Mathf.Clamp01((num - snap.t) / (snap2.t - snap.t)) : 1f);
		_velocity = ((snap2.t > snap.t + 0.001f) ? ((snap2.pos - snap.pos) / (snap2.t - snap.t)) : Vector3.zero);
		if (!_seated)
		{
			base.transform.position = Vector3.Lerp(snap.pos, snap2.pos, t);
			base.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(snap.yaw, snap2.yaw, t), 0f);
		}
		_pitch = Mathf.Lerp(snap.pitch, snap2.pitch, t);
		_speed = Mathf.Lerp(snap.speed, snap2.speed, t);
		while (_snaps.Count > 2 && _snaps[1].t < num)
		{
			_snaps.RemoveAt(0);
		}
	}

	private void OnDestroy()
	{
		if (_ragdoll != null)
		{
			_ragdoll.Destroy();
			_ragdoll = null;
		}
		if (_rig != null)
		{
			_rig.Posed -= OnPosed;
		}
		_hold?.Destroy();
		_band?.Destroy();
		_shapeItem?.Destroy();
		foreach (var tracer in _tracers)
		{
			LineRenderer item = tracer.line;
			if (item != null)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		Material[] array = new Material[3] { _suit, _accent, _visor };
		foreach (Material material in array)
		{
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
	}
}
