using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties;

public static class HSCTheme
{
	public static readonly Color Bg = DeviceUI.Hex("#07111a");

	public static readonly Color BgDeep = DeviceUI.Hex("#040a10");

	public static readonly Color Panel = DeviceUI.Hex("#0a1823");

	public static readonly Color PanelDark = DeviceUI.Hex("#08131c");

	public static readonly Color Border = DeviceUI.Hex("#1b3d55");

	public static readonly Color BorderBright = DeviceUI.Hex("#2f7099");

	public static readonly Color Cyan = DeviceUI.Hex("#7fd4f5");

	public static readonly Color CyanDim = DeviceUI.Hex("#3c7fa1");

	public static readonly Color Title = DeviceUI.Hex("#cdeffd");

	public static readonly Color Ice = DeviceUI.Hex("#eaf8ff");

	public static readonly Color Text = DeviceUI.Hex("#9db7c8");

	public static readonly Color Dim = DeviceUI.Hex("#58758a");

	public static readonly Color Red = DeviceUI.Hex("#ff3b4f");

	public static readonly Color RedText = DeviceUI.Hex("#ff6676");

	public static readonly Color RedBg = DeviceUI.Hex("#2a0911");

	public static readonly Color RedBg2 = DeviceUI.Hex("#3d0c18");

	public static readonly Color RedBorder = DeviceUI.Hex("#8a1b2b");

	public static readonly Color Amber = DeviceUI.Hex("#ffb547");

	public static readonly Color Green = DeviceUI.Hex("#4cf2a0");

	public static ButtonLook Primary => new ButtonLook
	{
		bg = DeviceUI.Hex("#0c2536"),
		bgHover = DeviceUI.Hex("#123650"),
		bgPressed = DeviceUI.Hex("#184767"),
		border = Cyan,
		text = Ice
	};

	public static ButtonLook Danger => new ButtonLook
	{
		bg = DeviceUI.Hex("#3d0b14"),
		bgHover = DeviceUI.Hex("#5a0f1d"),
		bgPressed = DeviceUI.Hex("#701326"),
		border = DeviceUI.Hex("#c42a3c"),
		text = DeviceUI.Hex("#ff8d99")
	};

	public static ButtonLook Ghost => new ButtonLook
	{
		bg = Panel,
		bgHover = DeviceUI.Hex("#0f2434"),
		bgPressed = DeviceUI.Hex("#143046"),
		border = Border,
		text = Cyan
	};

	public static InputLook Input => new InputLook
	{
		bg = DeviceUI.Hex("#061019"),
		bgFocus = DeviceUI.Hex("#0a1c29"),
		border = Border,
		text = Ice,
		placeholder = DeviceUI.Hex("#3d5a6e"),
		caret = Cyan
	};

	public static string HexOf(Color c)
	{
		return ColorUtility.ToHtmlStringRGB(c);
	}

	public static ButtonLook Solid(Color c)
	{
		return new ButtonLook
		{
			bg = Color.Lerp(c, Color.black, 0.55f),
			bgHover = Color.Lerp(c, Color.black, 0.4f),
			bgPressed = Color.Lerp(c, Color.black, 0.3f),
			border = c,
			text = Color.Lerp(c, Color.white, 0.6f)
		};
	}

	public static Text Label(Transform parent, string text, Color? color = null, int size = 12)
	{
		return DeviceUI.Text(parent, DeviceUI.Track(text.ToUpperInvariant()), DeviceFonts.Display, size, color ?? Cyan, TextAnchor.UpperLeft, wrap: true);
	}

	public static Text Heading(Transform parent, string text, int size = 46, Color? color = null)
	{
		Text text2 = DeviceUI.Text(parent, text, DeviceFonts.Display, size, color ?? Title, TextAnchor.UpperLeft, wrap: true);
		DeviceUI.AddGlow(text2, Cyan, 0.45f);
		return text2;
	}

	public static Text Body(Transform parent, string text, int size = 19, Color? color = null)
	{
		Text text2 = DeviceUI.Text(parent, text, DeviceFonts.Body, size, color ?? Text, TextAnchor.UpperLeft, wrap: true);
		text2.lineSpacing = 1.12f;
		return text2;
	}

	public static RectTransform AutoPanel(Transform parent, RectOffset padding = null, float spacing = 10f, Color? bg = null, Color? border = null, string name = "Panel")
	{
		Image image = DeviceUI.Panel(parent, bg ?? Panel, border ?? Border, name);
		DeviceUI.VStack(image, spacing, padding ?? new RectOffset(32, 32, 26, 28));
		return image.rectTransform;
	}

	public static RectTransform PageHeader(Transform parent, string label, string title, string description)
	{
		RectTransform rectTransform = AutoPanel(parent, new RectOffset(32, 32, 28, 30), 8f, null, Border, "Page Header");
		Label(rectTransform, label);
		Heading(rectTransform, title, 48).Layout(-1f, -1f, -1f, -1f, 66f);
		if (!string.IsNullOrEmpty(description))
		{
			Body(rectTransform, description, 18);
		}
		return rectTransform;
	}

	public static RectTransform Badge(Transform parent, string text, Color color, int size = 10)
	{
		Image image = DeviceUI.Panel(parent, Color.Lerp(Panel, color, 0.08f), color, "Badge " + text);
		DeviceUI.Text(image.transform, DeviceUI.Track(text.ToUpperInvariant()), DeviceFonts.Display, size, color, TextAnchor.MiddleCenter).rectTransform.FillParent(6f, 0f, 6f);
		return image.rectTransform;
	}

	public static Image Divider(Transform parent, Color? color = null)
	{
		Image image = DeviceUI.Img(parent, color ?? DeviceUI.Hex("#15324a"), null, "Divider");
		image.Layout(1f);
		return image;
	}

	public static string StateText(ContractState s)
	{
		return s switch
		{
			ContractState.Active => "Contract active", 
			ContractState.TargetDown => "Target down - bring the body in", 
			ContractState.Paid => "Paid", 
			ContractState.Abandoned => "Abandoned", 
			_ => "Open warrant", 
		};
	}

	public static Color StateColor(ContractState s)
	{
		return s switch
		{
			ContractState.Active => Cyan, 
			ContractState.TargetDown => Amber, 
			ContractState.Paid => Green, 
			ContractState.Abandoned => Dim, 
			_ => Text, 
		};
	}
}
