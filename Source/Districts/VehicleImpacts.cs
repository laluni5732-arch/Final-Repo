using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Districts;

public class VehicleImpacts : MonoBehaviour
{
	public float knockSpeed = 6.5f;

	public float bigHeight = 2.6f;

	public float bigKnockSpeed = 12f;

	private readonly List<BountyTarget> _targets = new List<BountyTarget>();

	private readonly List<IBountyHunter> _hunters = new List<IBountyHunter>();

	private readonly Dictionary<object, float> _cooldown = new Dictionary<object, float>();

	private float _nextScan;

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		if (deltaTime <= 0f)
		{
			return;
		}
		List<CityVehicle> all = CityVehicle.All;
		bool flag = false;
		for (int i = 0; i < all.Count; i++)
		{
			CityVehicle cityVehicle = all[i];
			if (cityVehicle != null && cityVehicle.Model != null && cityVehicle.State != CityVehicle.Mode.Traffic && cityVehicle.Velocity.sqrMagnitude > knockSpeed * knockSpeed * 0.8f)
			{
				flag = true;
				break;
			}
		}
		if (!flag)
		{
			return;
		}
		if (Time.time >= _nextScan)
		{
			_nextScan = Time.time + 0.5f;
			_targets.Clear();
			BountyTarget[] array = Object.FindObjectsByType<BountyTarget>();
			foreach (BountyTarget bountyTarget in array)
			{
				if (bountyTarget != null)
				{
					_targets.Add(bountyTarget);
				}
			}
			_hunters.Clear();
			BountyHunters.Collect(_hunters);
		}
		for (int k = 0; k < all.Count; k++)
		{
			CityVehicle cityVehicle2 = all[k];
			if (cityVehicle2 == null || cityVehicle2.Model == null || cityVehicle2.State == CityVehicle.Mode.Traffic)
			{
				continue;
			}
			Vector3 velocity = cityVehicle2.Velocity;
			velocity.y = 0f;
			float magnitude = velocity.magnitude;
			if (magnitude < knockSpeed * 0.9f)
			{
				continue;
			}
			foreach (BountyTarget target in _targets)
			{
				if (!(target == null) && target.isActiveAndEnabled)
				{
					float radius = target.Radius;
					if (Ahead(cityVehicle2, velocity, magnitude, deltaTime, target.transform.position, radius, target.Height))
					{
						HitTarget(cityVehicle2, target, velocity, magnitude);
					}
				}
			}
			foreach (IBountyHunter hunter in _hunters)
			{
				if (hunter is PoliceOfficerUnit { Alive: not false } policeOfficerUnit && !(policeOfficerUnit.Root == null) && Ahead(cityVehicle2, velocity, magnitude, deltaTime, policeOfficerUnit.Root.position, 0.3f, 1.8f) && Cool(policeOfficerUnit))
				{
					float damage = Damage(magnitude);
					policeOfficerUnit.TakeHit(damage, policeOfficerUnit.Root.position + Vector3.up, velocity * 0.9f + Vector3.up * 3f);
					BloodFX.Thud(policeOfficerUnit.Root.position + Vector3.up * 0.9f, Mathf.Clamp01(magnitude / 20f));
				}
			}
		}
	}

	private static bool Ahead(CityVehicle v, Vector3 vel, float sp, float dt, Vector3 pos, float radius, float height)
	{
		Transform transform = v.transform;
		Vector3 vector = pos - transform.position;
		float num = sp * Mathf.Max(dt, 0.016f) * 2f;
		float num2 = v.Model.HalfWidth + radius + 0.1f;
		float num3 = v.Model.HalfLength + radius + 0.1f;
		float num4 = num3 + num + 1f;
		if (vector.x * vector.x + vector.z * vector.z > num4 * num4)
		{
			return false;
		}
		Quaternion quaternion = Quaternion.Inverse(transform.rotation);
		Vector3 vector2 = quaternion * vector;
		if (vector2.y < -1.6f || vector2.y > Mathf.Max(1.5f, height * 0.5f) || Mathf.Abs(vector2.x) > num2)
		{
			return false;
		}
		Vector3 vector3 = quaternion * vel;
		float num5 = num3 + ((vector3.z > 0f) ? num : 0f);
		float num6 = 0f - num3 - ((vector3.z < 0f) ? num : 0f);
		if (vector2.z > num5 || vector2.z < num6)
		{
			return false;
		}
		return Vector3.Dot(vel, new Vector3(vector.x, 0f, vector.z)) > 0f;
	}

	private bool Cool(object who)
	{
		if (_cooldown.TryGetValue(who, out var value) && Time.time < value)
		{
			return false;
		}
		_cooldown[who] = Time.time + 1.2f;
		if (_cooldown.Count > 64)
		{
			List<object> list = new List<object>();
			foreach (KeyValuePair<object, float> item in _cooldown)
			{
				if (Time.time > item.Value + 5f)
				{
					list.Add(item.Key);
				}
			}
			foreach (object item2 in list)
			{
				_cooldown.Remove(item2);
			}
		}
		return true;
	}

	private static float Damage(float speed)
	{
		return speed * speed * 0.35f + speed * 2f;
	}

	private void HitTarget(CityVehicle v, BountyTarget t, Vector3 vel, float sp)
	{
		bool flag = t.Height >= bigHeight;
		if (!(sp >= (flag ? bigKnockSpeed : knockSpeed)))
		{
			return;
		}
		if (RagdollKnockdown.IsDown(t))
		{
			if (Cool(t))
			{
				RagdollKnockdown.Shove(t, vel * 0.6f + Vector3.up * 1.5f, v.Colliders);
			}
		}
		else if (Cool(t))
		{
			Transform transform = v.transform;
			float num = (flag ? 0.55f : 1f);
			float num2 = Mathf.Clamp(1.2f + sp * 0.25f, 1.5f, 7f) * num;
			Vector3 velocity = (vel * Random.Range(0.85f, 1.05f) + transform.right * (Random.Range(-1f, 1f) * sp * 0.1f)) * num + Vector3.up * num2;
			Vector3 vector = t.transform.position + Vector3.up * Mathf.Min(1f, t.Height * 0.45f);
			if (t.IsAlive)
			{
				t.TakeDamage(Damage(sp), vector, vel.normalized);
			}
			RagdollKnockdown.Hit(t, velocity, Mathf.Lerp(1.6f, 3.2f, Mathf.Clamp01((sp - knockSpeed) / 14f)), v.Colliders);
			BloodFX.Impact(vector, vel, Mathf.Clamp01(sp / 16f));
			BloodFX.Thud(vector, Mathf.Clamp01(sp / 20f));
			if (v.Body != null && !v.Body.isKinematic)
			{
				v.Body.linearVelocity *= (flag ? 0.8f : 0.93f);
			}
			if (v.State == CityVehicle.Mode.Local)
			{
				CarDamage.Of(v).Hit((flag ? 6f : 2f) + sp * (flag ? 0.45f : 0.12f), vector);
			}
		}
	}
}
