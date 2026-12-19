using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Voices;

public static class VoiceScripts
{
	public static List<ScriptedLine> All()
	{
		List<ScriptedLine> list = new List<ScriptedLine>();
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			string name = assembly.GetName().Name;
			if (name.StartsWith("Unity") || name.StartsWith("System") || name.StartsWith("mscorlib") || name.StartsWith("Mono."))
			{
				continue;
			}
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch
			{
				continue;
			}
			Type[] array = types;
			for (int j = 0; j < array.Length; j++)
			{
				MethodInfo[] methods = array[j].GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo in methods)
				{
					if (methodInfo.GetCustomAttributes(typeof(VoiceScriptAttribute), inherit: false).Length == 0 || methodInfo.GetParameters().Length != 0)
					{
						continue;
					}
					try
					{
						if (!(methodInfo.Invoke(null, null) is IEnumerable<ScriptedLine> enumerable))
						{
							continue;
						}
						foreach (ScriptedLine item in enumerable)
						{
							list.Add(item);
						}
					}
					catch (Exception exception)
					{
						Debug.LogException(exception);
					}
				}
			}
		}
		return list;
	}

	public static Dictionary<string, ScriptedLine> AllForHeroes(IEnumerable<string> heroIds)
	{
		Dictionary<string, ScriptedLine> dictionary = new Dictionary<string, ScriptedLine>();
		string bakeHeroId = VoiceCast.BakeHeroId;
		try
		{
			foreach (string heroId in heroIds)
			{
				VoiceCast.BakeHeroId = heroId;
				foreach (ScriptedLine item in All())
				{
					if (item.voice != null && !string.IsNullOrWhiteSpace(item.SpokenText) && !dictionary.ContainsKey(item.Key))
					{
						dictionary[item.Key] = item;
					}
				}
			}
			return dictionary;
		}
		finally
		{
			VoiceCast.BakeHeroId = bakeHeroId;
		}
	}
}
