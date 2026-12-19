using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameHUD;

public class WeaponViewmodel : MonoBehaviour
{
	public static bool Lowered;

	public static bool WristUp;

	private float _lower;

	private float _wrist;

	private bool _armsShown;

	private Camera _cam;

	private const float TargetReach = 0.6f;

	private const float TargetPalm = 0.084f;

	private static readonly RaycastHit[] WallHits = new RaycastHit[12];

	private static readonly Vector3 AnchorR = new Vector3(0.155f, -0.25f, -0.07f);

	private static readonly Vector3 AnchorL = new Vector3(-0.155f, -0.25f, -0.07f);

	private ItemDefinition _shown;

	private bool _hasShown;

	private bool _hidden;

	private bool _visibleSet;

	private ItemInstance _item;

	private HoldStyle _style;

	private Light _flash;

	private float _equip;

	private float _kick;

	private float _swing = 1f;

	private float _flashT;

	private float _bobPhase;

	private float _bobWeight;

	private float _slideT;

	private float _pumpT = 1f;

	private float _wall;

	private float _breath;

	private Vector3 _lastCamPos;

	private Quaternion _lastCamRot;

	private Vector2 _sway;

	private GameObject _armsModel;

	private float _armsHeight = 1.7f;

	private float _armsYaw;

	private bool _armsDirty = true;

	private Transform _armsRoot;

	private HumanArm _armL;

	private HumanArm _armR;

	private readonly List<Renderer> _armRenderers = new List<Renderer>();

	public static Vector2 WristScreenPoint = new Vector2(0.455f, 0.165f);

	public const float WristDepth = 0.32f;

	public HumanArm LeftArm => _armL;

	public HumanArm RightArm => _armR;

	public IReadOnlyList<Renderer> ArmRenderers => _armRenderers;

	public int ArmsVersion { get; private set; }

	public bool ArmsShown => _armsShown;

	public float WristBlend => Mathf.SmoothStep(0f, 1f, _wrist);

	public float Aim { get; set; }

	public bool ScopeView { get; set; }

	public Transform IgnoreRoot { get; set; }

	public float BobSpeed { get; set; } = -1f;

	public float WallBlend => _wall;

	public float ReloadBlend { get; set; }

	public float UseBlend { get; set; }

	public float ReloadProgress { get; set; } = -1f;

	public float UseProgress { get; set; } = -1f;

	public float ChipGlow { get; private set; }

	public Vector3 MuzzlePosition
	{
		get
		{
			if (_item == null)
			{
				return base.transform.position + base.transform.forward * 0.5f - base.transform.up * 0.15f;
			}
			return _item.MuzzlePosition;
		}
	}

	public ItemInstance Item => _item;

	public bool ArmsFromModel { get; private set; }

	public float RightError
	{
		get
		{
			if (_armR == null)
			{
				return 0f;
			}
			return _armR.LastError;
		}
	}

	public float LeftError
	{
		get
		{
			if (_armL == null)
			{
				return 0f;
			}
			return _armL.LastError;
		}
	}

	private Vector3 Pivot
	{
		get
		{
			if (_style != HoldStyle.Case && _style != HoldStyle.Tablet)
			{
				return _item.Model.right.point;
			}
			return Vector3.zero;
		}
	}

	public event Action Posed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetLowered()
	{
		Lowered = false;
		WristUp = false;
	}

	private void Awake()
	{
		GameObject gameObject = new GameObject("Muzzle Flash");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_flash = gameObject.AddComponent<Light>();
		_flash.type = LightType.Point;
		_flash.range = 7f;
		_flash.intensity = 0f;
		_flash.shadows = LightShadows.None;
		_flash.enabled = false;
		_lastCamPos = ((base.transform.parent != null) ? base.transform.parent.position : Vector3.zero);
		_lastCamRot = ((base.transform.parent != null) ? base.transform.parent.rotation : Quaternion.identity);
	}

	public void SetArms(GameObject characterModel, float height, float modelYaw)
	{
		if (!(characterModel == _armsModel) || !Mathf.Approximately(height, _armsHeight) || _armsDirty)
		{
			_armsModel = characterModel;
			_armsHeight = ((height > 0.1f) ? height : 1.7f);
			_armsYaw = modelYaw;
			_armsDirty = true;
		}
	}

	public void Show(ItemDefinition item)
	{
		if (!_hasShown || !(item == _shown))
		{
			_hasShown = true;
			_shown = item;
			_item?.Destroy();
			_item = null;
			_equip = 0f;
			_swing = 1f;
			_pumpT = 1f;
			_slideT = 0f;
			_visibleSet = false;
			if (item == null)
			{
				SetArmsVisible(on: false);
				return;
			}
			_item = ItemInstance.Create(item, base.transform, base.gameObject.layer, castShadows: false, "Model: " + item.DisplayName);
			_style = _item.Model.style;
		}
	}

	public void Kick(float strength, Color flashColor)
	{
		_kick = Mathf.Min(1.5f, _kick + 0.6f * strength);
		_flashT = 1f;
		_flash.color = flashColor;
		_slideT = 1f;
		if (_item != null && _item.Model.pumpAction)
		{
			_pumpT = -0.12f;
		}
		if (_item != null)
		{
			_flash.transform.position = _item.MuzzlePosition;
		}
	}

	public void Swing()
	{
		_swing = 0f;
	}

	private void BuildArms()
	{
		_armsDirty = false;
		ArmsVersion++;
		if (_armsRoot != null)
		{
			UnityEngine.Object.Destroy(_armsRoot.gameObject);
		}
		_armsRoot = null;
		_armL = (_armR = null);
		_armRenderers.Clear();
		ArmsFromModel = false;
		if (_armsModel != null)
		{
			try
			{
				ArmsFromModel = BuildModelArms();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[GameHUD] Couldn't build first-person arms from the character model: " + ex.Message);
				ArmsFromModel = false;
			}
		}
		if (!ArmsFromModel)
		{
			if (_armsRoot != null)
			{
				UnityEngine.Object.Destroy(_armsRoot.gameObject);
			}
			_armsRoot = HumanArm.BuildStandIn(base.transform, base.gameObject.layer, new Color(0.06f, 0.065f, 0.075f), new Color(0.025f, 0.025f, 0.028f), out _armL, out _armR);
			float reach = _armR.Reach;
			if (reach > 0.01f)
			{
				_armsRoot.localScale = Vector3.one * (0.6f / reach);
			}
			_armRenderers.AddRange(_armsRoot.GetComponentsInChildren<Renderer>(includeInactive: true));
		}
		SetArmsVisible(_item != null);
	}

	private bool BuildModelArms()
	{
		GameObject gameObject = UnityEngine.Object.Instantiate(_armsModel, base.transform);
		gameObject.name = "Arms (" + _armsModel.name + ")";
		_armsRoot = gameObject.transform;
		_armsRoot.localPosition = Vector3.zero;
		_armsRoot.localRotation = Quaternion.Euler(0f, _armsYaw, 0f);
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			UnityEngine.Object.Destroy(componentsInChildren[i]);
		}
		Transform[] componentsInChildren2 = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].gameObject.layer = base.gameObject.layer;
		}
		Animator componentInChildren = gameObject.GetComponentInChildren<Animator>();
		SkinnedMeshRenderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
		if (componentsInChildren3.Length == 0)
		{
			return false;
		}
		HumanArm humanArm = HumanArm.Create(_armsRoot, left: false);
		HumanArm humanArm2 = HumanArm.Create(_armsRoot, left: true);
		if (humanArm == null || humanArm2 == null || !humanArm.HasFingers)
		{
			return false;
		}
		if (componentInChildren != null)
		{
			componentInChildren.enabled = false;
		}
		HashSet<Transform> hashSet = new HashSet<Transform>();
		HumanArm.Collect(humanArm.Upper, hashSet);
		HumanArm.Collect(humanArm2.Upper, hashSet);
		FirstPersonHands componentInChildren2 = gameObject.GetComponentInChildren<FirstPersonHands>(includeInactive: true);
		if (componentInChildren2 != null)
		{
			HashSet<Transform> hashSet2 = new HashSet<Transform>();
			HumanArm.Collect(humanArm.Hand, hashSet2);
			HumanArm.Collect(humanArm2.Hand, hashSet2);
			hashSet.ExceptWith(hashSet2);
		}
		SkinnedMeshRenderer[] array = componentsInChildren3;
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in array)
		{
			Func<int, bool> dropVertex = null;
			if (componentInChildren2 != null)
			{
				Mesh mesh = new Mesh();
				skinnedMeshRenderer.BakeMesh(mesh, useScale: false);
				Vector3[] vertices = mesh.vertices;
				UnityEngine.Object.Destroy(mesh);
				bool[] cut = new bool[vertices.Length];
				HumanArm[] array2 = new HumanArm[2] { humanArm, humanArm2 };
				foreach (HumanArm humanArm3 in array2)
				{
					Vector3 position = humanArm3.Hand.position;
					Vector3 normalized = (position - humanArm3.Lower.position).normalized;
					float num = humanArm3.PalmLength * Mathf.Max(0.05f, componentInChildren2.cutBack);
					for (int k = 0; k < vertices.Length; k++)
					{
						if (!cut[k])
						{
							Vector3 vector = skinnedMeshRenderer.transform.TransformPoint(vertices[k]) - position;
							if (Vector3.Dot(vector, normalized) > 0f - num && Vector3.ProjectOnPlane(vector, normalized).magnitude < humanArm3.PalmLength * 2.5f)
							{
								cut[k] = true;
							}
						}
					}
				}
				dropVertex = (int num2) => num2 < cut.Length && cut[num2];
			}
			Mesh mesh2 = HumanArm.ArmsOnly(skinnedMeshRenderer, hashSet, dropVertex);
			if (mesh2 == null)
			{
				skinnedMeshRenderer.enabled = false;
				continue;
			}
			skinnedMeshRenderer.sharedMesh = mesh2;
			skinnedMeshRenderer.updateWhenOffscreen = true;
			skinnedMeshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			skinnedMeshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
			skinnedMeshRenderer.skinnedMotionVectors = false;
			_armRenderers.Add(skinnedMeshRenderer);
		}
		Renderer[] componentsInChildren4 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer in componentsInChildren4)
		{
			if (!(renderer is SkinnedMeshRenderer))
			{
				renderer.enabled = false;
			}
		}
		if (_armRenderers.Count == 0)
		{
			return false;
		}
		float reach = humanArm.Reach;
		float palmLength = humanArm.PalmLength;
		if (reach < 0.0001f || palmLength < 0.0001f)
		{
			return false;
		}
		float a = 0.084f / palmLength;
		a = Mathf.Min(a, 0.78f / reach);
		if (componentInChildren2 != null)
		{
			a = Mathf.Clamp(a, 0.8f, Mathf.Max(0.8f, componentInChildren2.maxArmScale));
			Material skin = ItemPickup.MakeMat(componentInChildren2.skin, Color.black, componentInChildren2.smoothness, 0f);
			humanArm.AddJointedHand(skin, base.gameObject.layer, componentInChildren2.thickness, _armRenderers, componentInChildren2.cutBack);
			humanArm2.AddJointedHand(skin, base.gameObject.layer, componentInChildren2.thickness, _armRenderers, componentInChildren2.cutBack);
		}
		_armsRoot.localScale *= a;
		Vector3 vector2 = base.transform.InverseTransformPoint((humanArm.Upper.position + humanArm2.Upper.position) * 0.5f);
		_armsRoot.localPosition += (AnchorR + AnchorL) * 0.5f - vector2;
		_armR = humanArm;
		_armL = humanArm2;
		return true;
	}

	private void SetArmsVisible(bool on)
	{
		_armsShown = on && _armRenderers.Count > 0;
		foreach (Renderer armRenderer in _armRenderers)
		{
			if (armRenderer != null)
			{
				armRenderer.enabled = on;
			}
		}
	}

	private static float Smooth(float a, float b, float x)
	{
		return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
	}

	private static float Window(float a, float b, float c, float d, float x)
	{
		return Smooth(a, b, x) * (1f - Smooth(c, d, x));
	}

	private void BasePose(out Vector3 pos, out Quaternion rot)
	{
		switch (_style)
		{
		case HoldStyle.Pistol:
			pos = new Vector3(0.105f, -0.138f, 0.35f);
			rot = Quaternion.Euler(-2f, -5f, -8f);
			break;
		case HoldStyle.Rifle:
			pos = new Vector3(0.11f, -0.16f, 0.235f);
			rot = Quaternion.Euler(0f, -4f, 0f);
			break;
		case HoldStyle.Shotgun:
			pos = new Vector3(0.12f, -0.165f, 0.215f);
			rot = Quaternion.Euler(0f, -5f, 0f);
			break;
		case HoldStyle.Blade:
			pos = new Vector3(0.14f, -0.215f, 0.3f);
			rot = Quaternion.Euler(-52f, -14f, -18f);
			break;
		case HoldStyle.Injector:
			pos = new Vector3(0.12f, -0.15f, 0.3f);
			rot = Quaternion.Euler(22f, -20f, 0f);
			break;
		case HoldStyle.Case:
			pos = new Vector3(0f, -0.165f, 0.34f);
			rot = Quaternion.Euler(14f, 0f, 0f);
			break;
		case HoldStyle.Tablet:
			pos = new Vector3(0f, -0.18f, 0.3f);
			rot = Quaternion.Euler(40f, 0f, 0f);
			break;
		case HoldStyle.Bag:
			pos = new Vector3(0.16f, -0.1f, 0.42f);
			rot = Quaternion.Euler(0f, -25f, 0f);
			break;
		default:
			pos = new Vector3(0.12f, -0.17f, 0.3f);
			rot = Quaternion.Euler(-10f, -20f, 0f);
			break;
		}
	}

	private void LateUpdate()
	{
		float deltaTime = Time.deltaTime;
		if (_armsDirty)
		{
			BuildArms();
		}
		Transform parent = base.transform.parent;
		if (parent != null)
		{
			Vector3 eulerAngles = (Quaternion.Inverse(_lastCamRot) * parent.rotation).eulerAngles;
			float num = Mathf.DeltaAngle(0f, eulerAngles.y);
			float num2 = Mathf.DeltaAngle(0f, eulerAngles.x);
			_sway = Vector2.Lerp(_sway, new Vector2(Mathf.Clamp((0f - num) * 0.004f, -0.03f, 0.03f), Mathf.Clamp(num2 * 0.004f, -0.03f, 0.03f)), deltaTime * 10f);
			float num3 = ((BobSpeed >= 0f) ? BobSpeed : ((deltaTime > 0f) ? (Vector3.ProjectOnPlane(parent.position - _lastCamPos, Vector3.up).magnitude / deltaTime) : 0f));
			if (num3 > 30f)
			{
				num3 = 0f;
			}
			_bobPhase += deltaTime * Mathf.Clamp(num3, 0f, 9f) * 1.6f;
			_bobWeight = Mathf.Lerp(_bobWeight, Mathf.Clamp01(num3 / 4f), deltaTime * 6f);
			_lastCamPos = parent.position;
			_lastCamRot = parent.rotation;
		}
		_flashT = Mathf.MoveTowards(_flashT, 0f, deltaTime * 22f);
		_flash.enabled = _flashT > 0f;
		_flash.intensity = _flashT * 6f;
		_wrist = Mathf.MoveTowards(_wrist, (WristUp && !ScopeView) ? 1f : 0f, deltaTime * 4.2f);
		if (_item == null)
		{
			_hidden = false;
			bool flag = _wrist > 0.001f && _armL != null && _armR != null;
			SetArmsVisible(flag);
			if (flag)
			{
				PoseEmptyHanded();
			}
			this.Posed?.Invoke();
			return;
		}
		if (ScopeView != _hidden || !_visibleSet)
		{
			_hidden = ScopeView;
			_visibleSet = true;
			_item.SetVisible(!_hidden);
		}
		SetArmsVisible(!_hidden);
		_breath += deltaTime;
		_equip = Mathf.MoveTowards(_equip, 1f, deltaTime * 4.5f);
		_kick = Mathf.MoveTowards(_kick, 0f, deltaTime * 7f);
		_swing = Mathf.MoveTowards(_swing, 1f, deltaTime * 2.6f);
		_slideT = Mathf.MoveTowards(_slideT, 0f, deltaTime * 14f);
		_pumpT = Mathf.MoveTowards(_pumpT, 1f, deltaTime * 2.4f);
		float value = 0f;
		if (parent != null && (_style == HoldStyle.Pistol || _style == HoldStyle.Rifle || _style == HoldStyle.Shotgun || _style == HoldStyle.Blade))
		{
			float num4 = ((_style == HoldStyle.Pistol) ? 0.55f : 0.75f);
			int num5 = Physics.SphereCastNonAlloc(parent.position, 0.06f, parent.forward, WallHits, num4, -5, QueryTriggerInteraction.Ignore);
			float num6 = float.MaxValue;
			for (int i = 0; i < num5; i++)
			{
				Collider collider = WallHits[i].collider;
				if (!(collider == null) && !(WallHits[i].distance <= 0f) && !collider.transform.IsChildOf(parent.root) && (!(IgnoreRoot != null) || !collider.transform.IsChildOf(IgnoreRoot)))
				{
					num6 = Mathf.Min(num6, WallHits[i].distance);
				}
			}
			if (num6 < num4)
			{
				value = Mathf.Clamp01(1f - num6 / num4) * 1.4f;
			}
		}
		_wall = Mathf.MoveTowards(_wall, Mathf.Clamp01(value), deltaTime * 4f);
		float num7 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Aim));
		float num8 = 1f - num7 * 0.85f;
		BasePose(out var pos, out var rot);
		Vector3 vector = new Vector3(Mathf.Cos(_bobPhase) * 0.007f, Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.009f, 0f) * _bobWeight;
		float num9 = Mathf.Sin(_breath * 1.6f) * 0.0025f;
		_lower = Mathf.MoveTowards(_lower, (Lowered || WristUp) ? 1f : 0f, deltaTime * 3.5f);
		float num10 = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, _equip), Mathf.SmoothStep(0f, 1f, _lower) * 1.3f);
		pos += (vector + new Vector3(_sway.x, _sway.y + num9, 0f)) * num8;
		pos += new Vector3(0.02f * num10, -0.22f * num10, -0.05f * num10 - _kick * 0.045f);
		rot = Quaternion.Euler((0f - _kick) * Mathf.Lerp(8f, 2.6f, num7) + num10 * 55f, num10 * -10f, 0f) * rot;
		rot = Quaternion.Euler(-38f * _wall, 8f * _wall, 0f) * rot;
		pos += new Vector3(-0.02f, 0.03f, -0.08f) * _wall;
		float num11 = ReloadProgress;
		if (num11 < 0f && ReloadBlend > 0f)
		{
			num11 = 0.5f;
		}
		bool flag2 = num11 >= 0f && _item.Model.pumpAction;
		if (num11 >= 0f)
		{
			float num12 = Window(0.02f, 0.14f, 0.86f, 0.98f, num11);
			rot *= Quaternion.Euler(flag2 ? (-6f * num12) : (-14f * num12), 0f, flag2 ? (35f * num12) : (-28f * num12));
			pos += new Vector3(-0.03f, 0.02f, 0f) * num12;
		}
		if (_swing < 1f && _style == HoldStyle.Blade)
		{
			float swing = _swing;
			float num13 = Smooth(0f, 0.22f, swing) * (1f - Smooth(0.22f, 0.42f, swing));
			float num14 = Smooth(0.2f, 0.45f, swing) * (1f - Smooth(0.55f, 1f, swing));
			pos += new Vector3(0.05f, 0.09f, -0.04f) * num13 + new Vector3(-0.2f, -0.05f, 0.12f) * num14;
			rot = Quaternion.Euler(-25f * num13 + 55f * num14, 25f * num13 - 60f * num14, 20f * num13 - 45f * num14) * rot;
		}
		else if (_swing < 1f)
		{
			float num15 = Mathf.Sin(_swing * MathF.PI);
			pos += new Vector3(-0.05f, 0.02f, 0.12f) * num15;
		}
		float num16 = ((UseProgress >= 0f) ? UseProgress : ((UseBlend > 0f) ? 0.5f : (-1f)));
		if (num16 >= 0f && _style == HoldStyle.Case)
		{
			float num17 = Window(0f, 0.15f, 0.85f, 1f, num16);
			pos += new Vector3(0f, 0.04f, -0.08f) * num17 + new Vector3(0f, Mathf.Sin(num16 * 40f) * 0.004f, 0f) * num17;
			rot = Quaternion.Euler(-25f * num17, 0f, 0f) * rot;
		}
		Quaternion quaternion = rot;
		Vector3 vector2 = pos - quaternion * Pivot;
		if (num7 > 0.0001f)
		{
			Quaternion quaternion2 = Quaternion.Euler((0f - _kick) * 2.6f - _sway.y * 8f, _sway.x * 8f, 0f);
			Vector3 b = new Vector3(0f, 0f, _item.SightRelief) + vector * 0.12f + new Vector3(0f, num9 * 0.15f, (0f - _kick) * 0.028f) - quaternion2 * _item.SightLocal;
			vector2 = Vector3.Lerp(vector2, b, num7);
			quaternion = Quaternion.Slerp(quaternion, quaternion2, num7);
		}
		_item.Root.localPosition = vector2;
		_item.Root.localRotation = quaternion;
		_item.Root.localScale = Vector3.one;
		if (_item.Model.pumpAction)
		{
			float num18 = ((_pumpT < 0f) ? 0f : Mathf.Sin(Mathf.Clamp01(_pumpT) * MathF.PI));
			if (num11 >= 0f)
			{
				num18 = Mathf.Max(num18, Mathf.Sin(Mathf.Clamp01((num11 - 0.86f) / 0.12f) * MathF.PI));
			}
			_item.SetSlide(num18);
		}
		else
		{
			float b2 = ((num11 >= 0f) ? Mathf.Sin(Mathf.Clamp01((num11 - 0.84f) / 0.12f) * MathF.PI) : 0f);
			_item.SetSlide(Mathf.Max(_slideT, b2));
		}
		float num19 = 0f;
		if (num11 >= 0f && !flag2 && _item.Mag != null)
		{
			float num20 = Smooth(0.16f, 0.38f, num11);
			float num21 = Smooth(0.6f, 0.8f, num11);
			num19 = 0.32f * num20 * (1f - num21);
		}
		_item.SetMag(num19, num19 * 25f);
		PoseArms(num11, num16, flag2);
		if (_wrist > 0.001f && _armL != null)
		{
			PoseWrist(WristBlend);
		}
		_flash.transform.position = _item.MuzzlePosition;
		this.Posed?.Invoke();
	}

	private void PoseEmptyHanded()
	{
		_armR.Upper.position = base.transform.TransformPoint(AnchorR);
		_armL.Upper.position = base.transform.TransformPoint(AnchorL);
		Quaternion handFrame = Quaternion.LookRotation(-base.transform.up, base.transform.forward);
		Vector3 vector = base.transform.TransformPoint(new Vector3(0.3f, -0.85f, 0.05f));
		FitReach(_armR, vector, AnchorR);
		_armR.Reach2(vector, handFrame, base.transform.TransformDirection(new Vector3(0.55f, -1f, -0.15f)));
		_armR.Curl(0.3f, 0.25f, 0.2f);
		Vector3 vector2 = base.transform.TransformPoint(new Vector3(-0.3f, -0.85f, 0.05f));
		FitReach(_armL, vector2, AnchorL);
		_armL.Reach2(vector2, handFrame, base.transform.TransformDirection(new Vector3(-0.55f, -1f, -0.15f)));
		_armL.Curl(0.3f, 0.25f, 0.2f);
		PoseWrist(WristBlend);
	}

	private void PoseWrist(float w)
	{
		if (!(w <= 0.001f) && _armL != null)
		{
			if (_cam == null && base.transform.parent != null)
			{
				_cam = base.transform.parent.GetComponent<Camera>();
			}
			float num = ((_cam != null) ? _cam.fieldOfView : 70f);
			float num2 = ((_cam != null) ? _cam.aspect : 1.7777778f);
			float num3 = Mathf.Tan(num * 0.5f * (MathF.PI / 180f));
			Vector2 wristScreenPoint = WristScreenPoint;
			Vector3 vector = new Vector3((wristScreenPoint.x - 0.5f) * 2f * num3 * num2 * 0.32f, (wristScreenPoint.y - 0.5f) * 2f * num3 * 0.32f, 0.32f);
			vector += new Vector3(-0.04f, -0.16f, -0.02f) * (1f - w);
			Vector3 normalized = new Vector3(0.9f, 0.1f, 0.42f).normalized;
			Vector3 normalized2 = Vector3.ProjectOnPlane(new Vector3(0.05f, 1f, -0.62f), normalized).normalized;
			float num4 = ((_armL.PalmLength > 0.01f) ? _armL.PalmLength : 0.084f);
			Vector3 vector2 = base.transform.TransformPoint(vector + normalized * num4 * 0.55f);
			Quaternion handFrame = Quaternion.LookRotation(base.transform.TransformDirection(normalized), base.transform.TransformDirection(normalized2));
			Vector3 pole = base.transform.TransformDirection(new Vector3(-0.45f, -1f, -0.25f));
			FitReach(_armL, vector2, AnchorL);
			_armL.Reach2(vector2, handFrame, pole, w);
			_armL.Curl(0.32f, 0.22f, 0.18f, w);
		}
	}

	private void PoseArms(float reload, float use, bool shotgunLoad)
	{
		if (_armR == null || _armL == null)
		{
			return;
		}
		_armR.Upper.position = base.transform.TransformPoint(AnchorR);
		_armL.Upper.position = base.transform.TransformPoint(AnchorL);
		Vector3 forward = -base.transform.up;
		Vector3 pole = base.transform.TransformDirection(new Vector3(0.55f, -1f, -0.15f));
		Vector3 pole2 = base.transform.TransformDirection(new Vector3(-0.55f, -1f, -0.15f));
		ItemModel model = _item.Model;
		HandGrip g = _item.RightGrip;
		FitReach(_armR, g.point, AnchorR);
		_armR.Hold(in g, pole);
		Vector3 vector = base.transform.TransformPoint(new Vector3(-0.3f, -0.85f, 0.05f));
		FitReach(_armL, vector, AnchorL);
		_armL.Reach2(vector, Quaternion.LookRotation(forward, base.transform.forward), pole2);
		_armL.Curl(0.3f, 0.25f, 0.2f);
		HandGrip g2 = default(HandGrip);
		if (model.TwoHanded)
		{
			g2 = _item.LeftGrip;
		}
		float num = 1f;
		if (reload >= 0f && !shotgunLoad && model.mag != null)
		{
			float num2 = Window(0.08f, 0.16f, 0.82f, 0.92f, reload);
			HandGrip magGrip = _item.MagGrip;
			if (!model.TwoHanded)
			{
				g2 = magGrip;
				num = num2;
			}
			else if (num2 > 0.001f)
			{
				g2 = Blend(g2, magGrip, num2);
			}
		}
		else if (shotgunLoad)
		{
			float num3 = Mathf.InverseLerp(0.1f, 0.84f, reload);
			float num4 = Mathf.Repeat(num3 * 3f, 1f);
			float t = ((num3 >= 1f) ? 0f : Mathf.Sin(num4 * MathF.PI));
			Vector3 vector2 = _item.Root.TransformPoint(model.loadPort);
			HandGrip b = HandGrip.Palm(Vector3.Lerp(vector2 + _item.Root.TransformDirection(new Vector3(-0.03f, -0.14f, -0.02f)), vector2 + _item.Root.TransformDirection(new Vector3(0f, -0.035f, 0f)), t), _item.Root.TransformDirection(new Vector3(0f, 0.6f, 1f)), _item.Root.TransformDirection(new Vector3(-0.3f, -1f, 0f)), 0.55f, 0.6f);
			float t2 = Window(0.06f, 0.12f, 0.84f, 0.9f, reload);
			g2 = Blend(g2, b, t2);
		}
		if (use >= 0f && _style == HoldStyle.Injector)
		{
			float num5 = Window(0f, 0.18f, 0.85f, 1f, use);
			HandGrip g3 = HandGrip.Palm(base.transform.TransformPoint(new Vector3(-0.02f, -0.2f, 0.36f)), base.transform.TransformDirection(new Vector3(0.9f, 0.05f, 0.35f)), base.transform.TransformDirection(Vector3.up), 0.35f, 0.3f);
			g2 = g3;
			num = num5;
			FitReach(_armL, g3.point, AnchorL);
			_armL.Hold(in g3, pole2, num5);
			if (num5 > 0.01f)
			{
				float num6 = Window(0.25f, 0.42f, 0.7f, 0.85f, use);
				Vector3 vector3 = Vector3.Lerp(_armL.Lower.position, _armL.Hand.position, 0.55f) + base.transform.up * 0.035f;
				Vector3 normalized = (vector3 - _item.MuzzlePosition).normalized;
				if (num6 > 0.001f)
				{
					Quaternion b2 = Quaternion.FromToRotation(_item.Root.forward, normalized) * _item.Root.rotation;
					Vector3 muzzle = model.muzzle;
					Vector3 vector4 = Vector3.Lerp(vector3 + base.transform.up * 0.08f, vector3, num6);
					_item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, b2, num5);
					Vector3 vector5 = _item.Root.TransformPoint(muzzle);
					_item.Root.position += (vector4 - vector5) * num5 * num6;
					g = _item.RightGrip;
					FitReach(_armR, g.point, AnchorR);
					_armR.Hold(in g, pole);
				}
			}
			_armL.Curl(0.35f, 0.3f, 0.3f, num5);
			g2.valid = false;
		}
		ChipGlow = 0f;
		if (use >= 0f && _item.Item != null && _item.Item.iconShape == ItemIconShape.Chip)
		{
			float w = Window(0f, 0.16f, 0.86f, 1f, use);
			PoseWrist(w);
			float num7 = Window(0.1f, 0.4f, 0.76f, 0.95f, use);
			if (num7 > 0.001f)
			{
				Vector3 vector6 = _armL.HandFrame * Vector3.up;
				Vector3 vector7 = Vector3.Lerp(_armL.Lower.position, _armL.Hand.position, 0.8f) + vector6 * 0.03f;
				float t3 = Smooth(0.4f, 0.54f, use) * (1f - Smooth(0.74f, 0.86f, use));
				Vector3 vector8 = vector7 + vector6 * Mathf.Lerp(0.045f, -0.006f, t3);
				Vector3 position = ((model.muzzle.sqrMagnitude > 1E-08f) ? model.muzzle : (Vector3.up * 0.02f));
				Quaternion b3 = Quaternion.FromToRotation(_item.Root.TransformDirection(position.normalized), -vector6) * _item.Root.rotation;
				_item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, b3, num7);
				Vector3 vector9 = _item.Root.TransformPoint(position);
				_item.Root.position += (vector8 - vector9) * num7;
				g = _item.RightGrip;
				FitReach(_armR, g.point, AnchorR);
				_armR.Hold(in g, pole);
			}
			ChipGlow = Smooth(0.5f, 0.6f, use) * (1f - Smooth(0.86f, 1f, use));
			g2.valid = false;
		}
		if (g2.valid && num > 0.001f)
		{
			FitReach(_armL, g2.point, AnchorL);
			_armL.Hold(in g2, pole2, num);
		}
	}

	private void FitReach(HumanArm arm, Vector3 target, Vector3 anchorLocal)
	{
		Vector3 vector = base.transform.TransformPoint(anchorLocal);
		float num = arm.GripReach * 0.97f;
		Vector3 vector2 = target - vector;
		float magnitude = vector2.magnitude;
		if (magnitude > num && magnitude > 0.0001f)
		{
			arm.Upper.position = vector + vector2 / magnitude * (magnitude - num);
		}
		else
		{
			arm.Upper.position = vector;
		}
	}

	private static HandGrip Blend(HandGrip a, HandGrip b, float t)
	{
		if (!a.valid)
		{
			return b;
		}
		if (!b.valid || t <= 0f)
		{
			return a;
		}
		if (t >= 1f)
		{
			return b;
		}
		HandGrip result = ((t < 0.5f) ? a : b);
		result.point = Vector3.Lerp(a.point, b.point, t);
		result.axis = Vector3.Slerp(a.axis, b.axis, t);
		result.back = Vector3.Slerp(a.back, b.back, t);
		result.fingers = Mathf.Lerp(a.fingers, b.fingers, t);
		result.index = Mathf.Lerp(a.index, b.index, t);
		result.thumb = Mathf.Lerp(a.thumb, b.thumb, t);
		if (a.kind != b.kind)
		{
			result.kind = ((t < 0.5f) ? a.kind : b.kind);
			result.axis = ((t < 0.5f) ? a.axis : b.axis);
		}
		return result;
	}

	private void OnDestroy()
	{
		_item?.Destroy();
		if (_armsRoot != null)
		{
			UnityEngine.Object.Destroy(_armsRoot.gameObject);
		}
	}
}
