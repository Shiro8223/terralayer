using System;
using Microsoft.Xna.Framework;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.6: a Sigil's class. The four damage classes, plus the secret Tide Sigil from Duke Fishron, which joins
	/// whatever class the other pieces share (see <see cref="ArmourSets"/>). Saved by name; add new values at the end.
	/// </summary>
	public enum SigilKind : byte
	{
		Melee,
		Ranged,
		Magic,
		Summon,
		Tide,
		Count
	}

	/// <summary>1.3.6: an armour piece's weight. None: a piece from outside the forge (an heir's starting set).</summary>
	public enum ArmourWeight : byte
	{
		None,
		Light,
		Medium,
		Heavy
	}

	public enum ArmourSlot : byte
	{
		Head,
		Body,
		Legs
	}

	public static class SigilDefs
	{
		public static string Name(SigilKind k) => k switch {
			SigilKind.Ranged => Loc.T("Ranged"),
			SigilKind.Magic => Loc.T("Magic"),
			SigilKind.Summon => Loc.T("Summon"),
			SigilKind.Tide => Loc.T("Tide"),
			_ => Loc.T("Melee")
		};

		public static Color Color(SigilKind k) => k == SigilKind.Tide ? new Color(80, 200, 230) : AttunementDefs.Color((Attunement)(byte)k);

		/// <summary>The class a Sigil serves; null for Tide, which takes the set's class.</summary>
		public static Attunement? ClassOf(SigilKind k) => k == SigilKind.Tide ? null : (Attunement)(byte)k;

		public static SigilKind Of(Attunement a) => (SigilKind)(byte)a;

		/// <summary>Attuned class damage per armour piece: Common +3% ... Legendary +8%.</summary>
		public static float PieceDamage(Rarity r) => r switch {
			Rarity.Common => 0.03f,
			Rarity.Uncommon => 0.04f,
			Rarity.Rare => 0.05f,
			Rarity.Epic => 0.06f,
			_ => 0.08f
		};

		/// <summary>Armour-rune sockets on a crafted piece: 1, or 2 from an Epic Sigil up.</summary>
		public static int Sockets(Rarity r) => r >= Rarity.Epic ? 2 : 1;

		public static DamageClass DamageOf(Attunement a) => a switch {
			Attunement.Ranged => DamageClass.Ranged,
			Attunement.Magic => DamageClass.Magic,
			Attunement.Summon => DamageClass.Summon,
			_ => DamageClass.Melee
		};
	}

	public static class WeightDefs
	{
		public static string Name(ArmourWeight w) => w switch {
			ArmourWeight.Light => Loc.T("Light"),
			ArmourWeight.Medium => Loc.T("Medium"),
			ArmourWeight.Heavy => Loc.T("Heavy"),
			_ => ""
		};

		public static Color Color(ArmourWeight w) => w switch {
			ArmourWeight.Light => new Color(170, 230, 255),
			ArmourWeight.Medium => new Color(220, 210, 160),
			ArmourWeight.Heavy => new Color(190, 170, 160),
			_ => new Color(170, 170, 180)
		};
	}

	/// <summary>
	/// 1.3.6, The Forge: the armour tables. Defence comes from a piece's tier and weight, not from the vanilla item, so
	/// any class can build tanky or glassy. A set's defence splits 30% helm, 40% chest, 30% legs.
	/// </summary>
	public static class ForgeDefs
	{
		public const int Tiers = 5;

		/// <summary>Full-set defence by [tier - 1, weight - 1] (Light, Medium, Heavy).</summary>
		private static readonly int[,] SetDefence = {
			{ 6, 9, 12 },
			{ 10, 15, 20 },
			{ 15, 22, 30 },
			{ 21, 31, 42 },
			{ 28, 42, 56 },
		};

		public static int SetTotal(int tier, ArmourWeight w) =>
			w == ArmourWeight.None ? 0 : SetDefence[Math.Clamp(tier, 1, Tiers) - 1, (int)w - 1];

		/// <summary>One piece's defence: the helm takes round(30%), the legs what's left after round(70%), the chest the middle.</summary>
		public static int Defence(int tier, ArmourWeight w, ArmourSlot s)
		{
			int total = SetTotal(tier, w);
			int helm = (int)Math.Round(total * 0.3, MidpointRounding.AwayFromZero);
			int upTo = (int)Math.Round(total * 0.7, MidpointRounding.AwayFromZero);
			return s switch {
				ArmourSlot.Head => helm,
				ArmourSlot.Body => upTo - helm,
				_ => total - upTo
			};
		}

		public static string SlotName(ArmourSlot s) => s switch {
			ArmourSlot.Head => Loc.T("Helm"),
			ArmourSlot.Body => Loc.T("Chest"),
			_ => Loc.T("Legs")
		};

		/// <summary>Each floor's material, by tier (= floor number).</summary>
		public static int MaterialType(int tier) => Math.Clamp(tier, 1, Tiers) switch {
			1 => ModContent.ItemType<AncientIron>(),
			2 => ModContent.ItemType<LivingrootFibre>(),
			3 => ModContent.ItemType<CinderIngot>(),
			4 => ModContent.ItemType<PrismShard>(),
			_ => ModContent.ItemType<TempleRelic>()
		};

		public static int TierOfMaterial(int type)
		{
			for (int t = 1; t <= Tiers; t++)
				if (MaterialType(t) == type)
					return t;
			return 0;
		}

		/// <summary>Crafting a piece: its tier's material (chest 4 per tier, helm and legs 3 per tier) and gold (5g / 4g per tier).</summary>
		public static int CraftMaterials(int tier, ArmourSlot s) => (s == ArmourSlot.Body ? 4 : 3) * Math.Clamp(tier, 1, Tiers);

		public static long CraftGold(int tier, ArmourSlot s) => (s == ArmourSlot.Body ? 5 : 4) * Math.Clamp(tier, 1, Tiers) * Coins.Gold;

		/// <summary>Salvaging a found piece gives back its Armour Base and a few of its tier's material (2 to 4).</summary>
		public static int SalvageMaterials(int tier) => 2 + Math.Clamp(tier, 1, Tiers) / 2;

		/// <summary>Swapping a crafted piece's Sigil costs a Wayshard (the old Sigil is destroyed).</summary>
		public const int ReattuneWayshards = 1;

		/// <summary>
		/// The Smithy's price to evolve a weapon into <paramref name="stage"/> (2 to 5): that floor's material, Refinement
		/// Shards and gold.
		/// </summary>
		public static (int materialTier, int materials, int shards, long gold) EvolveCost(int stage) => Math.Clamp(stage, 2, 5) switch {
			2 => (2, 8, 5, 10 * Coins.Gold),
			3 => (3, 12, 10, 20 * Coins.Gold),
			4 => (4, 16, 15, 40 * Coins.Gold),
			_ => (5, 20, 20, 80 * Coins.Gold)
		};

		/// <summary>The Legend Shrine: 5 of every floor's material and 50g.</summary>
		public const int LegendMaterials = 5;
		public static readonly long LegendGold = 50 * Coins.Gold;

		/// <summary>How many of <paramref name="type"/> a player carries (main inventory, coins and ammo slots included).</summary>
		public static int Count(Player p, int type)
		{
			int n = 0;
			for (int i = 0; i < Main.InventorySlotsTotal; i++)
				if (p.inventory[i].type == type)
					n += p.inventory[i].stack;
			return n;
		}

		/// <summary>Takes <paramref name="count"/> of <paramref name="type"/> from the inventory (call only after checking Count).</summary>
		public static void Take(Player p, int type, int count)
		{
			for (int i = 0; i < Main.InventorySlotsTotal && count > 0; i++) {
				Item it = p.inventory[i];
				if (it.type != type)
					continue;
				int take = Math.Min(count, it.stack);
				it.stack -= take;
				count -= take;
				if (it.stack <= 0)
					it.TurnToAir(fullReset: true);
			}
		}
	}
}
