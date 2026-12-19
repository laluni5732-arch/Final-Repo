using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    /// <summary>Colours and building blocks that recreate the HSC website look (dark navy, ice-cyan Orbitron headings, red bounties).</summary>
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

        public static string HexOf(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static ButtonLook Primary => new ButtonLook
        {
            bg = DeviceUI.Hex("#0c2536"), bgHover = DeviceUI.Hex("#123650"), bgPressed = DeviceUI.Hex("#184767"),
            border = Cyan, text = Ice,
        };

        public static ButtonLook Danger => new ButtonLook
        {
            bg = DeviceUI.Hex("#3d0b14"), bgHover = DeviceUI.Hex("#5a0f1d"), bgPressed = DeviceUI.Hex("#701326"),
            border = DeviceUI.Hex("#c42a3c"), text = DeviceUI.Hex("#ff8d99"),
        };

        public static ButtonLook Ghost => new ButtonLook
        {
            bg = Panel, bgHover = DeviceUI.Hex("#0f2434"), bgPressed = DeviceUI.Hex("#143046"),
            border = Border, text = Cyan,
        };

        public static ButtonLook Solid(Color c) => new ButtonLook
        {
            bg = Color.Lerp(c, Color.black, 0.55f), bgHover = Color.Lerp(c, Color.black, 0.4f), bgPressed = Color.Lerp(c, Color.black, 0.3f),
            border = c, text = Color.Lerp(c, Color.white, 0.6f),
        };

        public static InputLook Input => new InputLook
        {
            bg = DeviceUI.Hex("#061019"), bgFocus = DeviceUI.Hex("#0a1c29"), border = Border, text = Ice,
            placeholder = DeviceUI.Hex("#3d5a6e"), caret = Cyan,
        };

        // ------------------------------------------------------------------ text

        /// <summary>Small wide-tracked cyan label ("HSC GLOBAL THREAT DATABASE // ACTIVE WARRANTS").</summary>
        public static Text Label(Transform parent, string text, Color? color = null, int size = 12)
        {
            var t = DeviceUI.Text(parent, DeviceUI.Track(text.ToUpperInvariant()), DeviceFonts.Display, size, color ?? Cyan, TextAnchor.UpperLeft, true);
            return t;
        }

        /// <summary>Big glowing Orbitron heading.</summary>
        public static Text Heading(Transform parent, string text, int size = 46, Color? color = null)
        {
            var t = DeviceUI.Text(parent, text, DeviceFonts.Display, size, color ?? Title, TextAnchor.UpperLeft, true);
            DeviceUI.AddGlow(t, Cyan, 0.45f);
            return t;
        }

        public static Text Body(Transform parent, string text, int size = 19, Color? color = null)
        {
            var t = DeviceUI.Text(parent, text, DeviceFonts.Body, size, color ?? Text, TextAnchor.UpperLeft, true);
            t.lineSpacing = 1.12f;
            return t;
        }

        // ------------------------------------------------------------------ blocks

        /// <summary>Bordered panel that sizes itself to its content (vertical stack with padding).</summary>
        public static RectTransform AutoPanel(Transform parent, RectOffset padding = null, float spacing = 10f, Color? bg = null, Color? border = null, string name = "Panel")
        {
            var p = DeviceUI.Panel(parent, bg ?? Panel, border ?? Border, name);
            DeviceUI.VStack(p, spacing, padding ?? new RectOffset(32, 32, 26, 28));
            return p.rectTransform;
        }

        /// <summary>The website's page header box: tracked label, big title, description.</summary>
        public static RectTransform PageHeader(Transform parent, string label, string title, string description)
        {
            var p = AutoPanel(parent, new RectOffset(32, 32, 28, 30), 8f, null, Border, "Page Header");
            Label(p, label);
            Heading(p, title, 48).Layout(-1f, -1f, -1f, -1f, 66f);
            if (!string.IsNullOrEmpty(description)) Body(p, description, 18);
            return p;
        }

        /// <summary>Red/amber/cyan bordered badge ("CRITICAL").</summary>
        public static RectTransform Badge(Transform parent, string text, Color color, int size = 10)
        {
            var img = DeviceUI.Panel(parent, Color.Lerp(Panel, color, 0.08f), color, "Badge " + text);
            var t = DeviceUI.Text(img.transform, DeviceUI.Track(text.ToUpperInvariant()), DeviceFonts.Display, size, color, TextAnchor.MiddleCenter);
            t.rectTransform.FillParent(6f, 0f, 6f, 0f);
            return img.rectTransform;
        }

        /// <summary>1 px horizontal divider.</summary>
        public static Image Divider(Transform parent, Color? color = null)
        {
            var d = DeviceUI.Img(parent, color ?? DeviceUI.Hex("#15324a"), null, "Divider");
            d.Layout(1f);
            return d;
        }

        public static string StateText(ContractState s) => s switch
        {
            ContractState.Active => "Contract active",
            ContractState.TargetDown => "Target down - bring the body in",
            ContractState.Paid => "Paid",
            ContractState.Abandoned => "Abandoned",
            _ => "Open warrant",
        };

        public static Color StateColor(ContractState s) => s switch
        {
            ContractState.Active => Cyan,
            ContractState.TargetDown => Amber,
            ContractState.Paid => Green,
            ContractState.Abandoned => Dim,
            _ => Text,
        };
    }
}
