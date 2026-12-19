using System.Text;
using Bounties;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Districts;

public class HscBoardScreen : MonoBehaviour
{
	private Text _list;

	private float _next;

	private readonly StringBuilder _sb = new StringBuilder();

	private void Start()
	{
		RectTransform parent = (RectTransform)base.transform;
		_list = DeviceUI.Text(parent, "", DeviceFonts.BodyBold, 24, Color.white, TextAnchor.UpperLeft, wrap: true, "List");
		_list.rectTransform.FillParent(26f, 66f, 26f, 14f);
		_list.lineSpacing = 1.05f;
	}

	private void Update()
	{
		if (Time.unscaledTime < _next || _list == null)
		{
			return;
		}
		_next = Time.unscaledTime + 3f;
		_sb.Clear();
		int localLevel = BossLevel.LocalLevel;
		int num = 0;
		foreach (BountyDefinition item in BountyManager.Catalog)
		{
			if (!(item == null))
			{
				string value = ColorUtility.ToHtmlStringRGB(BossLevel.ColorOf(BossLevel.Rate(item, localLevel)));
				ContractState contractState = BountyManager.StateOf(item);
				_sb.Append("<color=#").Append(value).Append(">LV ")
					.Append(BossLevel.Of(item))
					.Append("</color>  ")
					.Append(item.subjectName)
					.Append("  <color=#7fb7c9>")
					.Append(item.ZoneName.ToUpperInvariant())
					.Append("  ")
					.Append(Bank.Format(item.reward))
					.Append("</color>")
					.Append(contractState switch
					{
						ContractState.TargetDown => "  <color=#53e39b>DOWN</color>", 
						ContractState.Active => "  <color=#53e39b>ACTIVE</color>", 
						_ => "", 
					})
					.Append('\n');
				if (++num >= 9)
				{
					break;
				}
			}
		}
		if (num == 0)
		{
			_sb.Append("No open warrants.");
		}
		_list.text = _sb.ToString();
	}
}
