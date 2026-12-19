using System;

namespace CyberpunkCity;

[Flags]
public enum BindContext
{
	OnFoot = 1,
	Driving = 2,
	Riding = 4,
	Everywhere = 7
}
