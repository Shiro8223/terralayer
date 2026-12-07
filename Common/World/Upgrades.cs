using System;
using Terralayer.Common.Utilities;
using Terraria.ID;

namespace Terralayer.Common.World
{
	public enum UpgradeType
	{
		Might,
		ForgeMastery,
		Vitality,
		Bulwark,
		Fleetfoot,
		RuneAffinity,
		Arcana,
		FieldKit,
		SecondWind,
		Scouting,
		TollRelief,
		Fortune,
		AncestralBlessing,
		ChargeMastery,
		LegacyOfKings,
		GrappleMastery, // 1.3: hook hold time and cooldown
		RuneVault,      // 1.3.5: Rune Vault capacity
		Count
	}

	/// <summary>
	/// A skill-tree node. <paramref name="Parent"/> must have at least one level before this node can be bought
	/// (-1 = branch root). Col/Row place it on the tree; Icon is the vanilla item drawn on the node. Shift nudges it
	/// sideways by part of a column (1.3.5: two nodes sharing a parent and a row).
	/// </summary>
	public record UpgradeInfo(string NameText, string DescriptionText, int MaxLevel, long BaseCost, double Growth, string Structure,
		int Parent, int Col, int Row, int Icon, float Shift = 0f)
	{
		public string Name => Loc.T(NameText);
		public string Description => Loc.T(DescriptionText);
	}

	/// <summary>Permanent, per-character upgrades bought at the Estate. Each needs its building to exist first.</summary>
	public static class Upgrades
	{
		private static readonly UpgradeInfo[] Infos = {
			new(Loc.N("Might"), Loc.N("+5% damage per level"), 10, 3 * Coins.Gold, 1.45, Loc.N("Smithy"), -1, 0, 0, ItemID.WarriorEmblem),
			new(Loc.N("Forge Mastery"), Loc.N("Heirs start with +1 weapon refinement per level"), 4, 8 * Coins.Gold, 2.0, Loc.N("Smithy"), (int)UpgradeType.Might, 0, 1, ItemID.IronAnvil),
			new(Loc.N("Vitality"), Loc.N("+15 max life per level"), 10, 3 * Coins.Gold, 1.45, Loc.N("Yard"), -1, 1, 0, ItemID.LifeCrystal),
			new(Loc.N("Bulwark"), Loc.N("+2 defense per level"), 8, 4 * Coins.Gold, 1.5, Loc.N("Yard"), (int)UpgradeType.Vitality, 1, 1, ItemID.CobaltShield),
			new(Loc.N("Fleetfoot"), Loc.N("+4% movement speed per level"), 5, 4 * Coins.Gold, 1.6, Loc.N("Yard"), -1, 2, 0, ItemID.HermesBoots),
			new(Loc.N("Rune Affinity"), Loc.N("+25% chance per level that an heir starts with a rune"), 4, 10 * Coins.Gold, 1.8, Loc.N("Sanctum"), (int)UpgradeType.Arcana, 3, 1, ItemID.SpellTome),
			new(Loc.N("Arcana"), Loc.N("+20 max mana per level"), 8, 4 * Coins.Gold, 1.5, Loc.N("Sanctum"), -1, 3, 0, ItemID.ManaCrystal),
			new(Loc.N("Field Kit"), Loc.N("+2 healing potions at the start of every descent per level"), 3, 12 * Coins.Gold, 2.0, Loc.N("Infirmary"), (int)UpgradeType.GrappleMastery, 2, 2, ItemID.HealingPotion),
			new(Loc.N("Second Wind"), Loc.N("Once per descent, survive a killing blow with 30% life"), 1, 60 * Coins.Gold, 1.0, Loc.N("Infirmary"), (int)UpgradeType.Bulwark, 1, 2, ItemID.AnkhCharm),
			new(Loc.N("Scouting"), Loc.N("The map shows what kind of room lies behind every rift"), 1, 40 * Coins.Gold, 1.0, Loc.N("Tower"), (int)UpgradeType.TollRelief, 4, 2, ItemID.Compass),
			new(Loc.N("Toll Relief"), Loc.N("The Gatekeeper takes 8% less per level"), 5, 20 * Coins.Gold, 1.6, Loc.N("Treasury"), (int)UpgradeType.Fortune, 4, 1, ItemID.PiggyBank),
			new(Loc.N("Fortune"), Loc.N("+8% gold found per level"), 10, 10 * Coins.Gold, 1.45, Loc.N("Treasury"), -1, 4, 0, ItemID.GoldCoin),
			new(Loc.N("Ancestral Blessing"), Loc.N("Every descent starts with a random Boon"), 1, 90 * Coins.Gold, 1.0, Loc.N("Reliquary"), (int)UpgradeType.RuneAffinity, 3, 2, ItemID.StarinaBottle, -0.42f),
			new(Loc.N("Charge Mastery"), Loc.N("+15% ability charge rate per level"), 5, 25 * Coins.Gold, 1.6, Loc.N("Keep"), (int)UpgradeType.FieldKit, 2, 3, ItemID.FallenStar),
			new(Loc.N("Legacy of Kings"), Loc.N("+5% damage and +5% max life per level"), 3, 120 * Coins.Gold, 1.8, Loc.N("Keep"), (int)UpgradeType.ForgeMastery, 0, 2, ItemID.GoldCrown),
			new(Loc.N("Grappling"), Loc.N("Hooks hold 1s longer and cool down 0.35s faster per level (base: 3s hold, 2s cooldown in the Depths)"), 4, 5 * Coins.Gold, 1.6, Loc.N("Yard"), (int)UpgradeType.Fleetfoot, 2, 1, ItemID.GrapplingHook),
			new(Loc.N("Rune Vault"), Loc.N("+6 Rune Vault capacity per level (it holds 10 to start). Runes in the vault, at the Runeforge, survive every heir"), 5, 15 * Coins.Gold, 1.7, Loc.N("Sanctum"), (int)UpgradeType.RuneAffinity, 3, 2, ItemID.Safe, 0.42f),
		};

		public static UpgradeInfo Get(UpgradeType t) => Infos[(int)t];

		public static readonly string[] Branches = { Loc.N("Might"), Loc.N("Survival"), Loc.N("Agility"), Loc.N("Arcane"), Loc.N("Fortune") };

		public static long CostFor(UpgradeType t, int level)
		{
			UpgradeInfo info = Get(t);
			return (long)Math.Round(info.BaseCost * Math.Pow(info.Growth, level) / Coins.Silver) * Coins.Silver;
		}
	}
}
