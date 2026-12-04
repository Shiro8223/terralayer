using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Heirs
{
	public enum HeirTrait
	{
		// Boons
		Swift, Sturdy, Lucky, Featherweight, Bloodthirsty, NightEyes, QuickHands, EagleEye,
		TreasureSense, DangerSense, Gilled, CloudStep, WallCrawler, Magnetic, ThickSkin,
		// Burdens (pay out bonus gold)
		GlassBones, Myopic, Hemophiliac, Brittle, WeakArms, Clumsy, Heavy, FrailMind, CursedPurse, Sluggish,
		Count
	}

	/// <summary>GoldBonus is extra gold found, as a fraction. Burdens are worth taking for the gold.</summary>
	public record TraitInfo(string NameText, string DescriptionText, float GoldBonus)
	{
		public string Name => Loc.T(NameText);
		public string Description => Loc.T(DescriptionText);
		public bool Positive => GoldBonus <= 0f;
	}

	public static class TraitDefs
	{
		private static readonly TraitInfo[] Infos = {
			new(Loc.N("Swift"), Loc.N("+25% movement speed"), 0f),
			new(Loc.N("Sturdy"), Loc.N("+8 defense"), 0f),
			new(Loc.N("Lucky"), Loc.N("+0.3 luck: better loot rolls and crits"), 0f),
			new(Loc.N("Featherweight"), Loc.N("Innate Lucky Horseshoe: no fall damage"), 0f),
			new(Loc.N("Bloodthirsty"), Loc.N("Heal 5 life whenever you slay a foe"), 0f),
			new(Loc.N("Night Eyes"), Loc.N("You give off a soft light"), 0f),
			new(Loc.N("Quick Hands"), Loc.N("+12% attack speed"), 0f),
			new(Loc.N("Eagle Eye"), Loc.N("+10% crit chance"), 0f),
			new(Loc.N("Treasure Sense"), Loc.N("See treasure and chests through walls"), 0f),
			new(Loc.N("Danger Sense"), Loc.N("See traps and hazards through walls"), 0f),
			new(Loc.N("Gilled"), Loc.N("Innate Diving Gear: breathe and swim underwater"), 0f),
			new(Loc.N("Cloud Step"), Loc.N("Innate Cloud in a Bottle: a double jump"), 0f),
			new(Loc.N("Wall Crawler"), Loc.N("Innate Tiger Climbing Gear: cling to and climb walls"), 0f),
			new(Loc.N("Magnetic"), Loc.N("Innate Treasure Magnet: items fly to you from afar"), 0f),
			new(Loc.N("Thick Skin"), Loc.N("Reflect 50% of contact damage"), 0f),

			new(Loc.N("Glass Bones"), Loc.N("-35% max life, +20% damage"), 0.15f),
			new(Loc.N("Myopic"), Loc.N("Darkness clouds your vision"), 0.30f),
			new(Loc.N("Hemophiliac"), Loc.N("Regeneration effects don't work; heals are 20% weaker"), 0.20f),
			new(Loc.N("Brittle"), Loc.N("Take 25% more damage"), 0.25f),
			new(Loc.N("Weak Arms"), Loc.N("-15% damage"), 0.20f),
			new(Loc.N("Clumsy"), Loc.N("-15% attack speed"), 0.15f),
			new(Loc.N("Heavy"), Loc.N("You fall faster and jump lower"), 0.15f),
			new(Loc.N("Frail Mind"), Loc.N("-50% max mana"), 0.10f),
			new(Loc.N("Cursed Purse"), Loc.N("-15% max life"), 0.40f),
			new(Loc.N("Sluggish"), Loc.N("-15% movement speed"), 0.15f),
		};

		public static TraitInfo Get(HeirTrait t) => Infos[(int)t];

		public static void Apply(Player p, HeirTrait t, ref float lifeMult, ref float manaMult)
		{
			switch (t) {
				case HeirTrait.Swift: p.moveSpeed += 0.25f; break;
				case HeirTrait.Sturdy: p.statDefense += 8; break;
				case HeirTrait.Lucky: p.luck += 0.3f; break;

				case HeirTrait.QuickHands: p.GetAttackSpeed(DamageClass.Generic) += 0.12f; break;
				case HeirTrait.EagleEye: p.GetCritChance(DamageClass.Generic) += 10; break;
				case HeirTrait.TreasureSense: p.findTreasure = true; break;
				case HeirTrait.DangerSense: p.dangerSense = true; break;

				case HeirTrait.ThickSkin: p.thorns += 0.5f; break;

				case HeirTrait.GlassBones: lifeMult -= 0.35f; p.GetDamage(DamageClass.Generic) += 0.20f; break;
				case HeirTrait.Myopic: p.AddBuff(BuffID.Darkness, 2); break;
				case HeirTrait.WeakArms: p.GetDamage(DamageClass.Generic) -= 0.15f; break;
				case HeirTrait.Clumsy: p.GetAttackSpeed(DamageClass.Generic) -= 0.15f; break;
				case HeirTrait.Heavy: p.jumpSpeedBoost -= 1.5f; p.maxFallSpeed += 4f; break;
				case HeirTrait.FrailMind: manaMult -= 0.5f; break;
				case HeirTrait.CursedPurse: lifeMult -= 0.15f; break;
				case HeirTrait.Sluggish: p.moveSpeed -= 0.15f; break;
			}
		}

		/// <summary>
		/// Traits that are an accessory in all but name: the heir gets that accessory, marked innate, equipped (so it
		/// shows in the slots, works with other gear, and can be taken off). 0 = none.
		/// </summary>
		public static int InnateItem(HeirTrait t) => t switch {
			HeirTrait.Featherweight => ItemID.LuckyHorseshoe,
			HeirTrait.Gilled => ItemID.DivingGear,
			HeirTrait.CloudStep => ItemID.CloudinaBottle,
			HeirTrait.WallCrawler => ItemID.TigerClimbingGear,
			HeirTrait.Magnetic => ItemID.TreasureMagnet,
			_ => 0
		};

		/// <summary>Two traits that make no sense together.</summary>
		public static bool Conflicts(HeirTrait a, HeirTrait b) =>
			(a == HeirTrait.Swift && b == HeirTrait.Sluggish) || (a == HeirTrait.Sluggish && b == HeirTrait.Swift) ||
			(a == HeirTrait.Featherweight && b == HeirTrait.Heavy) || (a == HeirTrait.Heavy && b == HeirTrait.Featherweight) ||
			(a == HeirTrait.QuickHands && b == HeirTrait.Clumsy) || (a == HeirTrait.Clumsy && b == HeirTrait.QuickHands) ||
			(a == HeirTrait.NightEyes && b == HeirTrait.Myopic) || (a == HeirTrait.Myopic && b == HeirTrait.NightEyes);
	}
}
