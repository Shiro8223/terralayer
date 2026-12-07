using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Items
{
	/// <summary>Armour runes. Saved by name since 1.3.6 (and as numbers before): add new values only before Count.</summary>
	public enum ArmorRuneType : byte
	{
		Fortitude,
		Vigor,
		Swiftness,
		Warding,
		Renewal,
		Fury,
		Zephyr,
		Focus,
		Fortune,
		Thorns,
		// 1.3.6: class runes, so ranged, summon, magic and melee builds have choices of their own.
		Quiver,
		Leash,
		Flow,
		Edge,
		Count
	}

	public struct ArmorSocket
	{
		public ArmorRuneType Type;
		public Rarity Rarity;

		public ArmorSocket(ArmorRuneType type, Rarity rarity)
		{
			Type = type;
			Rarity = rarity;
		}

		/// <summary>An heir's starting runes are stored like this (type * 16 + rarity), and so were armour runes before 1.3.6.</summary>
		public int Encode() => (int)Type * 16 + (int)Rarity;

		public static ArmorSocket Decode(int v) => new((ArmorRuneType)(v / 16), (Rarity)(v % 16));

		/// <summary>1.3.6: saved as "Name/rarity", so a renumbered enum can't turn one rune into another.</summary>
		public string Save() => $"{Type}/{(int)Rarity}";

		public static bool TryLoad(string s, out ArmorSocket socket)
		{
			socket = default;
			string[] parts = s?.Split('/');
			if (parts == null || parts.Length != 2 || !Enum.TryParse(parts[0], out ArmorRuneType t) || t >= ArmorRuneType.Count || !int.TryParse(parts[1], out int r))
				return false;
			socket = new ArmorSocket(t, (Rarity)Math.Clamp(r, 0, (int)Rarity.Legendary));
			return true;
		}
	}

	public record ArmorRuneInfo(string NameText, Color Color)
	{
		public string Name => Loc.T(NameText);
	}

	public static class ArmorRuneDefs
	{
		private static readonly ArmorRuneInfo[] Infos = {
			new(Loc.N("Fortitude"), new Color(170, 170, 200)),
			new(Loc.N("Vigor"), new Color(230, 70, 80)),
			new(Loc.N("Swiftness"), new Color(120, 230, 200)),
			new(Loc.N("Warding"), new Color(110, 160, 255)),
			new(Loc.N("Renewal"), new Color(120, 230, 110)),
			new(Loc.N("Fury"), new Color(255, 120, 60)),
			new(Loc.N("Zephyr"), new Color(200, 240, 255)),
			new(Loc.N("Focus"), new Color(160, 120, 255)),
			new(Loc.N("Fortune"), new Color(255, 210, 60)),
			new(Loc.N("Thorns"), new Color(160, 200, 90)),
			new(Loc.N("Quiver"), new Color(120, 220, 120)),
			new(Loc.N("Leash"), new Color(200, 140, 255)),
			new(Loc.N("Flow"), new Color(110, 170, 255)),
			new(Loc.N("Edge"), new Color(255, 150, 90)),
		};

		public static ArmorRuneInfo Get(ArmorRuneType t) => Infos[(int)t];

		public static string Describe(ArmorSocket s)
		{
			float p = RarityDefs.Potency(s.Rarity);
			return s.Type switch {
				ArmorRuneType.Fortitude => Loc.T("+{0} defense", (int)(2 * p)),
				ArmorRuneType.Vigor => Loc.T("+{0} max life", (int)(10 * p)),
				ArmorRuneType.Swiftness => Loc.T("+{0}% movement speed", (int)(5 * p)),
				ArmorRuneType.Warding => Loc.T("{0}% less damage taken", (int)(3 * p)),
				ArmorRuneType.Renewal => Loc.T("+{0:0.#} life regeneration", p),
				ArmorRuneType.Fury => Loc.T("+{0}% crit chance", (int)(3 * p)),
				ArmorRuneType.Zephyr => p >= 1.7f ? Loc.T("Higher jumps, no fall damage") : Loc.T("Higher jumps"),
				ArmorRuneType.Focus => Loc.T("+{0} max mana, faster mana regen", (int)(15 * p)),
				ArmorRuneType.Fortune => Loc.T("+{0}% gold found", (int)(5 * p)),
				ArmorRuneType.Thorns => Loc.T("Reflect {0}% of contact damage", (int)(30 * p)),
				ArmorRuneType.Quiver => Loc.T("{0}% chance not to use ammo, +{1}% ranged crit", (int)(8 * p), (int)(3 * p)),
				ArmorRuneType.Leash => Loc.T("+{0}% whip range, +{1}% whip speed", (int)(10 * p), (int)(6 * p)),
				ArmorRuneType.Flow => Loc.T("{0}% lower mana cost", (int)(6 * p)),
				ArmorRuneType.Edge => Loc.T("+{0}% melee weapon size, +{1}% melee knockback", (int)(8 * p), (int)(10 * p)),
				_ => ""
			};
		}

		public static void Apply(Player player, ArmorSocket s)
		{
			float p = RarityDefs.Potency(s.Rarity);
			var sets = player.GetModPlayer<ArmourSets>();
			switch (s.Type) {
				case ArmorRuneType.Fortitude: player.statDefense += (int)(2 * p); break;
				case ArmorRuneType.Vigor: player.statLifeMax2 += (int)(10 * p); break;
				case ArmorRuneType.Swiftness: player.moveSpeed += 0.05f * p; break;
				case ArmorRuneType.Warding: player.endurance += 0.03f * p; break;
				case ArmorRuneType.Renewal: player.lifeRegen += (int)(2 * p); break;
				case ArmorRuneType.Fury: player.GetCritChance(DamageClass.Generic) += 3 * p; break;
				case ArmorRuneType.Zephyr:
					player.jumpSpeedBoost += 0.6f * p;
					if (p >= 1.7f)
						player.noFallDmg = true;
					break;
				case ArmorRuneType.Focus: player.statManaMax2 += (int)(15 * p); player.manaRegenBonus += (int)(10 * p); break;
				case ArmorRuneType.Fortune:
					player.GetModPlayer<LegacyPlayer>().ArmorGoldBonus += 0.05f * p;
					player.GetModPlayer<LegacyPlayer>().FortuneWorn = true;
					break;
				case ArmorRuneType.Thorns: player.thorns += 0.3f * p; break;
				case ArmorRuneType.Quiver:
					sets.AmmoSave += 0.08f * p;
					player.GetCritChance(DamageClass.Ranged) += 3 * p;
					break;
				case ArmorRuneType.Leash:
					player.whipRangeMultiplier += 0.10f * p;
					player.GetAttackSpeed(DamageClass.SummonMeleeSpeed) += 0.06f * p;
					break;
				case ArmorRuneType.Flow: player.manaCost -= 0.06f * p; break;
				case ArmorRuneType.Edge:
					sets.MeleeScale += 0.08f * p;
					player.GetKnockback(DamageClass.Melee) += 0.10f * p;
					break;
			}
		}

		/// <summary>1.3.6, Matched runes: the same armour rune on all three pieces adds a small bonus of its own.</summary>
		public static string DescribeMatched(ArmorRuneType t) => t switch {
			ArmorRuneType.Fortitude => Loc.T("+3 defense"),
			ArmorRuneType.Vigor => Loc.T("+20 max life"),
			ArmorRuneType.Swiftness => Loc.T("+5% movement speed"),
			ArmorRuneType.Warding => Loc.T("debuffs wear off 25% faster"),
			ArmorRuneType.Renewal => Loc.T("+1 life regeneration"),
			ArmorRuneType.Fury => Loc.T("+3% crit chance"),
			ArmorRuneType.Zephyr => Loc.T("no fall damage"),
			ArmorRuneType.Focus => Loc.T("+20 max mana"),
			ArmorRuneType.Fortune => Loc.T("+5% gold found"),
			ArmorRuneType.Thorns => Loc.T("reflect 20% more contact damage"),
			ArmorRuneType.Quiver => Loc.T("5% more chance not to use ammo"),
			ArmorRuneType.Leash => Loc.T("+5% summon damage"),
			ArmorRuneType.Flow => Loc.T("5% lower mana cost"),
			ArmorRuneType.Edge => Loc.T("+5% melee speed"),
			_ => ""
		};

		public static void ApplyMatched(Player player, ArmorRuneType t)
		{
			var sets = player.GetModPlayer<ArmourSets>();
			switch (t) {
				case ArmorRuneType.Fortitude: player.statDefense += 3; break;
				case ArmorRuneType.Vigor: player.statLifeMax2 += 20; break;
				case ArmorRuneType.Swiftness: player.moveSpeed += 0.05f; break;
				case ArmorRuneType.Warding: sets.DebuffWard = true; break;
				case ArmorRuneType.Renewal: player.lifeRegen += 2; break;
				case ArmorRuneType.Fury: player.GetCritChance(DamageClass.Generic) += 3; break;
				case ArmorRuneType.Zephyr: player.noFallDmg = true; break;
				case ArmorRuneType.Focus: player.statManaMax2 += 20; break;
				case ArmorRuneType.Fortune: player.GetModPlayer<LegacyPlayer>().ArmorGoldBonus += 0.05f; break;
				case ArmorRuneType.Thorns: player.thorns += 0.2f; break;
				case ArmorRuneType.Quiver: sets.AmmoSave += 0.05f; break;
				case ArmorRuneType.Leash: player.GetDamage(DamageClass.Summon) += 0.05f; break;
				case ArmorRuneType.Flow: player.manaCost -= 0.05f; break;
				case ArmorRuneType.Edge: player.GetAttackSpeed(DamageClass.Melee) += 0.05f; break;
			}
		}
	}

	/// <summary>
	/// Every real armour piece (helmet, chest, legs) carries armour-rune sockets. 1.3.6, The Forge: a piece can also have
	/// a tier and a weight, which set its defence (see <see cref="ForgeDefs"/>), and an attunement from a Sigil. Pieces
	/// crafted at the Smith (<see cref="Content.Items.CraftedArmour"/>) always have all three, plus a look from the
	/// Wardrobe; found pieces have a tier and weight and, 40% of the time, a Common or Uncommon attunement. An heir's
	/// starting armour has none of it and keeps its vanilla defence.
	/// </summary>
	public class RunedArmor : GlobalItem
	{
		public override bool InstancePerEntity => true;

		public List<ArmorSocket> Runes = new();
		/// <summary>1 to 5; 0 for armour from outside the forge (vanilla defence).</summary>
		public int Tier;
		public ArmourWeight Weight;
		public bool Attuned;
		public SigilKind Sigil;
		public Rarity SigilRarity;
		/// <summary>Crafted pieces: the vanilla item whose look it wears (0: the weight's default look).</summary>
		public int Look;

		/// <summary>The first socket, for code from before pieces had more than one.</summary>
		public bool HasRune
		{
			get => Runes.Count > 0;
			set {
				if (!value)
					Runes.Clear();
				else if (Runes.Count == 0)
					Runes.Add(default);
			}
		}

		public ArmorSocket Rune
		{
			get => Runes.Count > 0 ? Runes[0] : default;
			set {
				if (Runes.Count == 0)
					Runes.Add(value);
				else
					Runes[0] = value;
			}
		}

		public static bool IsArmor(Item item) => (item.headSlot >= 0 || item.bodySlot >= 0 || item.legSlot >= 0) && !item.vanity && !item.accessory;

		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => lateInstantiation && IsArmor(entity);

		public static RunedArmor Of(Item item) => item != null && !item.IsAir && item.TryGetGlobalItem(out RunedArmor r) ? r : null;

		public override GlobalItem Clone(Item from, Item to)
		{
			var clone = (RunedArmor)base.Clone(from, to);
			clone.Runes = new List<ArmorSocket>(Runes);
			return clone;
		}

		public static ArmourSlot SlotOf(Item item) => item.headSlot >= 0 ? ArmourSlot.Head : item.bodySlot >= 0 ? ArmourSlot.Body : ArmourSlot.Legs;

		public static bool IsCrafted(Item item) => item?.ModItem is Content.Items.CraftedArmour;

		/// <summary>A found piece: armour from the Depths with a tier (salvageable at the Smith), not a crafted one.</summary>
		public bool Found(Item item) => Tier > 0 && !IsCrafted(item);

		/// <summary>The class this piece's Sigil serves (null if it has none, or for Tide, which takes the set's class).</summary>
		public Attunement? Class => Attuned ? SigilDefs.ClassOf(Sigil) : null;

		/// <summary>
		/// Armour-rune sockets: a crafted piece has its Sigil's (1, or 2 from Epic), and its chest one more while the
		/// wearer has a full Medium set on; anything else has one.
		/// </summary>
		public int Capacity(Item item, Player wearer = null)
		{
			if (!IsCrafted(item))
				return 1;
			int n = SigilDefs.Sockets(SigilRarity);
			if (SlotOf(item) == ArmourSlot.Body && wearer != null && wearer.GetModPlayer<ArmourSets>().FullWeight == ArmourWeight.Medium && wearer.armor[1] == item)
				n++;
			return n;
		}

		/// <summary>The most sockets this piece can ever have (the Medium chest's extra one included): runes past Capacity stay but sleep.</summary>
		public int MaxCapacity(Item item) => IsCrafted(item) ? SigilDefs.Sockets(SigilRarity) + (SlotOf(item) == ArmourSlot.Body && Weight == ArmourWeight.Medium ? 1 : 0) : 1;

		public int DefenceValue(Item item) => Tier > 0 ? ForgeDefs.Defence(Tier, Weight, SlotOf(item)) : item.defense;

		/// <summary>Sets the item's defence from its tier and weight (vanilla adds item.defense; the tooltip shows it).</summary>
		public void SyncDefence(Item item)
		{
			if (Tier > 0 && TerralayerWorld.Active)
				item.defense = ForgeDefs.Defence(Tier, Weight, SlotOf(item));
		}

		public override void UpdateEquip(Item item, Player player)
		{
			if (!TerralayerWorld.Active)
				return;
			// Vanilla has already added item.defense this frame: correct it to the table, and keep it right from now on.
			if (Tier > 0) {
				int want = ForgeDefs.Defence(Tier, Weight, SlotOf(item));
				player.statDefense += want - item.defense;
				item.defense = want;
			}
			int cap = Capacity(item, player);
			for (int i = 0; i < Runes.Count && i < cap; i++)
				ArmorRuneDefs.Apply(player, Runes[i]);
		}

		public override void UpdateInventory(Item item, Player player) => SyncDefence(item);

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (!TerralayerWorld.Active)
				return;
			if (Tier > 0) {
				TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
				if (name != null && IsCrafted(item))
					name.Text = Loc.T("T{0} {1}", Tier, name.Text);
				tooltips.Add(new TooltipLine(Mod, "ArmourTier", Loc.T("Tier {0} {1} {2}: {3} defense", Tier, WeightDefs.Name(Weight), ForgeDefs.SlotName(SlotOf(item)).ToLowerInvariant(), ForgeDefs.Defence(Tier, Weight, SlotOf(item)))) { OverrideColor = WeightDefs.Color(Weight) });
				tooltips.Add(new TooltipLine(Mod, "ArmourWeight", ArmourSets.DescribeWeightPiece(Weight)) { OverrideColor = WeightDefs.Color(Weight) * 0.9f });
			}
			if (Attuned) {
				string cls = SigilDefs.Name(Sigil);
				string what = Sigil == SigilKind.Tide
					? Loc.T("+{0}% damage to the class your other pieces share", (int)Math.Round(SigilDefs.PieceDamage(SigilRarity) * 100))
					: Loc.T("+{0}% {1} damage", (int)Math.Round(SigilDefs.PieceDamage(SigilRarity) * 100), cls.ToLowerInvariant());
				tooltips.Add(new TooltipLine(Mod, "Attunement", Loc.T("Attuned: {0} ({1} Sigil): {2}", cls, RarityDefs.Name(SigilRarity), what)) { OverrideColor = SigilDefs.Color(Sigil) });
			}
			else if (Tier > 0)
				tooltips.Add(new TooltipLine(Mod, "Attunement", Loc.T("Not attuned")) { OverrideColor = new Color(140, 140, 150) });

			int cap = Capacity(item, Main.LocalPlayer);
			for (int i = 0; i < Runes.Count; i++) {
				ArmorSocket rune = Runes[i];
				bool asleep = i >= cap;
				tooltips.Add(new TooltipLine(Mod, "ArmorRune", Loc.T("{0} Rune ({1}): {2}", ArmorRuneDefs.Get(rune.Type).Name, RarityDefs.Name(rune.Rarity), ArmorRuneDefs.Describe(rune))
					+ (asleep ? Loc.T(" (asleep: needs a full Medium set)") : "")) { OverrideColor = asleep ? new Color(130, 130, 140) : RarityDefs.Color(rune.Rarity) });
			}
			for (int i = Runes.Count; i < cap; i++)
				tooltips.Add(new TooltipLine(Mod, "ArmorSocket", Loc.T("Empty armor-rune socket")) { OverrideColor = new Color(140, 140, 150) });
			if (Found(item))
				tooltips.Add(new TooltipLine(Mod, "Salvage", Loc.T("Salvage it at the Smith's Armoury for its Armour Base, materials and its look")) { OverrideColor = new Color(150, 150, 170) });
		}

		public override void SaveData(Item item, TagCompound tag)
		{
			if (Runes.Count > 0)
				tag["armorRunes"] = Runes.Select(r => r.Save()).ToList();
			if (Tier > 0) {
				tag["aTier"] = (byte)Tier;
				tag["aWeight"] = Weight.ToString();
			}
			if (Attuned) {
				tag["aSigil"] = Sigil.ToString();
				tag["aSigilRarity"] = (byte)SigilRarity;
			}
			if (Look > 0)
				tag["aLook"] = ItemID.Search.GetName(Look);
		}

		public override void LoadData(Item item, TagCompound tag)
		{
			Runes = new List<ArmorSocket>();
			if (tag.ContainsKey("armorRunes")) {
				foreach (string s in tag.GetList<string>("armorRunes"))
					if (ArmorSocket.TryLoad(s, out ArmorSocket sock))
						Runes.Add(sock);
			}
			else if (tag.ContainsKey("armorRune")) // before 1.3.6: one socket, type * 16 + rarity
				Runes.Add(ArmorSocket.Decode(tag.GetInt("armorRune")));
			Tier = tag.ContainsKey("aTier") ? Math.Clamp((int)tag.GetByte("aTier"), 1, ForgeDefs.Tiers) : 0;
			Weight = Tier > 0 && Enum.TryParse(tag.GetString("aWeight"), out ArmourWeight w) ? w : ArmourWeight.None;
			if (Tier > 0 && Weight == ArmourWeight.None)
				Weight = ArmourWeight.Medium;
			Attuned = tag.ContainsKey("aSigil") && Enum.TryParse(tag.GetString("aSigil"), out Sigil) && Sigil < SigilKind.Count;
			SigilRarity = Attuned ? (Rarity)Math.Clamp((int)tag.GetByte("aSigilRarity"), 0, (int)Rarity.Legendary) : Rarity.Common;
			Look = tag.ContainsKey("aLook") && ItemID.Search.TryGetId(tag.GetString("aLook"), out int look) ? look : 0;
			SyncDefence(item);
		}

		// 1.3.6: type and rarity go as separate bytes (the old single byte, type * 16 + rarity, overflowed past 15 runes).
		public override void NetSend(Item item, BinaryWriter writer)
		{
			writer.Write((byte)Runes.Count);
			foreach (ArmorSocket r in Runes) {
				writer.Write((byte)r.Type);
				writer.Write((byte)r.Rarity);
			}
			writer.Write((byte)Tier);
			writer.Write((byte)Weight);
			writer.Write(Attuned);
			writer.Write((byte)Sigil);
			writer.Write((byte)SigilRarity);
			writer.Write((short)Look);
		}

		public override void NetReceive(Item item, BinaryReader reader)
		{
			int n = reader.ReadByte();
			Runes = new List<ArmorSocket>(n);
			for (int i = 0; i < n; i++)
				Runes.Add(new ArmorSocket((ArmorRuneType)reader.ReadByte(), (Rarity)reader.ReadByte()));
			Tier = reader.ReadByte();
			Weight = (ArmourWeight)reader.ReadByte();
			Attuned = reader.ReadBoolean();
			Sigil = (SigilKind)reader.ReadByte();
			SigilRarity = (Rarity)reader.ReadByte();
			Look = reader.ReadInt16();
			SyncDefence(item);
		}
	}
}
