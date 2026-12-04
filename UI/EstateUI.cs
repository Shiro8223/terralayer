using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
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
	/// The Estate: the Steward's drafting table. The Homestead page is a blueprint: the next building drawn as an
	/// elevation with its dimensions, the construction roadmap, and the way to the family skill tree. The Family
	/// Chronicle page is the family book: the house's standing, the current heir and every ancestor with their fate.
	/// </summary>
	public class EstateUI : UIState
	{
		private const int F = 16;
		public static readonly Color Chalk = new(226, 240, 255);
		public static readonly Color ChalkDim = new(150, 190, 230);

		private EstateFrame root;
		private UIList list;
		private RoyalScrollbar bar;
		/// <summary>The header's buttons (rebuilt with the page: blueprint ones on the Homestead, wooden on the Chronicle).</summary>
		private readonly List<UIElement> header = new();
		private UIElement content;
		private int tab;
		private bool needsRebuild;
		/// <summary>When the blueprint started rolling out across the table.</summary>
		private DateTime rolledAt = DateTime.MinValue;
		private const float RollTime = 0.9f;

		private bool Book => tab == 1;
		private Color TextColor => Book ? Tavern.Ink : Chalk;
		private Color SoftColor => Book ? Tavern.InkSoft : ChalkDim;

		public override void OnInitialize()
		{
			root = new EstateFrame { HAlign = 0.5f, VAlign = 0.5f };
			Append(root);

			// The page's contents, clipped to the paper while the blueprint rolls out. Added before the buttons, so the
			// buttons sit on top of it and get their clicks (Close used to sit under it and never heard one).
			content = new RevealArea(() => root.Revealed);
			content.Width.Set(0, 1f);
			content.Height.Set(0, 1f);
			root.Append(content);

			list = new UIList { ListPadding = 8f, ManualSortMethod = _ => { } };
			content.Append(list);
			bar = new RoyalScrollbar(list);
			content.Append(bar);
			list.SetScrollbar(bar);
		}

		public override void OnActivate()
		{
			// (Activate also runs once at mod load: nothing to animate or play there.)
			if (Main.gameMenu)
				return;
			if (!Book) {
				rolledAt = DateTime.UtcNow;
				SoundEngine.PlaySound(SoundID.Item64 with { Volume = 0.45f, Pitch = -0.2f });
			}
		}

		/// <summary>
		/// The header buttons, right to left: Close, the page toggle and (on the Homestead) Open Skill Tree. On the
		/// Homestead they're drawn on the blueprint and roll out with it (they live in the revealed area); on the
		/// Chronicle they're wooden.
		/// </summary>
		private void BuildHeader()
		{
			foreach (UIElement b in header)
				b.Remove();
			header.Clear();
			UIElement Button(string text, Action onClick) => Book ? new WoodButton(text, onClick, 0.85f) : new BlueprintButton(text, onClick);
			var buttons = new List<(UIElement b, int w)> {
				(Button(Loc.T("Close"), () => ModContent.GetInstance<UISystem>().CloseAll()), 100),
				(Button(Book ? Loc.T("Homestead") : Loc.T("Family Chronicle"), () => {
					tab = Book ? 0 : 1;
					if (!Book) {
						rolledAt = DateTime.UtcNow; // back to the blueprint: it rolls out again
						SoundEngine.PlaySound(SoundID.Item64 with { Volume = 0.45f, Pitch = -0.2f });
					}
					needsRebuild = true;
				}), 190),
			};
			if (!Book)
				buttons.Add((Button(Loc.T("Open Skill Tree"), () => ModContent.GetInstance<UISystem>().OpenSkillTree()), 190));
			int right = F + 14;
			foreach (var (b, w) in buttons) {
				b.Width.Set(w, 0);
				b.Height.Set(34, 0);
				b.Left.Set(-right - w, 1f);
				b.Top.Set(F + 12, 0);
				right += w + 12;
				content.Append(b); // after the list, so on top of it and clickable
				header.Add(b);
			}
		}

		private void Layout()
		{
			int w = Math.Min(900, UISystem.UIWidth - 60);
			int h = Math.Min(660, UISystem.UIHeight - 60);
			root.Width.Set(w, 0);
			root.Height.Set(h, 0);
			root.Book = Book;
			const int top = F + 64;
			// The Chronicle's text starts past the ruled red margin line (26px into the paper).
			int left = Book ? F + 40 : F + 18;
			list.Left.Set(left, 0);
			list.Top.Set(top, 0);
			list.Width.Set(w - left - F - 18 - 16, 0);
			list.Height.Set(h - top - F - 12, 0);
			bar.Left.Set(w - F - 22, 0);
			bar.Top.Set(top + 4, 0);
			bar.Height.Set(h - top - F - 20, 0);
			if (Book) {
				bar.Track = Tavern.InkSoft * 0.4f; bar.Handle = Tavern.InkSoft; bar.HandleHot = Tavern.Ink; bar.Shine = Tavern.Parchment * 0.5f;
			}
			else {
				bar.Track = ChalkDim * 0.4f; bar.Handle = ChalkDim; bar.HandleHot = Chalk; bar.Shine = Color.White * 0.5f;
			}
			BuildHeader();
		}

		public void Rebuild()
		{
			Layout();
			list.Clear();
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			var world = TerralayerWorld.Instance;
			if (Book)
				BuildChronicle(lp, world);
			else
				BuildHomestead(lp, world);
			Recalculate();
		}

		// ------------------------------------------------------------------ Homestead

		private void BuildHomestead(LegacyPlayer lp, TerralayerWorld world)
		{
			StructureDef next = world.NextStructure;
			list.Add(new EstateHeading(next != null ? Loc.T("Next construction") : Loc.T("The homestead stands complete"), Chalk));
			list.Add(new BlueprintCard(next, next == null ? null : () => Buy(next.Cost, () => world.RequestBuild(next.Key))));

			int built = Structures.All.Count(s => world.HasBuilt(s.Key));
			list.Add(new EstateHeading(Loc.T("Construction roadmap   {0}/{1}", built, Structures.All.Count), Chalk));
			list.Add(new Roadmap(world));

		}

		private void Buy(long cost, Action onBought)
		{
			if (!Main.LocalPlayer.BuyItem(cost)) {
				Main.NewText(Loc.T("You cannot afford that."), Color.OrangeRed);
				return;
			}
			SoundEngine.PlaySound(SoundID.Coins);
			onBought();
			needsRebuild = true;
		}

		// ------------------------------------------------------------------ Family Chronicle

		private void BuildChronicle(LegacyPlayer lp, TerralayerWorld world)
		{
			list.Add(new EstateHeading(Loc.T("The House of {0}", lp.Player.name), Tavern.Ink, big: true));
			int t = lp.Trophies.Count;
			list.Add(Text(Loc.T("Generation {0}   |   Guardian trophies: {1} (+{2}% damage, +{3} max life)   |   Deepest floor opened: {4}", lp.Generation, t, t * 2, t * 10, world.MaxFloorUnlocked), 0.8f, Tavern.InkSoft));
			if (lp.Heir != null) {
				ClassInfo ci = ClassDefs.Get(lp.Heir.Class);
				list.Add(Text(Loc.T("Bearing the name now: [c/{0}:{1}], {2} of the {3} path.", Ink(ci.Color).Hex3(), lp.HeirTitle, lp.Heir.ClassLabel, ci.Name), 0.84f, Tavern.Ink));
			}

			list.Add(new EstateHeading(Loc.T("Those who came before"), Tavern.Ink));
			if (lp.Ancestors.Count == 0)
				list.Add(Text(Loc.T("The family book is still blank. Its first page is written when an heir falls in the Depths or retires to the estate."), 0.8f, Tavern.InkSoft));
			foreach (AncestorRecord a in lp.Ancestors)
				list.Add(new AncestorRow(a));
		}

		/// <summary>A class colour deep enough to read as ink on parchment.</summary>
		public static Color Ink(Color c) => Color.Lerp(c, new Color(40, 22, 10), 0.45f);

		private static RichText Text(string text, float scale, Color color)
		{
			var t = UIFactory.Text(text, scale, color);
			t.Shadow = false;
			return t;
		}

		public override void Update(GameTime gameTime)
		{
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			// The blueprint rolls out across the table, left to right; the page shows as it goes.
			float k = Book ? 1f : MathHelper.Clamp((float)(DateTime.UtcNow - rolledAt).TotalSeconds / RollTime, 0f, 1f);
			root.Reveal = k * k * (3f - 2f * k);
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>The drafting table: a walnut frame with brass corners around blueprint paper (or parchment, for the Chronicle).</summary>
	public class EstateFrame : UIElement
	{
		public bool Book;
		/// <summary>How far the blueprint has unrolled (0-1).</summary>
		public float Reveal = 1f;

		/// <summary>The unrolled part of the paper (UI space), or null when it's fully out.</summary>
		public Rectangle? Revealed
		{
			get {
				if (Reveal >= 1f)
					return null;
				CalculatedStyle d = GetDimensions();
				return new Rectangle((int)d.X + 16, (int)d.Y + 16, (int)((d.Width - 32) * Reveal), (int)d.Height - 32);
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			const int F = 16;
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 10, r.Y + 14, r.Width, r.Height), Color.Black * 0.5f);
			Tavern.Wood(sb, r, new Color(110, 80, 70), 6);
			global::Terralayer.UI.Draw.Border(sb, r, Tavern.OakDeep, 2);
			var paper = new Rectangle(r.X + F, r.Y + F, r.Width - 2 * F, r.Height - 2 * F);
			if (Reveal <= 0.001f) {
				Roll(sb, paper.X, paper);
				return;
			}
			var clip = Reveal < 1f ? Clip.Begin(sb, new Rectangle(paper.X, paper.Y, (int)(paper.Width * Reveal), paper.Height)) : default;

			if (Book) {
				Royal.VGradient(sb, paper, Tavern.Parchment, Tavern.ParchmentDark, 12);
				for (int i = 0; i < 10; i++)
					global::Terralayer.UI.Draw.Border(sb, new Rectangle(paper.X + i, paper.Y + i, paper.Width - 2 * i, paper.Height - 2 * i), new Color(120, 76, 34) * (0.3f * (1f - i / 10f)), 1);
				// A bound spine shadow down the left margin, and a ruled margin line.
				Royal.VGradient(sb, new Rectangle(paper.X, paper.Y, 10, paper.Height), Color.Black * 0.25f, Color.Black * 0.25f, 1);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X + 26, paper.Y + 96, 1, paper.Height - 100), new Color(170, 60, 50) * 0.35f);
			}
			else {
				// Blueprint: deep blue with a fine grid and heavier lines every fifth square.
				Royal.VGradient(sb, paper, new Color(30, 72, 132), new Color(18, 46, 92), 12);
				for (int x = paper.X + 16, i = 1; x < paper.Right; x += 16, i++)
					global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, paper.Y, 1, paper.Height), Color.White * (i % 5 == 0 ? 0.13f : 0.05f));
				for (int y = paper.Y + 16, i = 1; y < paper.Bottom; y += 16, i++)
					global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X, y, paper.Width, 1), Color.White * (i % 5 == 0 ? 0.13f : 0.05f));
				sb.Draw(GenTextures.Vignette, paper, Color.Black * 0.35f);
				global::Terralayer.UI.Draw.Border(sb, new Rectangle(paper.X + 8, paper.Y + 8, paper.Width - 16, paper.Height - 16), EstateUI.Chalk * 0.35f, 1);
			}
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(paper.X, paper.Y, paper.Width, 5), Color.Black * 0.3f);

			// Brass corner caps and the title.
			foreach (Vector2 c in new[] { new Vector2(r.X + 8, r.Y + 8), new Vector2(r.Right - 8, r.Y + 8), new Vector2(r.X + 8, r.Bottom - 8), new Vector2(r.Right - 8, r.Bottom - 8) }) {
				Royal.Diamond(sb, c, 16f, new Color(120, 84, 30));
				Royal.Diamond(sb, c, 11f, Tavern.Brass);
				Royal.Diamond(sb, c + new Vector2(-1, -1), 3f, Color.White * 0.7f);
			}
			string title = Book ? Loc.T("THE FAMILY CHRONICLE") : Loc.T("THE ESTATE");
			if (Book)
				Tavern.Carved(sb, title, new Vector2(paper.X + 22 + Royal.Measure(title, 0.55f, true).X / 2f, paper.Y + 10), 0.55f, big: true);
			else
				Royal.Text(sb, title, new Vector2(paper.X + 22, paper.Y + 10), EstateUI.Chalk, 0.55f, 0f, big: true);
			if (Reveal < 1f) {
				Clip.End(sb, clip);
				Roll(sb, paper.X + (int)(paper.Width * Reveal), paper);
			}
		}

		/// <summary>The rolled-up rest of the blueprint: a paper cylinder standing at the unrolled edge.</summary>
		private static void Roll(SpriteBatch sb, int x, Rectangle paper)
		{
			const int w = 22;
			var roll = new Rectangle(x - w / 2, paper.Y - 6, w, paper.Height + 12);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(roll.X + 6, roll.Y + 4, roll.Width, roll.Height), Color.Black * 0.45f);
			for (int i = 0; i < w; i++) {
				float f = (float)Math.Sin(Math.PI * (i + 0.5f) / w); // round: bright in the middle, dark at the edges
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(roll.X + i, roll.Y, 1, roll.Height), Color.Lerp(new Color(10, 26, 54), new Color(70, 120, 190), f));
			}
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(roll.X, roll.Y, roll.Width, 3), Color.Black * 0.3f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(roll.X, roll.Bottom - 3, roll.Width, 3), Color.Black * 0.3f);
		}
	}

	/// <summary>A container whose drawing is clipped to a rectangle while one is given (null: drawn as normal).</summary>
	public class RevealArea : UIElement
	{
		private readonly Func<Rectangle?> clip;
		public RevealArea(Func<Rectangle?> clip) => this.clip = clip;

		public override void Draw(SpriteBatch sb)
		{
			Rectangle? r = clip();
			if (r == null) {
				base.Draw(sb);
				return;
			}
			if (r.Value.Width <= 0)
				return;
			var saved = Clip.Begin(sb, r.Value);
			base.Draw(sb);
			Clip.End(sb, saved);
		}
	}

	/// <summary>A section heading with a ruled line running out to the right.</summary>
	public class EstateHeading : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly Color color;
		private readonly bool big;

		public EstateHeading(string text, Color color, bool big = false)
		{
			textRaw = big ? text : text.ToUpperInvariant();
			this.color = color;
			this.big = big;
			Width.Set(0, 1f);
			Height.Set(big ? 40 : 28, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			float scale = big ? 0.5f : 0.82f;
			var font = big ? FontAssets.DeathText.Value : FontAssets.MouseText.Value;
			sb.DrawString(font, text, new Vector2(d.X, d.Y + 6), color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
			float x = d.X + font.MeasureString(text).X * scale + 10;
			float y = d.Y + (big ? 26 : 16);
			if (x < d.X + d.Width)
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)x, (int)y, (int)(d.X + d.Width - x), 1), color * 0.5f);
		}
	}

	/// <summary>Text on the left, a plank button on the right.</summary>
	public class ActionRow : UIElement
	{
		private readonly RichText text;

		public ActionRow(string body, string action, Action onClick, Color color)
		{
			Width.Set(0, 1f);
			text = new RichText(body, 0.76f, color, true) { Shadow = false };
			text.Width.Set(-200, 1f);
			Append(text);
			var b = new BlueprintButton(action, onClick);
			b.Width.Set(180, 0);
			b.Height.Set(34, 0);
			b.Left.Set(-180, 1f);
			b.Top.Set(4, 0);
			Append(b);
		}

		public override void Recalculate()
		{
			base.Recalculate();
			Height.Set(Math.Max(44, text.Height.Pixels + 4), 0);
			base.Recalculate();
		}
	}

	/// <summary>
	/// 1.3.4: a button drawn onto the blueprint: a chalk outline over the blue (a touch lighter on hover), dimension
	/// ticks out from its corners, the label in chalk capitals.
	/// </summary>
	public class BlueprintButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);

		public BlueprintButton(string text, Action onClick)
		{
			this.textRaw = text;
			OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuOpen);
				onClick();
			};
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering;
			Color chalk = hover ? EstateUI.Chalk : EstateUI.Chalk * 0.8f;
			global::Terralayer.UI.Draw.Rect(sb, r, (hover ? EstateUI.Chalk * 0.14f : EstateUI.Chalk * 0.05f));
			global::Terralayer.UI.Draw.Border(sb, r, chalk, 1);
			// Dimension lines: each edge runs on a little past the corner, the same on all four.
			const int T = 7;
			Color tick = chalk * 0.6f;
			void R(int x, int y, int w, int h) => global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, y, w, h), tick);
			R(r.X - T, r.Y, T, 1);          R(r.X, r.Y - T, 1, T);              // top left
			R(r.Right, r.Y, T, 1);          R(r.Right - 1, r.Y - T, 1, T);      // top right
			R(r.X - T, r.Bottom - 1, T, 1); R(r.X, r.Bottom, 1, T);             // bottom left
			R(r.Right, r.Bottom - 1, T, 1); R(r.Right - 1, r.Bottom, 1, T);     // bottom right
			Royal.Text(sb, text.ToUpperInvariant(), new Vector2(r.Center.X, r.Y + r.Height / 2f - 10), chalk, 0.78f, 0.5f, r.Width - 16);
		}
	}

	/// <summary>Chalk line drawings of the homestead's buildings.</summary>
	public static class Plans
	{
		/// <summary>An elevation of the building in <paramref name="area"/>: walls, a roof (pitched for houses, crenellated otherwise), door and windows.</summary>
		public static Rectangle House(SpriteBatch sb, Rectangle area, StructureDef s, Color c, float thick = 2f, bool dimensions = false)
		{
			float w = Math.Max(8, s.Width), h = Math.Max(6, s.Height);
			float roofH = h * (s.House ? 0.45f : 0.2f);
			float scale = Math.Min(area.Width / w, area.Height / (h + roofH));
			int bw = (int)(w * scale), bh = (int)(h * scale), rh = (int)(roofH * scale);
			var body = new Rectangle(area.Center.X - bw / 2, area.Bottom - bh, bw, bh);
			void L(float x0, float y0, float x1, float y1) => global::Terralayer.UI.Draw.Line(sb, new Vector2(x0, y0), new Vector2(x1, y1), c, thick);

			L(body.X, body.Y, body.Right, body.Y);
			L(body.X, body.Bottom, body.Right, body.Bottom);
			L(body.X, body.Y, body.X, body.Bottom);
			L(body.Right, body.Y, body.Right, body.Bottom);
			if (s.House) {
				L(body.X - bw * 0.06f, body.Y, body.Center.X, body.Y - rh);
				L(body.Center.X, body.Y - rh, body.Right + bw * 0.06f, body.Y);
				L(body.X - bw * 0.06f, body.Y, body.Right + bw * 0.06f, body.Y);
			}
			else {
				int merlons = Math.Max(3, bw / 14);
				float mw = bw / (merlons * 2f - 1);
				for (int i = 0; i < merlons; i++) {
					float x = body.X + i * 2 * mw;
					L(x, body.Y, x, body.Y - rh);
					L(x, body.Y - rh, x + mw, body.Y - rh);
					L(x + mw, body.Y - rh, x + mw, body.Y);
				}
			}
			// Door and windows.
			float dw = Math.Max(4, bw * 0.12f), dh = bh * 0.45f;
			L(body.Center.X - dw / 2, body.Bottom, body.Center.X - dw / 2, body.Bottom - dh);
			L(body.Center.X - dw / 2, body.Bottom - dh, body.Center.X + dw / 2, body.Bottom - dh);
			L(body.Center.X + dw / 2, body.Bottom - dh, body.Center.X + dw / 2, body.Bottom);
			float ww = Math.Max(3, bw * 0.1f);
			foreach (float fx in new[] { 0.22f, 0.78f }) {
				float cx = body.X + bw * fx, cy = body.Y + bh * 0.35f;
				var win = new Rectangle((int)(cx - ww / 2), (int)(cy - ww / 2), (int)ww, (int)ww);
				global::Terralayer.UI.Draw.Border(sb, win, c, Math.Max(1, (int)(thick * 0.6f)));
			}

			if (dimensions) {
				// Dimension lines under and to the right, with ticks and the size in tiles.
				var dim = c * 0.75f;
				float y = body.Bottom + 12;
				global::Terralayer.UI.Draw.Line(sb, new Vector2(body.X, y), new Vector2(body.Right, y), dim, 1f);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(body.X, y - 5), new Vector2(body.X, y + 5), dim, 1f);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(body.Right, y - 5), new Vector2(body.Right, y + 5), dim, 1f);
				Royal.Text(sb, Loc.T("{0} tiles", s.Width), new Vector2(body.Center.X, y + 4), dim, 0.62f, 0.5f);
				float x = body.Right + 14;
				global::Terralayer.UI.Draw.Line(sb, new Vector2(x, body.Y), new Vector2(x, body.Bottom), dim, 1f);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(x - 5, body.Y), new Vector2(x + 5, body.Y), dim, 1f);
				global::Terralayer.UI.Draw.Line(sb, new Vector2(x - 5, body.Bottom), new Vector2(x + 5, body.Bottom), dim, 1f);
				Royal.Text(sb, $"{s.Height}", new Vector2(x + 8, body.Center.Y - 8), dim, 0.62f);
			}
			return body;
		}

		public static int ResidentHead(StructureDef s)
		{
			try {
				int type = s.Resident?.Invoke() ?? 0;
				return type > 0 ? NPC.TypeToDefaultHeadIndex(type) : -1;
			}
			catch (Exception) {
				return -1;
			}
		}

		public static string ResidentName(StructureDef s)
		{
			try {
				int type = s.Resident?.Invoke() ?? 0;
				return type > 0 ? Lang.GetNPCNameValue(type) : null;
			}
			catch (Exception) {
				return null;
			}
		}
	}

	/// <summary>The next building's plans: its elevation with dimensions, name, cost, what it brings, its resident, and the commission button.</summary>
	public class BlueprintCard : UIElement
	{
		private readonly StructureDef next;
		private const int DrawW = 290;

		public BlueprintCard(StructureDef next, Action commission)
		{
			this.next = next;
			Width.Set(0, 1f);
			Height.Set(230, 0);
			string body = next?.Description ?? Loc.T("Your estate is Legendary!");
			var desc = new RichText(body, 0.78f, EstateUI.Chalk, true) { Shadow = false };
			desc.Left.Set(DrawW + 30, 0);
			desc.Top.Set(78, 0);
			desc.Width.Set(-DrawW - 46, 1f);
			Append(desc);
			if (commission != null) {
				var b = new WoodButton(next.Cost > 0 ? Loc.T("Commission") : Loc.T("Raise it"), commission, 0.9f);
				b.Width.Set(170, 0);
				b.Height.Set(38, 0);
				b.Left.Set(-186, 1f);
				b.Top.Set(-52, 1f);
				Append(b);
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			Color chalk = EstateUI.Chalk;
			// A sheet laid on the table: a slightly lighter panel with a dashed edge.
			global::Terralayer.UI.Draw.Rect(sb, r, Color.White * 0.04f);
			for (int x = r.X; x < r.Right; x += 12) {
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, r.Y, 6, 1), chalk * 0.5f);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(x, r.Bottom - 1, 6, 1), chalk * 0.5f);
			}
			for (int y = r.Y; y < r.Bottom; y += 12) {
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X, y, 1, 6), chalk * 0.5f);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.Right - 1, y, 1, 6), chalk * 0.5f);
			}

			var drawArea = new Rectangle(r.X + 24, r.Y + 26, DrawW - 40, r.Height - 70);
			if (next == null) {
				// The complete homestead: a presentation plate. The Grand Keep large in the middle with a pennant on its
				// tallest point, the Founder's Hall and the Heraldry Hall smaller either side, a ground line with
				// grass, and a gold COMPLETE stamp across it.
				float t = Main.GlobalTimeWrappedHourly;
				StructureDef keep = Structures.Get("Keep") ?? Structures.All[^1];
				StructureDef left = Structures.All[0], right = Structures.All[^1] == keep ? Structures.All[^2] : Structures.All[^1];
				int ground = drawArea.Bottom - 6;
				Rectangle mid = Plans.House(sb, new Rectangle(drawArea.Center.X - 70, drawArea.Y + 6, 140, ground - drawArea.Y - 6), keep, chalk, 2f);
				Plans.House(sb, new Rectangle(drawArea.X, ground - 70, 80, 70), left, chalk * 0.8f, 1.5f);
				Plans.House(sb, new Rectangle(drawArea.Right - 80, ground - 70, 80, 70), right, chalk * 0.8f, 1.5f);
				D.Line(sb, new Vector2(drawArea.X - 10, ground), new Vector2(drawArea.Right + 10, ground), chalk, 2f);
				for (int x = drawArea.X - 6; x < drawArea.Right + 6; x += 9)
					D.Line(sb, new Vector2(x, ground), new Vector2(x + 3, ground - 5), EstateUI.ChalkDim * 0.7f, 1f);
				// The pennant on the keep, rippling.
				var pole = new Vector2(mid.Center.X, mid.Y - mid.Height * 0.4f);
				D.Line(sb, pole, pole - new Vector2(0, 30), chalk, 2f);
				for (int i = 0; i < 6; i++) {
					float px0 = pole.X + i * 5, px1 = px0 + 5;
					float y0 = pole.Y - 30 + (float)Math.Sin(t * 4f + i) * 2, y1 = pole.Y - 30 + (float)Math.Sin(t * 4f + i + 1) * 2;
					D.Line(sb, new Vector2(px0, y0), new Vector2(px1, y1), new Color(255, 215, 90), 2f);
					D.Line(sb, new Vector2(px0, y0 + 10 - i * 1.5f), new Vector2(px1, y1 + 10 - (i + 1) * 1.5f), new Color(255, 215, 90), 2f);
				}
				Royal.Glow(sb, new Rectangle(drawArea.Center.X - 120, drawArea.Y - 20, 240, drawArea.Height + 40), new Color(255, 215, 90), 0.12f);
				Tavern.Stamp(sb, Loc.T("COMPLETE"), new Vector2(drawArea.Center.X, drawArea.Center.Y + 20), new Color(255, 205, 80) * 0.85f, -0.2f, 0.5f);

				float x2 = r.X + DrawW + 30;
				Royal.Text(sb, Loc.T("The homestead is complete"), new Vector2(x2, r.Y + 16), chalk, 0.5f, 0f, r.Width - DrawW - 46, big: true);
				Royal.Text(sb, Loc.T("All {0} buildings stand, from the Founder's Hall to the Heraldry Hall.", Structures.All.Count), new Vector2(x2, r.Y + 58), EstateUI.ChalkDim, 0.74f, 0f, r.Width - DrawW - 46);
				return;
			}
			Plans.House(sb, drawArea, next, chalk, 2f, dimensions: true);
			Royal.Text(sb, Loc.T("ELEVATION"), new Vector2(r.X + 16, r.Y + 8), EstateUI.ChalkDim, 0.6f);

			float x0 = r.X + DrawW + 30;
			Royal.Text(sb, next.Name, new Vector2(x0, r.Y + 14), chalk, 0.55f, 0f, r.Width - DrawW - 46, big: true);
			string cost = next.Cost > 0 ? Loc.T("Cost: {0}", Coins.FormatPlain(next.Cost)) : Loc.T("Cost: nothing");
			Royal.Text(sb, cost, new Vector2(x0, r.Y + 52), new Color(255, 215, 90), 0.8f);

			int head = Plans.ResidentHead(next);
			string resident = Plans.ResidentName(next);
			if (resident != null) {
				float ry = r.Bottom - 46;
				Royal.Text(sb, Loc.T("Resident:"), new Vector2(x0, ry), EstateUI.ChalkDim, 0.74f);
				float hx = x0 + Royal.Measure(Loc.T("Resident:"), 0.74f).X + 8;
				if (head >= 0 && head < TextureAssets.NpcHead.Length) {
					Texture2D tex = TextureAssets.NpcHead[head].Value;
					sb.Draw(tex, new Vector2(hx + tex.Width / 2f, ry + 8), null, Color.White, 0f, tex.Size() / 2f, 1f, SpriteEffects.None, 0f);
					hx += tex.Width + 6;
				}
				Royal.Text(sb, resident, new Vector2(hx, ry), chalk, 0.74f);
			}
		}
	}

	/// <summary>Every building in order as a small plan: built ones solid, the next one glowing, the rest faint.</summary>
	public class Roadmap : UIElement
	{
		private readonly TerralayerWorld world;

		public Roadmap(TerralayerWorld world)
		{
			this.world = world;
			Width.Set(0, 1f);
			Height.Set(112, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var all = Structures.All;
			int n = all.Count;
			float slot = d.Width / n;
			StructureDef next = world.NextStructure;
			float lineY = d.Y + 30;
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(d.X + slot / 2), (int)lineY + 18, (int)(d.Width - slot), 1), EstateUI.ChalkDim * 0.5f);
			float pulse = 0.6f + 0.4f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f);
			for (int i = 0; i < n; i++) {
				StructureDef s = all[i];
				bool built = world.HasBuilt(s.Key);
				bool isNext = s == next;
				float cx = d.X + slot * (i + 0.5f);
				var area = new Rectangle((int)(cx - Math.Min(24, slot / 2 - 4)), (int)d.Y + 4, (int)Math.Min(48, slot - 8), 44);
				Color c = built ? EstateUI.Chalk : isNext ? Color.Lerp(EstateUI.Chalk, new Color(255, 220, 120), pulse) : EstateUI.ChalkDim * 0.35f;
				if (isNext)
					Royal.Glow(sb, new Rectangle(area.X - 16, area.Y - 12, area.Width + 32, area.Height + 24), new Color(255, 220, 120), 0.3f * pulse);
				Rectangle body = Plans.House(sb, area, s, c, built || isNext ? 1.5f : 1f);
				if (built)
					global::Terralayer.UI.Draw.Rect(sb, body, EstateUI.Chalk * 0.12f);
				// A tick on the built ones.
				if (built) {
					var t = new Vector2(area.Right - 2, area.Y + 4);
					global::Terralayer.UI.Draw.Line(sb, t + new Vector2(-8, 0), t + new Vector2(-4, 5), new Color(140, 255, 160), 2f);
					global::Terralayer.UI.Draw.Line(sb, t + new Vector2(-4, 5), t + new Vector2(4, -6), new Color(140, 255, 160), 2f);
				}
				// The name under it, on up to two lines.
				string[] words = s.Name.Split(' ');
				string l1 = words[0], l2 = words.Length > 1 ? string.Join(" ", words.Skip(1)) : "";
				Color nc = built || isNext ? EstateUI.Chalk : EstateUI.ChalkDim * 0.6f;
				Royal.Text(sb, l1, new Vector2(cx, d.Y + 56), nc, 0.62f, 0.5f, slot - 4);
				if (l2.Length > 0)
					Royal.Text(sb, l2, new Vector2(cx, d.Y + 72), nc, 0.62f, 0.5f, slot - 4);
				var hit = new Rectangle((int)(cx - slot / 2), (int)d.Y, (int)slot, (int)d.Height);
				if (hit.Contains(Main.MouseScreen.ToPoint()))
					Main.hoverItemName = $"{s.Name}{(built ? " (built)" : isNext ? " (next)" : "")}\n{UIFactory.Wrap(s.Description, 360)}";
			}
		}
	}

	/// <summary>One ancestor in the family book: a numbered roundel, their name in their class's ink, and their fate.</summary>
	public class AncestorRow : UIElement
	{
		private readonly AncestorRecord a;
		private readonly RichText name, fate;

		public AncestorRow(AncestorRecord a)
		{
			this.a = a;
			Width.Set(0, 1f);
			ClassInfo ci = ClassDefs.Get(a.Class);
			name = new RichText(Loc.T("[c/{0}:{1}]   {2} path", EstateUI.Ink(ci.Color).Hex3(), a.Name, ci.Name), 0.86f, Tavern.InkSoft, true) { Shadow = false };
			name.Left.Set(54, 0);
			name.Width.Set(-54, 1f);
			Append(name);
			fate = new RichText(a.Fate, 0.74f, Tavern.InkSoft, true) { Shadow = false };
			fate.Left.Set(54, 0);
			fate.Width.Set(-54, 1f);
			Append(fate);
		}

		public override void Recalculate()
		{
			base.Recalculate();
			fate.Top.Set(name.Height.Pixels - 2, 0);
			Height.Set(Math.Max(44, fate.Top.Pixels + fate.Height.Pixels + 6), 0);
			base.Recalculate();
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var c = new Vector2(d.X + 22, d.Y + 20);
			Color ink = EstateUI.Ink(ClassDefs.Get(a.Class).Color);
			Royal.Diamond(sb, c, 30f, ink * 0.25f);
			Royal.Diamond(sb, c, 26f, Tavern.Parchment);
			global::Terralayer.UI.Draw.Line(sb, c + new Vector2(-18, 0), c + new Vector2(0, -18), ink, 1.5f);
			global::Terralayer.UI.Draw.Line(sb, c + new Vector2(0, -18), c + new Vector2(18, 0), ink, 1.5f);
			global::Terralayer.UI.Draw.Line(sb, c + new Vector2(18, 0), c + new Vector2(0, 18), ink, 1.5f);
			global::Terralayer.UI.Draw.Line(sb, c + new Vector2(0, 18), c + new Vector2(-18, 0), ink, 1.5f);
			string gen = a.Generation.ToString();
			var font = FontAssets.MouseText.Value;
			Vector2 size = font.MeasureString(gen) * 0.8f;
			sb.DrawString(font, gen, c - size / 2f + new Vector2(0, 2), Tavern.Ink, 0f, Vector2.Zero, 0.8f, SpriteEffects.None, 0f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)d.X + 54, (int)(d.Y + d.Height - 2), (int)d.Width - 54, 1), Tavern.InkSoft * 0.25f);
		}
	}

	/// <summary>Shown when a character carrying outside gear enters a Terralayer world.</summary>
	public class WipeWarningUI : UIState
	{
		private UIPanel root;

		public override void OnInitialize()
		{
			root = UIFactory.Panel(640, 330, new Color(60, 24, 30) * 0.97f);
			Append(root);

			var title = new UIText(Loc.T("This is a Terralayer world"), 0.6f, large: true) { HAlign = 0.5f };
			title.Top.Set(4, 0);
			root.Append(title);

			var body = UIFactory.Text(
				Loc.T("Terralayer is its own game. To play here, this character will be stripped of EVERYTHING it carries:\n") +
				Loc.T("- every item, coin, armor piece, accessory, dye, pet, mount and hook\n") +
				Loc.T("- the contents of its piggy bank, safe, forge and void vault\n") +
				Loc.T("- life crystals, life fruit and mana crystals it has consumed\n") +
				Loc.T("It will also be set to Softcore. This cannot be undone. Use a fresh character if you want to keep this one intact."),
				0.85f, new Color(240, 220, 220));
			body.Top.Set(52, 0);
			root.Append(body);

			var accept = new TextButton(Loc.T("Strip this character and enter"), () => Main.LocalPlayer.GetModPlayer<LegacyPlayer>().AcceptWorld());
			accept.Width.Set(-10, 0.5f);
			accept.Height.Set(44, 0);
			accept.VAlign = 1f;
			root.Append(accept);

			var leave = new TextButton(Loc.T("Leave this world"), () => WorldGen.SaveAndQuit());
			leave.Width.Set(-10, 0.5f);
			leave.Height.Set(44, 0);
			leave.VAlign = 1f;
			leave.HAlign = 1f;
			root.Append(leave);
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}
	}
}
