using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Quests;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Terralayer.UI
{
	/// <summary>
	/// The Herald's quest board, as a tavern noticeboard: oak planks in a heavy frame with iron brackets, a carved sign
	/// hanging above, lanterns either side. Posted notices are pinned parchment on the left (unique quests are dark,
	/// enchanted scrolls); your sworn quests (up to three) on the right. Each notice carries a 1-5 star rating in its
	/// own colour and the rewards it pays.
	/// </summary>
	public class QuestUI : UIState
	{
		private const int F = 18; // frame thickness

		private BoardFrame root;
		private AdventurerBanner rank;

		/// <summary>When the board was opened: it drops in on its ropes, then the lanterns follow.</summary>
		public static DateTime OpenedAt = DateTime.MinValue;
		public static float SinceOpen => (float)(DateTime.UtcNow - OpenedAt).TotalSeconds;
		private bool settled;
		private UIElement content;

		/// <summary>When Leave / Esc was pressed (the board pulls away first), or MinValue.</summary>
		public static DateTime ClosingAt = DateTime.MinValue;
		public static bool Closing => ClosingAt != DateTime.MinValue;
		public static float SinceClosing => Closing ? (float)(DateTime.UtcNow - ClosingAt).TotalSeconds : -1f;
		private const float Fall = 0.42f;
		private static bool ContentShown => !Closing && SinceOpen >= Fall + 0.12f;

		/// <summary>Leave / Esc: the lanterns pull up, the notices vanish and the board is hauled up off the screen, then it closes.</summary>
		public void BeginClose()
		{
			if (Closing)
				return;
			ClosingAt = DateTime.UtcNow;
			settled = false;
			SoundEngine.PlaySound(SoundID.MenuClose);
		}
		private UIList board, mine;
		private RoyalScrollbar boardBar, mineBar;
		private WoodButton reroll, close;
		private bool needsRebuild;

		public override void OnInitialize()
		{
			var dim = new Dimmer();
			dim.Width.Set(0, 1f);
			dim.Height.Set(0, 1f);
			Append(dim);

			root = new BoardFrame { HAlign = 0.5f, VAlign = 0.5f };
			Append(root);
			// The notices, buttons and rank only show once the board has landed (and vanish before it pulls away).
			content = new ShowWhen(() => ContentShown);
			content.Width.Set(0, 1f);
			content.Height.Set(0, 1f);
			root.Append(content);

			close = new WoodButton(Loc.T("Leave"), () => BeginClose());
			close.Width.Set(100, 0);
			close.Height.Set(34, 0);
			close.Left.Set(-F - 12 - 100, 1f);
			close.Top.Set(F + 12, 0);
			content.Append(close);

			reroll = new WoodButton(Loc.T("Repost ({0})", Coins.FormatPlain(QuestDefs.RerollCost)), () => {
				if (Main.LocalPlayer.GetModPlayer<QuestPlayer>().Reroll())
					needsRebuild = true;
			}, 0.8f);
			reroll.Width.Set(170, 0);
			reroll.Height.Set(34, 0);
			reroll.Left.Set(-F - 12 - 100 - 10 - 170, 1f);
			reroll.Top.Set(F + 12, 0);
			content.Append(reroll);


			// The adventurer rank, across the whole board.
			rank = new AdventurerBanner();
			rank.Left.Set(F + 12, 0);
			rank.Width.Set(-2 * F - 24, 1f);
			rank.Top.Set(F + 58, 0); // 1.3.4: up into the purse's old place
			rank.Height.Set(64, 0);
			content.Append(rank);

			board = MakeList(out boardBar);
			mine = MakeList(out mineBar);
		}

		private UIList MakeList(out RoyalScrollbar bar)
		{
			var list = new UIList { ListPadding = 10f, ManualSortMethod = _ => { } };
			content.Append(list);
			bar = new RoyalScrollbar(list) {
				Track = Tavern.OakDeep, Handle = Tavern.Iron, HandleHot = Tavern.IronLight, Shine = Tavern.IronLight * 0.5f,
			};
			content.Append(bar);
			list.SetScrollbar(bar);
			return list;
		}

		/// <summary>Sizes the board to the screen and places the two columns either side of the beam.</summary>
		private void Layout()
		{
			int w = Math.Min(1120, UISystem.UIWidth - 90);
			int h = Math.Min(700, UISystem.UIHeight - 90);
			root.Width.Set(w, 0);
			root.Height.Set(h, 0);
			int split = (int)(w * 0.58f);
			root.Split = split;

			const int listTop = BoardFrame.ShelfY + 52;
			Place(board, boardBar, F + 12, split - 10 - (F + 12), listTop, h);
			Place(mine, mineBar, split + 14, w - F - 4 - (split + 14), listTop, h);
		}

		private static void Place(UIList list, RoyalScrollbar bar, int x, int width, int top, int h)
		{
			list.Left.Set(x, 0);
			list.Top.Set(top, 0);
			list.Width.Set(width - 22, 0);
			list.Height.Set(h - top - F - 8, 0);
			bar.Left.Set(x + width - 14, 0);
			bar.Top.Set(top + 4, 0);
			bar.Height.Set(h - top - F - 16, 0);
		}

		public void Rebuild()
		{
			Layout();
			var qp = Main.LocalPlayer.GetModPlayer<QuestPlayer>();
			qp.EnsureBoard();
			string weapon = qp.StartingWeaponName();
			bool full = qp.SlotsUsed >= qp.Slots;

			board.Clear();
			// 1.3.3: a unique quest is pinned above the notices. It can always be accepted: it never takes a slot.
			qp.UpdateUnique();
			foreach (Quest q in qp.Unique) {
				Quest quest = q;
				board.Add(new QuestCard(quest, weapon, false, Loc.T("Accept"), () => {
					if (qp.Accept(quest))
						needsRebuild = true;
				}));
			}
			foreach (Quest q in qp.Board) {
				Quest quest = q;
				board.Add(new QuestCard(quest, weapon, false, full ? Loc.T("Board full") : Loc.T("Accept"), full ? null : () => {
					if (qp.Accept(quest))
						needsRebuild = true;
				}));
			}

			mine.Clear();
			if (qp.Active.Count == 0)
				mine.Add(Note(Loc.T("No sworn quests yet. Take a notice from the board; it stays here, across heirs, until you claim or abandon it.")));
			foreach (Quest q in qp.Active) {
				Quest quest = q;
				if (quest.Complete)
					mine.Add(new QuestCard(quest, weapon, true, Loc.T("Claim"), () => { qp.Claim(quest); needsRebuild = true; }));
				else
					mine.Add(new QuestCard(quest, weapon, true, Loc.T("Abandon"), () => { qp.Abandon(quest); needsRebuild = true; }));
			}
			root.SwornLabel = Loc.T("SWORN QUESTS  {0}/{1}", qp.SlotsUsed, qp.Slots);
			Recalculate();
		}

		private static UIElement Note(string text)
		{
			var t = UIFactory.Text(text, 0.8f, Tavern.Cream * 0.85f);
			t.Height.Set(60, 0);
			return t;
		}

		public override void OnActivate()
		{
			OpenedAt = DateTime.UtcNow;
			ClosingAt = DateTime.MinValue;
			settled = false;
			// Start off the top of the screen, so nothing shows in its resting place before the drop.
			root.Top.Set(16 - UISystem.UIHeight - 120, 0);
			root.Recalculate();
			// (Activate also runs at mod load, before any player exists: the banner snaps on its first draw instead.)
			rank?.Reset();
		}

		/// <summary>
		/// The drop-in: the board falls from above the screen, the ropes catch it (a damped bounce) and it sways side to
		/// side before settling. The lanterns follow a beat later (see BoardFrame).
		/// </summary>
		private void Animate()
		{
			float t = SinceOpen;
			if (settled)
				return;
			const float fall = Fall;
			float offY, offX = 0f;
			if (Closing) {
				// The reverse: a beat for the lanterns to pull up, then the board is hauled up and away, faster and faster.
				float ct = SinceClosing;
				float k = MathHelper.Clamp((ct - 0.18f) / 0.36f, 0f, 1f);
				offY = -(UISystem.UIHeight + 120) * k * k + 8f * (float)Math.Sin(MathHelper.Clamp(ct / 0.18f, 0f, 1f) * MathHelper.Pi);
				root.Top.Set(16 + offY, 0);
				root.Left.Set(0, 0);
				root.Recalculate();
				if (ct > 0.56f) {
					ClosingAt = DateTime.MinValue;
					ModContent.GetInstance<UISystem>().CloseAll();
				}
				return;
			}
			if (t < fall) {
				float k = t / fall;
				offY = -(UISystem.UIHeight + 120) * (1f - k * k);
			}
			else {
				float tt = t - fall;
				offY = 20f * (float)Math.Exp(-4.5f * tt) * (float)Math.Sin(tt * 13f);
				offX = 9f * (float)Math.Exp(-2.8f * tt) * (float)Math.Sin(tt * 6.5f);
				if (tt > 2.2f) {
					offY = offX = 0f;
					settled = true;
				}
			}
			root.Top.Set(16 + offY, 0);
			root.Left.Set(offX, 0);
			root.Recalculate();
		}

		public override void Update(GameTime gameTime)
		{
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			Animate();
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}

		/// <summary>The room behind the board goes dim and warm.</summary>
		private class Dimmer : UIElement
		{
			public override bool ContainsPoint(Vector2 point) => false;

			protected override void DrawSelf(SpriteBatch sb)
			{
				CalculatedStyle d = GetDimensions();
				var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
				global::Terralayer.UI.Draw.Rect(sb, r, new Color(20, 10, 4) * 0.55f);
				sb.Draw(GenTextures.Vignette, r, Color.Black * 0.6f);
			}
		}
	}

	/// <summary>A container that draws (and takes the mouse) only while <c>show</c> says so.</summary>
	public class ShowWhen : UIElement
	{
		private readonly Func<bool> show;
		public ShowWhen(Func<bool> show) => this.show = show;

		public override bool ContainsPoint(Vector2 point) => show() && base.ContainsPoint(point);

		public override void Draw(SpriteBatch sb)
		{
			if (show())
				base.Draw(sb);
		}
	}

	/// <summary>The noticeboard itself: planks, the frame, a shelf rail, the dividing beam, the sign and the lanterns.</summary>
	public class BoardFrame : UIElement
	{
		public const int ShelfY = 162;
		public int Split = 600;
		public string SwornLabel = Loc.T("SWORN QUESTS");

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			const int F = 18;

			// Lanterns on the wall either side, then the board's shadow and planks.
			// Lanterns on chains from the top of the screen, either side of the board, swinging gently.
			// They drop in on their chains a beat after the board, swing wide and settle, then their lights catch.
			float lt = QuestUI.SinceOpen - 0.6f;
			if (lt > 0f) {
				float ext = MathHelper.Clamp(lt / 0.35f, 0f, 1f);
				ext = 1f - (1f - ext) * (1f - ext);
				float wide = 0.32f * (float)Math.Exp(-2.4f * lt);
				float light = MathHelper.Clamp((lt - 0.3f) / 0.45f, 0f, 1f);
				if (light < 1f && light > 0f)
					light *= 0.6f + 0.4f * (float)Math.Sin(lt * 40f); // sputtering into life
				if (QuestUI.Closing) {
					// Closing: they go dark and pull up first.
					float back = MathHelper.Clamp(QuestUI.SinceClosing / 0.22f, 0f, 1f);
					ext *= 1f - back * back;
					light *= 1f - back;
				}
				float len = (r.Y + 60) * ext;
				Tavern.Lantern(sb, new Vector2(r.X - 34, 0), len, 0f, wide, light);
				Tavern.Lantern(sb, new Vector2(r.Right + 34, 0), len, 2.1f, wide * 0.8f, light);
			}
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 10, r.Y + 14, r.Width, r.Height), Color.Black * 0.5f);
			Tavern.Wood(sb, r, Color.White);
			// Lamplight pooling at the top, darker towards the bottom.
			Royal.Glow(sb, new Rectangle(r.X - r.Width / 4, r.Y - r.Height / 2, r.Width * 3 / 2, r.Height), Tavern.Lamp, 0.18f);
			Royal.VGradient(sb, new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2), Color.Transparent, Color.Black * 0.35f, 10);

			// A shelf rail under the header, and the beam between the columns.
			var rail = new Rectangle(r.X + F, r.Y + ShelfY, r.Width - 2 * F, 12);
			Tavern.Wood(sb, rail, new Color(150, 130, 110), 9);
			global::Terralayer.UI.Draw.Border(sb, rail, Tavern.OakDeep, 1);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(rail.X, rail.Bottom, rail.Width, 4), Color.Black * 0.35f);
			var beam = new Rectangle(r.X + Split - 6, rail.Bottom, 14, r.Bottom - F - rail.Bottom);
			Tavern.Beam(sb, beam, new Color(140, 120, 100));
			Tavern.Nail(sb, new Vector2(beam.Center.X, beam.Y + 10));
			Tavern.Nail(sb, new Vector2(beam.Center.X, beam.Bottom - 10));

			// Column headings, burnt into small plaques.
			Tavern.Plaque(sb, new Rectangle(r.X + F + 12, rail.Bottom + 10, 230, 30), Loc.T("POSTED NOTICES"), 0.82f, Color.White);
			Tavern.Plaque(sb, new Rectangle(r.X + Split + 14, rail.Bottom + 10, 250, 30), SwornLabel, 0.82f, Color.White);

			Tavern.Frame(sb, r, F);

			// The carved sign, hanging from two ropes tied off at the top of the screen; it sways a little.
			int sway = (int)Math.Round(Math.Sin(Main.GlobalTimeWrappedHourly * 1.1f) * 2.5f);
			var sign = new Rectangle(r.Center.X - 250 + sway, r.Y - 34, 500, 62);
			foreach (int x in new[] { sign.X + 40, sign.Right - 40 }) {
				float topX = x - sway + (x < sign.Center.X ? 20 : -20);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(x, sign.Y + 4), new Vector2(topX, 0), new Color(120, 90, 50), 3f);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(x + 1, sign.Y + 4), new Vector2(topX + 1, 0), new Color(170, 135, 80) * 0.6f, 1f);
				Tavern.Nail(sb, new Vector2(x, sign.Y + 8), 6);
			}
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(sign.X + 6, sign.Y + 8, sign.Width, sign.Height), Color.Black * 0.5f);
			Tavern.Wood(sb, sign, new Color(225, 195, 160), 4);
			global::Terralayer.UI.Draw.Border(sb, sign, Tavern.OakDeep, 3);
			global::Terralayer.UI.Draw.Border(sb, new Rectangle(sign.X + 6, sign.Y + 6, sign.Width - 12, sign.Height - 12), Tavern.OakDark * 0.7f, 1);
			Royal.Text(sb, Loc.T("THE HERALD'S QUEST BOARD"), new Vector2(sign.Center.X, sign.Y + 13), Color.White, 0.62f, 0.5f, sign.Width - 60, big: true);
		}
	}

	/// <summary>
	/// The adventurer rank, across the whole board: a big medallion with the rank's numeral, its name, a long XP bar and
	/// what the next rank brings. The bar fills smoothly when XP comes in; crossing into a new rank it fills to the end,
	/// flashes "RANK UP!" and carries on from the new rank's start. Hover for the current and next perk.
	/// </summary>
	public class AdventurerBanner : UIElement
	{
		private float shownXp = -1f;
		private int shownRank = -1;
		private float rankUpAt = -10f, gainAt = -10f;
		private int gain;
		private int lastTarget = -1;

		/// <summary>Forget what was shown: the next draw jumps straight to the real XP. Safe at mod load.</summary>
		public void Reset()
		{
			shownXp = -1f;
			shownRank = -1;
			lastTarget = -1;
		}

		/// <summary>Jump straight to the real XP (when the board opens) rather than animating from zero.</summary>
		public void Snap()
		{
			var qp = Main.LocalPlayer.GetModPlayer<QuestPlayer>();
			shownXp = qp.AdventurerXp;
			shownRank = qp.Rank;
			lastTarget = qp.AdventurerXp;
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			var qp = Main.LocalPlayer.GetModPlayer<QuestPlayer>();
			float now = Main.GlobalTimeWrappedHourly;
			if (shownXp < 0)
				Snap();

			// The bar catches up with the real XP; the rank shown follows the bar, so a rank-up plays out on it.
			if (lastTarget >= 0 && qp.AdventurerXp > lastTarget) {
				gain = qp.AdventurerXp - lastTarget;
				gainAt = now;
			}
			lastTarget = qp.AdventurerXp;
			shownXp = shownXp < qp.AdventurerXp ? Math.Min(qp.AdventurerXp, shownXp + Math.Max(0.6f, (qp.AdventurerXp - shownXp) * 0.05f)) : qp.AdventurerXp;
			int rank = AdventurerRanks.RankOf((int)shownXp);
			if (shownRank >= 0 && rank > shownRank) {
				rankUpAt = now;
				SoundEngine.PlaySound(SoundID.Item4);
			}
			shownRank = rank;
			RankInfo info = AdventurerRanks.Get(rank);
			bool top = rank + 1 >= AdventurerRanks.All.Length;
			float flash = MathHelper.Clamp(1f - (now - rankUpAt) / 1.4f, 0f, 1f);
			if (now < rankUpAt)
				flash = 0f;

			// The banner: a dark plank strip with brass trim.
			if (flash > 0f)
				Royal.Glow(sb, new Rectangle(r.X - 40, r.Y - 30, r.Width + 80, r.Height + 60), info.Color, 0.6f * flash);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 4, r.Y + 5, r.Width, r.Height), Color.Black * 0.45f);
			Tavern.Wood(sb, r, new Color(96, 74, 58), 6);
			Royal.VGradient(sb, r, Color.Black * 0.1f, Color.Black * 0.35f, 4);
			global::Terralayer.UI.Draw.Border(sb, r, Tavern.OakDeep, 2);
			global::Terralayer.UI.Draw.Border(sb, new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), Tavern.Brass * 0.45f, 1);
			Tavern.Nail(sb, new Vector2(r.X + 8, r.Y + 8), 4);
			Tavern.Nail(sb, new Vector2(r.Right - 8, r.Y + 8), 4);
			Tavern.Nail(sb, new Vector2(r.X + 8, r.Bottom - 8), 4);
			Tavern.Nail(sb, new Vector2(r.Right - 8, r.Bottom - 8), 4);

			// The medallion.
			var c = new Vector2(r.X + 44, r.Center.Y);
			Royal.Glow(sb, new Rectangle((int)c.X - 44, (int)c.Y - 44, 88, 88), info.Color, 0.4f + 0.4f * flash);
			SkillArt.DrawDisc(sb, c, 24, Tavern.OakDeep);
			SkillArt.DrawDisc(sb, c, 20, Color.Lerp(Tavern.OakDeep, info.Color, 0.5f));
			SkillArt.DrawRing(sb, c, 24, info.Color);
			Royal.Text(sb, AdventurerRanks.Roman(rank), new Vector2(c.X, c.Y - 13), Color.White, 0.42f, 0.5f, big: true);

			// The name.
			float nx = r.X + 80;
			Utils.DrawBorderString(sb, Loc.T("ADVENTURER RANK"), new Vector2(nx, r.Y + 7), Tavern.Cream * 0.7f, 0.6f);
			Royal.Text(sb, info.Name.ToUpperInvariant(), new Vector2(nx, r.Y + 22), info.Color, 0.46f, 0f, big: true);
			float nameW = Math.Max(FontAssets.MouseText.Value.MeasureString(Loc.T("ADVENTURER RANK")).X * 0.6f, Royal.Measure(info.Name.ToUpperInvariant(), 0.46f, true).X);

			// The bar, across the rest of the banner.
			float bx = nx + nameW + 24;
			var bar = new Rectangle((int)bx, r.Y + 24, (int)(r.Right - 18 - bx), 16);
			float progress = AdventurerRanks.Progress((int)shownXp);
			global::Terralayer.UI.Draw.Rect(sb, bar, Color.Black * 0.6f);
			if (progress > 0f) {
				var fill = new Rectangle(bar.X, bar.Y, (int)(bar.Width * progress), bar.Height);
				Royal.VGradient(sb, fill, Color.Lerp(info.Color, Color.White, 0.35f), Color.Lerp(info.Color, Color.Black, 0.35f), 4);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(fill.X, fill.Y, fill.Width, 1), Color.White * 0.4f);
				if (qp.AdventurerXp > shownXp + 0.5f)
					Royal.Glow(sb, new Rectangle(fill.Right - 20, fill.Y - 12, 40, fill.Height + 24), Color.White, 0.6f);
			}
			global::Terralayer.UI.Draw.Border(sb, bar, Tavern.Brass * 0.7f, 1);
			for (int i = 1; i < 10; i++)
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(bar.X + bar.Width * i / 10, bar.Y + 2, 1, bar.Height - 4), Color.Black * 0.3f);
			RankInfo next = top ? null : AdventurerRanks.Get(rank + 1);
			string xpText = top ? Loc.T("{0} XP  |  the highest rank", (int)shownXp) : Loc.T("{0} / {1} XP", (int)shownXp, next.Xp);
			Utils.DrawBorderString(sb, xpText, new Vector2(bar.X, r.Y + 6), Tavern.Cream, 0.66f);
			if (!top)
				Utils.DrawBorderString(sb, Loc.T("Next: {0}  -  {1}", next.Name, next.Perk), new Vector2(bar.Right, r.Y + 6), next.Color * 0.9f, 0.62f, 1f);
			Utils.DrawBorderString(sb, Loc.T("Quests completed: {0}", qp.Completed), new Vector2(bar.X, bar.Bottom + 4), Tavern.Cream * 0.7f, 0.58f);

			// "+XP" rising off the bar, and RANK UP!
			float g = now - gainAt;
			if (g >= 0f && g < 1.6f && gain > 0)
				Utils.DrawBorderString(sb, Loc.T("+{0} XP", gain), new Vector2(bar.X + bar.Width * progress, bar.Y - 6 - g * 16), new Color(160, 255, 170) * (1f - g / 1.6f), 0.8f, 0.5f);
			if (flash > 0f)
				Royal.Text(sb, Loc.T("RANK UP!"), new Vector2(bar.Center.X, bar.Y - 8 - (1f - flash) * 10), info.Color * flash, 0.5f, 0.5f, big: true);

			if (r.Contains(Main.MouseScreen.ToPoint())) {
				Main.hoverItemName = top ? $"{info.Name}: {info.Perk}" : Loc.T("{0}: {1}\nNext, {2} ({3} XP): {4}", info.Name, info.Perk, next.Name, next.Xp, next.Perk);
				Main.LocalPlayer.mouseInterface = true;
			}
		}
	}

	/// <summary>The purse, on a little dark plaque.</summary>
	public class PursePlaque : UIElement
	{
		public string Text = "";

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), Color.Black * 0.4f);
			Tavern.Wood(sb, r, new Color(110, 90, 75), 2);
			global::Terralayer.UI.Draw.Border(sb, r, Tavern.OakDeep, 2);
			Tavern.Nail(sb, new Vector2(r.X + 8, r.Center.Y), 4);
			Tavern.Nail(sb, new Vector2(r.Right - 8, r.Center.Y), 4);
			TextSnippet[] snippets = ChatManager.ParseMessage(Text, Tavern.Cream).ToArray();
			Vector2 size = ChatManager.GetStringSize(FontAssets.MouseText.Value, snippets, new Vector2(0.82f));
			float scale = size.X > r.Width - 30 ? 0.82f * (r.Width - 30) / size.X : 0.82f;
			size = ChatManager.GetStringSize(FontAssets.MouseText.Value, snippets, new Vector2(scale));
			ChatManager.DrawColorCodedStringWithShadow(sb, FontAssets.MouseText.Value, snippets, new Vector2(r.Center.X - size.X / 2f, r.Y + 6), 0f, Vector2.Zero, new Vector2(scale), out _);
		}
	}

	/// <summary>
	/// One notice: parchment pinned to the board (or, for a unique quest, a dark enchanted scroll). Title, star rating,
	/// description, progress, and a leather strip along the bottom with the rewards and a button. Grows to fit its text.
	/// </summary>
	public class QuestCard : UIElement
	{
		private const int Band = 44;
		private readonly Color color;
		private readonly bool unique, accepted, complete;
		private readonly int seed;
		private readonly RichText title, descText, statusText;
		private readonly RewardRow rewards;
		private readonly WoodButton button;
		private int bandTop = 100;
		private int bandHeight = Band;

		public QuestCard(Quest q, string weapon, bool accepted, string action, Action onClick)
		{
			unique = QuestDefs.IsUnique(q);
			this.accepted = accepted;
			complete = accepted && q.Complete;
			color = unique ? new Color(255, 175, 235) : QuestDefs.StarColor(q.Stars);
			seed = (int)q.Type * 31 + q.Stars * 7 + q.Param;
			Width.Set(0, 1f);
			Height.Set(150, 0);

			Color ink = unique ? new Color(240, 230, 255) : Tavern.Ink;
			// Expert / Master titles are in their difficulty's colour, so they keep a shadow to stay readable on parchment.
			title = new RichText(unique ? QuestDefs.Rainbow(Loc.T("Unique: ") + QuestDefs.Title(q)) : QuestDefs.Title(q), 0.95f, ink, true) { Shadow = unique || q.Difficulty != Common.Depths.DungeonDifficulty.Normal };
			title.Left.Set(24, 0);
			title.Top.Set(16, 0);
			title.Width.Set(-24 - 140, 1f);
			Append(title);

			var stars = new StarRating(q.Stars, unique);
			stars.Left.Set(-112 - 16, 1f);
			stars.Top.Set(18, 0);
			Append(stars);

			string text = unique ? QuestDefs.DescribeUnique(q, Main.LocalPlayer) : QuestDefs.Describe(q, weapon);
			descText = new RichText(text, 0.76f, unique ? new Color(225, 215, 240) : Tavern.InkSoft, true) { Shadow = unique };
			descText.Left.Set(24, 0);
			descText.Width.Set(-24 - 18, 1f);
			Append(descText);

			if (accepted) {
				string status;
				Color sc;
				int target = QuestDefs.Target(q);
				if (q.Complete) {
					status = Loc.T("Complete! Claim your reward.");
					sc = unique ? new Color(120, 255, 140) : new Color(30, 110, 40);
				}
				else if (unique) {
					status = Loc.T("Unique: doesn't take a quest slot. Progress: {0}/{1}", q.Progress, target);
					sc = new Color(255, 200, 240);
				}
				else if (target > 1) {
					status = q.Type == QuestType.Pilgrim ? Loc.T("Best descent so far: {0}/{1}", q.Progress, target) : Loc.T("Progress: {0}/{1}", q.Progress, target);
					sc = new Color(120, 76, 14);
				}
				else {
					status = Loc.T("In progress: judged during your descents.");
					sc = new Color(110, 90, 70);
				}
				statusText = new RichText(status, 0.76f, sc, true) { Shadow = unique };
				statusText.Left.Set(24, 0);
				statusText.Width.Set(-24 - 18, 1f);
				Append(statusText);
			}

			rewards = new RewardRow(q.Rewards, AdventurerRanks.XpFor(q));
			rewards.Left.Set(22, 0);
			rewards.Width.Set(-22 - 140, 1f); // clear of the button: chips wrap onto another row instead of running under it
			rewards.Height.Set(24, 0);
			Append(rewards);

			button = new WoodButton(action, onClick ?? (() => { }), 0.8f).WithEnabled(onClick != null);
			button.Width.Set(112, 0);
			button.Height.Set(30, 0);
			button.Left.Set(-112 - 14, 1f);
			Append(button);
		}

		public override void Recalculate()
		{
			base.Recalculate();
			// Text flows top to bottom; the leather strip and the card's height follow it.
			float y = Math.Max(title.Top.Pixels + title.Height.Pixels, 64) + 2;
			descText.Top.Set(y, 0);
			y += descText.Height.Pixels + 4;
			if (statusText != null) {
				statusText.Top.Set(y, 0);
				y += statusText.Height.Pixels + 4;
			}
			bandTop = (int)y + 6;
			bandHeight = (int)Math.Max(Band, rewards.Height.Pixels + 16);
			rewards.Top.Set(bandTop + 8, 0);
			button.Top.Set(bandTop + (bandHeight - 30) / 2f, 0);
			float need = bandTop + bandHeight + 8;
			Height.Set(need, 0);
			base.Recalculate();
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			var paper = new Rectangle(r.X + 4, r.Y + 6, r.Width - 8, r.Height - 10);
			bool hover = IsMouseHovering;

			if (hover)
				Royal.Glow(sb, new Rectangle(paper.X - 30, paper.Y - 24, paper.Width + 60, paper.Height + 48), Tavern.Lamp, 0.22f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X + 5, paper.Y + 6, paper.Width, paper.Height), Color.Black * 0.45f);

			if (unique) {
				// A dark scroll with shifting, enchanted light.
				Royal.Glow(sb, new Rectangle(paper.X - 20, paper.Y - 20, paper.Width + 40, paper.Height + 40), Main.DiscoColor, 0.35f);
				Royal.VGradient(sb, paper, new Color(52, 30, 74), new Color(20, 12, 34), 12);
				global::Terralayer.UI.Draw.Border(sb, paper, Main.DiscoColor * 0.9f, 2);
				global::Terralayer.UI.Draw.Border(sb, new Rectangle(paper.X + 5, paper.Y + 5, paper.Width - 10, paper.Height - 10), Main.DiscoColor * 0.3f, 1);
			}
			else {
				// Parchment: lighter in the middle, scorched at the edges, an old tankard ring.
				Royal.VGradient(sb, paper, Tavern.Parchment, Tavern.ParchmentDark, 10);
				for (int i = 0; i < 7; i++) {
					var band = new Rectangle(paper.X + i, paper.Y + i, paper.Width - 2 * i, paper.Height - 2 * i);
					global::Terralayer.UI.Draw.Border(sb, band, new Color(120, 76, 34) * (0.32f * (1f - i / 7f)), 1);
				}
				var rng = new Random(seed);
				Tavern.Stain(sb, new Vector2(paper.X + paper.Width * (0.55f + 0.3f * (float)rng.NextDouble()), paper.Y + 30 + (float)rng.NextDouble() * Math.Max(1, bandTop - 50)), 22 + rng.Next(10), 1f);
				// Little tears along the top and bottom edges.
				for (int x = paper.X + 10; x < paper.Right - 10; x += 9 + rng.Next(14)) {
					global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, paper.Y, 2 + rng.Next(3), 1 + rng.Next(3)), Tavern.OakDark * 0.8f);
					global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x + 4, paper.Bottom - 2, 2 + rng.Next(3), 2), Tavern.OakDark * 0.6f);
				}
			}

			// A ribbon of the rating's colour down the left edge.
			Color spine = unique ? Main.DiscoColor : color;
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X + 8, paper.Y + 8, 6, bandTop - 6), spine * 0.85f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X + 8, paper.Y + 8, 2, bandTop - 6), Color.White * 0.25f);

			// The leather strip with stitching, for the rewards and the button.
			var strip = new Rectangle(paper.X + 2, r.Y + bandTop, paper.Width - 4, bandHeight);
			Royal.VGradient(sb, strip, new Color(96, 62, 36), new Color(60, 38, 22), 4);
			for (int x = strip.X + 6; x < strip.Right - 6; x += 10)
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, strip.Y + 3, 5, 1), Tavern.Cream * 0.35f);

			// The pin, in the rating's colour.
			var pin = new Vector2(paper.Center.X, paper.Y + 3);
			sb.Draw(GenTextures.Glow, new Rectangle((int)pin.X - 9, (int)pin.Y - 6, 22, 22), Color.Black * 0.5f);
			sb.Draw(GenTextures.Glow, new Rectangle((int)pin.X - 11, (int)pin.Y - 11, 22, 22), spine);
			sb.Draw(GenTextures.Glow, new Rectangle((int)pin.X - 6, (int)pin.Y - 7, 8, 8), Color.White * 0.9f);

			if (complete)
				Tavern.Stamp(sb, Loc.T("COMPLETE"), new Vector2(paper.Right - 100, r.Y + bandTop * 0.62f), new Color(40, 140, 50) * 0.75f, -0.18f, 0.48f);
		}
	}

	/// <summary>
	/// 1.3.4: the star rating drawn straight onto the notice: no plate, no tier ribbon, nothing moving. Lit stars in the
	/// rating's colour on a soft, still glow; the rest are faint ink outlines. A unique quest's stars run through the
	/// colour wheel (fixed, not cycling).
	/// </summary>
	public class StarRating : UIElement
	{
		private readonly int stars;
		private readonly bool unique;

		public StarRating(int stars, bool unique = false)
		{
			this.stars = Math.Clamp(stars, 1, 5);
			this.unique = unique;
			Width.Set(112, 0);
			Height.Set(24, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			Color c = QuestDefs.StarColor(stars);
			Texture2D star = GenTextures.Star;
			Texture2D glow = GenTextures.Glow;
			for (int i = 0; i < 5; i++) {
				var at = new Vector2(d.X + 12 + i * 22f, d.Y + d.Height / 2f);
				bool lit = i < stars || unique;
				Color sc = unique ? Main.hslToRgb(i * 0.18f, 1f, 0.6f) : c;
				if (lit) {
					sb.Draw(glow, at, null, new Color(sc.R, sc.G, sc.B, 0) * 0.45f, 0f, glow.Size() / 2f, 0.5f, SpriteEffects.None, 0f);
					sb.Draw(star, at, null, Tavern.Ink * 0.9f, 0f, star.Size() / 2f, 0.36f, SpriteEffects.None, 0f);
					sb.Draw(star, at, null, sc, 0f, star.Size() / 2f, 0.3f, SpriteEffects.None, 0f);
				}
				else {
					sb.Draw(star, at, null, Tavern.InkSoft * 0.45f, 0f, star.Size() / 2f, 0.32f, SpriteEffects.None, 0f);
					sb.Draw(star, at, null, Tavern.ParchmentDark, 0f, star.Size() / 2f, 0.24f, SpriteEffects.None, 0f);
				}
			}
		}
	}

	/// <summary>The rewards a quest pays, as item icons with short labels; hover one for the details.</summary>
	public class RewardRow : UIElement
	{
		private readonly List<QuestReward> rewards;
		private readonly int xp;
		private const float Scale = 0.7f, ChipH = 24f, Gap = 6f;

		public RewardRow(List<QuestReward> rewards, int xp = 0)
		{
			this.rewards = rewards;
			this.xp = xp;
		}

		/// <summary>Every chip: the adventurer XP first, then each reward (icon, short label, colour, hover text).</summary>
		private IEnumerable<(int item, string label, Color color, string hover)> Chips()
		{
			if (xp > 0)
				yield return (0, Loc.T("+{0} XP", xp), new Color(150, 255, 170), Loc.T("{0} adventurer XP: raises your adventurer rank", xp));
			foreach (QuestReward r in rewards)
				yield return (QuestDefs.RewardIcon(r), QuestDefs.RewardShort(r), QuestDefs.RewardColor(r), QuestDefs.RewardText(r));
		}

		private static float ChipWidth(string label) => 30 + FontAssets.MouseText.Value.MeasureString(label).X * Scale + 10;

		/// <summary>Lays the chips out in rows that wrap at this row's width; returns each chip's rectangle.</summary>
		private List<Rectangle> Layout(float x0, float y0, float width)
		{
			var rects = new List<Rectangle>();
			float x = x0, y = y0;
			foreach (var chip in Chips()) {
				float w = ChipWidth(chip.label);
				if (x > x0 && x + w > x0 + width) {
					x = x0;
					y += ChipH + Gap;
				}
				rects.Add(new Rectangle((int)x, (int)y, (int)w, (int)ChipH));
				x += w + Gap;
			}
			return rects;
		}

		/// <summary>Tall enough for every row of chips (the notice's leather strip grows to match).</summary>
		public override void Recalculate()
		{
			base.Recalculate();
			float width = GetDimensions().Width;
			if (width <= 1f)
				return;
			List<Rectangle> rects = Layout(0, 0, width);
			float h = rects.Count == 0 ? ChipH : rects.Max(r => r.Bottom);
			if (Math.Abs(Height.Pixels - h) > 0.5f) {
				Height.Set(h, 0);
				base.Recalculate();
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			List<Rectangle> rects = Layout(d.X, d.Y, d.Width);
			int i = 0;
			Point mouse = Main.MouseScreen.ToPoint();
			foreach (var chip in Chips()) {
				Rectangle r = rects[i++];
				bool hover = r.Contains(mouse);
				// A small dark plate edged in the reward's colour.
				Shapes.RoundRect(sb, r, 6, hover ? new Color(70, 48, 30) : new Color(44, 28, 16));
				Shapes.RoundBorder(sb, r, 6, chip.color * (hover ? 1f : 0.65f), 1.2f);
				var icon = new Vector2(r.X + 14, r.Center.Y);
				if (chip.item > 0) {
					Main.instance.LoadItem(chip.item);
					Texture2D tex = TextureAssets.Item[chip.item].Value;
					Rectangle frame = Main.itemAnimations[chip.item] != null ? Main.itemAnimations[chip.item].GetFrame(tex) : tex.Frame();
					float sc = Math.Min(1f, 18f / Math.Max(frame.Width, frame.Height));
					sb.Draw(tex, icon, frame, Color.White, 0f, frame.Size() / 2f, sc, SpriteEffects.None, 0f);
				}
				else {
					SkillArt.DrawDisc(sb, icon, 8, new Color(30, 70, 40));
					SkillArt.DrawRing(sb, icon, 8, new Color(140, 240, 150));
				}
				Utils.DrawBorderString(sb, chip.label, new Vector2(r.X + 28, r.Y + 5), chip.color, Scale);
				if (hover)
					Main.hoverItemName = chip.hover;
			}
		}
	}
}
