using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.UI;
using D = Terralayer.UI.Draw;
using Terralayer.Common.Utilities;

namespace Terralayer.UI
{
	/// <summary>
	/// Shown when a merge rolls an evolution: the weapon can advance to the next stage of its line (keeping its rarity
	/// and runes; refinement resets), or you can keep what you have. 1.3.4: in the room-reward style. "EVOLUTION"
	/// between gold rules, then the two weapons side by side as sheer panes with an arrow between: the one you have
	/// (click to keep it) and what it becomes (click to evolve). Hover a weapon for its tooltip. The panes rise and fade
	/// in like the reward panes.
	/// </summary>
	public class EvolveUI : UIState
	{
		private const int PaneW = 210, PaneH = 186, Gap = 84, Top = 46;
		private UIElement root;
		private EvolveHeader header;
		private EvolvePane current, evolved;
		private float age;

		public override void OnInitialize()
		{
			root = new UIElement { HAlign = 0.5f, VAlign = 0.82f };
			root.Width.Set(2 * PaneW + Gap, 0);
			root.Height.Set(Top + PaneH + 34, 0);
			Append(root);

			header = new EvolveHeader();
			header.Width.Set(0, 1f);
			header.Height.Set(Top, 0);
			root.Append(header);

			current = new EvolvePane(false, () => Main.LocalPlayer.GetModPlayer<LegacyPlayer>().DeclineEvolution());
			current.Width.Set(PaneW, 0);
			current.Height.Set(PaneH, 0);
			current.Top.Set(Top, 0);
			root.Append(current);

			evolved = new EvolvePane(true, () => Main.LocalPlayer.GetModPlayer<LegacyPlayer>().AcceptEvolution());
			evolved.Width.Set(PaneW, 0);
			evolved.Height.Set(PaneH, 0);
			evolved.Left.Set(PaneW + Gap, 0);
			evolved.Top.Set(Top, 0);
			root.Append(evolved);
		}

		public override void OnActivate() => age = 0f;

		private static float EaseOut(float p) => 1f - (1f - p) * (1f - p) * (1f - p);

		public override void Update(GameTime gameTime)
		{
			// Rebuilt from the weapon in the slot every frame. (Cached by slot number, a second evolution in the same
			// slot - A to B, then B to C - kept showing the first, "A into B".)
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.PendingEvolutionSlot >= 0) {
				Item item = Main.LocalPlayer.inventory[lp.PendingEvolutionSlot];
				var r = RefinedWeapon.Of(item);
				int next = Loot.EvolutionOf(item.type);
				if (r != null && next > 0) {
					current.Set(item, r.Rarity, r.Level - 1);
					if (evolved.Item?.type != next)
						evolved.Set(new Item(next), r.Rarity, 0);
					else
						evolved.Set(evolved.Item, r.Rarity, 0);
				}
			}

			age += 1f / 60f;
			header.Opacity = MathHelper.Clamp(age / 0.25f, 0f, 1f);
			for (int i = 0; i < 2; i++) {
				EvolvePane pane = i == 0 ? current : evolved;
				float e = EaseOut(MathHelper.Clamp((age - 0.08f - i * 0.1f) / 0.42f, 0f, 1f));
				pane.Opacity = e;
				pane.Top.Set(Top + (1f - e) * 50f - 4f * pane.HoverT, 0);
			}
			root.Recalculate();
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}

		protected override void DrawChildren(SpriteBatch sb)
		{
			base.DrawChildren(sb);
			// The arrow between the panes, and one short line under them.
			Rectangle r = root.GetDimensions().ToRectangle();
			float a = Math.Min(current.Opacity, evolved.Opacity);
			if (a <= 0.01f)
				return;
			var mid = new Vector2(r.X + PaneW + Gap / 2f, r.Y + Top + PaneH * 0.42f);
			Color gold = Royal.Gold * a;
			for (int k = 0; k < 2; k++) {
				var c = mid + new Vector2(-8 + k * 14, 0);
				D.Line(sb, c + new Vector2(-6, -10), c + new Vector2(4, 0), gold * (0.5f + 0.5f * k), 3f);
				D.Line(sb, c + new Vector2(-6, 10), c + new Vector2(4, 0), gold * (0.5f + 0.5f * k), 3f);
			}
			Royal.Text(sb, Loc.T("Rarity and runes carry over.  Refinement resets to +0."), new Vector2(r.Center.X, r.Y + Top + PaneH + 12),
				Royal.Parchment * 0.75f * a, 0.7f, 0.5f);
			// 1.3.6: asked for at the Smithy, so say what accepting costs.
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.SmithyEvolve && lp.SmithyEvolveCost(lp.PendingEvolutionSlot) is var (mat, n, shards, price))
				Royal.Text(sb, Loc.T("The Smith's price: {0} {1}, {2} Refinement Shards and {3}.", n, Lang.GetItemNameValue(mat), shards, Coins.FormatPlain(price)),
					new Vector2(r.Center.X, r.Y + Top + PaneH + 32), new Color(255, 215, 120) * a, 0.7f, 0.5f);
		}
	}

	/// <summary>"EVOLUTION" between two thin gold rules (the room-reward heading).</summary>
	public class EvolveHeader : UIElement
	{
		public float Opacity = 1f;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (Opacity <= 0.01f)
				return;
			Rectangle r = GetDimensions().ToRectangle();
			float a = Opacity;
			const string title = "EVOLUTION";
			float w = Royal.Measure(title, 0.46f, big: true).X;
			Royal.Text(sb, title, new Vector2(r.Center.X, r.Y + 4), Royal.Gold * a, 0.46f, 0.5f, 0f, big: true);
			int y = r.Y + 20, gap = (int)(w / 2) + 18, len = 110;
			D.Rect(sb, new Rectangle(r.Center.X - gap - len, y, len, 1), Royal.Gold * 0.45f * a);
			D.Rect(sb, new Rectangle(r.Center.X + gap, y, len, 1), Royal.Gold * 0.45f * a);
			Royal.Diamond(sb, new Vector2(r.Center.X - gap - len - 4, y + 0.5f), 6f, Royal.Gold * 0.7f * a);
			Royal.Diamond(sb, new Vector2(r.Center.X + gap + len + 4, y + 0.5f), 6f, Royal.Gold * 0.7f * a);
		}
	}

	/// <summary>
	/// One weapon as a sheer pane, edged in its rarity's colour: a small label at the top (NOW / EVOLVES INTO), the
	/// weapon on a soft glow (hover it for its tooltip), its name and refinement, and a thin strip saying what clicking
	/// does (KEEP / EVOLVE). The evolved pane glows a little brighter. The whole pane is the button.
	/// </summary>
	public class EvolvePane : UIElement
	{
		private readonly bool isNext;
		public Item Item;
		private Rarity rarity;
		private int plus;
		public float Opacity = 1f, HoverT;

		public EvolvePane(bool isNext, Action onPick)
		{
			this.isNext = isNext;
			OnLeftClick += (_, _) => {
				if (Opacity < 0.6f)
					return;
				if (isNext)
					SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.7f });
				onPick();
			};
			OnMouseOver += (_, _) => {
				if (HoverT < 0.3f && Opacity > 0.6f)
					SoundEngine.PlaySound(SoundID.MenuTick);
			};
		}

		public void Set(Item item, Rarity rarity, int plus)
		{
			Item = item;
			this.rarity = rarity;
			this.plus = plus;
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			HoverT = MathHelper.Lerp(HoverT, IsMouseHovering && Opacity > 0.6f ? 1f : 0f, 0.2f);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (Item == null || Item.IsAir || Opacity <= 0.01f)
				return;
			Rectangle r = GetDimensions().ToRectangle();
			float a = Opacity, h = HoverT, t = Main.GlobalTimeWrappedHourly;
			Color c = RarityDefs.Color(rarity);

			// The pane: sheer and dark, hairlines and corner ticks in the rarity's colour.
			D.Rect(sb, r, Color.Black * (0.45f + 0.1f * h) * a);
			if (h > 0.01f)
				D.Rect(sb, r, c * (0.08f * h * a));
			D.Border(sb, r, c * ((0.2f + 0.3f * h) * a), 1);
			D.Rect(sb, new Rectangle(r.X, r.Y, r.Width, 2), c * ((0.65f + 0.35f * h) * a));
			Color tick = c * ((0.7f + 0.3f * h) * a);
			const int L = 12;
			D.Rect(sb, new Rectangle(r.X, r.Bottom - 2, L, 2), tick);
			D.Rect(sb, new Rectangle(r.X, r.Bottom - L, 2, L), tick);
			D.Rect(sb, new Rectangle(r.Right - L, r.Bottom - 2, L, 2), tick);
			D.Rect(sb, new Rectangle(r.Right - 2, r.Bottom - L, 2, L), tick);
			D.Rect(sb, new Rectangle(r.X, r.Y, 2, L), tick);
			D.Rect(sb, new Rectangle(r.Right - 2, r.Y, 2, L), tick);

			// The label.
			string label = isNext ? Loc.T("EVOLVES INTO") : Loc.T("NOW");
			Royal.Text(sb, label, new Vector2(r.Center.X, r.Y + 10), (isNext ? c : Color.Lerp(c, Color.Gray, 0.4f)) * a, 0.6f, 0.5f);

			// The weapon on its glow; hover it for the tooltip.
			var m = new Vector2(r.Center.X, r.Y + 66 + (float)Math.Sin(t * 2f + (isNext ? 1f : 0f)) * 2f);
			float glow = ((isNext ? 0.45f : 0.22f) * (0.85f + 0.15f * (float)Math.Sin(t * 2.5f)) + 0.2f * h) * a;
			Royal.Glow(sb, new Rectangle((int)m.X - 46, (int)m.Y - 40, 92, 80), c, glow);
			Royal.DrawItem(sb, Item.type, m, 46, Color.White * a);
			var iconArea = new Rectangle((int)m.X - 30, (int)m.Y - 30, 60, 60);
			if (a > 0.6f && iconArea.Contains(Main.MouseScreen.ToPoint())) {
				Main.HoverItem = Item.Clone();
				Main.hoverItemName = Item.Name;
			}

			// Name and refinement.
			Royal.Text(sb, Item.Name, new Vector2(r.Center.X, r.Y + 108), Color.Lerp(c, Color.White, 0.45f) * a, 0.86f, 0.5f, r.Width - 20);
			Royal.Text(sb, $"+{plus}", new Vector2(r.Center.X, r.Y + 128), (plus > 0 ? Royal.Gold : Royal.Parchment * 0.6f) * a, 0.72f, 0.5f);

			// What clicking does.
			var strip = new Rectangle(r.X + 14, r.Bottom - 34, r.Width - 28, 24);
			if (h > 0.01f)
				D.Rect(sb, strip, c * (0.18f * h * a));
			D.Border(sb, strip, c * ((0.3f + 0.6f * h) * a), 1);
			Royal.Text(sb, isNext ? Loc.T("EVOLVE") : Loc.T("KEEP"), new Vector2(strip.Center.X, strip.Y + 4), Color.Lerp(Royal.Parchment * 0.8f, Color.White, h) * a, 0.7f, 0.5f);
		}
	}
}
