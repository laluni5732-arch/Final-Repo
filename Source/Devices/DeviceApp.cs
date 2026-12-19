using UnityEngine;

namespace Devices;

public abstract class DeviceApp
{
	public abstract string Name { get; }

	public virtual string Description => "";

	public virtual int Badge => 0;

	public virtual Color AccentColor => new Color(0.35f, 0.8f, 1f);

	public virtual AppGlyph Glyph => AppGlyph.Generic;

	public virtual Sprite CustomIcon => null;

	public virtual int Order => 100;

	public virtual DeviceKind Devices => DeviceKind.Both;

	public virtual Color BackgroundColor => new Color(0.035f, 0.05f, 0.07f, 1f);

	public DeviceScreen Device { get; internal set; }

	public RectTransform Root { get; internal set; }

	public DeviceKind RunningOn
	{
		get
		{
			if (!(Device != null))
			{
				return DeviceKind.Laptop;
			}
			return Device.Kind;
		}
	}

	public bool OnArmband => RunningOn == DeviceKind.Armband;

	public string LaunchArgument { get; internal set; }

	public virtual void OnOpen()
	{
	}

	public virtual void OnUpdate()
	{
	}

	public virtual void OnClose()
	{
	}

	public virtual bool OnBack()
	{
		return false;
	}
}
