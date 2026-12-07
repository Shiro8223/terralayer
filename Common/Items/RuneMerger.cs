using System;
using System.Collections.Generic;
using System.Linq;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.ModLoader;

namespace Terralayer.Common.Items
{
	/// <summary>
	/// 1.3.6, the rune merger at the Runeforge (it replaces right-click fusing). Identical runes (same type and rarity)
	/// merge into one of the next rarity: 4 Commons, 5 Uncommons, 6 Rares or 7 Epics, plus Rune Essence, a floor
	/// material from Rare up, and gold. Up to half the runes can be replaced with Essence. The merge never fails; each
	/// extra rune fed in past the minimum adds 4% to the result's inscription odds. Unwanted runes break down into
	/// Essence (1 / 2 / 4 / 8 / 16 by rarity), so no rune is wasted. Sigils merge the same way (they have no odds).
	/// </summary>
	public static class RuneMerger
	{
		public const int OverfeedBonus = 4;

		/// <summary>The rarity of a rune or Sigil; null for anything else.</summary>
		public static Rarity? RarityOf(Item item) => item?.ModItem switch {
			RuneItem r => r.Rarity,
			ArmorRuneItem a => a.Rarity,
			SigilItem s => s.Rarity,
			_ => null
		};

		public static int OddsOf(Item item) => item?.ModItem switch {
			RuneItem r => r.Chance,
			ArmorRuneItem a => a.Chance,
			_ => -1
		};

		public static bool Mergeable(Item item) => item != null && !item.IsAir && RarityOf(item) != null;

		public static bool HasOdds(int type) => new Item(type).ModItem is RuneItem or ArmorRuneItem;

		/// <summary>Identical runes needed to merge up from <paramref name="from"/>: 4, 5, 6, 7.</summary>
		public static int RunesNeeded(Rarity from) => 4 + (int)from;

		/// <summary>What a rune or Sigil of this rarity breaks down into: 1, 2, 4, 8, 16 Essence.</summary>
		public static int EssenceValue(Rarity r) => 1 << (int)r;

		/// <summary>The Essence every merge from <paramref name="from"/> takes: two runes' worth (2, 4, 8, 16).</summary>
		public static int BaseEssence(Rarity from) => 2 * EssenceValue(from);

		/// <summary>The Essence that stands in for one missing rune: two runes' worth.</summary>
		public static int EssencePerRune(Rarity from) => 2 * EssenceValue(from);

		/// <summary>A floor material for the higher merges: 3 Cinder Ingots for Rare, 4 Prism Shards for Epic, 5 Temple Relics for Legendary.</summary>
		public static (int type, int count)? Material(Rarity to) => to switch {
			Rarity.Rare => (ForgeDefs.MaterialType(3), 3),
			Rarity.Epic => (ForgeDefs.MaterialType(4), 4),
			Rarity.Legendary => (ForgeDefs.MaterialType(5), 5),
			_ => null
		};

		public static long Gold(Rarity to) => to switch {
			Rarity.Uncommon => 1 * Coins.Gold,
			Rarity.Rare => 3 * Coins.Gold,
			Rarity.Epic => 8 * Coins.Gold,
			_ => 20 * Coins.Gold
		};

		/// <summary>The inventory slots holding a rune or Sigil of <paramref name="type"/> at <paramref name="rarity"/>, best odds first.</summary>
		public static List<int> Slots(Player p, int type, Rarity rarity) => Enumerable.Range(0, Main.InventorySlotsTotal)
			.Where(i => p.inventory[i].type == type && RarityOf(p.inventory[i]) == rarity && !p.inventory[i].favorited)
			.OrderByDescending(i => OddsOf(p.inventory[i])).ToList();

		/// <summary>What a merge would take and give.</summary>
		public struct MergeRecipe
		{
			public int Type;
			public Rarity From, To;
			public int Needed, Owned, Runes, Substituted, Extra, Essence, EssenceHeld;
			public (int type, int count)? Material;
			public int MaterialHeld;
			public long Gold;
			public int Odds;
			public bool Top;

			public bool CanPay(Player p) => !Top && Runes + Substituted >= Needed && EssenceHeld >= Essence
				&& (Material is not var (_, n) || MaterialHeld >= n) && p.CanAfford(Gold);
		}

		/// <summary>
		/// The merge of <paramref name="type"/> runes at <paramref name="from"/> with <paramref name="extra"/> runes fed past the
		/// minimum. Missing runes (up to half) are covered with Essence automatically.
		/// </summary>
		public static MergeRecipe Plan(Player p, int type, Rarity from, int extra)
		{
			var rec = new MergeRecipe { Type = type, From = from, To = from + 1, Top = from >= Rarity.Legendary };
			if (rec.Top)
				return rec;
			List<int> slots = Slots(p, type, from);
			rec.Needed = RunesNeeded(from);
			rec.Owned = slots.Count;
			rec.Substituted = Math.Clamp(rec.Needed - rec.Owned, 0, rec.Needed / 2);
			int base_ = rec.Needed - rec.Substituted;
			rec.Extra = Math.Clamp(extra, 0, Math.Max(0, rec.Owned - base_));
			rec.Runes = Math.Min(rec.Owned, base_ + rec.Extra);
			rec.Essence = BaseEssence(from) + rec.Substituted * EssencePerRune(from);
			rec.EssenceHeld = ForgeDefs.Count(p, ModContent.ItemType<RuneEssence>());
			rec.Material = Material(rec.To);
			rec.MaterialHeld = rec.Material is var (mt, _) ? ForgeDefs.Count(p, mt) : 0;
			rec.Gold = Gold(rec.To);
			if (HasOdds(type)) {
				int best = slots.Take(rec.Runes).Select(i => OddsOf(p.inventory[i])).DefaultIfEmpty(RuneOdds.Min(from)).Max();
				rec.Odds = RuneOdds.Clamp(rec.To, RuneOdds.Fused(rec.To, best) + OverfeedBonus * rec.Extra);
			}
			else
				rec.Odds = -1;
			return rec;
		}

		/// <summary>Pays for and makes the merge. Returns the new rune (already in the pack), or null.</summary>
		public static Item Merge(Player p, int type, Rarity from, int extra)
		{
			MergeRecipe rec = Plan(p, type, from, extra);
			if (!rec.CanPay(p) || !p.BuyItem(rec.Gold))
				return null;
			List<int> slots = Slots(p, type, from).Take(rec.Runes).ToList();
			Item sample = p.inventory[slots.Count > 0 ? slots[0] : 0];
			Item result = sample.ModItem switch {
				RuneItem r => RuneItem.Create(r.Kind, rec.To, chance: rec.Odds),
				ArmorRuneItem a => ArmorRuneItem.Create(a.Kind, rec.To, chance: rec.Odds),
				SigilItem s => SigilItem.Create(s.Kind, rec.To),
				_ => null
			};
			if (result == null)
				return null;
			ForgeDefs.Take(p, ModContent.ItemType<RuneEssence>(), rec.Essence);
			if (rec.Material is var (mt, mn))
				ForgeDefs.Take(p, mt, mn);
			int keep = slots[0];
			foreach (int i in slots)
				p.inventory[i].TurnToAir(fullReset: true);
			p.inventory[keep] = result;
			return result;
		}

		/// <summary>Breaks the rune or Sigil in <paramref name="slot"/> down into Essence. Returns how much.</summary>
		public static int BreakDown(Player p, int slot)
		{
			Item item = slot >= 0 && slot < Main.InventorySlotsTotal ? p.inventory[slot] : null;
			if (RarityOf(item) is not Rarity r)
				return 0;
			int n = EssenceValue(r) * Math.Max(1, item.stack);
			item.TurnToAir(fullReset: true);
			p.QuickSpawnItem(p.GetSource_Misc("RuneMerger"), ModContent.ItemType<RuneEssence>(), n);
			return n;
		}
	}
}
