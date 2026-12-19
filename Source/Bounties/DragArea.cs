using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Bounties;

public class DragArea : MonoBehaviour, IDragHandler, IEventSystemHandler, IBeginDragHandler
{
	public event Action<float> Dragged;

	public void OnBeginDrag(PointerEventData e)
	{
	}

	public void OnDrag(PointerEventData e)
	{
		this.Dragged?.Invoke(0f - e.delta.x);
	}
}
