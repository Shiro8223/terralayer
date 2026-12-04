using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.3.2: a splinter of a rift. Anyone can use one to travel to an explored room, like a slow, fragile, one-shot
	/// Rift Jump: it takes a 1.5 second channel that a hit breaks, it won't open from a sealed room, it only reaches
	/// rooms that have been cleared, and it gives no speed surge. A Riftwalker (anyone with Rift Jump) is attuned to
	/// them instead: a Wayshard restores 50 ability charge, a free jump. Found now and then in chests and at the Peddler.
	/// </summary>
	public class Wayshard : ModItem
	{
		public const int ChannelTicks = 90;
		public const float AttunedCharge = 50f;

		public override string Texture => "Terralayer/Assets/Wayshard";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 20;
			Item.height = 26;
			Item.maxStack = Item.CommonMaxStack; // 1.3.4: no carry limit (it was 3)
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = Item.useAnimation = 30;
			Item.UseSound = SoundID.Item8;
			Item.rare = ItemRarityID.LightRed;
			Item.value = 0;
		}

		/// <summary>The work happens in LegacyPlayer: the shard is only spent once a jump (or attunement) actually lands.</summary>
		public override bool CanUseItem(Player player) =>
			TerralayerWorld.Active && player.whoAmI == Main.myPlayer && player.GetModPlayer<LegacyPlayer>().TryUseWayshard();

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip"));
			var lp = Main.LocalPlayer?.GetModPlayer<LegacyPlayer>();
			bool attuned = lp != null && lp.AbilityClass == HeirClass.Riftwalker;
			var riftColor = ClassDefs.Get(HeirClass.Riftwalker).Color;
			if (attuned) {
				tooltips.Add(new TooltipLine(Mod, "Attuned", Loc.T("Attuned: restores {0} ability charge (a free Rift Jump)", (int)AttunedCharge)) { OverrideColor = riftColor });
				tooltips.Add(new TooltipLine(Mod, "Other", Loc.T("Other heirs channel these to travel to a cleared room")) { OverrideColor = new Color(160, 160, 180) });
			}
			else {
				tooltips.Add(new TooltipLine(Mod, "Use", Loc.T("Use in the Depths to choose an explored, cleared room on the map, then channel for 1.5 seconds to step through")) { OverrideColor = riftColor });
				tooltips.Add(new TooltipLine(Mod, "Limits", Loc.T("Won't open while your room is sealed; taking damage breaks the channel (the shard isn't spent)")) { OverrideColor = new Color(170, 170, 190) });
			}
			tooltips.Add(new TooltipLine(Mod, "Single", Loc.T("Single use")) { OverrideColor = new Color(140, 140, 160) });
		}
	}
}
