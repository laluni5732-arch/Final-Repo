using UnityEngine;
using UnityEngine.UI;

namespace GameHUD;

[DisallowMultipleComponent]
public class AccessibleText : MonoBehaviour
{
	public int baseSize;

	private Outline _outline;

	private Text _t;

	private int _want;

	private int _set = -1;

	private bool _external;

	private string _fitText;

	private Vector2 _fitRect;

	private float _fitScale;

	private int _fitWant = -1;

	public void Apply()
	{
		if (_t == null)
		{
			_t = GetComponent<Text>();
		}
		if (_t == null)
		{
			return;
		}
		_want = UIAccess.Size(baseSize);
		_t.fontSize = (_set = _want);
		_external = false;
		_fitWant = -1;
		if (UIAccess.HighContrast)
		{
			if (_outline == null)
			{
				_outline = base.gameObject.AddComponent<Outline>();
			}
			_outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
			_outline.effectDistance = new Vector2(1.2f, -1.2f);
			_outline.enabled = true;
		}
		else if (_outline != null)
		{
			_outline.enabled = false;
		}
	}

	private void LateUpdate()
	{
		if (_t == null || _external || _want <= baseSize)
		{
			return;
		}
		if (_t.fontSize != _set)
		{
			_external = true;
			return;
		}
		Vector2 size = _t.rectTransform.rect.size;
		string text = _t.text;
		float pixelsPerUnit = _t.pixelsPerUnit;
		if (_fitWant == _want && size == _fitRect && text == _fitText && Mathf.Approximately(pixelsPerUnit, _fitScale))
		{
			return;
		}
		_fitWant = _want;
		_fitRect = size;
		_fitText = text;
		_fitScale = pixelsPerUnit;
		int num = _want;
		if (size.x > 1f && size.y > 1f && !string.IsNullOrEmpty(text) && !LayoutDriven())
		{
			while (num > baseSize && !Fits(num, size, text))
			{
				num--;
			}
		}
		if (num != _t.fontSize)
		{
			_t.fontSize = num;
		}
		_set = num;
	}

	private bool LayoutDriven()
	{
		if (GetComponent<ILayoutSelfController>() != null)
		{
			return true;
		}
		Transform parent = base.transform.parent;
		if (parent != null)
		{
			return parent.GetComponent<ILayoutGroup>() != null;
		}
		return false;
	}

	private bool Fits(int f, Vector2 box, string text)
	{
		_t.fontSize = f;
		if (_t.horizontalOverflow == HorizontalWrapMode.Overflow && _t.preferredWidth > box.x * 1.04f + 2f)
		{
			return false;
		}
		return _t.preferredHeight <= box.y * 1.12f + 2f;
	}
}
