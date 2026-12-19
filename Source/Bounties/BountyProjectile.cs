using CyberpunkCity;
using GameHUD;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bounties;

public class BountyProjectile : MonoBehaviour
{
	public float damage = 12f;

	public float gravity = 6f;

	public float radius = 0.16f;

	public Color color = new Color(0.5f, 1f, 0.2f);

	public float puddleRadius = 1.8f;

	public float puddleDamagePerSecond = 8f;

	public float puddleDuration = 4f;

	public Transform owner;

	private Vector3 _velocity;

	private Vector3 _launchPos;

	private Vector3 _launchVel;

	private float _life = 5f;

	private BountyTarget _source;

	public static BountyProjectile Launch(Vector3 position, Vector3 velocity, Transform owner, Color color)
	{
		GameObject obj = new GameObject("Projectile");
		obj.transform.position = position;
		BountyProjectile bountyProjectile = obj.AddComponent<BountyProjectile>();
		bountyProjectile._velocity = (bountyProjectile._launchVel = velocity);
		bountyProjectile._launchPos = position;
		bountyProjectile.owner = owner;
		bountyProjectile.color = color;
		bountyProjectile._source = BountyFX.Source;
		bountyProjectile.BuildVisual();
		return bountyProjectile;
	}

	private void Start()
	{
		if (_source != null)
		{
			BountyFX.EmitFrom(_source, new FxEvent
			{
				kind = FxKind.Projectile,
				position = _launchPos,
				vector = _launchVel,
				color = color,
				a = damage,
				b = gravity,
				c = puddleRadius,
				d = puddleDamagePerSecond,
				e = puddleDuration
			});
		}
	}

	private void BuildVisual()
	{
		GameObject obj = new GameObject("Core");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.localScale = Vector3.one * radius * 2f;
		obj.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
		MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = ItemPickup.MakeMat(color * 0.4f, color * 4f, 0.9f, 0f);
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		TrailRenderer trailRenderer = base.gameObject.AddComponent<TrailRenderer>();
		trailRenderer.sharedMaterial = BountyFX.Transparent;
		trailRenderer.time = 0.22f;
		trailRenderer.startWidth = radius * 1.6f;
		trailRenderer.endWidth = 0f;
		trailRenderer.startColor = BountyFX.Hdr(color, 2f, 1f);
		trailRenderer.endColor = color.WithAlpha(0f);
		trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
		Light light = base.gameObject.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = color;
		light.range = 3.5f;
		light.intensity = 2.5f;
		light.shadows = LightShadows.None;
	}

	private void OnDestroy()
	{
		Transform transform = base.transform.Find("Core");
		if (transform != null)
		{
			MeshRenderer component = transform.GetComponent<MeshRenderer>();
			if (component != null && component.sharedMaterial != null)
			{
				Object.Destroy(component.sharedMaterial);
			}
		}
	}

	private void Update()
	{
		float deltaTime = Time.deltaTime;
		_life -= deltaTime;
		if (_life <= 0f)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		_velocity += Vector3.down * gravity * deltaTime;
		Vector3 position = base.transform.position;
		Vector3 vector = _velocity * deltaTime;
		RaycastHit[] array = Physics.SphereCastAll(position, radius, vector.normalized, vector.magnitude, -1, QueryTriggerInteraction.Ignore);
		RaycastHit raycastHit = default(RaycastHit);
		float num = float.MaxValue;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit2 = array2[i];
			if ((!(owner != null) || !raycastHit2.collider.transform.IsChildOf(owner)) && raycastHit2.distance < num)
			{
				num = raycastHit2.distance;
				raycastHit = raycastHit2;
			}
		}
		if (raycastHit.collider != null)
		{
			Impact((raycastHit.point == Vector3.zero) ? position : raycastHit.point, raycastHit.normal, raycastHit.collider);
		}
		else
		{
			base.transform.position = position + vector;
		}
	}

	private void Impact(Vector3 point, Vector3 normal, Collider hit)
	{
		PlayerHealth componentInParent = hit.GetComponentInParent<PlayerHealth>();
		CityPlayerController cityPlayerController = ((componentInParent != null) ? componentInParent.GetComponent<CityPlayerController>() : null);
		if (componentInParent != null && (cityPlayerController == null || cityPlayerController.enabled))
		{
			componentInParent.TakeDamage(damage, point, _velocity.normalized);
		}
		BountyFX.Sound(BountyFX.Splat, point, 0.8f, Random.Range(0.9f, 1.15f));
		BountyFX.Flash(point + normal * 0.2f, color, 3f, 4f, 0.3f);
		Vector3 position = point;
		if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hitInfo, 4f, -1, QueryTriggerInteraction.Ignore) && (owner == null || !hitInfo.collider.transform.IsChildOf(owner)) && hitInfo.collider.GetComponentInParent<PlayerHealth>() == null)
		{
			position = hitInfo.point;
		}
		if (puddleDuration > 0f)
		{
			BountyHazard.Create(position, puddleRadius, puddleDamagePerSecond, puddleDuration, color);
		}
		Object.Destroy(base.gameObject);
	}
}
