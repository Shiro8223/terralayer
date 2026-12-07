using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.3.6: the rune merger, at either Runeforge (it replaces right-click fusing). Carried runes and Sigils, grouped by
	/// type and rarity, on the left: choose one to merge up. Every carried rune or Sigil on the right: click one twice to
	/// break it down into Rune Essence. The circle shows the recipe (see <see cref="RuneMerger"/>).
	/// </summary>
	public partial class RuneforgeUI
	{
		private bool merger;
		private int mergeType = -1;
		private Rarity mergeRarity;
		private int mergeExtra;
		private int breakSlot = -1;
		private DateTime breakAt = DateTime.MinValue;
		private DateTime mergedAt = DateTime.MinValue;

		private RuneMerger.MergeRecipe MergePlan() => RuneMerger.Plan(Main.LocalPlayer, mergeType, mergeRarity, mergeExtra);

		private static string MergeName(Item item) => item.ModItem is SigilItem s ? $"{RarityDefs.Name(s.Rarity)} {item.Name}" : Describe(item).name;

		private void RebuildMerger()
		{
			target = null;
			rune = null;
			controls.RemoveAllChildren();
			Player p = Main.LocalPlayer;
			var groups = Enumerable.Range(0, Main.InventorySlotsTotal)
				.Where(i => RuneMerger.Mergeable(p.inventory[i]) && !p.inventory[i].favorited)
				.GroupBy(i => (type: p.inventory[i].type, rarity: RuneMerger.RarityOf(p.inventory[i]).Value))
				.OrderBy(g => p.inventory[g.First()].ModItem is RuneItem ? 0 : p.inventory[g.First()].ModItem is ArmorRuneItem ? 1 : 2)
				.ThenByDescending(g => g.Count() >= RuneMerger.RunesNeeded(g.Key.rarity) / 2)
				.ThenBy(g => g.Key.type).ThenBy(g => g.Key.rarity)
				.ToList();
			if (!groups.Any(g => g.Key.type == mergeType && g.Key.rarity == mergeRarity)) {
				var first = groups.FirstOrDefault(g => g.Key.rarity < Rarity.Legendary);
				mergeType = first?.Key.type ?? -1;
				mergeRarity = first?.Key.rarity ?? Rarity.Common;
				mergeExtra = 0;
			}
			foreach (var g in groups) {
				var key = g.Key;
				Item sample = p.inventory[g.First()];
				int count = g.Count(), needed = RuneMerger.RunesNeeded(key.rarity);
				string sub = key.rarity >= Rarity.Legendary ? Loc.T("x{0}  |  the top rarity", count)
					: Loc.T("x{0}  |  {1} for {2} (half can be Essence)", count, needed, RarityDefs.Name(key.rarity + 1));
				vessels.Add(new ArcaneTile(sample, MergeName(sample), sub, RarityDefs.Color(key.rarity), () => mergeType == key.type && mergeRarity == key.rarity, () => {
					mergeType = key.type;
					mergeRarity = key.rarity;
					mergeExtra = 0;
					needsRebuild = true;
					SoundEngine.PlaySound(SoundID.Item8 with { Volume = 0.4f, Pitch = 0.5f });
				}));
			}
			if (groups.Count == 0)
				vessels.Add(Note(Loc.T("You carry no runes or Sigils. (Favourited ones are left out.)")));

			bool armed = (DateTime.UtcNow - breakAt).TotalSeconds < 3;
			for (int i = 0; i < Main.InventorySlotsTotal; i++) {
				Item item = p.inventory[i];
				if (!RuneMerger.Mergeable(item) || item.favorited)
					continue;
				int slot = i;
				int value = RuneMerger.EssenceValue(RuneMerger.RarityOf(item).Value);
				string sub = armed && breakSlot == slot ? Loc.T("[c/FF8C6E:Click again to break it into {0} Essence]", value) : Loc.T("{0} Essence  |  click twice to break down", value);
				runes.Add(new ArcaneTile(item, MergeName(item), sub, RarityDefs.Color(RuneMerger.RarityOf(item).Value), () => breakSlot == slot && (DateTime.UtcNow - breakAt).TotalSeconds < 3, () => {
					if (breakSlot == slot && (DateTime.UtcNow - breakAt).TotalSeconds < 3) {
						string name = MergeName(Main.LocalPlayer.inventory[slot]);
						int n = RuneMerger.BreakDown(Main.LocalPlayer, slot);
						if (n > 0) {
							SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.6f });
							Main.NewText(Loc.T("{0} breaks down into {1} Rune Essence.", name, n), new Color(200, 170, 255));
						}
						breakSlot = -1;
					}
					else {
						breakSlot = slot;
						breakAt = DateTime.UtcNow;
						SoundEngine.PlaySound(SoundID.MenuTick);
					}
					needsRebuild = true;
				}));
			}
			if (runes.Count == 0)
				runes.Add(Note(Loc.T("Nothing to break down.")));

			// MERGE, with the extra-rune feeder beside it (runes only: Sigils have no odds to raise).
			var go = new ArcaneButton(Loc.T("MERGE"), Merge, () => mergeType > 0 && MergePlan().CanPay(Main.LocalPlayer), true) {
				Price = () => mergeType > 0 && mergeRarity < Rarity.Legendary ? RuneMerger.Gold(mergeRarity + 1) : 0,
			};
			go.Width.Set(220, 0);
			go.Height.Set(42, 0);
			go.Left.Set(-110, 0.5f);
			go.Top.Set(-52, 1f);
			controls.Append(go);
			if (mergeType > 0 && RuneMerger.HasOdds(mergeType)) {
				var less = new ArcaneButton(Loc.T("Feed -1"), () => { mergeExtra = Math.Max(0, mergeExtra - 1); }, () => mergeExtra > 0, false);
				var more = new ArcaneButton(Loc.T("Feed +1"), () => { mergeExtra = MergePlan().Extra + 1; mergeExtra = MergePlan().Extra; }, () => {
					var rec = MergePlan();
					return rec.Runes < rec.Owned;
				}, false);
				less.Width.Set(100, 0);
				less.Height.Set(20, 0);
				less.Left.Set(118, 0.5f);
				less.Top.Set(-54, 1f);
				more.Width.Set(100, 0);
				more.Height.Set(20, 0);
				more.Left.Set(118, 0.5f);
				more.Top.Set(-31, 1f);
				controls.Append(less);
				controls.Append(more);
			}
			controls.Recalculate();
		}

		private void Merge()
		{
			Player p = Main.LocalPlayer;
			Item made = RuneMerger.Merge(p, mergeType, mergeRarity, mergeExtra);
			if (made == null) {
				Main.NewText(Loc.T("You can't cover that merge."), Color.OrangeRed);
				return;
			}
			SoundEngine.PlaySound(SoundID.Coins);
			SoundEngine.PlaySound(SoundID.Item37);
			int odds = RuneMerger.OddsOf(made);
			Main.NewText(odds >= 0 ? Loc.T("Merged: {0} ({1}% odds).", MergeName(made), odds) : Loc.T("Merged: {0}.", MergeName(made)), RarityDefs.Color(RuneMerger.RarityOf(made).Value));
			mergedAt = DateTime.UtcNow;
			// Follow the new rune up a tier if there are more to merge; otherwise the list picks the next group.
			mergeRarity = RuneMerger.RarityOf(made).Value;
			mergeExtra = 0;
			needsRebuild = true;
		}

		/// <summary>The merger in the circle: what comes out in the middle, the inputs around it, the recipe beneath.</summary>
		private void DrawMerger(SpriteBatch sb, Rectangle r, Vector2 c, float radius)
		{
			Player p = Main.LocalPlayer;
			int essence = ForgeDefs.Count(p, ModContent.ItemType<RuneEssence>());
			Royal.DrawItem(sb, ModContent.ItemType<RuneEssence>(), new Vector2(r.X + 18, r.Y + 14), 20, Color.White);
			Royal.Text(sb, Loc.T("{0} Rune Essence", essence), new Vector2(r.X + 32, r.Y + 4), new Color(210, 180, 255), 0.72f);
			if (mergeType <= 0) {
				Royal.Text(sb, Loc.T("RUNE MERGER"), new Vector2(c.X, c.Y - 30), new Color(220, 200, 255), 0.8f, 0.5f);
				Royal.Text(sb, Loc.T("Carry identical runes or Sigils to merge them."), new Vector2(c.X, c.Y), Mist, 0.72f, 0.5f, radius * 1.8f);
				return;
			}
			RuneMerger.MergeRecipe rec = MergePlan();
			if (rec.Top) {
				Royal.DrawItem(sb, mergeType, c, radius * 0.5f, Color.White);
				Royal.Text(sb, Loc.T("Legendary is the top rarity."), new Vector2(c.X, c.Y + radius + 26), Mist, 0.72f, 0.5f, r.Width - 30);
				return;
			}
			float t = Main.GlobalTimeWrappedHourly;
			float since = (float)(DateTime.UtcNow - mergedAt).TotalSeconds;
			Color to = RarityDefs.Color(rec.To);
			Royal.Glow(sb, new Rectangle((int)(c.X - radius * 0.6f), (int)(c.Y - radius * 0.6f), (int)(radius * 1.2f), (int)(radius * 1.2f)), to, 0.5f + 0.15f * (float)Math.Sin(t * 2f) + (since < 1f ? 1f - since : 0f));
			Royal.DrawItem(sb, mergeType, c + new Vector2(0, (float)Math.Sin(t * 2f) * 2f), radius * 0.42f, Color.White);
			Royal.Text(sb, RarityDefs.Name(rec.To).ToUpperInvariant(), new Vector2(c.X, c.Y + radius * 0.3f), to, 0.7f, 0.5f);

			// The inputs around the ring: runes you carry, then the ones Essence stands in for, then the extras.
			int shown = rec.Needed + rec.Extra;
			float ringR = radius * 0.78f;
			Color from = RarityDefs.Color(rec.From);
			for (int i = 0; i < shown; i++) {
				float a = -MathHelper.PiOver2 + i * MathHelper.TwoPi / shown + t * 0.1f;
				var at = c + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * ringR;
				bool have = i < rec.Runes;
				bool essenceSlot = !have && i < rec.Runes + rec.Substituted;
				SkillArt.DrawDisc(sb, at, 14f, new Color(10, 6, 22));
				SkillArt.DrawRing(sb, at, 14f, have ? (i >= rec.Needed ? Aether : from) : essenceSlot ? new Color(200, 140, 255) : new Color(255, 90, 90));
				if (have)
					Royal.DrawItem(sb, mergeType, at, 18f, Color.White);
				else if (essenceSlot)
					Royal.DrawItem(sb, ModContent.ItemType<RuneEssence>(), at, 16f, Color.White);
			}

			// The recipe, line by line, red where you're short.
			float y = c.Y + radius + 22;
			Color ok = Mist, bad = new(255, 120, 110);
			void Line(string text, bool good)
			{
				Royal.Text(sb, text, new Vector2(c.X, y), good ? ok : bad, 0.68f, 0.5f, r.Width - 30);
				y += 19;
			}
			string runeLine = Loc.T("{0} of {1} runes (you carry {2})", rec.Runes, rec.Needed, rec.Owned);
			if (rec.Substituted > 0)
				runeLine += Loc.T(", Essence stands in for {0}", rec.Substituted);
			Line(runeLine, rec.Runes + rec.Substituted >= rec.Needed);
			Line(Loc.T("{0} Rune Essence (you hold {1})", rec.Essence, rec.EssenceHeld), rec.EssenceHeld >= rec.Essence);
			if (rec.Material is var (mt, mn))
				Line(Loc.T("{0} {1} (you hold {2})", mn, Lang.GetItemNameValue(mt), rec.MaterialHeld), rec.MaterialHeld >= mn);
			if (rec.Odds >= 0)
				Line(Loc.T("Never fails. Result odds {0}% ({1} extra fed, +{2}% each)", rec.Odds, rec.Extra, RuneMerger.OverfeedBonus), true);
			else
				Line(Loc.T("Never fails."), true);
		}
	}
}
