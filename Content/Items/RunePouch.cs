using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Items
{
	/// <summary>A sealed bag from the Runeweaver: right-click it to find out which rune, of which rarity and odds, is inside.</summary>
	public class RunePouch : ModItem
	{
		public override string Texture => $"Terraria/Images/Item_{ItemID.GoodieBag}";

		public const long Price = 5 * Coins.Gold;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = Item.CommonMaxStack;
			Item.rare = ItemRarityID.LightPurple;
			Item.value = 0;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Open", Loc.T("Right-click to open: one random rune, weapon or armor, of any rarity and any odds")) { OverrideColor = new Color(220, 180, 255) });
		}

		public override bool CanRightClick() => true;

		public override void RightClick(Player player)
		{
			var rng = new Random(Main.rand.Next());
			Item rune = Loot.RollRune(0, rng);
			int chance = rune.ModItem is RuneItem r ? r.Chance : rune.ModItem is ArmorRuneItem a ? a.Chance : 0;
			Rarity rarity = RuneMerger.RarityOf(rune) ?? Rarity.Common;
			player.QuickSpawnItem(player.GetSource_OpenItem(Type), rune);
			SoundEngine.PlaySound(SoundID.Item29, player.Center);
			CombatText.NewText(player.Hitbox, RarityDefs.Color(rarity), $"{RarityDefs.Name(rarity)} {rune.Name}! ({chance}%)", true);
		}
	}

	/// <summary>
	/// The Runeweaver's travelling stock: six random runes, each of a random rarity with random odds. 1.3.4: each comes
	/// in a limited quantity of 1-6 (see Quantity). The stock changes every time you come back from a descent (or an
	/// heir falls).
	/// </summary>
	public static class RuneStock
	{
		public const int Size = 6;
		/// <summary>1.3.6: Sigils on the shelf after the runes.</summary>
		public const int SigilSize = 2;

		public static List<Item> Generate(int seed)
		{
			var rng = new Random(seed);
			var list = new List<Item>();
			for (int i = 0; i < Size; i++) {
				Rarity rarity = RarityDefs.Roll(rng.NextDouble() < 0.35 ? 1 : 0, rng);
				Item rune = Loot.RuneOfRarity(rarity, rng);
				int chance = rune.ModItem is RuneItem r ? r.Chance : rune.ModItem is ArmorRuneItem a ? a.Chance : 50;
				long price = (long)(PriceFor(rarity) * (0.6 + chance / 100.0));
				rune.shopCustomPrice = (int)(price / (10 * Coins.Silver) * (10 * Coins.Silver)); // to the nearest 10 silver
				list.Add(rune);
			}
			// 1.3.6: Sigils too (they have no odds, so a flat price a little above a rune's).
			for (int i = 0; i < SigilSize; i++) {
				Rarity rarity = RarityDefs.Roll(rng.NextDouble() < 0.35 ? 1 : 0, rng);
				Item sigil = Loot.RollSigil(rarity, rng);
				sigil.shopCustomPrice = (int)(PriceFor(rarity) * 6 / 5);
				list.Add(sigil);
			}
			return list;
		}

		/// <summary>How many of stock entry <paramref name="index"/> the Runeweaver has: 1-6, fixed for this stock.</summary>
		public static int Quantity(int seed, int index) => new Random(unchecked(seed * 31 + index * 7919 + 17)).Next(1, 7);

		public static long PriceFor(Rarity r) => r switch {
			Rarity.Common => 3 * Coins.Gold,
			Rarity.Uncommon => 7 * Coins.Gold,
			Rarity.Rare => 15 * Coins.Gold,
			Rarity.Epic => 30 * Coins.Gold,
			_ => 60 * Coins.Gold
		};

		/// <summary>Do two rune items match exactly (type, rarity, odds)?</summary>
		public static bool Same(Item a, Item b) =>
			a.type == b.type && (a.ModItem, b.ModItem) switch {
				(RuneItem x, RuneItem y) => x.Rarity == y.Rarity && x.Chance == y.Chance,
				(ArmorRuneItem x, ArmorRuneItem y) => x.Rarity == y.Rarity && x.Chance == y.Chance,
				(SigilItem x, SigilItem y) => x.Rarity == y.Rarity,
				_ => false
			};
	}
}
