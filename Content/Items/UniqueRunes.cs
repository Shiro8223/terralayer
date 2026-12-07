using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.4: a unique rune. It only fits a Legendary capstone's Signature socket: right-click it with a capstone in your
	/// pack to set it there (a rune already in the socket comes back out). No odds, no gold.
	/// </summary>
	public abstract class UniqueRuneItem : ModItem
	{
		public abstract UniqueRune Kind { get; }

		public override string Texture => $"Terralayer/Assets/Runes/Unique/{Kind}";

		private bool set;

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.buyPrice(gold: 5);
			Item.rare = ItemRarityID.Orange;
		}

		public static int TypeFor(UniqueRune u) => u == UniqueRune.Dogmere ? ModContent.ItemType<DogmereRune>() : ModContent.ItemType<BluefireRune>();

		public override bool CanRightClick() => true;

		/// <summary>The capstone it goes in: the held one if it's a capstone, else the first with an empty socket, else the first.</summary>
		public static int CapstoneSlot(Player p)
		{
			if (RefinedWeapon.Of(p.inventory[p.selectedItem]) is { Capstone: true })
				return p.selectedItem;
			int any = -1;
			for (int i = 0; i < Main.InventorySlotsTotal; i++) {
				if (RefinedWeapon.Of(p.inventory[i]) is not { Capstone: true } r)
					continue;
				if (r.Signature == UniqueRune.None)
					return i;
				if (any < 0)
					any = i;
			}
			return any;
		}

		public override void RightClick(Player player)
		{
			set = false;
			int slot = CapstoneSlot(player);
			if (slot < 0) {
				Main.NewText(Loc.T("You carry no Legendary capstone to set it in."), new Color(255, 150, 120));
				return;
			}
			var r = RefinedWeapon.Of(player.inventory[slot]);
			if (r.Signature == Kind) {
				Main.NewText(Loc.T("That Signature socket already holds {0}.", UniqueRuneDefs.Name(Kind)), new Color(255, 150, 120));
				return;
			}
			if (r.Signature != UniqueRune.None)
				player.QuickSpawnItem(player.GetSource_Misc("TerralayerSignature"), TypeFor(r.Signature));
			r.Signature = Kind;
			set = true;
			if (Main.netMode == NetmodeID.MultiplayerClient)
				NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, PlayerItemSlotID.Inventory0 + slot);
			SoundEngine.PlaySound(SoundID.Item29);
			CombatText.NewText(player.Hitbox, UniqueRuneDefs.Color(Kind), Loc.T("Signature: {0}", UniqueRuneDefs.Name(Kind)), true);
		}

		public override bool ConsumeItem(Player player) => set;

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Unique", Loc.T("Unique rune")) { OverrideColor = new Color(255, 175, 40) });
			tooltips.Add(new TooltipLine(Mod, "Effect", UniqueRuneDefs.Summary(Kind)) { OverrideColor = UniqueRuneDefs.Color(Kind) });
			tooltips.Add(new TooltipLine(Mod, "How", Loc.T("Only fits a Legendary capstone's Signature socket. Right-click with a capstone in your pack to set it")) { OverrideColor = new Color(200, 190, 230) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die. The Rune Vault at the Runeforge keeps it through any death")) { OverrideColor = new Color(150, 150, 170) });
		}
	}

	public class DogmereRune : UniqueRuneItem { public override UniqueRune Kind => UniqueRune.Dogmere; }
	public class BluefireRune : UniqueRuneItem { public override UniqueRune Kind => UniqueRune.Bluefire; }
}
