using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// The Smithy, one scene per service. The Forge: pick a weapon from the rack and it floats over the anvil while
	/// your Refinement Shards fly into the sockets, then strike to refine it. Tinker's Bench: pick a recipe and its
	/// accessories sit on the workbench beside what they make. Storefront: your spare gear on the Smith's shelves under
	/// price tags; click one to sell it. (The rules behind each live in Tinkering, Selling and RefinementShard.)
	/// </summary>
	public partial class SmithUI : UIState
	{
		private enum Tab { Refine, Armoury, Tinker, Sell }
		private const int TabCount = 4;

		public static readonly Color Ember = new(255, 140, 50);
		public static readonly Color Steel = new(150, 150, 165);

		private SmithFrame root;
		private UIElement page;
		private RichText purse, shards;
		private readonly SmithTab[] tabs = new SmithTab[TabCount];
		private Tab tab;
		private bool needsRebuild;

		// The forge's and bench's current choice.
		public static int SelectedWeapon = -1;
		public static int SelectedRecipe = -1;
		public static DateTime SelectedAt = DateTime.UtcNow;
		public static DateTime StruckAt = DateTime.MinValue;

		public override void OnInitialize()
		{
			root = new SmithFrame { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(0, 0.92f);
			root.MaxWidth.Set(1020, 0);
			root.Height.Set(0, 0.9f);
			root.MaxHeight.Set(660, 0);
			Append(root);

			shards = new RichText("", 0.95f, Color.White, false);
			shards.Left.Set(26, 0);
			shards.Top.Set(18, 0);
			root.Append(shards);

			purse = new RichText("", 0.84f, Color.White, false) { HAlign = 1f };
			purse.Left.Set(-56, 0);
			purse.Top.Set(18, 0);
			root.Append(purse);

			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(28, 0);
			close.Height.Set(28, 0);
			close.Left.Set(-40, 1f);
			close.Top.Set(12, 0);
			root.Append(close);

			// 1.3.6: the Armoury (armour crafting, salvage and re-attuning) sits beside the Forge.
			string[] names = { Loc.T("The Forge"), Loc.T("Armoury"), Loc.T("Tinker's Bench"), Loc.T("Storefront") };
			int[] icons = { ItemID.IronAnvil, ItemID.MythrilChainmail, ItemID.TinkerersWorkshop, ItemID.GoldCoin };
			for (int i = 0; i < TabCount; i++) {
				var which = (Tab)i;
				tabs[i] = new SmithTab(names[i], icons[i], () => { tab = which; needsRebuild = true; });
				tabs[i].Width.Set(176, 0);
				tabs[i].Height.Set(36, 0);
				tabs[i].Left.Set(-362 + i * 184, 0.5f);
				tabs[i].Top.Set(56, 0);
				root.Append(tabs[i]);
			}

			page = new UIElement();
			page.Left.Set(16, 0);
			page.Top.Set(104, 0);
			page.Width.Set(-32, 1f);
			page.Height.Set(-120, 1f);
			root.Append(page);
		}

		public void Open()
		{
			tab = Tab.Refine;
			Rebuild();
		}

		private void Rebuild()
		{
			page.RemoveAllChildren();
			for (int i = 0; i < TabCount; i++)
				tabs[i].Selected = (Tab)i == tab;
			switch (tab) {
				case Tab.Refine: BuildForge(); break;
				case Tab.Armoury: BuildArmoury(); break;
				case Tab.Tinker: if (attuneMode) BuildAttune(); else BuildBench(); break;
				case Tab.Sell: BuildStore(); break;
			}
			Recalculate();
		}

		private static Player Me => Main.LocalPlayer;

		public static int ShardCount() => Me.inventory.Where(i => i.type == ModContent.ItemType<RefinementShard>()).Sum(i => i.stack);

		/// <summary>Takes <paramref name="count"/> Refinement Shards from the pack (call only after checking ShardCount).</summary>
		public static void TakeShards(int count)
		{
			for (int i = 0; i < Me.inventory.Length && count > 0; i++) {
				Item it = Me.inventory[i];
				if (it.type != ModContent.ItemType<RefinementShard>())
					continue;
				int take = Math.Min(count, it.stack);
				it.stack -= take;
				count -= take;
				if (it.stack <= 0)
					it.TurnToAir(fullReset: true);
			}
		}

		/// <summary>A titled, scrolling list down the left of a scene.</summary>
		private UIList SideList(string title, int width)
		{
			var panel = new SidePanel(title);
			panel.Width.Set(width, 0);
			panel.Height.Set(0, 1f);
			page.Append(panel);
			var list = new UIList { ListPadding = 6f, ManualSortMethod = _ => { } };
			list.Left.Set(10, 0);
			list.Top.Set(40, 0);
			list.Width.Set(-30, 1f);
			list.Height.Set(-50, 1f);
			panel.Append(list);
			var bar = new RoyalScrollbar(list) { Track = new Color(40, 34, 34), Handle = Steel * 0.8f, HandleHot = Steel, Shine = Color.White * 0.4f };
			bar.Left.Set(-18, 1f);
			bar.Top.Set(44, 0);
			bar.Height.Set(-58, 1f);
			panel.Append(bar);
			list.SetScrollbar(bar);
			return list;
		}

		// ------------------------------------------------------------------ the forge

		private void BuildForge()
		{
			UIList rack = SideList(Loc.T("WEAPON RACK"), 300);
			var weapons = new List<int>();
			for (int i = 0; i < 50; i++)
				if (RefinedWeapon.Of(Me.inventory[i]) != null)
					weapons.Add(i);
			if (!weapons.Contains(SelectedWeapon)) {
				SelectedWeapon = weapons.Count > 0 ? weapons[0] : -1;
				SelectedAt = DateTime.UtcNow;
			}
			foreach (int slot in weapons) {
				int s = slot;
				rack.Add(new PickTile(Me.inventory[slot], () => SelectedWeapon == s, () => {
					SelectedWeapon = s;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.Item52 with { Volume = 0.5f });
				}, () => {
					var r = RefinedWeapon.Of(Me.inventory[s]);
					return r == null ? "" : r.Level >= RefinedWeapon.MaxLevel ? Loc.T("Fully refined") : $"+{r.Level - 1}  ->  +{r.Level}";
				}));
			}
			if (weapons.Count == 0)
				rack.Add(Note(Loc.T("You carry no weapons.")));

			var scene = new ForgeScene();
			scene.Left.Set(310, 0);
			scene.Width.Set(-310, 1f);
			scene.Height.Set(0, 1f);
			page.Append(scene);

			var strike = new ForgeButton(Loc.T("STRIKE THE ANVIL"), () => Refine(), () => CanRefine(out _, out _)) {
				Sub = () => {
					if (SelectedWeapon < 0 || RefinedWeapon.Of(Me.inventory[SelectedWeapon]) is not RefinedWeapon r || r.Level >= RefinedWeapon.MaxLevel)
						return null;
					int cost = RefinementShard.CostFor(r.Level), have = ShardCount();
					return Loc.T("[c/{0}:{1} shards (you hold {2})]   [c/FFD75A:{3}]", (have >= cost ? "E6B4FF" : "FF7A6E"), cost, have, Coins.FormatPlain(RefinementShard.FeeFor(r.Level)));
				},
			};
			strike.Width.Set(280, 0);
			strike.Height.Set(48, 0);
			strike.Left.Set(-286, 0.5f);
			strike.Top.Set(-54, 1f);
			scene.Append(strike);

			// 1.3.6: evolving is something you choose and pay for here, from refinement +3.
			var evolve = new ForgeButton(Loc.T("EVOLVE"), () => StartEvolve(), () => CanEvolve(out _)) {
				Sub = () => EvolveSub(),
			};
			evolve.Width.Set(280, 0);
			evolve.Height.Set(48, 0);
			evolve.Left.Set(6, 0.5f);
			evolve.Top.Set(-54, 1f);
			scene.Append(evolve);
		}

		private static bool CanRefine(out int cost, out long fee)
		{
			cost = 0;
			fee = 0;
			if (SelectedWeapon < 0 || RefinedWeapon.Of(Me.inventory[SelectedWeapon]) is not RefinedWeapon r || r.Level >= RefinedWeapon.MaxLevel)
				return false;
			cost = RefinementShard.CostFor(r.Level);
			fee = RefinementShard.FeeFor(r.Level);
			return ShardCount() >= cost && Me.CanAfford(fee);
		}

		private void Refine()
		{
			if (!CanRefine(out int cost, out long fee))
				return;
			var r = RefinedWeapon.Of(Me.inventory[SelectedWeapon]);
			if (r == null || !Me.BuyItem(fee))
				return;
			int left = cost;
			for (int i = 0; i < Me.inventory.Length && left > 0; i++) {
				Item it = Me.inventory[i];
				if (it.type != ModContent.ItemType<RefinementShard>())
					continue;
				int take = Math.Min(left, it.stack);
				it.stack -= take;
				left -= take;
				if (it.stack <= 0)
					it.TurnToAir(fullReset: true);
			}
			r.AddFusions(r.Level - r.Fusion);
			StruckAt = DateTime.UtcNow;
			SelectedAt = DateTime.UtcNow;
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Item52);
			CombatText.NewText(Me.Hitbox, RarityDefs.Color(r.Rarity), Loc.T("Refined to +{0}!", r.Level - 1), true);
			needsRebuild = true;
		}

		// ------------------------------------------------------------------ the tinker's bench

		private void BuildBench()
		{
			UIList list = SideList(Loc.T("RECIPES"), 320);
			var counts = Tinkering.Owned(Me);
			var ready = Tinkering.Recipes.Where(r => r.requiredItem.All(i => counts.GetValueOrDefault(i.type) > 0)).ToList();
			var partial = Tinkering.Recipes.Where(r => !ready.Contains(r) && r.requiredItem.Any(i => counts.GetValueOrDefault(i.type) > 0)).Take(16).ToList();
			var shown = ready.Concat(partial).ToList();
			int sel = SelectedRecipe;
			if (sel < 0 || sel >= Tinkering.Recipes.Count || !shown.Contains(Tinkering.Recipes[sel]))
				SelectedRecipe = shown.Count > 0 ? Tinkering.Recipes.IndexOf(shown[0]) : -1;

			list.Add(Heading(ready.Count > 0 ? Loc.T("Ready to merge") : Loc.T("Nothing merges yet"), ready.Count > 0 ? new Color(130, 230, 130) : Steel));
			foreach (Recipe rec in shown) {
				if (partial.Count > 0 && rec == partial[0])
					list.Add(Heading(Loc.T("You have part of these"), Steel));
				int idx = Tinkering.Recipes.IndexOf(rec);
				bool isReady = ready.Contains(rec);
				Recipe recipe = rec;
				list.Add(new PickTile(new Item(rec.createItem.type), () => SelectedRecipe == idx, () => {
					SelectedRecipe = idx;
					SelectedAt = DateTime.UtcNow;
					SoundEngine.PlaySound(SoundID.MenuTick);
				}, () => isReady ? Loc.T("Ready") : Loc.T("{0}/{1} parts", recipe.requiredItem.Count(i => counts.GetValueOrDefault(i.type) > 0), recipe.requiredItem.Count), dim: !isReady));
			}

			var scene = new BenchScene();
			scene.Left.Set(330, 0);
			scene.Width.Set(-330, 1f);
			scene.Height.Set(0, 1f);
			page.Append(scene);

			var merge = new ForgeButton(Loc.T("MERGE"), () => {
				if (SelectedRecipe >= 0 && Tinkering.Merge(Me, Tinkering.Recipes[SelectedRecipe])) {
					StruckAt = DateTime.UtcNow;
					needsRebuild = true;
				}
			}, () => SelectedRecipe >= 0 && BenchScene.Ready(Tinkering.Recipes[SelectedRecipe]) && Me.CanAfford(Tinkering.Fee(Tinkering.Recipes[SelectedRecipe]))
				&& ShardCount() >= Tinkering.ShardCost(Tinkering.Recipes[SelectedRecipe])) {
				Sub = () => {
					if (SelectedRecipe < 0)
						return null;
					Recipe rec = Tinkering.Recipes[SelectedRecipe];
					int cost = Tinkering.ShardCost(rec), have = ShardCount();
					return Loc.T("[c/{0}:{1} shards (you hold {2})]   [c/FFD75A:{3}]", (have >= cost ? "E6B4FF" : "FF7A6E"), cost, have, Coins.FormatPlain(Tinkering.Fee(rec)));
				},
			};
			merge.Width.Set(300, 0);
			merge.Height.Set(48, 0);
			merge.Left.Set(-150, 0.5f);
			merge.Top.Set(-54, 1f);
			scene.Append(merge);
			AppendAttuneToggle(scene);
		}

		// ------------------------------------------------------------------ the storefront

		private void BuildStore()
		{
			var store = new Storefront();
			store.Width.Set(0, 1f);
			store.Height.Set(0, 1f);
			page.Append(store);

			var list = new UIList { ListPadding = 4f, ManualSortMethod = _ => { } };
			list.Left.Set(24, 0);
			list.Top.Set(62, 0);
			list.Width.Set(-60, 1f);
			list.Height.Set(-62 - 70, 1f);
			store.Append(list);
			var bar = new RoyalScrollbar(list) { Track = Tavern.OakDeep, Handle = Tavern.Brass * 0.8f, HandleHot = Tavern.Brass, Shine = Color.White * 0.4f };
			bar.Left.Set(-26, 1f);
			bar.Top.Set(66, 0);
			bar.Height.Set(-62 - 78, 1f);
			store.Append(bar);
			list.SetScrollbar(bar);

			var lp = Me.GetModPlayer<LegacyPlayer>();
			var slots = Enumerable.Range(0, 50).Where(i => Selling.Sellable(Me.inventory[i], i, lp)).ToList();
			const int perShelf = 6;
			for (int i = 0; i < slots.Count; i += perShelf) {
				var shelf = new Shelf();
				shelf.Width.Set(0, 1f);
				shelf.Height.Set(124, 0);
				for (int j = 0; j < perShelf && i + j < slots.Count; j++) {
					int slot = slots[i + j];
					var cell = new SellCell(slot, () => {
						if (Selling.Sell(Me, slot))
							needsRebuild = true;
					});
					cell.Left.Set(0, j / (float)perShelf);
					cell.Width.Set(-8, 1f / perShelf);
					cell.Height.Set(110, 0);
					shelf.Append(cell);
				}
				list.Add(shelf);
			}
			if (slots.Count == 0)
				list.Add(UIFactory.Text(Loc.T("The shelves are bare: your pack holds no spare weapons, armour or accessories. (Equipped gear, the item in your hand, favourited items and your class weapon are never offered.)"), 0.82f, Tavern.Cream));
		}

		// ------------------------------------------------------------------ widgets

		private static UIElement Heading(string text, Color color)
		{
			var t = UIFactory.Text(text.ToUpperInvariant(), 0.74f, color, wrapped: false);
			t.Height.Set(22, 0);
			return t;
		}

		private static UIElement Note(string text)
		{
			var t = UIFactory.Text(text, 0.76f, new Color(215, 205, 195));
			t.Height.Set(40, 0);
			return t;
		}

		public override void Update(GameTime gameTime)
		{
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			base.Update(gameTime);
			// The storefront is about the shop: no shard or purse readouts there.
			bool store = tab == Tab.Sell;
			shards.SetText(store ? "" : tab == Tab.Armoury ? MaterialsText() : Loc.T("[i:{0}] [c/E6B4FF:{1} refinement shards]", ModContent.ItemType<RefinementShard>(), ShardCount()));
			purse.SetText(store ? "" : Coins.PurseAndSafe(Me));
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>The Smithy's frame: soot-dark stone, a forge glow from below, an iron border with rivets, the title.</summary>
	public class SmithFrame : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			D.Rect(sb, new Rectangle(r.X + 10, r.Y + 14, r.Width, r.Height), Color.Black * 0.55f);
			Royal.VGradient(sb, r, new Color(30, 26, 26), new Color(12, 9, 9), 12);
			for (int y = r.Y + 30, row = 0; y < r.Bottom; y += 34, row++)
				for (int x = r.X + (row % 2 == 0 ? 0 : 40); x < r.Right; x += 80)
					D.Border(sb, new Rectangle(x, y, Math.Min(80, r.Right - x), Math.Min(34, r.Bottom - y)), Color.Black * 0.18f, 1);
			float flick = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 5f);
			Royal.Glow(sb, new Rectangle(r.X - r.Width / 4, r.Bottom - r.Height / 2, r.Width * 3 / 2, r.Height), SmithUI.Ember, 0.18f * flick);
			D.Border(sb, r, new Color(70, 66, 70), 4);
			D.Border(sb, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), new Color(24, 20, 20), 2);
			for (int x = r.X + 18; x < r.Right - 10; x += 60) {
				Tavern.Nail(sb, new Vector2(x, r.Y + 2), 5);
				Tavern.Nail(sb, new Vector2(x, r.Bottom - 2), 5);
			}
			Royal.Glow(sb, new Rectangle(r.Center.X - 220, r.Y - 4, 440, 60), SmithUI.Ember, 0.25f * flick);
			Royal.Text(sb, Loc.T("THE SMITHY"), new Vector2(r.Center.X, r.Y + 10), new Color(255, 200, 140), 0.66f, 0.5f, r.Width * 0.4f, big: true);
		}
	}

	/// <summary>A heavy iron tab with its tool's icon; the chosen one glows like hot metal.</summary>
	public class SmithTab : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly int icon;
		public bool Selected;

		public SmithTab(string text, int icon, Action onClick)
		{
			this.textRaw = text;
			this.icon = icon;
			OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuOpen);
				onClick?.Invoke();
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering;
			if (Selected)
				Royal.Glow(sb, new Rectangle(r.X - 20, r.Y - 14, r.Width + 40, r.Height + 28), SmithUI.Ember, 0.35f);
			Royal.VGradient(sb, r, Selected ? new Color(96, 60, 40) : hover ? new Color(70, 64, 66) : new Color(52, 48, 50), new Color(20, 18, 18), 6);
			D.Border(sb, r, Selected ? SmithUI.Ember : new Color(110, 106, 112), Selected ? 2 : 1);
			Tavern.Nail(sb, new Vector2(r.X + 7, r.Y + 7), 3);
			Tavern.Nail(sb, new Vector2(r.Right - 7, r.Y + 7), 3);
			Royal.DrawItem(sb, icon, new Vector2(r.X + 26, r.Center.Y), 22, Color.White);
			Royal.Text(sb, text, new Vector2(r.X + 44, r.Center.Y - 9), Selected || hover ? Color.White : new Color(210, 205, 205), 0.84f, 0f, r.Width - 52);
		}
	}

	/// <summary>A dark recessed panel with a stamped title, for the lists beside each scene.</summary>
	public class SidePanel : UIElement
	{
		private readonly string titleRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string title => Loc.T(titleRaw);
		public SidePanel(string title) => this.titleRaw = title;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Royal.VGradient(sb, r, new Color(22, 19, 19) * 0.95f, new Color(10, 8, 8) * 0.95f, 8);
			D.Border(sb, r, new Color(80, 74, 76), 2);
			Royal.Text(sb, title, new Vector2(r.X + 14, r.Y + 10), SmithUI.Steel, 0.8f);
			D.Rect(sb, new Rectangle(r.X + 12, r.Y + 32, r.Width - 24, 1), SmithUI.Steel * 0.4f);
		}
	}

	/// <summary>A selectable row in a side list: the item, its name and a short status. Hover for the tooltip.</summary>
	public class PickTile : UIElement
	{
		private readonly Item item;
		private readonly Func<bool> selected;
		private readonly Func<string> status;
		private readonly bool dim;

		public PickTile(Item item, Func<bool> selected, Action onPick, Func<string> status, bool dim = false)
		{
			this.item = item;
			this.selected = selected;
			this.status = status;
			this.dim = dim;
			Width.Set(0, 1f);
			Height.Set(46, 0);
			OnLeftClick += (_, _) => onPick();
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool sel = selected();
			bool hover = IsMouseHovering;
			var w = RefinedWeapon.Of(item);
			Color grade = w != null ? RarityDefs.Color(w.Rarity) : new Color(200, 200, 210);
			if (sel)
				Royal.Glow(sb, new Rectangle(r.X - 10, r.Y - 8, r.Width + 20, r.Height + 16), SmithUI.Ember, 0.3f);
			D.Rect(sb, r, sel ? new Color(70, 44, 30) : hover ? new Color(44, 38, 38) : new Color(30, 26, 26));
			D.Border(sb, r, sel ? SmithUI.Ember : new Color(70, 64, 66), sel ? 2 : 1);
			var icon = new Rectangle(r.X + 6, r.Y + 6, 34, 34);
			D.Rect(sb, icon, Color.Black * 0.4f);
			if (item != null && !item.IsAir)
				ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, icon.Center.ToVector2(), 1f, 30f, dim ? Color.Gray : Color.White);
			string name = item?.Name ?? "";
			if (w != null && w.Level > 1)
				name += $" +{w.Level - 1}";
			Royal.Text(sb, name, new Vector2(r.X + 48, r.Y + 5), dim ? Color.Gray : grade, 0.78f, 0f, r.Width - 56);
			Royal.Text(sb, status(), new Vector2(r.X + 48, r.Y + 25), dim ? new Color(140, 130, 130) : new Color(220, 190, 150), 0.66f, 0f, r.Width - 56);
			if (hover && item != null && !item.IsAir) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
			}
		}
	}

	/// <summary>A hot-iron button: glowing when it can be used, cold grey when it can't.</summary>
	public class ForgeButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly Func<bool> enabled;
		/// <summary>A live line under the label (the shard cost and how many you hold).</summary>
		public Func<string> Sub;

		public ForgeButton(string text, Action onClick, Func<bool> enabled)
		{
			this.textRaw = text;
			this.enabled = enabled;
			OnLeftClick += (_, _) => {
				if (enabled())
					onClick();
				else
					SoundEngine.PlaySound(SoundID.MenuClose);
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool on = enabled();
			bool hover = IsMouseHovering && on;
			float flick = 0.8f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f);
			if (on)
				Royal.Glow(sb, new Rectangle(r.X - 30, r.Y - 24, r.Width + 60, r.Height + 48), SmithUI.Ember, (hover ? 0.55f : 0.35f) * flick);
			Royal.VGradient(sb, r, on ? (hover ? new Color(220, 110, 40) : new Color(170, 76, 30)) : new Color(60, 56, 58), on ? new Color(70, 26, 10) : new Color(26, 24, 24), 8);
			D.Border(sb, r, on ? new Color(255, 200, 120) : new Color(90, 86, 90), 2);
			string sub = Sub?.Invoke();
			if (string.IsNullOrEmpty(sub))
				Royal.Text(sb, text, new Vector2(r.Center.X, r.Center.Y - Royal.Measure(text, 0.95f).Y * 0.4f), on ? Color.White : new Color(150, 145, 145), 0.95f, 0.5f, r.Width - 20);
			else {
				Royal.Text(sb, text, new Vector2(r.Center.X, r.Y + 5), on ? Color.White : new Color(150, 145, 145), 0.9f, 0.5f, r.Width - 20);
				Terraria.UI.Chat.ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, sub,
					new Vector2(r.Center.X - FontAssets.MouseText.Value.MeasureString(System.Text.RegularExpressions.Regex.Replace(sub, @"\[[ci]/[^:\]]*:([^\]]*)\]", "$1")).X * 0.36f, r.Y + 26), Color.White, 0f, Vector2.Zero, new Vector2(0.72f));
			}
		}
	}

	/// <summary>
	/// The forge: a smithing table before a glowing hearth. The chosen weapon rests on an engraved iron plate in the
	/// middle of the table, and the shard sockets ring around it, filling one by one (each lit socket sends a thread of
	/// light into the plate). What the strike will do is written above and below. Sparks fly when the hammer falls.
	/// </summary>
	public class ForgeScene : UIElement
	{
		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		public static void DrawBig(SpriteBatch sb, int type, Vector2 center, float scale, Color color)
		{
			if (type <= 0)
				return;
			Main.instance.LoadItem(type);
			Texture2D tex = TextureAssets.Item[type].Value;
			Rectangle frame = Main.itemAnimations[type] != null ? Main.itemAnimations[type].GetFrame(tex) : tex.Frame();
			sb.Draw(tex, center, frame, color, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			float t = Main.GlobalTimeWrappedHourly;
			float flick = 0.8f + 0.12f * (float)Math.Sin(t * 7f) + 0.08f * (float)Math.Sin(t * 17f);

			// The back wall: dark brick, the hearth's glow rising from behind the table, a few embers.
			Royal.VGradient(sb, r, new Color(28, 22, 20), new Color(10, 7, 7), 8);
			for (int y = r.Y, row = 0; y < r.Bottom; y += 22, row++)
				for (int x = r.X + (row % 2 == 0 ? 0 : 24); x < r.Right; x += 48)
					D.Border(sb, new Rectangle(x, y, Math.Min(48, r.Right - x), Math.Min(22, r.Bottom - y)), Color.Black * 0.2f, 1);
			Royal.Glow(sb, new Rectangle(r.Center.X - 360, r.Y + 20, 720, r.Height), SmithUI.Ember, 0.28f * flick);
			for (int i = 0; i < 24; i++) {
				float y = r.Bottom - (Hash(i, 2) * r.Height + t * (24 + 30 * Hash(i, 3))) % r.Height;
				float x = r.Center.X + (Hash(i, 4) - 0.5f) * r.Width * 0.8f + (float)Math.Sin(t * 2 + i) * 10;
				Royal.Glow(sb, new Rectangle((int)x - 4, (int)y - 4, 8, 8), new Color(255, 170, 60), 0.7f * ((y - r.Y) / r.Height));
			}

			// The shards you hold, large, in the corner.
			int held = SmithUI.ShardCount();
			Royal.Glow(sb, new Rectangle(r.X - 10, r.Y - 10, 150, 80), new Color(200, 120, 255), 0.35f);
			Royal.DrawItem(sb, ModContent.ItemType<RefinementShard>(), new Vector2(r.X + 28, r.Y + 30), 30, Color.White);
			Royal.Text(sb, held.ToString(), new Vector2(r.X + 50, r.Y + 14), new Color(235, 200, 255), 0.6f, 0f, big: true);
			Royal.Text(sb, "shards", new Vector2(r.X + 52, r.Y + 42), new Color(200, 180, 220), 0.66f);

			// The table: an oak top, a darker front edge and two stout legs.
			int tableH = Math.Clamp(r.Height - 240, 140, 290); // leaves room for three lines and the strike button below
			int tableW = Math.Min(r.Width - 60, 600);
			var top = new Rectangle(r.Center.X - tableW / 2, r.Y + 76, tableW, tableH);
			var edge = new Rectangle(top.X - 6, top.Bottom, top.Width + 12, 16);
			foreach (int lx in new[] { edge.X + 26, edge.Right - 26 - 22 })
				Royal.VGradient(sb, new Rectangle(lx, edge.Bottom, 22, 22), new Color(70, 46, 28), new Color(30, 18, 10), 3);
			D.Rect(sb, new Rectangle(top.X + 8, top.Y + 10, top.Width, top.Height + 16), Color.Black * 0.45f);
			Tavern.Wood(sb, top, new Color(190, 150, 115), 2);
			Royal.VGradient(sb, top, Color.White * 0.08f, Color.Black * 0.25f, 6);
			D.Border(sb, top, Tavern.OakDeep, 2);
			Tavern.Wood(sb, edge, new Color(120, 88, 62), 7);
			D.Border(sb, edge, Tavern.OakDeep, 2);
			D.Rect(sb, new Rectangle(edge.X, edge.Y, edge.Width, 2), Tavern.Cream * 0.25f);

			// The engraved iron plate in the middle of the table.
			var c = new Vector2(top.Center.X, top.Center.Y);
			float plateR = Math.Min(tableH * 0.3f, 88f);
			SkillArt.DrawDisc(sb, c + new Vector2(3, 5), plateR, Color.Black * 0.5f);
			SkillArt.DrawDisc(sb, c, plateR, new Color(62, 58, 66));
			SkillArt.DrawDisc(sb, c, plateR - 6, new Color(34, 32, 38));
			SkillArt.DrawRing(sb, c, plateR, new Color(120, 116, 128));
			SkillArt.DrawRing(sb, c, plateR - 10, SmithUI.Ember * 0.35f);
			for (int i = 0; i < 24; i++) {
				float a = i * MathHelper.TwoPi / 24f;
				var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
				D.Line(sb, c + dir * (plateR - 6), c + dir * (plateR - (i % 3 == 0 ? 14 : 10)), new Color(150, 146, 156) * 0.5f, 1f);
			}

			Player me = Main.LocalPlayer;
			int slot = SmithUI.SelectedWeapon;
			Item weapon = slot >= 0 ? me.inventory[slot] : null;
			var w = RefinedWeapon.Of(weapon);
			float tx = r.Center.X;
			if (w == null) {
				Royal.Text(sb, Loc.T("Choose a weapon from the rack."), new Vector2(tx, r.Y + 30), new Color(220, 200, 180), 0.9f, 0.5f);
				return;
			}

			// The weapon on the plate, glowing in its grade's colour.
			Color grade = RarityDefs.Color(w.Rarity);
			bool maxed = w.Level >= RefinedWeapon.MaxLevel;
			Royal.Glow(sb, new Rectangle((int)(c.X - plateR * 1.3f), (int)(c.Y - plateR * 1.3f), (int)(plateR * 2.6f), (int)(plateR * 2.6f)), maxed ? Royal.Gold : grade, 0.45f + 0.1f * (float)Math.Sin(t * 2f));
			Main.instance.LoadItem(weapon.type);
			Texture2D wt = TextureAssets.Item[weapon.type].Value;
			float bob = (float)Math.Sin(t * 2f) * 2f;
			DrawBig(sb, weapon.type, c + new Vector2(0, bob), Math.Min(3f, plateR * 1.35f / Math.Max(wt.Width, wt.Height)), Color.White);

			// Above the table: the weapon and the step this strike takes.
			Royal.Text(sb, $"{RarityDefs.Name(w.Rarity)} {weapon.Name}", new Vector2(tx, r.Y + 10), grade, 0.92f, 0.5f, r.Width - 340);
			if (maxed) {
				Royal.Text(sb, Loc.T("FULLY REFINED"), new Vector2(tx, r.Y + 34), Royal.Gold, 0.42f, 0.5f, big: true);
				Royal.Text(sb, Loc.T("The Smith has nothing more to teach this blade."), new Vector2(tx, edge.Bottom + 30), new Color(255, 215, 120), 0.78f, 0.5f, r.Width - 40);
				return;
			}
			Royal.Text(sb, $"+{w.Level - 1}   ->   +{w.Level}", new Vector2(tx, r.Y + 32), Color.White, 0.42f, 0.5f, big: true);

			// The shard sockets, ringed around the plate on the table, filling one by one after a weapon is chosen.
			int cost = RefinementShard.CostFor(w.Level);
			long fee = RefinementShard.FeeFor(w.Level);
			int have = SmithUI.ShardCount();
			float picked = (float)(DateTime.UtcNow - SmithUI.SelectedAt).TotalSeconds;
			float ringR = Math.Min(plateR + 30f, tableH / 2f - 16f);
			float socketR = Math.Min(12f, MathHelper.Pi * ringR / cost - 3f);
			int shardType = ModContent.ItemType<RefinementShard>();
			for (int i = 0; i < cost; i++) {
				float a = -MathHelper.PiOver2 + i * MathHelper.TwoPi / cost;
				var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
				Vector2 p = c + dir * ringR;
				bool filled = i < have && picked > 0.1f + i * 0.07f;
				// The socket: a dark hollow cut into the oak.
				SkillArt.DrawDisc(sb, p, socketR + 2, Color.Black * 0.35f);
				SkillArt.DrawDisc(sb, p, socketR, new Color(30, 20, 14));
				SkillArt.DrawRing(sb, p, socketR, filled ? new Color(230, 160, 255) : i < have ? new Color(120, 90, 140) : new Color(160, 60, 50));
				if (filled) {
					float pop = MathHelper.Clamp((picked - 0.1f - i * 0.07f) / 0.15f, 0f, 1f);
					// A thread of light from the shard into the plate.
					D.Line(sb, p - dir * socketR, c + dir * (plateR - 4), new Color(220, 150, 255, 0) * (0.35f + 0.15f * (float)Math.Sin(t * 4f + i)), 2f);
					Royal.Glow(sb, new Rectangle((int)(p.X - socketR * 1.6f), (int)(p.Y - socketR * 1.6f), (int)(socketR * 3.2f), (int)(socketR * 3.2f)), new Color(220, 140, 255), 0.6f * (1.5f - pop * 0.5f));
					Royal.DrawItem(sb, shardType, p, socketR * 1.5f * (1.3f - 0.3f * pop), Color.White);
				}
			}

			// Sparks off the plate when the hammer falls.
			float since = (float)(DateTime.UtcNow - SmithUI.StruckAt).TotalSeconds;
			if (since < 0.9f) {
				float a = 1f - since / 0.9f;
				Royal.Glow(sb, new Rectangle((int)c.X - 120, (int)c.Y - 120, 240, 240), Color.White, 0.6f * a);
				for (int i = 0; i < 26; i++) {
					float ang = Hash(i, 5) * MathHelper.TwoPi;
					float dist = since * (160 + 120 * Hash(i, 6));
					var p = c + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * dist + new Vector2(0, since * since * 200);
					Royal.Glow(sb, new Rectangle((int)p.X - 5, (int)p.Y - 5, 10, 10), new Color(255, 200, 90), a);
				}
			}

			// Below the table: what it does, and the cost.
			float y1 = edge.Bottom + 26;
			float now = RefinedWeapon.RefineBonus(w.Level) * 100, next = RefinedWeapon.RefineBonus(w.Level + 1) * 100;
			Royal.Text(sb, Loc.T("Refinement damage +{0:0}%  ->  +{1:0}%", now, next), new Vector2(tx, y1), new Color(150, 230, 140), 0.74f, 0.5f);
			y1 += 20;
			if (Loot.EvolutionOf(weapon.type) > 0 && w.Level + 1 >= RefinedWeapon.SmithyEvolveLevel && w.Level < RefinedWeapon.SmithyEvolveLevel) {
				Royal.Text(sb, Loc.T("At +{0} it can evolve into {1} here (evolving resets it to +0).", w.Level, Lang.GetItemNameValue(Loot.EvolutionOf(weapon.type))), new Vector2(tx, y1), new Color(220, 170, 255), 0.64f, 0.5f, r.Width - 30);
				y1 += 18;
			}
			string shardText = have >= cost ? Loc.T("{0} shards", cost) : Loc.T("{0}/{1} shards", have, cost);
			string feeText = me.CanAfford(fee) ? Coins.FormatPlain(fee) : Loc.T("{0} (can't afford)", Coins.FormatPlain(fee));
			Royal.Text(sb, $"{shardText}   +   {feeText}", new Vector2(tx, y1), have >= cost && me.CanAfford(fee) ? new Color(225, 200, 245) : new Color(255, 120, 110), 0.7f, 0.5f);
		}
	}

	/// <summary>
	/// The tinker's bench: a workbench with its tools, the recipe's accessories on it in iron frames (missing ones
	/// dark and marked red), an arrow, and what they become, glowing.
	/// </summary>
	public class BenchScene : UIElement
	{
		public static bool Ready(Recipe r)
		{
			var counts = Tinkering.Owned(Main.LocalPlayer);
			return r.requiredItem.All(i => counts.GetValueOrDefault(i.type) > 0);
		}

		private static void Slot(SpriteBatch sb, Vector2 c, float size, Item item, bool have, bool result)
		{
			var rect = new Rectangle((int)(c.X - size / 2), (int)(c.Y - size / 2), (int)size, (int)size);
			if (result)
				Royal.Glow(sb, new Rectangle(rect.X - 40, rect.Y - 40, rect.Width + 80, rect.Height + 80), new Color(120, 200, 255), 0.5f);
			D.Rect(sb, new Rectangle(rect.X + 3, rect.Y + 4, rect.Width, rect.Height), Color.Black * 0.5f);
			Royal.VGradient(sb, rect, new Color(60, 56, 60), new Color(26, 24, 26), 4);
			D.Border(sb, rect, result ? new Color(150, 220, 255) : have ? new Color(150, 146, 150) : new Color(170, 50, 50), result ? 3 : 2);
			Tavern.Nail(sb, new Vector2(rect.X + 5, rect.Y + 5), 3);
			Tavern.Nail(sb, new Vector2(rect.Right - 5, rect.Y + 5), 3);
			Tavern.Nail(sb, new Vector2(rect.X + 5, rect.Bottom - 5), 3);
			Tavern.Nail(sb, new Vector2(rect.Right - 5, rect.Bottom - 5), 3);
			ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, c, 1f, size * 0.7f, have || result ? Color.White : Color.Black * 0.6f);
			if (rect.Contains(Main.MouseScreen.ToPoint())) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Royal.VGradient(sb, r, new Color(28, 24, 22), new Color(12, 10, 9), 8);
			// Tools hung on the wall, lamplight, and the workbench top.
			int[] tools = { ItemID.IronHammer, ItemID.Wrench, ItemID.IronHammer, ItemID.Wrench };
			for (int i = 0; i < tools.Length; i++) {
				float x = r.X + 70 + i * (r.Width - 140) / 3f;
				ForgeScene.DrawBig(sb, tools[i], new Vector2(x, r.Y + 46), 1.6f, new Color(170, 165, 160));
				Tavern.Nail(sb, new Vector2(x, r.Y + 26), 4);
			}
			Royal.Glow(sb, new Rectangle(r.Center.X - 300, r.Y + 40, 600, 300), Tavern.Lamp, 0.18f);
			var bench = new Rectangle(r.X + 20, r.Y + 110, r.Width - 40, Math.Min(190, r.Height - 190));
			D.Rect(sb, new Rectangle(bench.X + 6, bench.Y + 8, bench.Width, bench.Height), Color.Black * 0.5f);
			Tavern.Wood(sb, bench, new Color(180, 150, 120), 3);
			D.Border(sb, bench, Tavern.OakDeep, 3);
			D.Rect(sb, new Rectangle(bench.X, bench.Y, bench.Width, 6), Tavern.Cream * 0.15f);
			ForgeScene.DrawBig(sb, ItemID.TinkerersWorkshop, new Vector2(bench.Right - 50, bench.Y - 22), 1.6f, Color.White);

			int sel = SmithUI.SelectedRecipe;
			if (sel < 0 || sel >= Tinkering.Recipes.Count) {
				Royal.Text(sb, Loc.T("Nothing to tinker yet: find accessories that combine."), new Vector2(r.Center.X, bench.Center.Y), Tavern.Cream, 0.86f, 0.5f, r.Width - 40);
				return;
			}
			Recipe rec = Tinkering.Recipes[sel];
			var counts = Tinkering.Owned(Main.LocalPlayer);
			int n = rec.requiredItem.Count;
			float size = Math.Min(64f, (r.Width - 220f) / (n * 1.6f + 1.4f));
			float gap = size * 0.5f;
			float total = n * size + (n - 1) * gap + 60 + size + 30;
			float x0 = r.Center.X - total / 2f + size / 2f;
			float y = bench.Center.Y - 10;
			for (int i = 0; i < n; i++) {
				Item need = rec.requiredItem[i];
				bool have = counts.GetValueOrDefault(need.type) > 0;
				Slot(sb, new Vector2(x0, y), size, need, have, false);
				Royal.Text(sb, need.Name, new Vector2(x0, y + size / 2 + 6), have ? Tavern.Cream : new Color(255, 120, 110), 0.6f, 0.5f, size + gap);
				x0 += size;
				if (i < n - 1) {
					Royal.Text(sb, "+", new Vector2(x0 + gap / 2, y - 16), Tavern.Cream, 1.2f, 0.5f);
					x0 += gap;
				}
			}
			// The arrow, then the result.
			float ax = x0 + 15;
			D.Line(sb, new Vector2(ax, y), new Vector2(ax + 40, y), Tavern.Brass, 4f);
			D.Line(sb, new Vector2(ax + 40, y), new Vector2(ax + 28, y - 10), Tavern.Brass, 4f);
			D.Line(sb, new Vector2(ax + 40, y), new Vector2(ax + 28, y + 10), Tavern.Brass, 4f);
			var result = new Item(rec.createItem.type);
			float rx = ax + 60 + 30 + size / 2;
			Slot(sb, new Vector2(rx, y), size + 12, result, true, true);
			Royal.Text(sb, result.Name, new Vector2(rx, y + size / 2 + 12), new Color(170, 225, 255), 0.7f, 0.5f, 200);

			long fee = Tinkering.Fee(rec);
			bool ready = Ready(rec);
			Royal.Text(sb, ready ? Loc.T("Costs {0} refinement shards and {1}   |   the parts are used up; the result keeps the best forge stage among them", Tinkering.ShardCost(rec), Coins.FormatPlain(fee)) : Loc.T("You're missing the parts marked in red."),
				new Vector2(r.Center.X, bench.Bottom + 14), ready ? (Main.LocalPlayer.CanAfford(fee) ? new Color(255, 215, 90) : new Color(255, 110, 100)) : new Color(255, 120, 110), 0.72f, 0.5f, r.Width - 30);
		}
	}

	/// <summary>The Smith's storefront: a striped awning, plank walls, shelves of your spare gear and the shop counter.</summary>
	public class Storefront : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Tavern.Wood(sb, r, new Color(150, 120, 100), 8);
			Royal.Glow(sb, r, Tavern.Lamp, 0.12f);
			// The awning: red and cream stripes with a scalloped edge.
			int stripes = Math.Max(8, r.Width / 46);
			float sw = r.Width / (float)stripes;
			for (int i = 0; i < stripes; i++) {
				var stripe = new Rectangle((int)(r.X + i * sw), r.Y, (int)sw + 1, 40);
				Color c = i % 2 == 0 ? new Color(170, 40, 40) : new Color(236, 222, 196);
				D.Rect(sb, stripe, c);
				for (int k = 0; k < (int)sw; k += 2) {
					float f = (float)Math.Sin(Math.PI * k / sw);
					D.Rect(sb, new Rectangle(stripe.X + k, stripe.Bottom, 2, (int)(10 * f)), c);
				}
			}
			Royal.VGradient(sb, new Rectangle(r.X, r.Y, r.Width, 40), Color.White * 0.12f, Color.Black * 0.15f, 4);
			// The counter along the bottom with its sign.
			var counter = new Rectangle(r.X, r.Bottom - 64, r.Width, 64);
			Tavern.Wood(sb, counter, new Color(200, 160, 120), 12);
			D.Rect(sb, new Rectangle(counter.X, counter.Y, counter.Width, 8), Tavern.OakDark);
			D.Rect(sb, new Rectangle(counter.X, counter.Y, counter.Width, 2), Tavern.Cream * 0.4f);
			Tavern.Plaque(sb, new Rectangle(counter.Center.X - 240, counter.Y + 18, 480, 34), Loc.T("WE BUY SPARE WEAPONS, ARMOUR & ACCESSORIES"), 0.72f, Color.White);
			Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(counter.X + 40, counter.Center.Y + 4), 26, Color.White);
			Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(counter.Right - 40, counter.Center.Y + 4), 26, Color.White);
		}
	}

	/// <summary>One shelf of goods: a plank on iron brackets under the items.</summary>
	public class Shelf : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			var plank = new Rectangle(r.X - 6, r.Y + 92, r.Width + 12, 12);
			D.Rect(sb, new Rectangle(plank.X, plank.Bottom, plank.Width, 6), Color.Black * 0.35f);
			Tavern.Wood(sb, plank, new Color(170, 130, 95), 5);
			D.Border(sb, plank, Tavern.OakDeep, 1);
			for (int x = r.X + 30; x < r.Right; x += Math.Max(120, r.Width / 3)) {
				D.Line(sb, new Vector2(x, plank.Bottom), new Vector2(x - 12, plank.Bottom + 14), Tavern.Iron, 3f);
				Tavern.Nail(sb, new Vector2(x, plank.Center.Y), 3);
			}
		}
	}

	/// <summary>An item for sale on a shelf, a price tag hanging from a string. Click to sell; hover for the tooltip.</summary>
	public class SellCell : UIElement
	{
		private readonly int slot;

		public SellCell(int slot, Action onSell)
		{
			this.slot = slot;
			OnLeftClick += (_, _) => onSell();
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Item item = Main.LocalPlayer.inventory[slot];
			if (item == null || item.IsAir)
				return;
			bool hover = IsMouseHovering;
			var w = RefinedWeapon.Of(item);
			Color grade = w != null ? RarityDefs.Color(w.Rarity) : Tavern.Cream;
			var itemAt = new Vector2(r.Center.X, r.Y + 54);
			if (hover)
				Royal.Glow(sb, new Rectangle(r.X - 10, r.Y, r.Width + 20, r.Height), Tavern.Lamp, 0.45f);
			if (w != null)
				Royal.Glow(sb, new Rectangle((int)itemAt.X - 34, (int)itemAt.Y - 34, 68, 68), grade, 0.35f);
			ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, itemAt, hover ? 1.15f : 1f, 52f, Color.White);

			// The price tag on its string.
			long price = Selling.Price(item);
			string label = Coins.FormatPlain(price);
			float tw = Math.Max(54, FontAssets.MouseText.Value.MeasureString(label).X * 0.62f + 18);
			var tag = new Rectangle((int)(r.Center.X + 6), r.Y + 6, (int)tw, 18);
			D.Line(sb, new Vector2(itemAt.X, itemAt.Y - 16), new Vector2(tag.X + 4, tag.Center.Y), new Color(200, 190, 170), 1f);
			D.Rect(sb, tag, hover ? new Color(96, 62, 36) : new Color(66, 42, 24));
			D.Border(sb, tag, Tavern.Brass * 0.8f, 1);
			Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(tag.X + 7, tag.Center.Y), 10, Color.White);
			Royal.Text(sb, label, new Vector2(tag.X + 14, tag.Y + 2), new Color(255, 215, 90), 0.62f, 0f, tw - 16);

			string name = item.Name + (w != null && w.Level > 1 ? $" +{w.Level - 1}" : "");
			Royal.Text(sb, name, new Vector2(r.Center.X, r.Y + 96), hover ? Color.White : grade, 0.62f, 0.5f, r.Width - 6);
			if (hover) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
			}
		}
	}

	/// <summary>Accessory merging, using the game's own Tinkerer's Workshop recipes.</summary>
	public class Tinkering : ModSystem
	{
		private static List<Recipe> recipes;

		/// <summary>Every Tinkerer's Workshop recipe that turns accessories into an accessory.</summary>
		public static List<Recipe> Recipes => recipes ??= Enumerable.Range(0, Recipe.numRecipes).Select(i => Main.recipe[i])
			.Where(r => r?.createItem != null && !r.createItem.IsAir && r.createItem.accessory
				&& r.requiredTile.Contains(TileID.TinkerersWorkbench) && r.requiredItem.Count >= 2
				&& r.requiredItem.All(i => i.accessory && i.stack == 1))
			.ToList();

		public override void Unload() => recipes = null;

		/// <summary>Accessory slots worn (not vanity).</summary>
		private static IEnumerable<int> WornSlots(Player p) => Enumerable.Range(3, 7).Where(i => i < p.armor.Length);

		public static Dictionary<int, int> Owned(Player p)
		{
			var counts = new Dictionary<int, int>();
			void Add(Item i)
			{
				if (i != null && !i.IsAir && i.accessory && AccessoryForge.Of(i)?.Innate != true)
					counts[i.type] = counts.GetValueOrDefault(i.type) + 1;
			}
			for (int i = 0; i < 50; i++)
				Add(p.inventory[i]);
			foreach (int s in WornSlots(p))
				Add(p.armor[s]);
			return counts;
		}

		public static long Fee(Recipe r) => Math.Max(2 * Coins.Gold, r.createItem.value / 4 / Coins.Silver * Coins.Silver);

		/// <summary>1.3.4: merging also costs Refinement Shards, one per part (at least two).</summary>
		public static int ShardCost(Recipe r) => Math.Max(2, r.requiredItem.Count);

		public static bool Merge(Player p, Recipe r)
		{
			var counts = Owned(p);
			if (r.requiredItem.Any(i => counts.GetValueOrDefault(i.type) < 1) || SmithUI.ShardCount() < ShardCost(r) || !p.BuyItem(Fee(r)))
				return false;
			SmithUI.TakeShards(ShardCost(r));
			int wornSlot = -1;
			// 1.3.6: the result keeps the highest forge stage among the parts, and that part's family.
			int bestStage = 0, bestFamily = -1;
			void Note(Item part)
			{
				var f = AccessoryForge.Of(part);
				if (f != null && (f.Stage > bestStage || f.Stage == bestStage && bestFamily < 0 && f.Family >= 0)) {
					bestStage = f.Stage;
					bestFamily = f.Family;
				}
			}
			foreach (Item need in r.requiredItem) {
				int inv = Array.FindIndex(p.inventory, 0, 50, i => i.type == need.type && AccessoryForge.Of(i)?.Innate != true);
				if (inv >= 0) {
					Note(p.inventory[inv]);
					p.inventory[inv].TurnToAir(fullReset: true);
					continue;
				}
				int worn = WornSlots(p).FirstOrDefault(s => p.armor[s].type == need.type && AccessoryForge.Of(p.armor[s])?.Innate != true, -1);
				if (worn >= 0) {
					Note(p.armor[worn]);
					p.armor[worn].TurnToAir(fullReset: true);
					if (wornSlot < 0)
						wornSlot = worn;
				}
			}
			var result = bestStage > 0 && bestFamily >= 0 ? AccessoryForge.Forged(r.createItem.type, bestStage, bestFamily) : AccessoryForge.WithFamily(new Item(r.createItem.type), bestFamily);
			if (wornSlot >= 0)
				p.armor[wornSlot] = result;
			else
				p.QuickSpawnItem(p.GetSource_Misc("TerralayerTinker"), result, 1);
			SoundEngine.PlaySound(SoundID.Item37);
			Main.NewText(Loc.T("The Smith merges them into {0}.", result.Name), new Color(255, 170, 90));
			return true;
		}
	}

	/// <summary>Selling spare gear to the Smith.</summary>
	public static class Selling
	{
		public static bool IsGear(Item item) =>
			RefinedWeapon.Of(item) != null || RunedArmor.Of(item) != null || item.accessory && !item.vanity;

		/// <summary>Spare gear only: not in hand, not favourited, and never the heir's own class weapon.</summary>
		public static bool Sellable(Item item, int slot, LegacyPlayer lp)
		{
			if (item == null || item.IsAir || item.favorited || slot == lp.Player.selectedItem || !IsGear(item) || AccessoryForge.Of(item)?.Innate == true || !RefinedWeapon.CanSell(item) || Common.Secrets.EternalItem.Is(item))
				return false;
			if (lp.Heir != null && RefinedWeapon.Of(item) != null && Loot.SameLine(item.type, lp.Heir.WeaponType))
				return false;
			return true;
		}

		/// <summary>A fifth of the item's value (at least 10 silver), more for rarity, refinement and an inscribed rune.</summary>
		public static long Price(Item item)
		{
			long price = Math.Max(10 * Coins.Silver, item.value / 5);
			var r = RefinedWeapon.Of(item);
			if (r != null)
				price = price * (10 + 4 * (int)r.Rarity + 2 * (r.Level - 1)) / 10;
			var a = RunedArmor.Of(item);
			if (a != null) {
				foreach (ArmorSocket rune in a.Runes)
					price += 30 * Coins.Silver * (1 + (int)rune.Rarity);
				if (a.Tier > 0)
					price += 15 * Coins.Silver * a.Tier;
			}
			return price;
		}

		public static bool Sell(Player p, int slot)
		{
			Item item = p.inventory[slot];
			if (!Sellable(item, slot, p.GetModPlayer<LegacyPlayer>()))
				return false;
			long price = Price(item);
			string name = item.Name;
			item.TurnToAir(fullReset: true);
			Coins.PutInInventory(p, price);
			SoundEngine.PlaySound(SoundID.Coins);
			Main.NewText(Loc.T("Sold {0} for {1}.", name, Coins.Format(price)), new Color(255, 215, 120));
			return true;
		}
	}
}
