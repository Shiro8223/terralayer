using System.Collections.Generic;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.6: accessory modifiers for the classes vanilla leaves out. Never rolled at random (or by a reforge): they come
	/// only from forging an accessory in a Sigil's family at the Smith's Tinker's Bench. Three stages each:
	/// Ranged: Steady, Keen, Deadeye (ranged crit; ammo saving at stage 3). Magic: Lucid, Arcane, Sage (max mana; lower
	/// mana cost at stage 3). Summon: Loyal, Devoted, Sovereign (summon damage; whip speed at stage 3).
	/// </summary>
	public abstract class FamilyPrefix : ModPrefix
	{
		public abstract int Stage { get; }

		public override PrefixCategory Category => PrefixCategory.Accessory;

		// Weight 0: never picked at random (a reforge included). CanRoll has to stay true all the same: by default it's
		// RollChance > 0, and Item.Prefix (a Sigil at the bench, loading a save, a net sync) refuses a prefix that can't roll.
		public override float RollChance(Item item) => 0f;

		public override bool CanRoll(Item item) => true;

		public override void ModifyValue(ref float valueMult) => valueMult *= 1f + 0.12f * Stage;

		protected static TooltipLine Line(Mod mod, string name, string text) => new(mod, name, text) { IsModifier = true };
	}

	public abstract class RangedPrefix : FamilyPrefix
	{
		private int Crit => 1 + 2 * Stage; // 3, 5, 7

		public override void ApplyAccessoryEffects(Player player)
		{
			player.GetCritChance(DamageClass.Ranged) += Crit;
			if (Stage >= 3 && TerralayerWorld.Active)
				player.GetModPlayer<ArmourSets>().AmmoSave += 0.10f;
		}

		public override IEnumerable<TooltipLine> GetTooltipLines(Item item)
		{
			yield return Line(Mod, "PrefixRangedCrit", Loc.T("+{0}% ranged critical strike chance", Crit));
			if (Stage >= 3)
				yield return Line(Mod, "PrefixAmmo", Loc.T("10% chance not to use ammo"));
		}
	}

	public class Steady : RangedPrefix { public override int Stage => 1; }
	public class Keen : RangedPrefix { public override int Stage => 2; }
	public class Deadeye : RangedPrefix { public override int Stage => 3; }

	public abstract class MagicPrefix : FamilyPrefix
	{
		private int Mana => 20 * Stage;

		public override void ApplyAccessoryEffects(Player player)
		{
			player.statManaMax2 += Mana;
			if (Stage >= 3)
				player.manaCost -= 0.08f;
		}

		public override IEnumerable<TooltipLine> GetTooltipLines(Item item)
		{
			yield return Line(Mod, "PrefixMana", Loc.T("+{0} max mana", Mana));
			if (Stage >= 3)
				yield return Line(Mod, "PrefixManaCost", Loc.T("8% lower mana cost"));
		}
	}

	public class Lucid : MagicPrefix { public override int Stage => 1; }
	public class Arcane : MagicPrefix { public override int Stage => 2; }
	public class Sage : MagicPrefix { public override int Stage => 3; }

	public abstract class SummonPrefix : FamilyPrefix
	{
		private int Damage => 1 + 2 * Stage; // 3, 5, 7

		public override void ApplyAccessoryEffects(Player player)
		{
			player.GetDamage(DamageClass.Summon) += Damage / 100f;
			if (Stage >= 3)
				player.GetAttackSpeed(DamageClass.SummonMeleeSpeed) += 0.10f;
		}

		public override IEnumerable<TooltipLine> GetTooltipLines(Item item)
		{
			yield return Line(Mod, "PrefixSummonDamage", Loc.T("+{0}% summon damage", Damage));
			if (Stage >= 3)
				yield return Line(Mod, "PrefixWhipSpeed", Loc.T("+10% whip speed"));
		}
	}

	public class Loyal : SummonPrefix { public override int Stage => 1; }
	public class Devoted : SummonPrefix { public override int Stage => 2; }
	public class Sovereign : SummonPrefix { public override int Stage => 3; }
}
