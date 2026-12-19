using System;
using System.Collections.Generic;

namespace Progression;

[Serializable]
public class ProgressData
{
	public int level = 1;

	public long xp;

	public int skillPoints;

	public List<NamedInt> ranks = new List<NamedInt>();

	public List<string> abilities = new List<string>();

	public string selectedAbility;

	public List<NamedDouble> stats = new List<NamedDouble>();

	public List<NamedInt> featTiers = new List<NamedInt>();

	public List<string> discovered = new List<string>();
}
