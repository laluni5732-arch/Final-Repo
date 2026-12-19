using Bounties;
using GameHUD;
using UnityEngine;

namespace Characters;

public class ThrownBomb : MonoBehaviour
{
	private BombAbility _ability;

	private PlayerCharacter _owner;

	private Vector3 _velocity;

	private float _fuse;

	private bool _done;

	private Material _mat;

	public static ThrownBomb Launch(BombAbility ability, PlayerCharacter owner, Vector3 position, Vector3 velocity)
	{
		GameObject obj = new GameObject("Thrown Bomb");
		obj.transform.position = position;
		ThrownBomb thrownBomb = obj.AddComponent<ThrownBomb>();
		thrownBomb._ability = ability;
		thrownBomb._owner = owner;
		thrownBomb._velocity = velocity;
		thrownBomb._fuse = ability.fuse;
		thrownBomb.Build(ability.color);
		return thrownBomb;
	}

	private void Build(Color color)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
		Object.Destroy(obj.GetComponent<Collider>());
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localScale = Vector3.one * 0.22f;
		_mat = ItemPickup.MakeMat(new Color(0.1f, 0.1f, 0.12f), color * 3f, 0.6f, 0.3f);
		obj.GetComponent<Renderer>().sharedMaterial = _mat;
		TrailRenderer trailRenderer = base.gameObject.AddComponent<TrailRenderer>();
		trailRenderer.sharedMaterial = BountyFX.Transparent;
		trailRenderer.time = 0.25f;
		trailRenderer.startWidth = 0.14f;
		trailRenderer.endWidth = 0f;
		trailRenderer.startColor = BountyFX.Hdr(color, 2f, 1f);
		trailRenderer.endColor = color.WithAlpha(0f);
		Light light = base.gameObject.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = color;
		light.range = 4f;
		light.intensity = 3f;
		light.shadows = LightShadows.None;
	}

	private void Update()
	{
		if (_done)
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		_fuse -= deltaTime;
		if (_fuse <= 0f)
		{
			Burst(base.transform.position);
			return;
		}
		_velocity += Vector3.down * _ability.gravity * deltaTime;
		Vector3 position = base.transform.position;
		Vector3 vector = _velocity * deltaTime;
		RaycastHit[] array = Physics.SphereCastAll(position, 0.12f, vector.normalized, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
		float num = float.MaxValue;
		Vector3? vector2 = null;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if ((!(_owner != null) || !raycastHit.collider.transform.IsChildOf(_owner.transform)) && raycastHit.distance < num)
			{
				num = raycastHit.distance;
				vector2 = ((raycastHit.point == Vector3.zero) ? position : raycastHit.point);
			}
		}
		if (vector2.HasValue)
		{
			Burst(vector2.Value);
			return;
		}
		base.transform.position = position + vector;
		base.transform.Rotate(720f * deltaTime, 300f * deltaTime, 0f);
	}

	private void Burst(Vector3 point)
	{
		_done = true;
		if (_ability != null)
		{
			_ability.Explode(_owner, point);
		}
		Object.Destroy(base.gameObject);
	}

	private void OnDestroy()
	{
		if (_mat != null)
		{
			Object.Destroy(_mat);
		}
	}
}
