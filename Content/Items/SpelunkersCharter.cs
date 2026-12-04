using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.3.3: the deed to the family's mining rights. Sold now and then by the Peddler in the Depths (never once the
	/// family has the class); using it unlocks the Spelunker class, so future heirs may be Spelunkers.
	/// </summary>
	public class SpelunkersCharter : ModItem
	{
		public const string KitKey = "Spelunker";

		/// <summary>20 gold plus 5 per floor: a tier-2 class's price, for a class you can't get any other way.</summary>
		public static int PriceGold(int floor) => 20 + 5 * floor;

		public override string Texture => "Terralayer/Assets/SpelunkersCharter";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.useTime = Item.useAnimation = 30;
			Item.consumable = true;
			Item.rare = ItemRarityID.Orange;
			Item.value = 0;
		}

		public override bool CanUseItem(Player player)
		{
			if (!TerralayerWorld.Active)
				return false;
			var lp = player.GetModPlayer<LegacyPlayer>();
			if (lp.UnlockedKits.Contains(KitKey)) {
				if (player.whoAmI == Main.myPlayer)
					Main.NewText(Loc.T("Your family already holds the Spelunker's charter."), Color.Gray);
				return false;
			}
			return true;
		}

		public override bool? UseItem(Player player)
		{
			if (player.whoAmI != Main.myPlayer)
				return true;
			var lp = player.GetModPlayer<LegacyPlayer>();
			lp.UnlockedKits.Add(KitKey);
			SoundEngine.PlaySound(SoundID.Item37, player.Center);
			SoundEngine.PlaySound(SoundID.Coins, player.Center);
			Main.NewText(Loc.T("The Spelunker class is unlocked! Future heirs may be Spelunkers: mining tools as weapons, and an eye for gold."), ClassDefs.Get(HeirClass.Spelunker).Color);
			return true;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip"));
			bool have = Main.LocalPlayer?.GetModPlayer<LegacyPlayer>().UnlockedKits.Contains(KitKey) == true;
			var gold = ClassDefs.Get(HeirClass.Spelunker).Color;
			tooltips.Add(new TooltipLine(Mod, "Use", have ? Loc.T("Your family already holds this charter") : Loc.T("Use to unlock the Spelunker class for your family")) { OverrideColor = have ? Color.Gray : gold });
			tooltips.Add(new TooltipLine(Mod, "What", Loc.T("Spelunkers fight with picks, drills and hammers, find 25% more gold, and can call a Gold Rush")) { OverrideColor = new Color(190, 190, 205) });
		}
	}
}
