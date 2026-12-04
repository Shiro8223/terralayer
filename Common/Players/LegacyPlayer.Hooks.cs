using System;
using Microsoft.Xna.Framework;
using Terralayer.Common.World;
using Terraria;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// 1.3: grappling hooks have a hold timer and a cooldown during a descent. A latched hook lets go after a few
	/// seconds, and you can't fire again until the cooldown runs out (shorter if you let go early). The Grappling node
	/// on the skill tree (Agility branch) lengthens the hold and shortens the cooldown.
	/// </summary>
	public partial class LegacyPlayer
	{
		/// <summary>Ticks the current grab has been latched.</summary>
		public int HookHeld;
		/// <summary>Ticks until a hook can be fired again, and what the cooldown started at (for the bar).</summary>
		public int HookCooldown, HookCooldownMax;

		public const int BaseHookHold = 3 * 60;
		public const int HookHoldPerLevel = 60;
		public const int BaseHookCooldown = 120;
		public const int HookCooldownPerLevel = 21; // 0.35 s

		private int GrappleLevel => Upgrades[(int)UpgradeType.GrappleMastery];

		/// <summary>How long a hook stays latched: 3 s, +1 s per Grappling level (7 s at max).</summary>
		public int HookHoldMax => BaseHookHold + HookHoldPerLevel * GrappleLevel;

		/// <summary>The cooldown after a full hold: 2 s, -0.35 s per Grappling level (0.6 s at max).</summary>
		public int HookCooldownFull => Math.Max(20, BaseHookCooldown - HookCooldownPerLevel * GrappleLevel);

		/// <summary>Hook rules only apply down in the Depths; the homestead stays free.</summary>
		private bool HookRulesApply => TerralayerWorld.Active && InRun;

		private bool AnyHookLatched()
		{
			foreach (Projectile proj in Main.ActiveProjectiles)
				if (proj.owner == Player.whoAmI && Main.projHook[proj.type] && proj.ai[0] == 2f)
					return true;
			return false;
		}

		/// <summary>Local player, every tick.</summary>
		private void UpdateHooks()
		{
			if (!HookRulesApply) {
				HookHeld = HookCooldown = 0;
				return;
			}
			if (HookCooldown > 0)
				HookCooldown--;

			if (AnyHookLatched()) {
				HookHeld++;
				if (HookHeld >= HookHoldMax) {
					Player.RemoveAllGrapplingHooks();
					CombatText.NewText(Player.Hitbox, new Color(150, 200, 255), Loc.T("Hook slips!"));
					StartHookCooldown();
				}
			}
			else if (HookHeld > 0) {
				StartHookCooldown();
			}
		}

		/// <summary>Letting go early earns a shorter cooldown (never under 35% of the full one).</summary>
		private void StartHookCooldown()
		{
			float used = Math.Clamp(HookHeld / (float)HookHoldMax, 0.35f, 1f);
			HookCooldown = HookCooldownMax = Math.Max(1, (int)(HookCooldownFull * used));
			HookHeld = 0;
		}

		/// <summary>No firing a hook (grapple key) while it's cooling down.</summary>
		public override void SetControls()
		{
			if (HookRulesApply && HookCooldown > 0) {
				Player.controlHook = false;
				Player.releaseHook = false;
			}
			// 1.3.4: Esc (the inventory key) closes a Terralayer screen or the map. Caught here, just before vanilla's own
			// inventory toggle in the same update, and marked as handled, so the inventory never flashes open.
			if (Player.whoAmI == Main.myPlayer && Player.controlInv && Player.releaseInventory
				&& ModContent.GetInstance<Systems.UISystem>().HandleEscape())
				Player.releaseInventory = false;
		}

		/// <summary>Nor by using the hook item itself from the hotbar.</summary>
		public override bool CanUseItem(Item item)
		{
			if (HookRulesApply && HookCooldown > 0 && item.shoot > 0 && Main.projHook[item.shoot])
				return false;
			return base.CanUseItem(item);
		}
	}
}
