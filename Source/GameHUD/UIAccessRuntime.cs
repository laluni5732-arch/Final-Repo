using UnityEngine;

namespace GameHUD;

public class UIAccessRuntime : MonoBehaviour
{
	private static UIAccessRuntime _instance;

	private float _next;

	public static void Ensure()
	{
		if (!(_instance != null) && Application.isPlaying)
		{
			GameObject obj = new GameObject("[UI Access]");
			Object.DontDestroyOnLoad(obj);
			_instance = obj.AddComponent<UIAccessRuntime>();
		}
	}

	private void Update()
	{
		if (!Mathf.Approximately(UIAccess.InterfaceScale, 1f) && !(Time.unscaledTime < _next))
		{
			_next = Time.unscaledTime + 0.5f;
			UIAccess.ScaleCanvases();
		}
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}
}
