using System.Collections;
using Bounties;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// A blink: a flash, and the boss is somewhere else: beside or behind the hunter, ready to strike. Moves through
    /// the character controller in short hops, so it never ends up inside a wall.
    /// </summary>
    [CreateAssetMenu(menuName = "Bounties/Abilities/Blink Dash", fileName = "BlinkDash", order = 17)]
    public class BlinkDashAbility : BountyAbility
    {
        [Header("Blink Dash")]
        public float windUp = 0.3f;
        public float distance = 7f;
        public float dashTime = 0.18f;
        public float strikeRange = 2.4f;
        public float damage = 16f;
        public float knockback = 7f;

        public override IEnumerator Use(BountyTarget self)
        {
            self.Announce(abilityName);
            self.Rig.Play(BountyRig.Move.Crouch, windUp + dashTime + 0.5f, 0.4f);
            for (float t = 0f; t < windUp; t += Time.deltaTime)
            {
                self.FacePlayer(720f);
                self.AddGlow(color * (t / windUp) * 2f);
                yield return null;
            }
            // Beside the hunter (left or right), a little behind if there's the room.
            var to = self.PlayerPosition - self.transform.position;
            to.y = 0f;
            var side = Vector3.Cross(Vector3.up, to.sqrMagnitude > 0.01f ? to.normalized : self.transform.forward) * (Random.value < 0.5f ? -1f : 1f);
            var goal = self.PlayerPosition + side * 2.6f + (to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero) * 1.2f;
            var path = goal - self.transform.position;
            path.y = 0f;
            if (path.magnitude > distance) path = path.normalized * distance;
            BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.2f);
            BountyFX.Sound(BountyFX.Whoosh, self.ChestPosition, 0.9f, 1.4f);
            const int hops = 6;
            for (int i = 0; i < hops; i++)
            {
                self.MoveBy(path / hops);
                self.AddGlow(color * 3f);
                yield return new WaitForSeconds(dashTime / hops);
            }
            BountyFX.Flash(self.ChestPosition, color, 6f, 6f, 0.2f);
            self.FacePlayer(5000f);
            if (Vector3.Distance(self.transform.position, self.PlayerPosition) <= strikeRange)
            {
                self.Rig.Play(BountyRig.Move.Swipe, 0.5f, 0.45f);
                yield return new WaitForSeconds(0.2f);
                if (Vector3.Distance(self.transform.position, self.PlayerPosition) <= strikeRange + 0.4f)
                {
                    var push = self.PlayerPosition - self.transform.position;
                    push.y = 0f;
                    self.DamagePlayer(damage, push.normalized * knockback + Vector3.up * 2f);
                    BountyFX.Sound(BountyFX.Thud, self.PlayerChest, 0.9f, 1.2f);
                }
                yield return new WaitForSeconds(0.3f);
            }
            else yield return new WaitForSeconds(0.25f);
        }
    }
}
