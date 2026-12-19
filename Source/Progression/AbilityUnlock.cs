using System;
using Characters;

namespace Progression;

public sealed class AbilityUnlock
{
	public string id;

	public int cost;

	public int level;

	public string source;

	public CharacterDefinition signatureOf;

	internal Func<CharacterAbility> make;

	private CharacterAbility _ability;

	public CharacterAbility Ability
	{
		get
		{
			if (!(_ability != null))
			{
				return _ability = make?.Invoke();
			}
			return _ability;
		}
	}
}
