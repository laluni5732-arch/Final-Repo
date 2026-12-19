using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameMenu;

public class PointerEnterCallback : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler
{
	public Action onEnter;

	public void OnPointerEnter(PointerEventData e)
	{
		onEnter?.Invoke();
	}
}
