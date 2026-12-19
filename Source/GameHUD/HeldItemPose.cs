using System;
using UnityEngine;

namespace GameHUD;

public sealed class HeldItemPose
{
	public enum SeatMode
	{
		None,
		Driver,
		Passenger
	}

	private readonly Transform _root;

	private readonly Transform _model;

	private readonly Transform _spine;

	private readonly Transform _chest;

	private readonly Transform _lThigh;

	private readonly Transform _lShin;

	private readonly Transform _rThigh;

	private readonly Transform _rShin;

	private readonly HumanArm _l;

	private readonly HumanArm _r;

	private readonly int _layer;

	private readonly float _height;

	private ItemInstance _item;

	public float Pitch;

	public bool Reloading;

	public bool Using;

	public bool Alive = true;

	public bool HideItem;

	public SeatMode Seat;

	public Transform Wheel;

	public float WheelRadius = 0.18f;

	public bool Handlebar;

	private float _kick;

	private float _swing = 1f;

	private float _slideT;

	private float _pumpT = 1f;

	private float _reloadT;

	private float _useT;

	private float _aim;

	private float _seatW;

	public bool Valid
	{
		get
		{
			if (_l != null)
			{
				return _r != null;
			}
			return false;
		}
	}

	public float RightError
	{
		get
		{
			if (_r == null)
			{
				return 0f;
			}
			return _r.LastError;
		}
	}

	public float LeftError
	{
		get
		{
			if (_l == null)
			{
				return 0f;
			}
			return _l.LastError;
		}
	}

	public Transform RightHand => _r?.Hand;

	public Transform LeftHand => _l?.Hand;

	public ItemDefinition Item
	{
		get
		{
			if (_item == null)
			{
				return null;
			}
			return _item.Item;
		}
	}

	public Vector3 MuzzlePosition
	{
		get
		{
			if (_item == null || !_item.Root.gameObject.activeInHierarchy)
			{
				return _root.position + Vector3.up * _height * 0.75f;
			}
			return _item.MuzzlePosition;
		}
	}

	private float ItemScale => Mathf.Clamp(_height / 1.75f, 0.72f, 1.12f);

	public HeldItemPose(Transform root, Transform modelRoot, float height, Transform spine, Transform chest, Transform lThigh, Transform lShin, Transform rThigh, Transform rShin)
	{
		_root = root;
		_model = modelRoot;
		_height = Mathf.Max(0.5f, height);
		_spine = spine;
		_chest = chest;
		_lThigh = lThigh;
		_lShin = lShin;
		_rThigh = rThigh;
		_rShin = rShin;
		_layer = ((modelRoot != null) ? modelRoot.gameObject.layer : 0);
		if (modelRoot != null)
		{
			_r = HumanArm.Create(modelRoot, left: false);
			_l = HumanArm.Create(modelRoot, left: true);
		}
	}

	public void SetItem(ItemDefinition item)
	{
		if (_item == null || !(_item.Item == item))
		{
			_item?.Destroy();
			_item = null;
			_reloadT = (_useT = 0f);
			_swing = 1f;
			if (!(item == null) && !(_model == null))
			{
				_item = ItemInstance.Create(item, _root, _layer, castShadows: true, "Held: " + item.DisplayName);
				_item.Root.localScale = Vector3.one * ItemScale;
			}
		}
	}

	public void Fired()
	{
		_kick = 1f;
		_slideT = 1f;
		if (_item != null && _item.Model.pumpAction)
		{
			_pumpT = -0.1f;
		}
	}

	public void Swung()
	{
		_swing = 0f;
	}

	public void Destroy()
	{
		_item?.Destroy();
		_item = null;
	}

	public void Tick(float dt)
	{
		_kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
		_swing = Mathf.MoveTowards(_swing, 1f, dt * 2.4f);
		_slideT = Mathf.MoveTowards(_slideT, 0f, dt * 12f);
		_pumpT = Mathf.MoveTowards(_pumpT, 1f, dt * 2.2f);
		_reloadT = (Reloading ? Mathf.Repeat(_reloadT + dt / 1.7f, 1f) : 0f);
		_useT = (Using ? Mathf.Min(1f, _useT + dt / 1.4f) : 0f);
		_aim = Mathf.MoveTowards(_aim, (_item != null && Seat == SeatMode.None) ? 1f : 0f, dt * 5f);
		_seatW = Mathf.MoveTowards(_seatW, (Seat != SeatMode.None) ? 1f : 0f, dt * 4f);
		if (_item != null)
		{
			bool flag = !HideItem && Alive && Seat == SeatMode.None;
			if (_item.Root.gameObject.activeSelf != flag)
			{
				_item.Root.gameObject.SetActive(flag);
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

	public void Apply()
	{
		if (!Valid || !Alive || _model == null || !_model.gameObject.activeInHierarchy)
		{
			return;
		}
		if (Seat != SeatMode.None)
		{
			ApplySeat();
		}
		else
		{
			if (_item == null || HideItem || _aim <= 0.001f)
			{
				return;
			}
			Quaternion quaternion = Quaternion.Euler(0f, _root.eulerAngles.y, 0f);
			Vector3 axis = quaternion * Vector3.right;
			float num = Mathf.Clamp(Pitch, -65f, 70f);
			HoldStyle style = _item.Model.style;
			float num2 = _height / 1.8f;
			float itemScale = ItemScale;
			bool flag = style == HoldStyle.Rifle || style == HoldStyle.Shotgun;
			bool flag2 = flag || style == HoldStyle.Pistol;
			float num3 = (flag2 ? (num * 0.55f) : (num * 0.2f));
			float num4 = (flag ? (-24f) : ((style == HoldStyle.Pistol) ? (-6f) : 0f));
			if (_spine != null)
			{
				_spine.rotation = Quaternion.AngleAxis(num4 * 0.4f * _aim, Vector3.up) * Quaternion.AngleAxis(num3 * 0.4f * _aim, axis) * _spine.rotation;
			}
			if (_chest != null && _chest != _spine)
			{
				_chest.rotation = Quaternion.AngleAxis(num4 * 0.6f * _aim, Vector3.up) * Quaternion.AngleAxis(num3 * 0.6f * _aim, axis) * _chest.rotation;
			}
			Quaternion quaternion2 = quaternion * Quaternion.Euler(num, 0f, 0f);
			Vector3 vector = quaternion2 * Vector3.forward;
			Vector3 vector2 = quaternion2 * Vector3.up;
			Vector3 position = _r.Upper.position;
			Vector3 position2 = _l.Upper.position;
			Vector3 vector3 = (position + position2) * 0.5f;
			float reach = _r.Reach;
			ItemModel model = _item.Model;
			Vector3 vector4 = model.right.point;
			Quaternion quaternion3;
			Vector3 vector5;
			switch (style)
			{
			case HoldStyle.Rifle:
			case HoldStyle.Shotgun:
				quaternion3 = quaternion2 * Quaternion.Euler(0f, -2f, 0f);
				vector4 = model.stock;
				vector5 = position - quaternion2 * Vector3.right * (0.05f * num2) + vector * (0.03f * num2) + vector2 * (0.015f * num2);
				break;
			case HoldStyle.Pistol:
				quaternion3 = quaternion2;
				vector5 = vector3 + vector * (reach * 0.8f) - vector2 * (0.06f * num2) + quaternion2 * Vector3.right * (0.02f * num2);
				break;
			case HoldStyle.Blade:
				quaternion3 = quaternion * Quaternion.Euler(-48f + num * 0.4f, -8f, 0f);
				vector5 = vector3 + quaternion * new Vector3(0.06f, -0.2f, 0.36f) * num2;
				break;
			case HoldStyle.Injector:
				quaternion3 = quaternion * Quaternion.Euler(75f, -10f, 0f);
				vector5 = position + quaternion * new Vector3(-0.15f, -0.8f, 0.6f).normalized * (_r.GripReach * 0.85f);
				break;
			case HoldStyle.Case:
				quaternion3 = quaternion * Quaternion.Euler(10f, 0f, 0f);
				vector4 = Vector3.zero;
				vector5 = vector3 + quaternion * new Vector3(0f, -0.62f, 0.78f).normalized * (_r.GripReach * 0.82f);
				break;
			case HoldStyle.Tablet:
				quaternion3 = quaternion * Quaternion.Euler(55f, 0f, 0f);
				vector4 = Vector3.zero;
				vector5 = vector3 + quaternion * new Vector3(0f, -0.6f, 0.8f).normalized * (_r.GripReach * 0.8f);
				break;
			case HoldStyle.Bag:
				quaternion3 = quaternion;
				vector5 = position + quaternion * new Vector3(0.12f, -1f, 0.1f).normalized * (_r.GripReach * 0.93f);
				break;
			default:
				quaternion3 = quaternion * Quaternion.Euler(-15f, -25f, 0f);
				vector5 = position + quaternion * new Vector3(-0.15f, -0.75f, 0.6f).normalized * (_r.GripReach * 0.85f);
				break;
			}
			if (_kick > 0f && flag2)
			{
				vector5 -= vector * (0.04f * _kick * num2);
				quaternion3 = Quaternion.AngleAxis(-9f * _kick, quaternion2 * Vector3.right) * quaternion3;
			}
			if (_swing < 1f && style == HoldStyle.Blade)
			{
				float num5 = Smooth(0f, 0.22f, _swing) * (1f - Smooth(0.22f, 0.42f, _swing));
				float num6 = Smooth(0.2f, 0.45f, _swing) * (1f - Smooth(0.55f, 1f, _swing));
				vector5 += (quaternion * new Vector3(0.12f, 0.22f, -0.08f) * num5 + quaternion * new Vector3(-0.3f, -0.12f, 0.2f) * num6) * num2;
				quaternion3 = quaternion * Quaternion.Euler(-30f * num5 + 60f * num6, 25f * num5 - 55f * num6, 25f * num5 - 40f * num6) * Quaternion.Inverse(quaternion) * quaternion3;
			}
			else if (_swing < 1f)
			{
				vector5 += vector * (Mathf.Sin(_swing * MathF.PI) * 0.2f * num2);
			}
			bool flag3 = Reloading && model.pumpAction;
			if (Reloading)
			{
				float num7 = Window(0f, 0.12f, 0.88f, 1f, _reloadT);
				quaternion3 *= Quaternion.Euler(-12f * num7, 0f, (flag3 ? 30f : (-30f)) * num7);
				vector5 += -vector2 * 0.05f * num7 * num2;
			}
			if (Using && style == HoldStyle.Case)
			{
				float num8 = Window(0f, 0.15f, 0.85f, 1f, _useT);
				vector5 += (quaternion * new Vector3(0f, 0.06f, -0.08f) + Vector3.up * Mathf.Sin(_useT * 40f) * 0.006f) * num8 * num2;
			}
			_item.Root.localScale = Vector3.one * itemScale;
			_item.Root.rotation = quaternion3;
			_item.Root.position = vector5 - quaternion3 * (vector4 * itemScale);
			if (flag && model.TwoHanded)
			{
				Vector3 vector6 = quaternion2 * Vector3.right;
				float num9 = 0f;
				for (int i = 0; i < 4; i++)
				{
					float num10 = Vector3.Distance(_item.LeftGrip.point, position2) - _l.GripReach * 0.97f;
					if (num10 <= 0.002f || num9 > 0.4f * num2)
					{
						break;
					}
					float num11 = Mathf.Min(num10, 0.4f * num2 - num9);
					num9 += num11;
					_item.Root.position += -vector * num11 * 0.85f - vector6 * num11 * 0.3f;
				}
			}
			if (model.pumpAction)
			{
				float num12 = ((_pumpT < 0f) ? 0f : Mathf.Sin(Mathf.Clamp01(_pumpT) * MathF.PI));
				if (flag3)
				{
					num12 = Mathf.Max(num12, Mathf.Sin(Mathf.Clamp01((_reloadT - 0.86f) / 0.12f) * MathF.PI));
				}
				_item.SetSlide(num12);
			}
			else
			{
				_item.SetSlide(_slideT);
			}
			float num13 = 0f;
			if (Reloading && !flag3 && _item.Mag != null)
			{
				num13 = 0.25f * Smooth(0.15f, 0.38f, _reloadT) * (1f - Smooth(0.6f, 0.8f, _reloadT));
			}
			_item.SetMag(num13, num13 * 25f);
			Vector3 pole = quaternion * new Vector3(0.7f, -1f, -0.35f);
			Vector3 pole2 = quaternion * new Vector3(-0.7f, -1f, -0.2f);
			HandGrip g = _item.RightGrip;
			_r.Hold(in g, pole, _aim);
			HandGrip g2 = (model.TwoHanded ? _item.LeftGrip : default(HandGrip));
			float num14 = (g2.valid ? _aim : 0f);
			if (Reloading && !flag3 && model.mag != null)
			{
				float num15 = Window(0.08f, 0.16f, 0.82f, 0.92f, _reloadT);
				if (num15 > 0.5f)
				{
					g2 = _item.MagGrip;
					num14 = _aim * num15;
				}
			}
			else if (flag3)
			{
				float num16 = Mathf.InverseLerp(0.1f, 0.84f, _reloadT);
				float t = ((num16 >= 1f) ? 0f : Mathf.Sin(Mathf.Repeat(num16 * 3f, 1f) * MathF.PI));
				Vector3 vector7 = _item.Root.TransformPoint(model.loadPort);
				Vector3 a = vector7 + _item.Root.TransformDirection(new Vector3(-0.03f, -0.14f, -0.02f));
				if (Window(0.06f, 0.12f, 0.84f, 0.9f, _reloadT) > 0.5f)
				{
					g2 = HandGrip.Palm(Vector3.Lerp(a, vector7, t), _item.Root.TransformDirection(new Vector3(0f, 0.6f, 1f)), _item.Root.TransformDirection(new Vector3(-0.3f, -1f, 0f)), 0.55f, 0.6f);
					num14 = _aim;
				}
			}
			if (Using && style == HoldStyle.Injector)
			{
				float num17 = Window(0f, 0.18f, 0.85f, 1f, _useT);
				HandGrip g3 = HandGrip.Palm(vector3 + quaternion * new Vector3(0.12f, -0.3f, 0.28f) * num2, quaternion * new Vector3(0.9f, 0.1f, 0.3f), Vector3.up, 0.35f, 0.3f);
				_l.Hold(in g3, pole2, num17);
				float num18 = Window(0.25f, 0.42f, 0.7f, 0.85f, _useT) * num17;
				if (num18 > 0.001f)
				{
					Vector3 vector8 = Vector3.Lerp(_l.Lower.position, _l.Hand.position, 0.55f) + Vector3.up * 0.04f * num2;
					Quaternion b = Quaternion.FromToRotation(_item.Root.forward, (vector8 - _item.MuzzlePosition).normalized) * _item.Root.rotation;
					_item.Root.rotation = Quaternion.Slerp(_item.Root.rotation, b, num18);
					Vector3 muzzlePosition = _item.MuzzlePosition;
					_item.Root.position += (Vector3.Lerp(vector8 + Vector3.up * 0.08f * num2, vector8, num18) - muzzlePosition) * num18;
					_r.Hold(_item.RightGrip, pole, _aim);
				}
				g2.valid = false;
			}
			if (g2.valid && num14 > 0.001f)
			{
				_l.Hold(in g2, pole2, num14);
			}
		}
	}

	private void LeanToReach(HandGrip gR, HandGrip gL, Quaternion R)
	{
		float num = Mathf.Max(Vector3.Distance(gR.point, _r.Upper.position) - _r.GripReach * 0.96f, Vector3.Distance(gL.point, _l.Upper.position) - _l.GripReach * 0.96f);
		if (!(num <= 0f) && !(_spine == null))
		{
			float num2 = Mathf.Max(0.2f, Vector3.Distance(_spine.position, _r.Upper.position));
			float num3 = Mathf.Clamp(num / num2 * 57.29578f * 1.15f, 0f, Handlebar ? 40f : 30f) * _seatW;
			Vector3 axis = R * Vector3.right;
			_spine.rotation = Quaternion.AngleAxis(num3 * 0.5f, axis) * _spine.rotation;
			if (_chest != null && _chest != _spine)
			{
				_chest.rotation = Quaternion.AngleAxis(num3 * 0.5f, axis) * _chest.rotation;
			}
		}
	}

	private void ApplySeat()
	{
		Quaternion quaternion = Quaternion.Euler(0f, _root.eulerAngles.y, 0f);
		float num = _height / 1.8f;
		Vector3 c;
		Vector3 wr;
		Vector3 wu;
		Vector3 toDriver;
		float r;
		if (Seat == SeatMode.Driver && Wheel != null && Handlebar)
		{
			Vector3 position = Wheel.position;
			Vector3 right = Wheel.right;
			Vector3 vector = Vector3.Cross(right, -Wheel.forward).normalized;
			if (Vector3.Dot(vector, Vector3.up) < 0f)
			{
				vector = -vector;
			}
			HandGrip g = HandGrip.Rod(position + right * WheelRadius, -right, (vector + quaternion * Vector3.forward * 0.35f).normalized, 0.95f, -1f, 0.85f);
			HandGrip g2 = HandGrip.Rod(position - right * WheelRadius, right, (vector + quaternion * Vector3.forward * 0.35f).normalized, 0.95f, -1f, 0.85f);
			LeanToReach(g, g2, quaternion);
			_r.Hold(in g, quaternion * new Vector3(0.9f, -0.6f, -0.2f), _seatW);
			_l.Hold(in g2, quaternion * new Vector3(-0.9f, -0.6f, -0.2f), _seatW);
		}
		else if (Seat == SeatMode.Driver && Wheel != null)
		{
			c = Wheel.position;
			wr = Wheel.right;
			wu = Wheel.up;
			toDriver = -Wheel.forward;
			r = WheelRadius;
			HandGrip g3 = Rim(18f, isLeft: false);
			HandGrip g4 = Rim(162f, isLeft: true);
			LeanToReach(g3, g4, quaternion);
			_r.Hold(in g3, quaternion * new Vector3(0.8f, -1f, -0.3f), _seatW);
			_l.Hold(in g4, quaternion * new Vector3(-0.8f, -1f, -0.3f), _seatW);
		}
		else
		{
			if (_rThigh != null && _rShin != null)
			{
				_r.Hold(HandGrip.Palm(Vector3.Lerp(_rThigh.position, _rShin.position, 0.62f) + Vector3.up * 0.07f * num, quaternion * new Vector3(0.05f, -0.15f, 1f), Vector3.up, 0.35f, 0.3f), quaternion * new Vector3(0.6f, -0.4f, -1f), _seatW);
			}
			if (_lThigh != null && _lShin != null)
			{
				_l.Hold(HandGrip.Palm(Vector3.Lerp(_lThigh.position, _lShin.position, 0.62f) + Vector3.up * 0.07f * num, quaternion * new Vector3(-0.05f, -0.15f, 1f), Vector3.up, 0.35f, 0.3f), quaternion * new Vector3(-0.6f, -0.4f, -1f), _seatW);
			}
		}
		HandGrip Rim(float deg, bool isLeft)
		{
			float f = deg * (MathF.PI / 180f);
			Vector3 vector2 = wr * Mathf.Cos(f) + wu * Mathf.Sin(f);
			Vector3 vector3 = -wr * Mathf.Sin(f) + wu * Mathf.Cos(f);
			Vector3 thumbAxis = (isLeft ? (-vector3) : vector3);
			return HandGrip.Rod(c + vector2 * r, thumbAxis, (vector2 * 0.55f + toDriver * 0.8f).normalized, 0.9f);
		}
	}
}
