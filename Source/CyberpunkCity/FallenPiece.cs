using System.Collections.Generic;
using UnityEngine;

namespace CyberpunkCity;

internal sealed class FallenPiece : MonoBehaviour
{
	private Rigidbody _rb;

	private readonly List<(Collider a, Collider b)> _ignored = new List<(Collider, Collider)>();

	private float _until;

	private float _nextSound;

	private int _sound;

	private bool _tall;

	internal void Init(Rigidbody rb, CityVehicle car, float ignoreFor, int sound, bool tall)
	{
		_rb = rb;
		_sound = sound;
		_tall = tall;
		_nextSound = Time.time + 0.25f;
		Release();
		if (car == null)
		{
			return;
		}
		Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
		foreach (Collider collider2 in car.Colliders)
		{
			if (collider2 == null)
			{
				continue;
			}
			Collider[] array = componentsInChildren;
			foreach (Collider collider in array)
			{
				if (!(collider == null))
				{
					Physics.IgnoreCollision(collider, collider2, ignore: true);
					_ignored.Add((collider, collider2));
				}
			}
		}
		_until = Time.time + ignoreFor;
	}

	internal void Release()
	{
		foreach (var (collider, collider2) in _ignored)
		{
			if (collider != null && collider2 != null)
			{
				Physics.IgnoreCollision(collider, collider2, ignore: false);
			}
		}
		_ignored.Clear();
	}

	private void Update()
	{
		if (_ignored.Count > 0 && Time.time > _until)
		{
			Release();
		}
		if (base.transform.position.y < -60f && _rb != null)
		{
			_rb.isKinematic = true;
			base.gameObject.SetActive(value: false);
		}
	}

	private void OnCollisionEnter(Collision c)
	{
		if (Time.time < _nextSound || c.contactCount == 0)
		{
			return;
		}
		float magnitude = c.relativeVelocity.magnitude;
		if (!(magnitude < 2.5f))
		{
			_nextSound = Time.time + 0.5f;
			Vector3 point = c.GetContact(0).point;
			CityCrashFX.Sound(_sound, point, Mathf.Clamp01(magnitude / 10f));
			if (_tall)
			{
				CityCrashFX.Sparks(point, Vector3.up, 12);
			}
		}
	}
}
