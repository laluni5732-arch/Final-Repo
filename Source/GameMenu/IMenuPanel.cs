namespace GameMenu;

public interface IMenuPanel
{
	bool IsOpen { get; }

	void Open();

	void Close();
}
