using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace GameMenu;

public class SaveIndicator : MonoBehaviour
{
	private static SaveIndicator _instance;

	private Text _text;

	private float _time;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_instance = null;
	}

	public static void Flash(string message)
	{
		if (_instance == null)
		{
			Canvas canvas = MenuTheme.MakeCanvas("Save Indicator", 94);
			Object.DontDestroyOnLoad(canvas.gameObject);
			_instance = canvas.gameObject.AddComponent<SaveIndicator>();
			_instance._text = DeviceUI.Text(canvas.transform, "", MenuTheme.Display, 15, MenuTheme.Accent, TextAnchor.LowerRight);
			_instance._text.rectTransform.Anchor(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 24f), new Vector2(400f, 24f));
			DeviceUI.Shadow(_instance._text, 1.5f, 0.9f);
		}
		_instance._text.text = DeviceUI.Track(message);
		_instance._time = 0f;
	}

	private void Update()
	{
		_time += Time.unscaledDeltaTime;
		float num = ((_time < 0.25f) ? (_time / 0.25f) : Mathf.Clamp01((2.6f - _time) / 0.6f));
		Color color = _text.color;
		color.a = num * (0.75f + 0.25f * Mathf.Sin(_time * 9f));
		_text.color = color;
		if (_time > 2.6f)
		{
			if (_instance == this)
			{
				_instance = null;
			}
			Object.Destroy(base.gameObject);
		}
	}
}
