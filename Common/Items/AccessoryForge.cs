using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// Accessories never drop with a modifier. Two copies of the same accessory merge into one a forge stage higher,
	/// and each stage brings a better modifier from the same family: stage 1 green, stage 2 blue, stage 3 yellow.
	/// Innate accessories come from an heir's trait: they can be equipped and unequipped, but not merged or sold.
	/// </summary>
	public class AccessoryForge : GlobalItem
	{
		public const int MaxStage = 3;

		public int Stage;
		public int Family = -1;
		public bool Innate;

		public override bool InstancePerEntity => true;

		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => lateInstantiation && entity.accessory && !entity.vanity;

		public static AccessoryForge Of(Item item) => item != null && !item.IsAir && item.TryGetGlobalItem(out AccessoryForge f) ? f : null;

		/// <summary>
		/// Modifier families, each climbing three tiers: defense, damage, movement speed, melee speed, and (1.3.6, new
		/// modifiers) ranged, magic and summon. Families 3-6 come only from a Sigil at the Tinker's Bench; a family picked
		/// at random is one of the first three, so melee speed never lands on a mage by accident.
		/// </summary>
		private static int[][] families;

		private static int[][] Families => families ??= new[] {
			new int[] { PrefixID.Hard, PrefixID.Guarding, PrefixID.Warding },
			new int[] { PrefixID.Jagged, PrefixID.Spiked, PrefixID.Menacing },
			new int[] { PrefixID.Brisk, PrefixID.Fleeting, PrefixID.Quick },
			new int[] { PrefixID.Wild, PrefixID.Rash, PrefixID.Violent },
			new int[] { ModContent.PrefixType<Steady>(), ModContent.PrefixType<Keen>(), ModContent.PrefixType<Deadeye>() },
			new int[] { ModContent.PrefixType<Lucid>(), ModContent.PrefixType<Arcane>(), ModContent.PrefixType<Sage>() },
			new int[] { ModContent.PrefixType<Loyal>(), ModContent.PrefixType<Devoted>(), ModContent.PrefixType<Sovereign>() },
		};

		public override void Unload() => families = null;

		public const int FamilyCount = 7;
		/// <summary>The families a merge without a Sigil picks from: defense, damage, speed.</summary>
		public const int GenericFamilies = 3;

		/// <summary>1.3.6: the family a Sigil gives: Melee is melee speed, then the three new ones.</summary>
		public static int FamilyOf(SigilKind k) => k switch {
			SigilKind.Ranged => 4,
			SigilKind.Magic => 5,
			SigilKind.Summon => 6,
			_ => 3
		};

		public static string FamilyName(int f) => f switch {
			0 => Loc.T("defense"),
			1 => Loc.T("damage"),
			2 => Loc.T("speed"),
			3 => Loc.T("melee speed"),
			4 => Loc.T("ranged"),
			5 => Loc.T("magic"),
			_ => Loc.T("summon")
		};

		public static int RarityFor(int stage) => stage switch { 1 => ItemRarityID.Green, 2 => ItemRarityID.Blue, 3 => ItemRarityID.Yellow, _ => -1 };

		public static Color ColorFor(int stage) => stage switch { 1 => new Color(110, 230, 110), 2 => new Color(90, 160, 255), _ => new Color(255, 230, 80) };

		/// <summary>A fresh copy of <paramref name="type"/> at a forge stage, carrying that stage's modifier.</summary>
		public static Item Forged(int type, int stage, int family)
		{
			var item = new Item(type);
			stage = Math.Clamp(stage, 0, MaxStage);
			family = Math.Clamp(family, -1, FamilyCount - 1);
			if (stage > 0 && family < 0)
				family = Main.rand.Next(GenericFamilies);
			if (stage > 0)
				item.Prefix(Families[family][stage - 1]);
			var f = Of(item);
			if (f != null) {
				f.Stage = stage;
				f.Family = family;
			}
			if (stage > 0)
				item.rare = RarityFor(stage);
			return item;
		}

		/// <summary>Merges <paramref name="b"/> into <paramref name="a"/>: one stage above the better of the two.</summary>
		public static Item Merge(Item a, Item b)
		{
			var fa = Of(a);
			var fb = Of(b);
			// 1.3.6: a family set by a Sigil wins; otherwise a random one of the three generic families.
			int family = fa.Family >= 0 ? fa.Family : fb.Family >= 0 ? fb.Family : Main.rand.Next(GenericFamilies);
			return Forged(a.type, Math.Max(fa.Stage, fb.Stage) + 1, family);
		}

		/// <summary>A stage-0 accessory with its family chosen ahead of its first merge (or none, for -1).</summary>
		public static Item WithFamily(Item item, int family)
		{
			var f = Of(item);
			if (f != null)
				f.Family = Math.Clamp(family, -1, FamilyCount - 1);
			return item;
		}

		/// <summary>1.3.6, the Tinker's Bench with a Sigil: the same accessory at the same stage, in the Sigil's family.</summary>
		public static Item Attuned(Item item, SigilKind kind)
		{
			var f = Of(item);
			if (f == null)
				return item;
			int family = FamilyOf(kind);
			if (f.Stage == 0)
				return WithFamily(new Item(item.type), family);
			Item result = Forged(item.type, f.Stage, family);
			result.favorited = item.favorited;
			return result;
		}

		public static bool CanMerge(Item item)
		{
			var f = Of(item);
			return f != null && !f.Innate && f.Stage < MaxStage;
		}

		public override void UpdateInventory(Item item, Player player)
		{
			if (Stage > 0)
				item.rare = RarityFor(Stage);
		}

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (!TerralayerWorld.Active)
				return;
			if (Innate) {
				tooltips.Add(new TooltipLine(Mod, "Innate", Loc.T("Innate: part of your heir (a trait). Equip or unequip it freely; it can't be merged or sold.")) { OverrideColor = new Color(170, 220, 255) });
				return;
			}
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null && Stage > 0)
				name.OverrideColor = ColorFor(Stage);
			string next = Stage >= MaxStage ? Loc.T("Fully forged.") : Loc.T("Pick up another copy to merge them one stage higher.");
			tooltips.Add(new TooltipLine(Mod, "ForgeStage", Loc.T("Forge stage {0}/{1}", Stage, MaxStage) + (Family >= 0 ? $" ({FamilyName(Family)})" : "") + $". {next}") {
				OverrideColor = Stage > 0 ? ColorFor(Stage) : new Color(170, 170, 185)
			});
		}

		public override void SaveData(Item item, TagCompound tag)
		{
			if (Stage > 0)
				tag["accStage"] = Stage;
			if (Family >= 0)
				tag["accFamily"] = Family;
			if (Innate)
				tag["accInnate"] = true;
		}

		public override void LoadData(Item item, TagCompound tag)
		{
			Stage = tag.ContainsKey("accStage") ? Math.Clamp(tag.GetInt("accStage"), 0, MaxStage) : 0;
			Family = tag.ContainsKey("accFamily") ? Math.Clamp(tag.GetInt("accFamily"), -1, FamilyCount - 1) : -1;
			Innate = tag.ContainsKey("accInnate") && tag.GetBool("accInnate");
		}

		public override void NetSend(Item item, BinaryWriter writer)
		{
			writer.Write((byte)Stage);
			writer.Write((sbyte)Family);
			writer.Write(Innate);
		}

		public override void NetReceive(Item item, BinaryReader reader)
		{
			Stage = reader.ReadByte();
			Family = reader.ReadSByte();
			Innate = reader.ReadBoolean();
		}
	}
}
