using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.4, Heart of the Wall: the extra accessory slot a Demon Heart opens for one heir. A Terralayer world is a Normal
	/// world, where vanilla won't let the Demon Heart be used or show its slot, so this slot is Terralayer's own: open
	/// while <see cref="LegacyPlayer.DemonHeart"/> is set, which dies with the heir (Wipe clears the flag and the slot).
	/// </summary>
	public class DemonHeartSlot : ModAccessorySlot
	{
		public override bool IsEnabled() => TerralayerWorld.Active && Player.GetModPlayer<LegacyPlayer>().DemonHeart;

		public override bool IsHidden() => !IsEnabled();

		public override void OnMouseHover(AccessorySlotType context)
		{
			if (context == AccessorySlotType.FunctionalSlot)
				Main.hoverItemName = Loc.T("Demon Heart slot: this heir's extra accessory");
		}

		/// <summary>What's in the local player's Demon Heart slot (air when it's closed).</summary>
		public static Item Worn(Player player)
		{
			if (player.whoAmI != Main.myPlayer || !player.GetModPlayer<LegacyPlayer>().DemonHeart)
				return null;
			return ModContent.GetInstance<DemonHeartSlot>().FunctionalItem;
		}
	}

	/// <summary>1.4: the vanilla Demon Heart, eaten with a right-click in a Terralayer world.</summary>
	public class DemonHeartUse : GlobalItem
	{
		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.type == ItemID.DemonHeart;

		public override bool CanRightClick(Item item) => TerralayerWorld.Active && !Main.LocalPlayer.GetModPlayer<LegacyPlayer>().DemonHeart;

		public override void RightClick(Item item, Player player)
		{
			var lp = player.GetModPlayer<LegacyPlayer>();
			lp.DemonHeart = true;
			SoundEngine.PlaySound(SoundID.Item4, player.Center);
			for (int i = 0; i < 30; i++)
				Dust.NewDustDirect(player.position, player.width, player.height, DustID.Blood, 0f, -2f, 0, default, 1.4f);
			Main.NewText(Loc.T("The Demon Heart beats with yours. {0} has an extra accessory slot (for this heir only).", player.name), new Color(255, 80, 120));
		}

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (!TerralayerWorld.Active)
				return;
			tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip"));
			bool has = Main.LocalPlayer.GetModPlayer<LegacyPlayer>().DemonHeart;
			tooltips.Add(new TooltipLine(Mod, "DemonHeart", has
				? Loc.T("This heir already carries a Demon Heart's slot.")
				: Loc.T("Right-click to eat: one extra accessory slot for this heir. Lost on death, like everything else.")) { OverrideColor = new Color(255, 120, 150) });
		}
	}
}
