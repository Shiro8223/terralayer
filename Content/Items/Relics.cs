using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.4: a Trinket, the base of every crafted Relic. Found in guardian hoards; the Smith's Armoury sets a rune or a
	/// Sigil into it (Relics mode). Not the "Trinket" reward card, which gives a random accessory.
	/// </summary>
	public class RelicTrinket : ModItem
	{
		public override string Texture => "Terralayer/Assets/Relics/Trinket";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.maxStack = Item.CommonMaxStack;
			Item.value = Item.buyPrice(gold: 2);
			Item.rare = ItemRarityID.LightRed;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Use", Loc.T("A relic setting. At the Smith's Armoury (Relics), set a rune or a Sigil into it to make a Relic")) { OverrideColor = new Color(255, 170, 90) });
			tooltips.Add(new TooltipLine(Mod, "Where", Loc.T("Found in guardian hoards")) { OverrideColor = new Color(150, 150, 170) });
		}
	}

	public enum RelicKind : byte
	{
		RuneCharm,
		AshenHeart,
		PrismLens,
		ConductorBaton,
		HuntersMark,
		CrackedHourglass,
		Count
	}

	public static class RelicDefs
	{
		public static string Name(RelicKind k) => Lang.GetItemNameValue(TypeFor(k));

		public static int TypeFor(RelicKind k) => k switch {
			RelicKind.RuneCharm => ModContent.ItemType<RuneCharm>(),
			RelicKind.AshenHeart => ModContent.ItemType<AshenHeart>(),
			RelicKind.PrismLens => ModContent.ItemType<PrismLens>(),
			RelicKind.ConductorBaton => ModContent.ItemType<ConductorBaton>(),
			RelicKind.HuntersMark => ModContent.ItemType<HuntersMark>(),
			_ => ModContent.ItemType<CrackedHourglass>()
		};

		public static string Effect(RelicKind k) => k switch {
			RelicKind.RuneCharm => Loc.T("Lends its rune to whichever weapon you use, at half potency. Only one Rune Charm works at a time"),
			RelicKind.AshenHeart => Loc.T("When you are hurt, your heart spits embers: nearby foes ignite and fireballs fly at them"),
			RelicKind.PrismLens => Loc.T("Every 10th magic shot also fires a rainbow beam"),
			RelicKind.ConductorBaton => Loc.T("Whip tags spread to foes near the tagged one"),
			RelicKind.HuntersMark => Loc.T("Ranged hits on a foe you have hit 5 times in a row deal +15% damage"),
			_ => Loc.T("Using your ability refunds 20% of its charge")
		};

		/// <summary>Crafted relics: what goes in besides the Trinket (Ashen Heart and Prism Lens are guardian finds).</summary>
		public static bool Craftable(RelicKind k) => k is RelicKind.RuneCharm or RelicKind.ConductorBaton or RelicKind.HuntersMark or RelicKind.CrackedHourglass;

		/// <summary>The floor material tier and count, and the gold, a relic costs at the Smith.</summary>
		public static (int tier, int count, long gold) Cost(RelicKind k) => k switch {
			RelicKind.RuneCharm => (2, 6, 5 * Coins.Gold),
			RelicKind.CrackedHourglass => (4, 6, 12 * Coins.Gold),
			_ => (3, 6, 8 * Coins.Gold)
		};

		public static string Needs(RelicKind k) => k switch {
			RelicKind.RuneCharm => Loc.T("a weapon rune (its rune and rarity carry over)"),
			RelicKind.ConductorBaton => Loc.T("a Summon Sigil"),
			RelicKind.HuntersMark => Loc.T("a Ranged Sigil"),
			RelicKind.CrackedHourglass => Loc.T("an Epic or Legendary Sigil"),
			RelicKind.AshenHeart => Loc.T("found in the Cinder Keep guardian's hoard"),
			_ => Loc.T("found in the Prism Spire guardian's hoard")
		};

		/// <summary>Does this item go into this relic?</summary>
		public static bool Accepts(RelicKind k, Item item) => k switch {
			RelicKind.RuneCharm => item.ModItem is RuneItem,
			RelicKind.ConductorBaton => item.ModItem is SigilItem s && (s.Kind == SigilKind.Summon || s.Kind == SigilKind.Tide),
			RelicKind.HuntersMark => item.ModItem is SigilItem s && (s.Kind == SigilKind.Ranged || s.Kind == SigilKind.Tide),
			RelicKind.CrackedHourglass => item.ModItem is SigilItem s && s.Rarity >= Rarity.Epic,
			_ => false
		};

		public static Item Create(RelicKind k, Item from = null)
		{
			var item = new Item(TypeFor(k));
			if (item.ModItem is RuneCharm c && from?.ModItem is RuneItem r) {
				c.Rune = r.Kind;
				c.Rarity = r.Rarity;
			}
			return item;
		}
	}

	/// <summary>1.4: Terralayer-only accessories with effects vanilla doesn't have. Lost on death like anything carried.</summary>
	public abstract class RelicItem : ModItem
	{
		public abstract RelicKind Kind { get; }

		public override string Texture => $"Terralayer/Assets/Relics/{Kind}";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.accessory = true;
			Item.value = Item.buyPrice(gold: 10);
			Item.rare = ItemRarityID.Pink;
		}

		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			if (!TerralayerWorld.Active)
				return;
			var lp = player.GetModPlayer<LegacyPlayer>();
			switch (Kind) {
				case RelicKind.AshenHeart: lp.AshenHeart = true; break;
				case RelicKind.PrismLens: lp.PrismLens = true; break;
				case RelicKind.ConductorBaton: lp.ConductorBaton = true; break;
				case RelicKind.HuntersMark: lp.HuntersMark = true; break;
				case RelicKind.CrackedHourglass: lp.CrackedHourglass = true; break;
			}
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Relic", Loc.T("Relic")) { OverrideColor = new Color(255, 175, 40) });
			tooltips.Add(new TooltipLine(Mod, "Effect", RelicDefs.Effect(Kind)) { OverrideColor = new Color(255, 220, 160) });
			if (!TerralayerWorld.Active)
				tooltips.Add(new TooltipLine(Mod, "World", Loc.T("Only works in a Terralayer world")) { OverrideColor = new Color(170, 150, 150) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die")) { OverrideColor = new Color(150, 150, 170) });
		}
	}

	/// <summary>A Trinket set with a weapon rune: every weapon fights with that rune too, at half potency.</summary>
	public class RuneCharm : RelicItem
	{
		public override RelicKind Kind => RelicKind.RuneCharm;

		public RuneType Rune = RuneType.Ember;
		public Rarity Rarity = Rarity.Common;

		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			var lp = player.GetModPlayer<LegacyPlayer>();
			// Only one charm counts: the first equipped.
			if (TerralayerWorld.Active && lp.CharmRune == null)
				lp.CharmRune = new RuneSocket(Rune, Rarity, charm: true);
		}

		/// <summary>One equipped at a time.</summary>
		public override bool CanEquipAccessory(Player player, int slot, bool modded)
		{
			for (int i = 3; i < 10 && i < player.armor.Length; i++)
				if ((modded || i != slot) && player.armor[i].ModItem is RuneCharm)
					return false;
			// 1.4: the Demon Heart's slot counts too; still one charm at a time.
			return modded || DemonHeartSlot.Worn(player)?.ModItem is not RuneCharm;
		}

		public override void UpdateInventory(Player player) => Item.rare = RarityDefs.Vanilla(Rarity);

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				name.Text = Loc.T("{0} ({1} {2})", name.Text, RarityDefs.Name(Rarity), RuneDefs.Get(Rune).Name);
				name.OverrideColor = RarityDefs.Color(Rarity);
			}
			base.ModifyTooltips(tooltips);
			var lent = new RuneSocket(Rune, Rarity, charm: true);
			tooltips.Insert(Math.Min(tooltips.Count, tooltips.FindIndex(t => t.Name == "Effect") + 1),
				new TooltipLine(Mod, "Lent", Loc.T("  {0} Rune at half potency: {1}", RuneDefs.Get(Rune).Name,
					RuneDefs.Describe(new RuneGroup(Rune, new[] { RarityDefs.Potency(Rarity) * RuneSocket.CharmPotency }, 1)))) { OverrideColor = RuneDefs.Get(Rune).Color });
		}

		// The rune's glyph shows in the setting.
		public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			var mark = ModContent.Request<Texture2D>(RuneForms.GlyphPath(RuneFamily.Weapon, Rune.ToString())).Value;
			spriteBatch.Draw(mark, position + new Vector2(0f, 3f) * scale, null, RuneDefs.Get(Rune).Color, 0f, mark.Size() / 2f, scale * 0.6f, SpriteEffects.None, 0f);
		}

		public override void SaveData(TagCompound tag)
		{
			tag["rune"] = (byte)Rune;
			tag["rarity"] = (byte)Rarity;
		}

		public override void LoadData(TagCompound tag)
		{
			Rune = (RuneType)Math.Min(tag.GetByte("rune"), (byte)(RuneType.Count - 1));
			Rarity = (Rarity)Math.Min(tag.GetByte("rarity"), (byte)Rarity.Legendary);
		}

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)Rune);
			writer.Write((byte)Rarity);
		}

		public override void NetReceive(BinaryReader reader)
		{
			Rune = (RuneType)reader.ReadByte();
			Rarity = (Rarity)reader.ReadByte();
		}
	}

	public class AshenHeart : RelicItem { public override RelicKind Kind => RelicKind.AshenHeart; }
	public class PrismLens : RelicItem { public override RelicKind Kind => RelicKind.PrismLens; }
	public class ConductorBaton : RelicItem { public override RelicKind Kind => RelicKind.ConductorBaton; }
	public class HuntersMark : RelicItem { public override RelicKind Kind => RelicKind.HuntersMark; }
	public class CrackedHourglass : RelicItem { public override RelicKind Kind => RelicKind.CrackedHourglass; }
}
