using CyberpunkCity;
using GameHUD;
using UnityEngine;

namespace Districts;

public class ZoneGuard : MonoBehaviour
{
	private float _next;

	private Vector3 _lastGood;

	private bool _hasGood;

	private void Update()
	{
		if (Time.time < _next || !CityZones.HasLayout)
		{
			return;
		}
		_next = Time.time + 0.4f;
		CityPlayerController active = CityPlayerController.Active;
		if (active == null)
		{
			return;
		}
		if (CityZones.OffStreets)
		{
			_hasGood = false;
			return;
		}
		Vector3 position = active.transform.position;
		ZoneId zoneId = CityZones.ZoneAt(position);
		if (!CityZones.IsLocked(zoneId))
		{
			_lastGood = position;
			_hasGood = true;
			return;
		}
		Vector3 point;
		if (_hasGood && !CityZones.IsLocked(CityZones.ZoneAt(_lastGood)) && (_lastGood - position).sqrMagnitude < 3600f)
		{
			point = _lastGood;
		}
		else if (!CityZones.NearestOpenPoint(position, out point))
		{
			return;
		}
		ZoneDefinition zoneDefinition = CityZones.Get(zoneId);
		Vector3 vector = position - point;
		vector.y = 0f;
		active.Teleport(point + Vector3.up * 0.1f, (vector.sqrMagnitude > 0.01f) ? Quaternion.LookRotation(-vector.normalized, Vector3.up) : active.transform.rotation);
		HUDAudio.Play(HUDAudio.Deny);
		HUDMessages.Show($"{zoneDefinition.UpperName} IS LOCKED  //  LEVEL {zoneDefinition.requiredLevel} REQUIRED (you're {CityZones.LocalLevel})", zoneDefinition.color);
	}
}
