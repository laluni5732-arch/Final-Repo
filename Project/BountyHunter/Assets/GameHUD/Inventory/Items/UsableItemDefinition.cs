using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// Base for items that run their own code when used from the hotbar (left click), such as key cards, gadgets
    /// or consumables with custom effects. Subclass it, override <see cref="Use"/>, and create an
    /// asset of your subclass.
    /// </summary>
    public abstract class UsableItemDefinition : ItemDefinition
    {
        /// <summary>
        /// Called when the player left-clicks with this item selected in the hotbar (after <see cref="UseTime"/>
        /// seconds of the use animation, if it has one).
        /// </summary>
        public abstract void Use(PlayerInventory user, ItemStack stack);

        /// <summary>Seconds the hands take to use it (the first-person use animation runs meanwhile). 0 = at once.</summary>
        public virtual float UseTime => 0f;

        /// <summary>Whether it can be used right now (a reason is shown if not).</summary>
        public virtual bool CanUse(PlayerInventory user, out string reason) { reason = null; return true; }
    }
}
