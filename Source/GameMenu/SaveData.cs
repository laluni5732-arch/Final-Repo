using System;
using System.Collections.Generic;
using Devices;
using Districts;
using Progression;
using Story;
using UnityEngine;
using Vehicles;

namespace GameMenu;

[Serializable]
public class SaveData
{
	public int version = 1;

	public string scene;

	public long savedAt;

	public float playSeconds;

	public Vector3 position;

	public float yaw;

	public float health = -1f;

	public bool flashlight;

	public int selectedSlot;

	public List<SaveSlot> hotbar = new List<SaveSlot>();

	public List<SaveSlot> main = new List<SaveSlot>();

	public List<SaveSlot> backpacks = new List<SaveSlot>();

	public List<SaveSlot> trinkets = new List<SaveSlot>();

	public string account;

	public string trackedBounty;

	public string character;

	public ProgressData progress;

	public List<OwnedCarData> cars = new List<OwnedCarData>();

	public DistrictSaveData districts;

	public ContactsSaveData contacts;

	public StorySaveData story;

	public DateTime SavedAt => new DateTime(savedAt);
}
