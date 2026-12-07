using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>1.4: unique runes. They only go in a capstone's Signature socket, so fun never competes with power.</summary>
	public enum UniqueRune : byte
	{
		None,
		/// <summary>Meowmere's cats become dogs (cosmetic).</summary>
		Dogmere,
		/// <summary>From the Eye of Cthulhu's blue fire: hits burn and frostburn at once (and so set off Thermal Shock).</summary>
		Bluefire,
		Count
	}

	public static class UniqueRuneDefs
	{
		public static string Name(UniqueRune u) => u switch {
			UniqueRune.Dogmere => Loc.T("Dogmere"),
			UniqueRune.Bluefire => Loc.T("Bluefire"),
			_ => ""
		};

		public static string Summary(UniqueRune u) => u switch {
			UniqueRune.Dogmere => Loc.T("Meowmere's cats become dogs. Same bite, better boys"),
			UniqueRune.Bluefire => Loc.T("Hits sear foes with blue fire: they burn and frostburn at once, which sets off Thermal Shock"),
			_ => ""
		};

		public static Color Color(UniqueRune u) => u switch {
			UniqueRune.Dogmere => new Color(230, 170, 110),
			_ => new Color(90, 170, 255)
		};
	}

	/// <summary>
	/// 1.4: Legendary capstones, crafted at the Smith's Armoury: a stage-5 weapon at +10, a Legendary Sigil of its
	/// class, 10 of each floor's material and 100g make the class's capstone. Runes and mastery carry over, refinement
	/// resets to +0, and it gains a Signature socket for a unique rune. In Terralayer worlds a capstone's damage is
	/// scaled to about 1.3x the best stage-5 weapon of its class (these are post-Moon Lord weapons; floor 5 is
	/// early Hardmode). The other secret classes (Corsair, Discordant, Lunarch, Empress) have none: their lines already end in the Moon Lord's treasures.
	/// </summary>
	public static class Capstones
	{
		public static readonly Dictionary<HeirClass, int> ByClass = new() {
			[HeirClass.Knight] = ItemID.Meowmere,
			[HeirClass.Ranger] = ItemID.SDMG,
			[HeirClass.Arcanist] = ItemID.LastPrism,
			[HeirClass.Shadowblade] = ItemID.Terrarian,
			[HeirClass.Berserker] = ItemID.DayBreak,
			[HeirClass.Beastcaller] = ItemID.StardustDragonStaff,
			[HeirClass.Riftwalker] = ItemID.NebulaBlaze,
			// The doc left these three open:
			[HeirClass.Chronomancer] = ItemID.LunarFlareBook, // moonlight falling out of time
			[HeirClass.Fishron] = ItemID.PiranhaGun,          // the Tidecaller's: teeth of the deep
			[HeirClass.Spelunker] = ItemID.SolarFlareDrill,   // the last drill
		};

		/// <summary>The secret Knight capstone, from three swords at +10 and a Meowmere.</summary>
		public const int Zenith = ItemID.Zenith;
		public static readonly int[] ZenithSwords = { ItemID.TrueExcalibur, ItemID.TerraBlade, ItemID.TheHorsemansBlade };

		public const int MaterialsEach = 10;
		public static readonly long Gold = 100 * Coins.Gold;
		public const float Target = 1.3f, ZenithTarget = 1.5f, MaxScale = 1.5f;

		public static bool IsCapstoneType(int type) => type == Zenith || ByClass.ContainsValue(type);

		/// <summary>The capstone a weapon can become: a stage-5 weapon of a class that has one (0 if none).</summary>
		public static int CapstoneFor(int type) =>
			Loot.StageOf(type) == Loot.Stages && ByClass.TryGetValue(Loot.ClassOf(type), out int cap) ? cap : 0;

		/// <summary>The Sigil class a weapon's capstone needs (by its damage type).</summary>
		public static SigilKind SigilFor(Item weapon) =>
			weapon.CountsAsClass(DamageClass.Summon) ? SigilKind.Summon
			: weapon.CountsAsClass(DamageClass.Magic) ? SigilKind.Magic
			: weapon.CountsAsClass(DamageClass.Ranged) ? SigilKind.Ranged
			: SigilKind.Melee;

		/// <summary>A Legendary Sigil of the weapon's class (or the secret Tide Sigil, which serves any).</summary>
		public static bool SigilFits(Item weapon, Item sigil) =>
			sigil?.ModItem is SigilItem s && s.Rarity == Rarity.Legendary && (s.Kind == SigilFor(weapon) || s.Kind == SigilKind.Tide);

		/// <summary>Is this weapon ready (stage 5 at +10, not a spare, with a capstone)?</summary>
		public static bool Ready(Item weapon, out string why)
		{
			why = null;
			var r = RefinedWeapon.Of(weapon);
			if (r == null || CapstoneFor(weapon.type) <= 0) {
				why = Loc.T("not a stage-5 weapon with a capstone");
				return false;
			}
			if (r.Spare) {
				why = Loc.T("spares can't be forged");
				return false;
			}
			if (r.Level < RefinedWeapon.MaxLevel) {
				why = Loc.T("needs refinement +{0}", RefinedWeapon.MaxLevel - 1);
				return false;
			}
			return true;
		}

		public static bool HasMaterials(Player p)
		{
			for (int t = 1; t <= ForgeDefs.Tiers; t++)
				if (ForgeDefs.Count(p, ForgeDefs.MaterialType(t)) < MaterialsEach)
					return false;
			return true;
		}

		public static void TakeMaterials(Player p)
		{
			for (int t = 1; t <= ForgeDefs.Tiers; t++)
				ForgeDefs.Take(p, ForgeDefs.MaterialType(t), MaterialsEach);
		}

		/// <summary>The capstone made from <paramref name="from"/>: Legendary, its runes and mastery, refinement +0, a Signature socket.</summary>
		public static Item Forge(Item from, int capstoneType)
		{
			var f = RefinedWeapon.Of(from);
			Item made = RefinedWeapon.Create(capstoneType, Rarity.Legendary, 1, f?.Runes);
			var m = RefinedWeapon.Of(made);
			if (m != null) {
				m.Capstone = true;
				m.Peak = Math.Max(m.Peak, f?.Peak ?? 1);
				m.Starter = f?.Starter ?? false;
				m.Signature = f?.Signature ?? UniqueRune.None;
			}
			made.favorited = from.favorited;
			return made;
		}

		// ------------------------------------------------------------------ the Zenith

		/// <summary>Inventory slots holding the Zenith's four weapons (the three swords at +10, any Meowmere), or null.</summary>
		public static int[] ZenithSlots(Player p)
		{
			var slots = new List<int>();
			foreach (int type in ZenithSwords.Append(ItemID.Meowmere)) {
				int found = -1;
				for (int i = 0; i < Main.InventorySlotsTotal && found < 0; i++) {
					Item it = p.inventory[i];
					if (it.type != type || RefinedWeapon.Of(it) is not RefinedWeapon r || r.Spare || slots.Contains(i))
						continue;
					if (type != ItemID.Meowmere && r.Level < RefinedWeapon.MaxLevel)
						continue;
					found = i;
				}
				if (found < 0)
					return null;
				slots.Add(found);
			}
			return slots.ToArray();
		}

		// ------------------------------------------------------------------ damage scaling

		private static readonly Dictionary<int, float> scales = new();

		/// <summary>A rough damage-per-second rating from the item's stats (summons: their damage alone).</summary>
		public static float Rating(int type)
		{
			if (!ContentSamples.ItemsByType.TryGetValue(type, out Item item) || item.damage <= 0)
				return 1f;
			if (item.CountsAsClass(DamageClass.Summon) && item.shoot > ProjectileID.None && ContentSamples.ProjectilesByType.TryGetValue(item.shoot, out Projectile p) && (p.minion || p.sentry))
				return item.damage;
			float hits = item.channel ? 6f : 60f / Math.Max(1, item.useStyle == ItemUseStyleID.Swing && item.noMelee == false ? item.useAnimation : item.useTime);
			// The Last Prism's beams and the Terrarian's orbiting shots hit far more often than its stats say.
			if (type == ItemID.LastPrism)
				hits *= 3f;
			if (type == ItemID.Terrarian)
				hits *= 1.5f;
			return item.damage * hits;
		}

		/// <summary>How much a capstone's damage is multiplied by in Terralayer worlds.</summary>
		public static float Scale(int type)
		{
			if (scales.TryGetValue(type, out float s))
				return s;
			HeirClass cls = type == Zenith ? HeirClass.Knight : ByClass.FirstOrDefault(kv => kv.Value == type).Key;
			float best = Loot.WeaponPool(cls, Loot.Stages).Max(Rating);
			s = Math.Clamp((type == Zenith ? ZenithTarget : Target) * best / Rating(type), 0.05f, MaxScale);
			scales[type] = s;
			return s;
		}

		public static void Clear() => scales.Clear();
	}
}
