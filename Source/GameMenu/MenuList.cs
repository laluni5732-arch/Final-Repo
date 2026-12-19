using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameMenu;

public class MenuList : MonoBehaviour
{
	private readonly List<MenuEntry> _items = new List<MenuEntry>();

	private int _index = -1;

	public bool InputEnabled = true;

	public MenuEntry Current
	{
		get
		{
			if (_index < 0 || _index >= _items.Count)
			{
				return null;
			}
			return _items[_index];
		}
	}

	public static MenuList Create(Transform parent, string name = "Menu")
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, name);
		DeviceUI.VStack(rectTransform, 4f);
		DeviceUI.FitHeight(rectTransform);
		return rectTransform.gameObject.AddComponent<MenuList>();
	}

	public MenuEntry Add(string text, string sub, Action onClick, int size = 32, float width = 560f)
	{
		MenuEntry menuEntry = MenuEntry.Create(base.transform, text, sub, onClick, size, width);
		menuEntry.list = this;
		_items.Add(menuEntry);
		return menuEntry;
	}

	public void Highlight(MenuEntry item, bool sound)
	{
		int num = _items.IndexOf(item);
		if (num >= 0 && num != _index)
		{
			_index = num;
			if (sound)
			{
				MenuTheme.HoverSound();
			}
		}
	}

	public void Select(int preferred)
	{
		_index = -1;
		for (int i = 0; i < _items.Count; i++)
		{
			int index = (preferred + i) % _items.Count;
			if (_items[index].Interactable)
			{
				_index = index;
				break;
			}
		}
	}

	private void Update()
	{
		if (!InputEnabled || _items.Count == 0)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null)
		{
			if (current.downArrowKey.wasPressedThisFrame || current.sKey.wasPressedThisFrame)
			{
				Step(1);
			}
			else if (current.upArrowKey.wasPressedThisFrame || current.wKey.wasPressedThisFrame)
			{
				Step(-1);
			}
			else if ((current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame || current.spaceKey.wasPressedThisFrame) && Current != null)
			{
				Current.Activate();
			}
		}
	}

	private void Step(int dir)
	{
		int num = ((_index >= 0) ? _index : ((dir > 0) ? (-1) : 0));
		for (int i = 1; i <= _items.Count; i++)
		{
			int num2 = ((num + dir * i) % _items.Count + _items.Count) % _items.Count;
			if (_items[num2].Interactable)
			{
				if (num2 != _index)
				{
					_index = num2;
					MenuTheme.HoverSound();
				}
				break;
			}
		}
	}
}
