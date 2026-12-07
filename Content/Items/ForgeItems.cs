using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Content.Items
{
	// =====================================================================================================
	// 1.3.6, The Forge: floor materials. One per floor, dropped by that floor's enemies and chests, with a big batch in
	// the guardian's hoard. They gate armour tiers, Smithy evolutions and the Legend Shrine. Lost on death.
	// =====================================================================================================
	public abstract class FloorMaterial : ModItem
	{
		public abstract int Tier { get; }

		public override string Texture => $"Terralayer/Assets/Materials/{Name}";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = Item.CommonMaxStack;
			Item.value = Item.sellPrice(silver: 2 * Tier);
			Item.rare = Tier switch { 1 => ItemRarityID.White, 2 => ItemRarityID.Green, 3 => ItemRarityID.Orange, 4 => ItemRarityID.LightPurple, _ => ItemRarityID.Yellow };
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "From", Loc.T("Floor material of the {0} (floor {1})", FloorDefs.Get(Tier).Name, Tier)) { OverrideColor = MaterialColor(Tier) });
			string evolve = Tier >= 2 ? Loc.T(", evolve weapons into stage {0} at the Smithy", Tier) : "";
			tooltips.Add(new TooltipLine(Mod, "Use", Loc.T("Crafts tier {0} armour at the Smith's Armoury{1}, and feeds the Legend Shrine", Tier, evolve)) { OverrideColor = new Color(255, 170, 90) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die")) { OverrideColor = new Color(150, 150, 170) });
		}

		public static Item Create(int tier, int stack = 1) => new(ForgeDefs.MaterialType(tier), Math.Max(1, stack));

		public static Color MaterialColor(int tier) => tier switch {
			1 => new Color(190, 180, 165),
			2 => new Color(140, 200, 90),
			3 => new Color(255, 120, 60),
			4 => new Color(200, 190, 255),
			_ => new Color(255, 200, 90)
		};
	}

	public class AncientIron : FloorMaterial { public override int Tier => 1; }
	public class LivingrootFibre : FloorMaterial { public override int Tier => 2; }
	public class CinderIngot : FloorMaterial { public override int Tier => 3; }
	public class PrismShard : FloorMaterial { public override int Tier => 4; }
	public class TempleRelic : FloorMaterial { public override int Tier => 5; }

	// =====================================================================================================
	// Sigils: a rune family that sets which damage class an item serves. Used in armour crafting at the Smith (the
	// piece's attunement) and on accessories at the Tinker's Bench (their modifier family). Kept by the Rune Vault.
	// =====================================================================================================
	public abstract class SigilItem : ModItem
	{
		public abstract SigilKind Kind { get; }

		public Rarity Rarity = Rarity.Common;

		/// <summary>How many the Runeweaver has left, while it sits in her shop (-1 elsewhere). Not saved.</summary>
		public int ShopStock = -1;

		public override string Texture => $"Terralayer/Assets/Sigils/{Kind}";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.buyPrice(silver: 60);
			Item.rare = RarityDefs.Vanilla(Rarity);
		}

		public static int TypeFor(SigilKind k) => k switch {
			SigilKind.Ranged => ModContent.ItemType<RangedSigil>(),
			SigilKind.Magic => ModContent.ItemType<MagicSigil>(),
			SigilKind.Summon => ModContent.ItemType<SummonSigil>(),
			SigilKind.Tide => ModContent.ItemType<TideSigil>(),
			_ => ModContent.ItemType<MeleeSigil>()
		};

		public static Item Create(SigilKind kind, Rarity rarity)
		{
			var item = new Item(TypeFor(kind));
			if (item.ModItem is SigilItem s) {
				s.Rarity = rarity;
				item.rare = RarityDefs.Vanilla(rarity);
			}
			return item;
		}

		public override void UpdateInventory(Player player) => Item.rare = RarityDefs.Vanilla(Rarity);

		// 1.4: drawn as its form (by rarity) with the class glyph on top.
		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Sigil, Kind.ToString(), Rarity, SigilDefs.Color(Kind), position, scale, 0f, drawColor);
			return false;
		}

		public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
		{
			RuneForms.Draw(spriteBatch, RuneFamily.Sigil, Kind.ToString(), Rarity, SigilDefs.Color(Kind), RuneForms.WorldCenter(Item), scale, rotation, lightColor);
			return false;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				// 1.4: the name gives the form ("Melee Sigil (Slab)").
				name.Text = Loc.T("{0} ({1})", name.Text, RuneForms.Form(Rarity));
				name.OverrideColor = RarityDefs.Color(Rarity);
			}
			tooltips.Add(new TooltipLine(Mod, "Rarity", Loc.T("{0} Sigil", RarityDefs.Name(Rarity))) { OverrideColor = RarityDefs.Color(Rarity) });
			int pct = (int)Math.Round(SigilDefs.PieceDamage(Rarity) * 100);
			int sockets = SigilDefs.Sockets(Rarity);
			string what = Kind == SigilKind.Tide
				? Loc.T("Armour: attunes a piece to whichever class your other pieces share (+{0}% of its damage, {1} armour-rune {^2:socket;sockets}). A Tidecaller's sets with Tide in them are 25% stronger", pct, sockets, sockets)
				: Loc.T("Armour: attunes a piece to {0} (+{1}% {2} damage, {3} armour-rune {^4:socket;sockets})", SigilDefs.Name(Kind), pct, SigilDefs.Name(Kind).ToLowerInvariant(), sockets, sockets);
			tooltips.Add(new TooltipLine(Mod, "Armour", what) { OverrideColor = SigilDefs.Color(Kind) });
			if (Kind != SigilKind.Tide)
				tooltips.Add(new TooltipLine(Mod, "Accessory", Loc.T("Accessory: sets its modifier family to {0} at the Tinker's Bench", SigilDefs.Name(Kind))) { OverrideColor = SigilDefs.Color(Kind) * 0.85f });
			if (ShopStock >= 0)
				tooltips.Add(new TooltipLine(Mod, "Stock", Loc.T("In stock: {0}", ShopStock)) { OverrideColor = ShopStock <= 1 ? new Color(255, 150, 90) : new Color(200, 190, 230) });
			tooltips.Add(new TooltipLine(Mod, "How", Loc.T("Used at the Smith: craft armour in the Armoury. Merge Sigils into higher rarities at the Runeforge")) { OverrideColor = new Color(150, 150, 170) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die. The Rune Vault at the Runeforge keeps it through any death")) { OverrideColor = new Color(150, 150, 170) });
		}

		public override void SaveData(TagCompound tag) => tag["rarity"] = (byte)Rarity;

		public override void LoadData(TagCompound tag) => Rarity = (Rarity)Math.Clamp((int)tag.GetByte("rarity"), 0, (int)Rarity.Legendary);

		public override void NetSend(BinaryWriter writer) => writer.Write((byte)Rarity);

		public override void NetReceive(BinaryReader reader) => Rarity = (Rarity)reader.ReadByte();
	}

	public class MeleeSigil : SigilItem { public override SigilKind Kind => SigilKind.Melee; }
	public class RangedSigil : SigilItem { public override SigilKind Kind => SigilKind.Ranged; }
	public class MagicSigil : SigilItem { public override SigilKind Kind => SigilKind.Magic; }
	public class SummonSigil : SigilItem { public override SigilKind Kind => SigilKind.Summon; }
	public class TideSigil : SigilItem { public override SigilKind Kind => SigilKind.Tide; }

	// =====================================================================================================
	// Armour Bases: the bare piece armour is crafted from. Sets the slot, tier and weight, which decide defence.
	// =====================================================================================================
	public abstract class ArmourBase : ModItem
	{
		public abstract ArmourSlot Slot { get; }

		public int Tier = 1;
		public ArmourWeight Weight = ArmourWeight.Medium;

		public override string Texture => $"Terralayer/Assets/Armour/{Slot switch { ArmourSlot.Head => "Helm", ArmourSlot.Body => "Chest", _ => "Legs" }}Base";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.sellPrice(silver: 20 * Tier);
			Item.rare = Math.Clamp(Tier - 1, 0, 4);
		}

		public static int TypeFor(ArmourSlot s) => s switch {
			ArmourSlot.Head => ModContent.ItemType<HelmBase>(),
			ArmourSlot.Body => ModContent.ItemType<ChestBase>(),
			_ => ModContent.ItemType<LegsBase>()
		};

		public static Item Create(ArmourSlot slot, int tier, ArmourWeight weight)
		{
			var item = new Item(TypeFor(slot));
			if (item.ModItem is ArmourBase b) {
				b.Tier = Math.Clamp(tier, 1, ForgeDefs.Tiers);
				b.Weight = weight == ArmourWeight.None ? ArmourWeight.Medium : weight;
				item.rare = Math.Clamp(b.Tier - 1, 0, 4);
			}
			return item;
		}

		public static Item Roll(int tier, Random rng) => Create((ArmourSlot)rng.Next(3), tier, (ArmourWeight)(1 + rng.Next(3)));

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null) {
				name.Text = Loc.T("T{0} {1} {2} Base", Tier, WeightDefs.Name(Weight), ForgeDefs.SlotName(Slot));
				name.OverrideColor = WeightDefs.Color(Weight);
			}
			tooltips.Add(new TooltipLine(Mod, "Defence", Loc.T("Crafts into a piece with {0} defense", ForgeDefs.Defence(Tier, Weight, Slot))) { OverrideColor = WeightDefs.Color(Weight) });
			tooltips.Add(new TooltipLine(Mod, "Weight", ArmourSets.DescribeWeightPiece(Weight)) { OverrideColor = WeightDefs.Color(Weight) * 0.9f });
			tooltips.Add(new TooltipLine(Mod, "Recipe", Loc.T("At the Smith's Armoury: this base + a Sigil + {0} {1} + {2}", ForgeDefs.CraftMaterials(Tier, Slot), Lang.GetItemNameValue(ForgeDefs.MaterialType(Tier)), Coins.FormatPlain(ForgeDefs.CraftGold(Tier, Slot)))) { OverrideColor = new Color(255, 170, 90) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die")) { OverrideColor = new Color(150, 150, 170) });
		}

		public override void SaveData(TagCompound tag)
		{
			tag["tier"] = (byte)Tier;
			tag["weight"] = Weight.ToString();
		}

		public override void LoadData(TagCompound tag)
		{
			Tier = Math.Clamp((int)tag.GetByte("tier"), 1, ForgeDefs.Tiers);
			Weight = Enum.TryParse(tag.GetString("weight"), out ArmourWeight w) && w != ArmourWeight.None ? w : ArmourWeight.Medium;
		}

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)Tier);
			writer.Write((byte)Weight);
		}

		public override void NetReceive(BinaryReader reader)
		{
			Tier = reader.ReadByte();
			Weight = (ArmourWeight)reader.ReadByte();
		}
	}

	public class HelmBase : ArmourBase { public override ArmourSlot Slot => ArmourSlot.Head; }
	public class ChestBase : ArmourBase { public override ArmourSlot Slot => ArmourSlot.Body; }
	public class LegsBase : ArmourBase { public override ArmourSlot Slot => ArmourSlot.Legs; }

	/// <summary>What an unwanted rune or Sigil breaks down into at the Runeforge's merger. Merges use it.</summary>
	public class RuneEssence : ModItem
	{
		public override string Texture => "Terralayer/Assets/Materials/RuneEssence";

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = Item.CommonMaxStack;
			Item.value = 0;
			Item.rare = ItemRarityID.LightPurple;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Use", Loc.T("Rune merges at the Runeforge use it, and it can stand in for missing runes")) { OverrideColor = new Color(200, 160, 255) });
			tooltips.Add(new TooltipLine(Mod, "From", Loc.T("Break down unwanted runes and Sigils at the Runeforge's merger to make more")) { OverrideColor = new Color(170, 170, 190) });
			tooltips.Add(new TooltipLine(Mod, "Keep", Loc.T("Kept if you return home alive; lost if you die. The Rune Vault at the Runeforge keeps it through any death")) { OverrideColor = new Color(150, 150, 170) });
		}
	}

	// =====================================================================================================
	// Crafted armour: one item per slot and weight. Tier, attunement, look and sockets live on the piece (RunedArmor).
	// Each has an equip slot of its own (drawn from a plain vanilla set), so no vanilla set bonus ever counts it; the
	// look chosen at crafting is drawn over it (ArmourSets.FrameEffects), and shown as its inventory icon.
	// =====================================================================================================
	public abstract class CraftedArmour : ModItem
	{
		public abstract ArmourSlot Slot { get; }
		public abstract ArmourWeight Weight { get; }

		private EquipType EquipKind => Slot switch { ArmourSlot.Head => EquipType.Head, ArmourSlot.Body => EquipType.Body, _ => EquipType.Legs };

		/// <summary>The weight's default look: Light a ninja's, Medium iron, Heavy platinum.</summary>
		public int DefaultLook => (Weight, Slot) switch {
			(ArmourWeight.Light, ArmourSlot.Head) => ItemID.NinjaHood,
			(ArmourWeight.Light, ArmourSlot.Body) => ItemID.NinjaShirt,
			(ArmourWeight.Light, _) => ItemID.NinjaPants,
			(ArmourWeight.Heavy, ArmourSlot.Head) => ItemID.PlatinumHelmet,
			(ArmourWeight.Heavy, ArmourSlot.Body) => ItemID.PlatinumChainmail,
			(ArmourWeight.Heavy, _) => ItemID.PlatinumGreaves,
			(_, ArmourSlot.Head) => ItemID.IronHelmet,
			(_, ArmourSlot.Body) => ItemID.IronChainmail,
			_ => ItemID.IronGreaves
		};

		public override string Texture => $"Terraria/Images/Item_{DefaultLook}";

		public override void Load()
		{
			int slot = Weight switch {
				ArmourWeight.Light => Slot switch { ArmourSlot.Head => ArmorIDs.Head.NinjaHood, ArmourSlot.Body => ArmorIDs.Body.NinjaShirt, _ => ArmorIDs.Legs.NinjaPants },
				ArmourWeight.Heavy => Slot switch { ArmourSlot.Head => ArmorIDs.Head.PlatinumHelmet, ArmourSlot.Body => ArmorIDs.Body.PlatinumChainmail, _ => ArmorIDs.Legs.PlatinumGreaves },
				_ => Slot switch { ArmourSlot.Head => ArmorIDs.Head.IronHelmet, ArmourSlot.Body => ArmorIDs.Body.IronChainmail, _ => ArmorIDs.Legs.IronGreaves },
			};
			string texture = Slot switch {
				ArmourSlot.Head => $"Terraria/Images/Armor_Head_{slot}",
				ArmourSlot.Body => $"Terraria/Images/Armor/Armor_{slot}",
				_ => $"Terraria/Images/Armor_Legs_{slot}"
			};
			EquipLoader.AddEquipTexture(Mod, texture, EquipKind, this);
		}

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 24;
			Item.maxStack = 1;
			Item.value = Item.sellPrice(silver: 50);
			Item.rare = ItemRarityID.Blue;
			Item.defense = 0; // set from the tier and weight (RunedArmor)
			int slot = EquipLoader.GetEquipSlot(Mod, Name, EquipKind);
			switch (Slot) {
				case ArmourSlot.Head: Item.headSlot = slot; break;
				case ArmourSlot.Body: Item.bodySlot = slot; break;
				default: Item.legSlot = slot; break;
			}
		}

		public override void UpdateInventory(Player player)
		{
			var r = RunedArmor.Of(Item);
			if (r != null && r.Attuned)
				Item.rare = RarityDefs.Vanilla(r.SigilRarity);
		}

		/// <summary>Creates a crafted piece: tier, attunement and look set, defence from the table.</summary>
		public static Item Create(ArmourSlot slot, ArmourWeight weight, int tier, SigilKind sigil, Rarity sigilRarity, int look)
		{
			int type = TypeFor(slot, weight);
			var item = new Item(type);
			var r = RunedArmor.Of(item);
			if (r != null) {
				r.Tier = Math.Clamp(tier, 1, ForgeDefs.Tiers);
				r.Weight = weight;
				r.Attuned = true;
				r.Sigil = sigil;
				r.SigilRarity = sigilRarity;
				r.Look = look;
				r.SyncDefence(item);
				item.rare = RarityDefs.Vanilla(sigilRarity);
			}
			return item;
		}

		public static int TypeFor(ArmourSlot slot, ArmourWeight weight) => (slot, weight) switch {
			(ArmourSlot.Head, ArmourWeight.Light) => ModContent.ItemType<LightHelm>(),
			(ArmourSlot.Head, ArmourWeight.Heavy) => ModContent.ItemType<HeavyHelm>(),
			(ArmourSlot.Head, _) => ModContent.ItemType<MediumHelm>(),
			(ArmourSlot.Body, ArmourWeight.Light) => ModContent.ItemType<LightChest>(),
			(ArmourSlot.Body, ArmourWeight.Heavy) => ModContent.ItemType<HeavyChest>(),
			(ArmourSlot.Body, _) => ModContent.ItemType<MediumChest>(),
			(_, ArmourWeight.Light) => ModContent.ItemType<LightLegs>(),
			(_, ArmourWeight.Heavy) => ModContent.ItemType<HeavyLegs>(),
			_ => ModContent.ItemType<MediumLegs>()
		};

		/// <summary>The look's item icon in place of the default one.</summary>
		private int IconType => RunedArmor.Of(Item) is RunedArmor r && r.Look > 0 ? r.Look : DefaultLook;

		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			int icon = IconType;
			if (icon == DefaultLook)
				return true;
			Main.instance.LoadItem(icon);
			Texture2D tex = TextureAssets.Item[icon].Value;
			Texture2D own = TextureAssets.Item[Type].Value;
			// The scale passed in fits our own icon into the slot; fit the look's icon the same way.
			float inventory = scale / Math.Min(1f, 32f / Math.Max(own.Width, own.Height));
			float s = inventory * Math.Min(1f, 32f / Math.Max(tex.Width, tex.Height));
			spriteBatch.Draw(tex, position, null, drawColor, 0f, tex.Size() / 2f, s, SpriteEffects.None, 0f);
			return false;
		}

		public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
		{
			int icon = IconType;
			if (icon == DefaultLook)
				return true;
			Main.instance.LoadItem(icon);
			Texture2D tex = TextureAssets.Item[icon].Value;
			Vector2 pos = Item.Bottom - Main.screenPosition - new Vector2(0, tex.Height / 2f);
			spriteBatch.Draw(tex, pos, null, lightColor, rotation, tex.Size() / 2f, scale, SpriteEffects.None, 0f);
			return false;
		}
	}

	public class LightHelm : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Head; public override ArmourWeight Weight => ArmourWeight.Light; }
	public class MediumHelm : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Head; public override ArmourWeight Weight => ArmourWeight.Medium; }
	public class HeavyHelm : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Head; public override ArmourWeight Weight => ArmourWeight.Heavy; }
	public class LightChest : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Body; public override ArmourWeight Weight => ArmourWeight.Light; }
	public class MediumChest : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Body; public override ArmourWeight Weight => ArmourWeight.Medium; }
	public class HeavyChest : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Body; public override ArmourWeight Weight => ArmourWeight.Heavy; }
	public class LightLegs : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Legs; public override ArmourWeight Weight => ArmourWeight.Light; }
	public class MediumLegs : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Legs; public override ArmourWeight Weight => ArmourWeight.Medium; }
	public class HeavyLegs : CraftedArmour { public override ArmourSlot Slot => ArmourSlot.Legs; public override ArmourWeight Weight => ArmourWeight.Heavy; }
}
