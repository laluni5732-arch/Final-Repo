using System;
using Devices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameMenu;

public class MenuEntry : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerClickHandler
{
	public Text label;

	public Text sub;

	public Image bar;

	public Image glow;

	public Action onClick;

	public MenuList list;

	private bool _interactable = true;

	private float _t;

	private float _labelX;

	public bool Highlighted
	{
		get
		{
			if (list != null)
			{
				return list.Current == this;
			}
			return false;
		}
	}

	public bool Interactable
	{
		get
		{
			return _interactable;
		}
		set
		{
			_interactable = value;
			Refresh(snap: true);
		}
	}

	public static MenuEntry Create(Transform parent, string text, string subText, Action onClick, int size = 32, float width = 560f)
	{
		bool flag = subText != null;
		RectTransform rectTransform = DeviceUI.Rect(parent, "Menu Entry " + text);
		rectTransform.Layout(Mathf.Round((float)size * (flag ? 2.45f : 1.85f)), width);
		rectTransform.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
		MenuEntry menuEntry = rectTransform.gameObject.AddComponent<MenuEntry>();
		menuEntry.onClick = onClick;
		menuEntry.glow = DeviceUI.Img(rectTransform, MenuTheme.Accent.Alpha(0f), MenuTheme.FadeRight, "Glow");
		menuEntry.glow.rectTransform.FillParent(0f, 4f, 0f, 4f);
		menuEntry.bar = DeviceUI.Img(rectTransform, MenuTheme.Accent, null, "Bar");
		menuEntry.bar.rectTransform.anchorMin = new Vector2(0f, 0.18f);
		menuEntry.bar.rectTransform.anchorMax = new Vector2(0f, 0.82f);
		menuEntry.bar.rectTransform.pivot = new Vector2(0f, 0.5f);
		menuEntry.bar.rectTransform.sizeDelta = new Vector2(4f, 0f);
		menuEntry.bar.rectTransform.anchoredPosition = Vector2.zero;
		menuEntry._labelX = 26f;
		menuEntry.label = DeviceUI.Text(rectTransform, text, MenuTheme.Display, size, MenuTheme.Text, TextAnchor.MiddleLeft, wrap: false, "Label");
		menuEntry.label.rectTransform.anchorMin = new Vector2(0f, flag ? 0.42f : 0f);
		menuEntry.label.rectTransform.anchorMax = new Vector2(1f, 1f);
		menuEntry.label.rectTransform.pivot = new Vector2(0f, 0.5f);
		menuEntry.label.rectTransform.offsetMin = new Vector2(menuEntry._labelX, 0f);
		menuEntry.label.rectTransform.offsetMax = Vector2.zero;
		DeviceUI.Shadow(menuEntry.label, 2f, 0.6f);
		if (flag)
		{
			menuEntry.sub = DeviceUI.Text(rectTransform, subText, MenuTheme.BodyBold, 21, MenuTheme.Dim, TextAnchor.UpperLeft, wrap: false, "Sub");
			menuEntry.sub.rectTransform.anchorMin = new Vector2(0f, 0f);
			menuEntry.sub.rectTransform.anchorMax = new Vector2(1f, 0.42f);
			menuEntry.sub.rectTransform.pivot = new Vector2(0f, 1f);
			menuEntry.sub.rectTransform.offsetMin = new Vector2(menuEntry._labelX + 2f, 0f);
			menuEntry.sub.rectTransform.offsetMax = new Vector2(0f, -2f);
			DeviceUI.Shadow(menuEntry.sub, 1.5f, 0.6f);
		}
		menuEntry.Refresh(snap: true);
		return menuEntry;
	}

	public void OnPointerEnter(PointerEventData e)
	{
		if (list != null && list.InputEnabled)
		{
			list.Highlight(this, sound: true);
		}
	}

	public void OnPointerClick(PointerEventData e)
	{
		if (e.button == PointerEventData.InputButton.Left)
		{
			Activate();
		}
	}

	public void Activate()
	{
		if (!(list != null) || list.InputEnabled)
		{
			if (!_interactable)
			{
				DeviceSounds.Deny();
				return;
			}
			MenuTheme.ClickSound();
			onClick?.Invoke();
		}
	}

	private void Update()
	{
		Refresh(snap: false);
	}

	private void Refresh(bool snap)
	{
		float num = ((Highlighted && _interactable) ? 1f : 0f);
		_t = (snap ? num : Mathf.MoveTowards(_t, num, Time.unscaledDeltaTime * 7f));
		float num2 = 1f - (1f - _t) * (1f - _t);
		if (bar != null)
		{
			bar.color = MenuTheme.Accent.Alpha(num2);
			bar.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(0.3f, 1f, num2), 1f);
		}
		if (glow != null)
		{
			glow.color = MenuTheme.Accent.Alpha(0.16f * num2);
		}
		if (label != null)
		{
			Color color = (_interactable ? Color.Lerp(MenuTheme.Text, Color.Lerp(MenuTheme.Accent, Color.white, 0.25f), num2) : MenuTheme.Faint.Alpha(0.75f));
			label.color = color;
			label.rectTransform.offsetMin = new Vector2(_labelX + 14f * num2, 0f);
		}
		if (sub != null)
		{
			sub.color = (_interactable ? MenuTheme.Dim : MenuTheme.Faint.Alpha(0.6f));
			sub.rectTransform.offsetMin = new Vector2(_labelX + 2f + 14f * num2, 0f);
		}
	}
}
