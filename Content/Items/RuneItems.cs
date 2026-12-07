using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// A rune stone. Carry it home and inscribe it at the Runeforge onto your heir's weapon or armor.
	/// Identical runes (same type and rarity) merge into one of the next rarity at the Runeforge's Rune Merger (1.3.6;
	/// they fused on a right-click in 1.3.5, and by themselves before that).
	/// </summary>
	public abstract class RuneItem : ModItem
	{
		public abstract RuneType Kind { get; }

		public Rarity Rarity = Rarity.Common;

		/// <summary>Odds (1-99%) that this rune takes when inscribed. A failure shatters it.</summary>
		public int Chance = -1;

		/// <summary>1.3.4: how many the Runeweaver has left, while it sits in her shop (-1 elsewhere). Not saved.</summary>
		public int ShopStock = -1;

		public override string Texture => $"Terralayer/Assets/Runes/{Kind}";

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.buyPrice(silver: 50);
			Item.rare = RarityDefs.Vanilla(Rarity);
			if (Chance < 0)
				Chance = RuneOdds.Roll(Rarity);
		}

		public RuneSocket Socket => new(Kind, Rarity);

		public static Item Create(RuneType type, Rarity rarity, System.Random rng = null, int chance = -1, bool shop = false)
		{
			var item = new Item(TypeFor(type));
			if (item.ModItem is RuneItem rune) {
				rune.Rarity = rarity;
				rune.Chance = chance >= 0 ? RuneOdds.Clamp(rarity, chance) : RuneOdds.Roll(rarity, rng, shop);
				item.rare = RarityDefs.Vanilla(rarity);
			}
			return item;
		}

		public static int TypeFor(RuneType type) => type switch {
			RuneType.Reaping => ModContent.ItemType<ReapingRune>(),
			RuneType.Splitting => ModContent.ItemType<SplittingRune>(),
			RuneType.Ember => ModContent.ItemType<EmberRune>(),
			RuneType.Frost => ModContent.ItemType<FrostRune>(),
			RuneType.Storm => ModContent.ItemType<StormRune>(),
			RuneType.Vampiric => ModContent.ItemType<VampiricRune>(),
			RuneType.Starfall => ModContent.ItemType<StarfallRune>(),
			RuneType.Hive => ModContent.ItemType<HiveRune>(),
			RuneType.Venom => ModContent.ItemType<VenomRune>(),
			RuneType.Midas => ModContent.ItemType<MidasRune>(),
			// 1.4: the class runes.
			RuneType.Ichor => ModContent.ItemType<IchorRune>(),
			RuneType.Cursed => ModContent.ItemType<CursedRune>(),
			RuneType.Ricochet => ModContent.ItemType<RicochetRune>(),
			RuneType.Piercing => ModContent.ItemType<PiercingRune>(),
			RuneType.Riposte => ModContent.ItemType<RiposteRune>(),
			RuneType.Cleave => ModContent.ItemType<CleaveRune>(),
			RuneType.Echo => ModContent.ItemType<EchoRune>(),
			RuneType.Overflow => ModContent.ItemType<OverflowRune>(),
			RuneType.PackTactics => ModContent.ItemType<PackTacticsRune>(),
			RuneType.Tagmaster => ModContent.ItemType<TagmasterRune>(),
			RuneType.Sentinel => ModContent.ItemType<SentinelRune>(),
			_ => ModContent.ItemType<QuakeRune>()
		};

		public override void UpdateInventory(Player player) => Item.rare = RarityDefs.Vanilla(Rarity);

		// 1.4: drawn as its form (by rarity) with its glyph on top.
		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Weapon, Kind.ToString(), Rarity, RuneDefs.Get(Kind).Color, position, scale, 0f, drawColor);
			return false;
		}

		public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Weapon, Kind.ToString(), Rarity, RuneDefs.Get(Kind).Color, RuneForms.WorldCenter(Item), scale, rotation, lightColor);
			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				// 1.4: the name gives the form, which shows the rarity ("Ember Slab").
				name.Text = Loc.T("{0} {1}", RuneDefs.Get(Kind).Name, RuneForms.Form(Rarity));
				name.OverrideColor = RarityDefs.Color(Rarity);
			}
			tooltips.Add(new TooltipLine(Mod, "Rarity", Loc.T("{0} weapon rune", RarityDefs.Name(Rarity))) { OverrideColor = RarityDefs.Color(Rarity) });
			if (RuneDefs.ClassOf(Kind) is Attunement cls)
				tooltips.Add(new TooltipLine(Mod, "Class", RuneDefs.ClassName(cls)) { OverrideColor = SigilDefs.Color(SigilDefs.Of(cls)) });
			tooltips.Add(new TooltipLine(Mod, "Effect", RuneDefs.Describe(Socket)) { OverrideColor = RuneDefs.Get(Kind).Color });
			tooltips.Add(new TooltipLine(Mod, "Odds", Loc.T("Inscription odds: {0}  (a failure shatters the rune)", RuneOdds.Tag(Chance))));
			if (ShopStock >= 0)
				tooltips.Add(new TooltipLine(Mod, "Stock", Loc.T("In stock: {0}", ShopStock)) { OverrideColor = ShopStock <= 1 ? new Color(255, 150, 90) : new Color(200, 190, 230) });
			tooltips.Add(new TooltipLine(Mod, "How", Loc.T("Inscribe it at the Runeforge on the homestead (costs gold)")));
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die. The Rune Vault at the Runeforge keeps it through any death")) { OverrideColor = new Color(150, 150, 170) });
			if (Rarity < Rarity.Legendary)
				tooltips.Add(new TooltipLine(Mod, "Fuse", Loc.T("Merge {0} identical runes into a higher rarity at a Runeforge's Rune Merger, or break it down into Essence there", RuneMerger.RunesNeeded(Rarity))) { OverrideColor = new Color(150, 150, 170) });
		}

		// 1.3.6: runes merge at the Runeforge's Rune Merger now (RuneMerger); right-clicking no longer fuses them.

		public override void SaveData(TagCompound tag)
		{
			tag["rarity"] = (byte)Rarity;
			tag["odds"] = Chance;
		}

		public override void LoadData(TagCompound tag)
		{
			Rarity = (Rarity)tag.GetByte("rarity");
			Chance = tag.ContainsKey("odds") ? RuneOdds.Clamp(Rarity, tag.GetInt("odds")) : RuneOdds.Roll(Rarity);
		}

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)Rarity);
			writer.Write((byte)Chance);
		}

		public override void NetReceive(BinaryReader reader)
		{
			Rarity = (Rarity)reader.ReadByte();
			Chance = reader.ReadByte();
		}
	}

	public class ReapingRune : RuneItem { public override RuneType Kind => RuneType.Reaping; }
	public class SplittingRune : RuneItem { public override RuneType Kind => RuneType.Splitting; }
	public class EmberRune : RuneItem { public override RuneType Kind => RuneType.Ember; }
	public class FrostRune : RuneItem { public override RuneType Kind => RuneType.Frost; }
	public class StormRune : RuneItem { public override RuneType Kind => RuneType.Storm; }
	public class VampiricRune : RuneItem { public override RuneType Kind => RuneType.Vampiric; }
	public class StarfallRune : RuneItem { public override RuneType Kind => RuneType.Starfall; }
	public class HiveRune : RuneItem { public override RuneType Kind => RuneType.Hive; }
	public class VenomRune : RuneItem { public override RuneType Kind => RuneType.Venom; }
	public class MidasRune : RuneItem { public override RuneType Kind => RuneType.Midas; }
	public class QuakeRune : RuneItem { public override RuneType Kind => RuneType.Quake; }
	// 1.4: class runes.
	public class IchorRune : RuneItem { public override RuneType Kind => RuneType.Ichor; }
	public class CursedRune : RuneItem { public override RuneType Kind => RuneType.Cursed; }
	public class RicochetRune : RuneItem { public override RuneType Kind => RuneType.Ricochet; }
	public class PiercingRune : RuneItem { public override RuneType Kind => RuneType.Piercing; }
	public class RiposteRune : RuneItem { public override RuneType Kind => RuneType.Riposte; }
	public class CleaveRune : RuneItem { public override RuneType Kind => RuneType.Cleave; }
	public class EchoRune : RuneItem { public override RuneType Kind => RuneType.Echo; }
	public class OverflowRune : RuneItem { public override RuneType Kind => RuneType.Overflow; }
	public class PackTacticsRune : RuneItem { public override RuneType Kind => RuneType.PackTactics; }
	public class TagmasterRune : RuneItem { public override RuneType Kind => RuneType.Tagmaster; }
	public class SentinelRune : RuneItem { public override RuneType Kind => RuneType.Sentinel; }
}

namespace Terralayer.Content.Items
{
	/// <summary>An armor rune. Inscribe it onto a helmet, chestpiece or leggings at the Runeforge.</summary>
	public abstract class ArmorRuneItem : ModItem
	{
		public abstract ArmorRuneType Kind { get; }

		public Rarity Rarity = Rarity.Common;

		/// <summary>Odds (1-99%) that this rune takes when inscribed. A failure shatters it.</summary>
		public int Chance = -1;

		/// <summary>1.3.4: how many the Runeweaver has left, while it sits in her shop (-1 elsewhere). Not saved.</summary>
		public int ShopStock = -1;

		public override string Texture => $"Terralayer/Assets/ArmorRunes/{Kind}";

		public ArmorSocket Socket => new(Kind, Rarity);

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.buyPrice(silver: 50);
			Item.rare = RarityDefs.Vanilla(Rarity);
			if (Chance < 0)
				Chance = RuneOdds.Roll(Rarity);
		}

		public static Item Create(ArmorRuneType type, Rarity rarity, System.Random rng = null, int chance = -1, bool shop = false)
		{
			var item = new Item(TypeFor(type));
			if (item.ModItem is ArmorRuneItem rune) {
				rune.Rarity = rarity;
				rune.Chance = chance >= 0 ? RuneOdds.Clamp(rarity, chance) : RuneOdds.Roll(rarity, rng, shop);
				item.rare = RarityDefs.Vanilla(rarity);
			}
			return item;
		}

		public static int TypeFor(ArmorRuneType type) => type switch {
			ArmorRuneType.Fortitude => ModContent.ItemType<FortitudeRune>(),
			ArmorRuneType.Vigor => ModContent.ItemType<VigorRune>(),
			ArmorRuneType.Swiftness => ModContent.ItemType<SwiftnessRune>(),
			ArmorRuneType.Warding => ModContent.ItemType<WardingRune>(),
			ArmorRuneType.Renewal => ModContent.ItemType<RenewalRune>(),
			ArmorRuneType.Fury => ModContent.ItemType<FuryRune>(),
			ArmorRuneType.Zephyr => ModContent.ItemType<ZephyrRune>(),
			ArmorRuneType.Focus => ModContent.ItemType<FocusRune>(),
			ArmorRuneType.Fortune => ModContent.ItemType<FortuneRune>(),
			// 1.3.6: the class armour runes.
			ArmorRuneType.Quiver => ModContent.ItemType<QuiverRune>(),
			ArmorRuneType.Leash => ModContent.ItemType<LeashRune>(),
			ArmorRuneType.Flow => ModContent.ItemType<FlowRune>(),
			ArmorRuneType.Edge => ModContent.ItemType<EdgeRune>(),
			_ => ModContent.ItemType<ThornsRune>()
		};

		public override void UpdateInventory(Player player) => Item.rare = RarityDefs.Vanilla(Rarity);

		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Armour, Kind.ToString(), Rarity, ArmorRuneDefs.Get(Kind).Color, position, scale, 0f, drawColor);
			return false;
		}

		public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Armour, Kind.ToString(), Rarity, ArmorRuneDefs.Get(Kind).Color, RuneForms.WorldCenter(Item), scale, rotation, lightColor);
			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				name.Text = Loc.T("{0} {1}", ArmorRuneDefs.Get(Kind).Name, RuneForms.Form(Rarity));
				name.OverrideColor = RarityDefs.Color(Rarity);
			}
			tooltips.Add(new TooltipLine(Mod, "Rarity", Loc.T("{0} armor rune", RarityDefs.Name(Rarity))) { OverrideColor = RarityDefs.Color(Rarity) });
			tooltips.Add(new TooltipLine(Mod, "Effect", Loc.T("Armor rune: ") + ArmorRuneDefs.Describe(Socket)) { OverrideColor = ArmorRuneDefs.Get(Kind).Color });
			tooltips.Add(new TooltipLine(Mod, "Odds", Loc.T("Inscription odds: {0}  (a failure shatters the rune)", RuneOdds.Tag(Chance))));
			if (ShopStock >= 0)
				tooltips.Add(new TooltipLine(Mod, "Stock", Loc.T("In stock: {0}", ShopStock)) { OverrideColor = ShopStock <= 1 ? new Color(255, 150, 90) : new Color(200, 190, 230) });
			tooltips.Add(new TooltipLine(Mod, "How", Loc.T("Inscribe it onto armor at a Runeforge (costs gold)")));
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die. The Rune Vault at the Runeforge keeps it through any death")) { OverrideColor = new Color(150, 150, 170) });
			if (Rarity < Rarity.Legendary)
				tooltips.Add(new TooltipLine(Mod, "Fuse", Loc.T("Merge {0} identical runes into a higher rarity at a Runeforge's Rune Merger, or break it down into Essence there", RuneMerger.RunesNeeded(Rarity))) { OverrideColor = new Color(150, 150, 170) });
		}

		// 1.3.6: runes merge at the Runeforge's Rune Merger now (RuneMerger); right-clicking no longer fuses them.

		public override void SaveData(TagCompound tag)
		{
			tag["rarity"] = (byte)Rarity;
			tag["odds"] = Chance;
		}

		public override void LoadData(TagCompound tag)
		{
			Rarity = (Rarity)tag.GetByte("rarity");
			Chance = tag.ContainsKey("odds") ? RuneOdds.Clamp(Rarity, tag.GetInt("odds")) : RuneOdds.Roll(Rarity);
		}

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)Rarity);
			writer.Write((byte)Chance);
		}

		public override void NetReceive(BinaryReader reader)
		{
			Rarity = (Rarity)reader.ReadByte();
			Chance = reader.ReadByte();
		}
	}

	public class FortitudeRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Fortitude; }
	public class VigorRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Vigor; }
	public class SwiftnessRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Swiftness; }
	public class WardingRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Warding; }
	public class RenewalRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Renewal; }
	public class FuryRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Fury; }
	public class ZephyrRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Zephyr; }
	public class FocusRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Focus; }
	public class FortuneRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Fortune; }
	public class ThornsRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Thorns; }
	public class QuiverRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Quiver; }
	public class LeashRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Leash; }
	public class FlowRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Flow; }
	public class EdgeRune : ArmorRuneItem { public override ArmorRuneType Kind => ArmorRuneType.Edge; }
}
