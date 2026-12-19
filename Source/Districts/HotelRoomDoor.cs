using CyberpunkCity;
using GameHUD;

namespace Districts;

public class HotelRoomDoor : CityInteractable
{
	public HotelTower tower;

	public int room;

	private bool Mine
	{
		get
		{
			if (tower != null)
			{
				return tower.MyRoom == room;
			}
			return false;
		}
	}

	public override string Prompt
	{
		get
		{
			if (tower == null)
			{
				return "Locked";
			}
			if (Mine)
			{
				return $"Room {room}: your room (walk up to open)";
			}
			int myRoom = tower.MyRoom;
			if (myRoom != 0)
			{
				return $"Room {room}: not yours (you're in {myRoom}, floor {HotelTower.FloorOf(myRoom)})";
			}
			return $"Room {room}: guests only (book at the front desk)";
		}
	}

	public override void Interact()
	{
		if (!(tower == null) && !Mine)
		{
			HUDAudio.Play(HUDAudio.Deny);
			int myRoom = tower.MyRoom;
			HUDMessages.Show((myRoom != 0) ? $"Wrong door. Your room is {myRoom}, on floor {HotelTower.FloorOf(myRoom)}: its door is lit green." : "Locked. Book a room with the front desk clerk.", HUDTheme.Hot);
		}
	}
}
