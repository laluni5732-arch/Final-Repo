using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Devices;

public class UIHover : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler
{
	public Graphic target;

	public Color normal;

	public Color hover;

	public void OnPointerEnter(PointerEventData e)
	{
		if (target != null)
		{
			target.color = hover;
		}
	}

	public void OnPointerExit(PointerEventData e)
	{
		if (target != null)
		{
			target.color = normal;
		}
	}

	private void OnDisable()
	{
		if (target != null)
		{
			target.color = normal;
		}
	}
}
