using System.Collections.Generic;
using UnityEngine;

namespace Districts;

public class Corpse : MonoBehaviour
{
	public static readonly List<Corpse> All = new List<Corpse>();

	public const int MaxBodies = 12;

	public List<Rigidbody> bodies;

	public Transform hips;

	public float lifetime = 150f;

	private float _age;

	private float _still;

	private float _restBy = 6f;

	private bool _rest;

	public bool AtRest => _rest;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		All.Clear();
	}

	private void OnEnable()
	{
		All.Add(this);
		while (All.Count > 12)
		{
			Corpse corpse = All[0];
			All.RemoveAt(0);
			if (corpse != null && corpse != this)
			{
				Object.Destroy(corpse.gameObject);
			}
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Update()
	{
		_age += Time.deltaTime;
		if (hips == null)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		Rigidbody rigidbody = ((bodies != null && bodies.Count > 0) ? bodies[0] : null);
		float num = ((rigidbody != null) ? rigidbody.linearVelocity.magnitude : 0f);
		_still = ((num < 0.35f) ? (_still + Time.deltaTime) : 0f);
		if (!_rest && (_still > 0.6f || _age > _restBy))
		{
			_rest = true;
			if (!TryGetComponent<Bleeder>(out var _))
			{
				BloodFX.Pool(hips.position, Random.Range(1.3f, 1.9f), Random.Range(7f, 11f));
			}
		}
		else if (_rest && num > 1.5f)
		{
			_rest = false;
			_restBy = _age + 6f;
		}
		if (_age > lifetime)
		{
			Object.Destroy(base.gameObject);
			return;
		}
		Camera main = Camera.main;
		if (main != null && _age > 8f && (main.transform.position - hips.position).sqrMagnitude > 19600f)
		{
			Object.Destroy(base.gameObject);
		}
	}
}
