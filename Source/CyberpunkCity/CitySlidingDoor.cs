using System;
using UnityEngine;

namespace CyberpunkCity;

public class CitySlidingDoor : MonoBehaviour
{
	public Transform leftPanel;

	public Transform rightPanel;

	[Tooltip("How far each panel slides (metres).")]
	public float slideDistance = 1.1f;

	public float triggerRadius = 3.2f;

	public float speed = 2.5f;

	public Func<bool> allowOpen;

	private Vector3 _leftClosed;

	private Vector3 _rightClosed;

	private float _t;

	public float OpenAmount => _t;

	private void Start()
	{
		if (leftPanel != null)
		{
			_leftClosed = leftPanel.localPosition;
		}
		if (rightPanel != null)
		{
			_rightClosed = rightPanel.localPosition;
		}
	}

	private void Update()
	{
		bool flag = CityNet.AnyoneNear(base.transform.position, triggerRadius);
		if (!flag && CityPlayerController.Active == null && Camera.main != null)
		{
			Vector3 vector = Camera.main.transform.position - base.transform.position;
			vector.y *= 0.5f;
			flag = vector.sqrMagnitude < triggerRadius * triggerRadius;
		}
		if (flag && allowOpen != null && !allowOpen())
		{
			flag = false;
		}
		_t = Mathf.MoveTowards(_t, flag ? 1f : 0f, Time.deltaTime * speed);
		float num = Mathf.SmoothStep(0f, 1f, _t);
		if (leftPanel != null)
		{
			leftPanel.localPosition = _leftClosed + Vector3.left * (slideDistance * num);
		}
		if (rightPanel != null)
		{
			rightPanel.localPosition = _rightClosed + Vector3.right * (slideDistance * num);
		}
	}
}
