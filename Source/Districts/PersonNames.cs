using UnityEngine;

namespace Districts;

public static class PersonNames
{
	private static readonly string[] Male = new string[24]
	{
		"Marcus", "Dante", "Ivan", "Kenji", "Rafael", "Theo", "Malik", "Victor", "Jonah", "Elias",
		"Hector", "Arjun", "Mateo", "Silas", "Rocco", "Desmond", "Luka", "Omar", "Felix", "Corbin",
		"Andre", "Wes", "Nico", "Booker"
	};

	private static readonly string[] Female = new string[24]
	{
		"Nadia", "Rosa", "Mei", "Vera", "Ingrid", "Talia", "Imani", "Lucia", "Sasha", "Priya",
		"Noor", "Elena", "Quinn", "Hana", "Juno", "Marisol", "Ada", "Tess", "Yara", "Celeste",
		"Wren", "Dara", "Opal", "Freya"
	};

	private static readonly string[] Last = new string[26]
	{
		"Okafor", "Reyes", "Nakamura", "Kowalski", "Vance", "Moreau", "Haddad", "Lindqvist", "Ferreira", "Osei",
		"Castellano", "Brandt", "Petrov", "Sato", "Mbeki", "Delgado", "Novak", "Hollis", "Aziz", "Quill",
		"Marsh", "Valdez", "Kaur", "Thorne", "Ibarra", "Wolfe"
	};

	public static string First(int seed, bool female)
	{
		string[] array = (female ? Female : Male);
		return array[Mathf.Abs(seed * 7 + 3) % array.Length];
	}

	public static string Full(int seed, bool female)
	{
		return First(seed, female) + " " + Last[Mathf.Abs(seed * 13 + 5) % Last.Length];
	}
}
