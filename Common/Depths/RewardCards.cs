using System;
using System.Collections.Generic;
using System.Linq;
using Terralayer.Common.Items;
using Terralayer.Content.Items;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// What a room-clear card can be. Each belongs to a rarity: Common cards are restoration (the only way life and
	/// ability charge come back in the Depths), Uncommon are refining and small supplies, Rare bring new gear, Epic
	/// include the Mystery Cache, and Legendary are the rare jackpots.
	/// </summary>
	public enum CardType : byte
	{
		// Common: restoration
		Mend, Recharge, CatchBreath, Bandage, Clarity, Rations, SparePotion, Tonic,
		// Uncommon
		Refine, Reforge, Boon, CoinPurse, Satchel, FullRestore, Charm,
		// Rare
		Arsenal, TwinBoon, RuneStone, Armory, Trinket, DoubleRefine,
		// Epic
		Mystery, AscendantRune, Triumph, Masterwork, GildedArsenal,
		// Legendary
		Ascension, LineBlessing, LegendaryRune,
		// 1.3.3 (appended so earlier values stay put): Hone is Epic, Exalt Legendary
		Hone, Exalt,
		Count
	}

	public record CardInfo(string NameText, Rarity Rarity, Func<int> Icon)
	{
		public string Name => Loc.T(NameText);
	}

	/// <summary>One rolled card. Item and Boon hold whatever the card was rolled with (a weapon, an accessory, a boon).</summary>
	public struct RewardCard
	{
		public CardType Type;
		public BoonStat Boon;
		public int Item;
		public Rarity ItemRarity;
		/// <summary>
		/// 1.3.4.1: the carried weapon a weapon card (Refine, Double Refine, Masterwork, Ascension, Hone, Exalt, Reforge)
		/// works on, picked at random from the inventory when the card is rolled, and its type. It used to be the class
		/// weapon (or, for Reforge, whatever you held), so no other weapon ever got these upgrades, and switching weapons
		/// while choosing changed the card.
		/// </summary>
		public Terraria.Item Weapon;
		public int WeaponType;
	}

	public static class RewardCards
	{
		private static readonly CardInfo[] Infos = {
			new(Loc.N("Mend"), Rarity.Common, () => ItemID.Heart),
			new(Loc.N("Recharge"), Rarity.Common, () => ItemID.FallenStar),
			new(Loc.N("Catch Your Breath"), Rarity.Common, () => ItemID.BottledWater),
			new(Loc.N("Bandage"), Rarity.Common, () => ItemID.AdhesiveBandage),
			new(Loc.N("Clarity"), Rarity.Common, () => ItemID.Star),
			new(Loc.N("Field Rations"), Rarity.Common, () => ItemID.CookedFish),
			new(Loc.N("Spare Potion"), Rarity.Common, () => ItemID.LesserHealingPotion),
			new(Loc.N("Ironskin Tonic"), Rarity.Common, () => ItemID.IronskinPotion),

			new(Loc.N("Refine"), Rarity.Uncommon, () => ItemID.IronAnvil),
			new(Loc.N("Reforge"), Rarity.Uncommon, () => ItemID.IronHammer),
			new(Loc.N("Boon"), Rarity.Uncommon, () => ItemID.StarinaBottle),
			new(Loc.N("Coin Purse"), Rarity.Uncommon, () => ItemID.GoldCoin),
			new(Loc.N("Potion Satchel"), Rarity.Uncommon, () => ItemID.RegenerationPotion),
			new(Loc.N("Full Restore"), Rarity.Uncommon, () => ItemID.LifeFruit),
			new(Loc.N("Charm"), Rarity.Uncommon, () => ItemID.Aglet),

			new(Loc.N("Arsenal"), Rarity.Rare, () => ItemID.WeaponRack),
			new(Loc.N("Twin Boon"), Rarity.Rare, () => ItemID.StarinaBottle),
			new(Loc.N("Rune Stone"), Rarity.Rare, () => ModContent.ItemType<EmberRune>()),
			new(Loc.N("Armory"), Rarity.Rare, () => ItemID.IronChainmail),
			new(Loc.N("Trinket"), Rarity.Rare, () => ItemID.HermesBoots),
			new(Loc.N("Double Refine"), Rarity.Rare, () => ItemID.MythrilAnvil),

			new(Loc.N("Mystery Cache"), Rarity.Epic, () => ItemID.WoodenCrate),
			new(Loc.N("Ascendant Rune"), Rarity.Epic, () => ModContent.ItemType<StarfallRune>()),
			new(Loc.N("Triumph"), Rarity.Epic, () => ItemID.FallenStar),
			new(Loc.N("Masterwork"), Rarity.Epic, () => ItemID.AdamantiteForge),
			new(Loc.N("Gilded Arsenal"), Rarity.Epic, () => ItemID.GoldBar),

			new(Loc.N("Ascension"), Rarity.Legendary, () => ItemID.LifeCrystal),
			new(Loc.N("Blessing of the Line"), Rarity.Legendary, () => ItemID.SoulofLight),
			new(Loc.N("Legendary Rune"), Rarity.Legendary, () => ModContent.ItemType<QuakeRune>()),

			new(Loc.N("Hone"), Rarity.Epic, () => ItemID.SharpeningStation),
			new(Loc.N("Exalt"), Rarity.Legendary, () => ItemID.LunarBar),
		};

		/// <summary>
		/// 1.3.3: cards that do the same kind of thing share a family, and one offer never holds two of a family (no
		/// Refine beside a Double Refine, no Hone beside an Exalt). 0: a family of its own.
		/// </summary>
		public static int Family(CardType t) => t switch {
			CardType.Refine or CardType.DoubleRefine or CardType.Masterwork or CardType.Ascension => 1,
			CardType.Boon or CardType.TwinBoon or CardType.Triumph or CardType.LineBlessing => 2,
			CardType.RuneStone or CardType.AscendantRune or CardType.LegendaryRune => 3,
			CardType.Arsenal or CardType.GildedArsenal => 4,
			CardType.Charm or CardType.Trinket => 5,
			CardType.Hone or CardType.Exalt => 6,
			CardType.SparePotion or CardType.Satchel => 7,
			_ => 0
		};

		public static CardInfo Get(CardType t) => Infos[(int)t];

		public static IEnumerable<CardType> OfRarity(Rarity r) =>
			Enumerable.Range(0, (int)CardType.Count).Select(i => (CardType)i).Where(t => Get(t).Rarity == r);

		/// <summary>
		/// Rarity for a free card slot. 1.3: Common 12%, Uncommon 43%, Rare 30%, Epic 12%, Legendary 3% (was 35/33/21/9/2,
		/// which, with a guaranteed restoration card on top, made most offers grey).
		/// </summary>
		public static Rarity RollRarity(Random rng)
		{
			double r = rng.NextDouble();
			return r switch {
				< 0.12 => Rarity.Common,
				< 0.55 => Rarity.Uncommon,
				< 0.85 => Rarity.Rare,
				< 0.97 => Rarity.Epic,
				_ => Rarity.Legendary
			};
		}

		/// <summary>Cards whose main effect is restoring life.</summary>
		public static bool IsHealing(CardType t) => t is CardType.Mend or CardType.CatchBreath or CardType.Bandage or CardType.SparePotion;

		public static bool IsRestoration(CardType t) => Get(t).Rarity == Rarity.Common || t == CardType.FullRestore;
	}
}
