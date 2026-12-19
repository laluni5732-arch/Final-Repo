using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Devices;

public static class DeviceAppRegistry
{
	private static List<Type> _types;

	private static readonly List<Func<DeviceApp>> Extra = new List<Func<DeviceApp>>();

	public static IReadOnlyList<Type> AppTypes
	{
		get
		{
			if (_types == null)
			{
				Scan();
			}
			return _types;
		}
	}

	public static void Register(Func<DeviceApp> factory)
	{
		if (factory != null)
		{
			Extra.Add(factory);
		}
	}

	private static void Scan()
	{
		_types = new List<Type>();
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			string name = assembly.GetName().Name;
			if (name.StartsWith("System") || name.StartsWith("Unity") || name.StartsWith("mscorlib") || name.StartsWith("Mono.") || name.StartsWith("netstandard") || name.StartsWith("nunit") || name.StartsWith("JetBrains") || name.StartsWith("Bee."))
			{
				continue;
			}
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (!(type == null) && !type.IsAbstract && typeof(DeviceApp).IsAssignableFrom(type) && !type.IsDefined(typeof(HiddenAppAttribute), inherit: false) && !(type.GetConstructor(Type.EmptyTypes) == null))
				{
					_types.Add(type);
				}
			}
		}
	}

	public static List<DeviceApp> CreateApps(DeviceKind kind)
	{
		List<DeviceApp> list = new List<DeviceApp>();
		foreach (Type appType in AppTypes)
		{
			try
			{
				DeviceApp deviceApp = (DeviceApp)Activator.CreateInstance(appType);
				if ((deviceApp.Devices & kind) != 0)
				{
					list.Add(deviceApp);
				}
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
		foreach (Func<DeviceApp> item in Extra)
		{
			try
			{
				DeviceApp deviceApp2 = item();
				if (deviceApp2 != null && (deviceApp2.Devices & kind) != 0)
				{
					list.Add(deviceApp2);
				}
			}
			catch (Exception exception2)
			{
				Debug.LogException(exception2);
			}
		}
		list.Sort((DeviceApp a, DeviceApp b) => (a.Order == b.Order) ? string.CompareOrdinal(a.Name, b.Name) : a.Order.CompareTo(b.Order));
		return list;
	}
}
