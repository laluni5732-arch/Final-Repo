using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Bounties;

public static class BountyPosterArt
{
	public const int W = 512;

	public const int H = 720;

	public const float Aspect = 32f / 45f;

	private const int StudioLayer = 28;

	private static readonly Dictionary<(BountyDefinition, PosterStyle), Material> Mats = new Dictionary<(BountyDefinition, PosterStyle), Material>();

	private static readonly List<(BountyDefinition def, PosterStyle style)> Queue = new List<(BountyDefinition, PosterStyle)>();

	private static Material _paperHolder;

	private static Material _screenHolder;

	private static Material _paperBlank;

	private static Material _screenBlank;

	private static Mesh _quad;

	private static Camera _cam;

	private static Texture2D _paperTex;

	private static int _lastPumpFrame = -1;

	private static int _builtFrame = -1;

	private static GameObject _building;

	private static (BountyDefinition def, PosterStyle style) _buildingKey;

	private static readonly Vector3 StudioPos = new Vector3(0f, -5200f, 0f);

	public static Mesh Quad
	{
		get
		{
			if (_quad != null)
			{
				return _quad;
			}
			_quad = new Mesh
			{
				name = "Poster Quad",
				hideFlags = HideFlags.DontSave
			};
			_quad.SetVertices(new Vector3[4]
			{
				new Vector3(-0.5f, -0.5f, 0f),
				new Vector3(0.5f, -0.5f, 0f),
				new Vector3(0.5f, 0.5f, 0f),
				new Vector3(-0.5f, 0.5f, 0f)
			});
			_quad.SetNormals(new Vector3[4]
			{
				Vector3.back,
				Vector3.back,
				Vector3.back,
				Vector3.back
			});
			_quad.SetUVs(0, new Vector2[4]
			{
				new Vector2(0f, 0f),
				new Vector2(1f, 0f),
				new Vector2(1f, 1f),
				new Vector2(0f, 1f)
			});
			_quad.SetTriangles(new int[6] { 0, 2, 1, 0, 3, 2 }, 0);
			_quad.RecalculateTangents();
			_quad.RecalculateBounds();
			return _quad;
		}
	}

	private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

	private static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit");

	private static Texture2D PaperTexture
	{
		get
		{
			if (_paperTex != null)
			{
				return _paperTex;
			}
			_paperTex = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: true)
			{
				name = "Poster Paper",
				hideFlags = HideFlags.DontSave,
				wrapMode = TextureWrapMode.Repeat
			};
			Color32[] array = new Color32[16384];
			System.Random random = new System.Random(5);
			float[] array2 = new float[16384];
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i] = (float)random.NextDouble();
			}
			for (int j = 0; j < 128; j++)
			{
				for (int k = 0; k < 128; k++)
				{
					float num = 0f;
					for (int l = -2; l <= 2; l++)
					{
						num += array2[(j + l + 128) % 128 * 128 + (k + l * 3 + 128) % 128];
					}
					num /= 5f;
					float num2 = array2[j * 128 + k];
					Color color = new Color(0.9f, 0.86f, 0.76f) * (0.9f + 0.1f * num) * (0.97f + 0.03f * num2);
					array[j * 128 + k] = new Color(color.r, color.g, color.b, 1f);
				}
			}
			_paperTex.SetPixels32(array);
			_paperTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
			return _paperTex;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Mats.Clear();
		Queue.Clear();
		_paperHolder = (_screenHolder = (_paperBlank = (_screenBlank = null)));
		_cam = null;
		_paperTex = null;
		_building = null;
		_lastPumpFrame = (_builtFrame = -1);
	}

	private static Material MakeMat(PosterStyle style, Texture tex, Color tint, string name)
	{
		Material material;
		if (style == PosterStyle.Paper)
		{
			material = new Material(Lit)
			{
				name = name,
				hideFlags = HideFlags.DontSave
			};
			material.SetTexture("_BaseMap", tex);
			material.SetColor("_BaseColor", tint);
			material.SetFloat("_Smoothness", 0.18f);
			material.SetFloat("_Metallic", 0f);
			material.EnableKeyword("_EMISSION");
			material.SetTexture("_EmissionMap", tex);
			material.SetColor("_EmissionColor", tint * 0.14f);
			material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
		}
		else
		{
			material = new Material(Unlit)
			{
				name = name,
				hideFlags = HideFlags.DontSave
			};
			material.SetTexture("_BaseMap", tex);
			material.SetColor("_BaseColor", tint * 1.35f);
		}
		material.enableInstancing = true;
		return material;
	}

	public static Material Placeholder(PosterStyle style)
	{
		if (style == PosterStyle.Paper)
		{
			if (!(_paperHolder != null))
			{
				return _paperHolder = MakeMat(style, PaperTexture, new Color(0.85f, 0.83f, 0.78f), "Poster Placeholder");
			}
			return _paperHolder;
		}
		if (!(_screenHolder != null))
		{
			return _screenHolder = MakeMat(style, Texture2D.blackTexture, new Color(0.02f, 0.05f, 0.08f), "Screen Placeholder");
		}
		return _screenHolder;
	}

	public static Material Blank(PosterStyle style)
	{
		if (style == PosterStyle.Paper)
		{
			if (!(_paperBlank != null))
			{
				return _paperBlank = MakeMat(style, Texture2D.whiteTexture, new Color(0.06f, 0.06f, 0.06f), "Poster Refresh");
			}
			return _paperBlank;
		}
		if (!(_screenBlank != null))
		{
			return _screenBlank = MakeMat(style, Texture2D.blackTexture, Color.black, "Screen Refresh");
		}
		return _screenBlank;
	}

	public static Material Idle(PosterStyle style)
	{
		return Get(null, style);
	}

	public static Material Get(BountyDefinition def, PosterStyle style)
	{
		if (Mats.TryGetValue((def, style), out var value) && value != null)
		{
			return value;
		}
		if (!Application.isPlaying)
		{
			return Placeholder(style);
		}
		if (!Queue.Contains((def, style)))
		{
			if (_building != null)
			{
				(BountyDefinition def, PosterStyle style) buildingKey = _buildingKey;
				BountyDefinition item = buildingKey.def;
				PosterStyle item2 = buildingKey.style;
				if (item == def && item2 == style)
				{
					goto IL_0084;
				}
			}
			Queue.Add((def, style));
		}
		goto IL_0084;
		IL_0084:
		return null;
	}

	public static void Pump()
	{
		if (Time.frameCount == _lastPumpFrame)
		{
			return;
		}
		_lastPumpFrame = Time.frameCount;
		if (_building != null)
		{
			if (Time.frameCount != _builtFrame)
			{
				(BountyDefinition, PosterStyle) buildingKey = _buildingKey;
				Texture texture = null;
				try
				{
					texture = Capture();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
				UnityEngine.Object.Destroy(_building);
				_building = null;
				Mats[buildingKey] = ((texture != null) ? MakeMat(buildingKey.Item2, texture, Color.white, (buildingKey.Item1 != null) ? $"Wanted {buildingKey.Item1.subjectName} ({buildingKey.Item2})" : ("HSC Notice " + buildingKey.Item2)) : Placeholder(buildingKey.Item2));
			}
		}
		else
		{
			if (Queue.Count == 0)
			{
				return;
			}
			_buildingKey = Queue[0];
			Queue.RemoveAt(0);
			try
			{
				Build(_buildingKey.def, _buildingKey.style);
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
				if (_building != null)
				{
					UnityEngine.Object.Destroy(_building);
				}
				_building = null;
				Mats[_buildingKey] = Placeholder(_buildingKey.style);
			}
			_builtFrame = Time.frameCount;
		}
	}

	private static void EnsureCamera()
	{
		if (!(_cam != null))
		{
			GameObject gameObject = new GameObject("Poster Studio Camera");
			gameObject.hideFlags = HideFlags.HideAndDontSave;
			gameObject.transform.SetPositionAndRotation(StudioPos, Quaternion.identity);
			_cam = gameObject.AddComponent<Camera>();
			_cam.enabled = false;
			_cam.clearFlags = CameraClearFlags.Color;
			_cam.backgroundColor = Color.black;
			_cam.cullingMask = 268435456;
			_cam.orthographic = true;
			_cam.orthographicSize = 5f;
			_cam.aspect = 32f / 45f;
			_cam.nearClipPlane = 0.1f;
			_cam.farClipPlane = 20f;
			_cam.allowHDR = false;
			_cam.allowMSAA = false;
			UniversalAdditionalCameraData universalAdditionalCameraData = _cam.GetUniversalAdditionalCameraData();
			universalAdditionalCameraData.renderPostProcessing = false;
			universalAdditionalCameraData.antialiasing = AntialiasingMode.None;
			universalAdditionalCameraData.renderShadows = false;
			universalAdditionalCameraData.requiresDepthTexture = false;
			universalAdditionalCameraData.requiresColorTexture = false;
		}
	}

	private static void Build(BountyDefinition def, PosterStyle style)
	{
		EnsureCamera();
		_building = new GameObject("Poster Canvas", typeof(RectTransform))
		{
			layer = 28,
			hideFlags = HideFlags.HideAndDontSave
		};
		RectTransform obj = (RectTransform)_building.transform;
		Canvas canvas = _building.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.WorldSpace;
		canvas.worldCamera = _cam;
		obj.sizeDelta = new Vector2(512f, 720f);
		obj.pivot = new Vector2(0.5f, 0.5f);
		obj.SetPositionAndRotation(StudioPos + Vector3.forward * 2f, Quaternion.identity);
		obj.localScale = Vector3.one * (_cam.orthographicSize * 2f / 720f);
		Layout(obj, def, style);
		Transform[] componentsInChildren = _building.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = 28;
		}
	}

	private static Texture Capture()
	{
		EnsureCamera();
		RenderTexture temporary = RenderTexture.GetTemporary(512, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
		RenderTexture renderTexture = new RenderTexture(512, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
		{
			name = "Wanted Poster",
			hideFlags = HideFlags.DontSave,
			useMipMap = true,
			autoGenerateMips = false,
			wrapMode = TextureWrapMode.Clamp,
			anisoLevel = 4
		};
		renderTexture.Create();
		bool fog = RenderSettings.fog;
		try
		{
			Canvas.ForceUpdateCanvases();
			RenderSettings.fog = false;
			_cam.aspect = 32f / 45f;
			_cam.targetTexture = temporary;
			_cam.Render();
			Graphics.CopyTexture(temporary, 0, 0, renderTexture, 0, 0);
			renderTexture.GenerateMips();
			return renderTexture;
		}
		finally
		{
			RenderSettings.fog = fog;
			_cam.targetTexture = null;
			RenderTexture.ReleaseTemporary(temporary);
		}
	}

	private static RectTransform Box(RectTransform parent, string name, float x, float yTop, float w, float h)
	{
		RectTransform rectTransform = DeviceUI.Rect(parent, name);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0f, 1f);
		rectTransform.anchoredPosition = new Vector2(x, 0f - yTop);
		rectTransform.sizeDelta = new Vector2(w, h);
		return rectTransform;
	}

	private static Text Label(RectTransform parent, string text, Font font, int size, Color c, TextAnchor align, float x, float yTop, float w, float h, int minSize = 10)
	{
		Text text2 = DeviceUI.Text(parent, text, font, size, c, align);
		RectTransform rectTransform = text2.rectTransform;
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0f, 1f);
		rectTransform.anchoredPosition = new Vector2(x, 0f - yTop);
		rectTransform.sizeDelta = new Vector2(w, h);
		text2.resizeTextForBestFit = true;
		text2.resizeTextMinSize = minSize;
		text2.resizeTextMaxSize = size;
		text2.horizontalOverflow = HorizontalWrapMode.Wrap;
		text2.verticalOverflow = VerticalWrapMode.Truncate;
		return text2;
	}

	private static void Layout(RectTransform root, BountyDefinition def, PosterStyle style)
	{
		bool flag = style == PosterStyle.Paper;
		Color color = (flag ? new Color(0.09f, 0.08f, 0.07f) : HSCTheme.Ice);
		Color color2 = (flag ? new Color(0.58f, 0.06f, 0.05f) : HSCTheme.Red);
		Color color3 = (flag ? new Color(0.28f, 0.25f, 0.22f) : HSCTheme.Text);
		Color color4 = (flag ? new Color(0.2f, 0.17f, 0.14f) : HSCTheme.BorderBright);
		if (flag)
		{
			RawImage rawImage = DeviceUI.Rect(root, "Paper").gameObject.AddComponent<RawImage>();
			rawImage.texture = PaperTexture;
			rawImage.uvRect = new Rect(0f, 0f, 1f, 1.4f);
			rawImage.rectTransform.FillParent();
		}
		else
		{
			DeviceUI.Img(root, HSCTheme.BgDeep, null, "Back").rectTransform.FillParent();
			DeviceUI.Img(root, HSCTheme.RedBg2.Alpha(0.9f), DeviceUI.GradientV, "Glow").rectTransform.FillParent(0f, 0f, 0f, 396f);
		}
		DeviceUI.Img(root, color4, DeviceUI.Border2, "Frame").rectTransform.FillParent(14f, 14f, 14f, 14f);
		if (!flag)
		{
			DeviceUI.Img(root, HSCTheme.Red.Alpha(0.6f), DeviceUI.Border, "Outer").rectTransform.FillParent(6f, 6f, 6f, 6f);
		}
		Text g = Label(root, (def != null) ? "WANTED" : "HSC", DeviceFonts.Heavy, 92, color2, TextAnchor.MiddleCenter, 24f, 26f, 464f, 100f);
		if (!flag)
		{
			DeviceUI.AddGlow(g, HSCTheme.Red, 1.2f);
		}
		Label(root, DeviceUI.Track((def != null) ? "DEAD OR ALIVE" : "HUMAN SYSTEMS CHECK"), DeviceFonts.Display, 22, color, TextAnchor.MiddleCenter, 24f, 122f, 464f, 30f);
		if (def == null)
		{
			Label(root, "NO OPEN CONTRACTS\nIN YOUR CLEARANCE", DeviceFonts.Heavy, 34, color, TextAnchor.MiddleCenter, 40f, 260f, 432f, 120f);
			Label(root, "Level up to unlock bounties in the Subs, the Slums and Rich.\nOpen the HSC app on your armband or laptop.", DeviceFonts.Body, 24, color3, TextAnchor.MiddleCenter, 40f, 400f, 432f, 120f);
			Footer(root, null, color, color2, color3, flag);
			return;
		}
		float num = 134f;
		float num2 = 166f;
		DeviceUI.Img(Box(root, "Portrait Frame", num - 8f, num2 - 8f, 260f, 308f), flag ? new Color(0.12f, 0.11f, 0.1f) : HSCTheme.BorderBright, null, "Back").rectTransform.FillParent();
		RawImage rawImage2 = Box(root, "Portrait", num, num2, 244f, 292f).gameObject.AddComponent<RawImage>();
		rawImage2.texture = BountyStudio.Portrait(def);
		rawImage2.color = (flag ? new Color(0.92f, 0.9f, 0.86f) : Color.white);
		Label(root, "CASE " + def.caseNumber, DeviceFonts.Display, 16, flag ? color2.Alpha(0.85f) : HSCTheme.RedText, TextAnchor.MiddleLeft, num + 10f, num2 + 292f - 32f, 224f, 24f).rectTransform.localRotation = Quaternion.identity;
		float num3 = num2 + 292f + 14f;
		Label(root, def.subjectName.ToUpperInvariant(), DeviceFonts.Heavy, 40, color, TextAnchor.MiddleCenter, 24f, num3, 464f, 46f, 18);
		num3 += 46f;
		string text = (string.IsNullOrEmpty(def.alias) ? def.classification : ("a.k.a. “" + def.alias + "”"));
		Label(root, text, DeviceFonts.BodyBold, 26, color3, TextAnchor.MiddleCenter, 24f, num3, 464f, 30f, 14);
		num3 += 36f;
		Color color5 = BountyDefinition.ThreatColor(def.threat);
		RectTransform parent = Box(root, "Threat", 36f, num3, 200f, 30f);
		DeviceUI.Img(parent, flag ? Color.Lerp(color5, Color.black, 0.35f) : color5.Alpha(0.22f), null, "Back").rectTransform.FillParent();
		if (!flag)
		{
			DeviceUI.Img(parent, color5, DeviceUI.Border, "Edge").rectTransform.FillParent();
		}
		Label(parent, "THREAT: " + def.threat.ToString().ToUpperInvariant(), DeviceFonts.Display, 17, flag ? Color.white : color5, TextAnchor.MiddleCenter, 0f, 0f, 200f, 30f);
		Label(root, "LAST SEEN: " + def.ZoneName.ToUpperInvariant(), DeviceFonts.Display, 17, color, TextAnchor.MiddleRight, 244f, num3, 232f, 30f);
		Footer(root, def, color, color2, color3, flag);
	}

	private static void Footer(RectTransform root, BountyDefinition def, Color ink, Color red, Color dim, bool paper)
	{
		RectTransform parent = Box(root, "Reward", 24f, 588f, 464f, 70f);
		DeviceUI.Img(parent, paper ? red : HSCTheme.RedBg2, null, "Back").rectTransform.FillParent();
		if (!paper)
		{
			DeviceUI.Img(parent, HSCTheme.Red, DeviceUI.Border2, "Edge").rectTransform.FillParent();
		}
		string text = ((def != null) ? ("REWARD  " + Bank.Format(def.reward)) : "BOUNTIES POSTED DAILY");
		Text g = Label(parent, text, DeviceFonts.Heavy, 36, paper ? new Color(1f, 0.95f, 0.85f) : HSCTheme.Ice, TextAnchor.MiddleCenter, 8f, 0f, 448f, 70f, 16);
		if (!paper)
		{
			DeviceUI.AddGlow(g, HSCTheme.Red, 0.8f);
		}
		Label(root, DeviceUI.Track("HSC  //  HUMAN SYSTEMS CHECK") + "\nBring the body to any police front desk to get paid.", DeviceFonts.Body, 18, dim, TextAnchor.MiddleCenter, 24f, 662f, 464f, 44f);
	}
}
