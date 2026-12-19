namespace GameHUD;

public abstract class UsableItemDefinition : ItemDefinition
{
	public virtual float UseTime => 0f;

	public abstract void Use(PlayerInventory user, ItemStack stack);

	public virtual bool CanUse(PlayerInventory user, out string reason)
	{
		reason = null;
		return true;
	}
}
