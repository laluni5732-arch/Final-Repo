using System;
using System.Collections.Generic;

namespace Districts;

[Serializable]
public class DistrictSaveData
{
	public List<string> houses = new List<string>();

	public string hotel = "";

	public int hotelRoom;

	public string home = "";

	public List<StorageSave> storages = new List<StorageSave>();
}
