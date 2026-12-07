using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Terralayer.UI
{
	/// <summary>
	/// The heir screen's royal look (a test theme): crimson velvet, gold trim, a stage behind red curtains. Colours,
	/// a baked velvet-fold texture and small drawing helpers.
	/// </summary>
	public class Royal : ModSystem
	{
		public static readonly Color Gold = new(255, 206, 96);
		public static readonly Color GoldDeep = new(186, 132, 44);
		public static readonly Color GoldDark = new(96, 62, 14);
		public static readonly Color GoldPale = new(255, 238, 180);
		public static readonly Color Crimson = new(140, 16, 32);
		public static readonly Color CrimsonDeep = new(52, 5, 14);
		public static readonly Color Ink = new(22, 6, 12);
		public static readonly Color Parchment = new(236, 222, 196);
		public static readonly Color Boon = new(150, 232, 140);
		public static readonly Color Bane = new(242, 118, 106);
		public static readonly Color Muted = new(196, 168, 120);

		private static Texture2D velvet;

		/// <summary>One row of velvet: sixteen folds of uneven width, deep creases and a soft sheen on each crest.</summary>
		public static Texture2D Velvet => velvet ??= MakeVelvet();

		private static Texture2D MakeVelvet()
		{
			const int W = 512, Folds = 16;
			var rng = new Random(7);
			var edges = new float[Folds + 1];
			float total = 0f;
			var widths = new float[Folds];
			for (int i = 0; i < Folds; i++) {
				widths[i] = 0.7f + 0.6f * (float)rng.NextDouble();
				total += widths[i];
			}
			for (int i = 0; i < Folds; i++)
				edges[i + 1] = edges[i] + widths[i] / total * W;

			var data = new Color[W * 2];
			int k = 0;
			for (int x = 0; x < W; x++) {
				while (k < Folds - 1 && x >= edges[k + 1])
					k++;
				float f = (x - edges[k]) / (edges[k + 1] - edges[k]);
				float shade = 0.5f - 0.5f * (float)Math.Cos(MathHelper.TwoPi * f);
				float s = (float)Math.Pow(shade, 1.3);
				Vector3 c = Vector3.Lerp(new Vector3(26, 2, 8), new Vector3(150, 16, 32), s);
				float sheen = (float)Math.Pow(shade, 10) * 0.32f;
				c += new Vector3(255, 110, 110) * sheen;
				var col = new Color((int)Math.Min(255, c.X), (int)Math.Min(255, c.Y), (int)Math.Min(255, c.Z), 255);
				data[x] = col;
				data[W + x] = col;
			}
			var tex = new Texture2D(Main.graphics.GraphicsDevice, W, 2);
			tex.SetData(data);
			return tex;
		}

		public override void Unload()
		{
			Texture2D v = velvet;
			velvet = null;
			Main.QueueMainThreadAction(() => v?.Dispose());
		}

		// ------------------------------------------------------------------ drawing helpers

		public static void Rect(SpriteBatch sb, Rectangle r, Color c) => global::Terralayer.UI.Draw.Rect(sb, r, c);

		public static void VGradient(SpriteBatch sb, Rectangle r, Color top, Color bottom, int steps = 12)
		{
			steps = Math.Max(1, Math.Min(steps, r.Height));
			for (int i = 0; i < steps; i++) {
				int y0 = r.Y + r.Height * i / steps;
				int y1 = r.Y + r.Height * (i + 1) / steps;
				Rect(sb, new Rectangle(r.X, y0, r.Width, y1 - y0), Color.Lerp(top, bottom, i / (float)Math.Max(1, steps - 1)));
			}
		}

		public static void Diamond(SpriteBatch sb, Vector2 c, float size, Color color) =>
			sb.Draw(TextureAssets.MagicPixel.Value, c, new Rectangle(0, 0, 1, 1), color, MathHelper.PiOver4, new Vector2(0.5f), size, SpriteEffects.None, 0f);

		/// <summary>A double gold border with a diamond at each corner.</summary>
		public static void GoldFrame(SpriteBatch sb, Rectangle r, float alpha = 1f, bool bright = false)
		{
			global::Terralayer.UI.Draw.Border(sb, r, (bright ? Gold : GoldDeep) * alpha, 2);
			var inner = new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8);
			global::Terralayer.UI.Draw.Border(sb, inner, (bright ? GoldPale : Gold) * (0.45f * alpha), 1);
			Rect(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 1), GoldPale * (0.25f * alpha));
			foreach (Vector2 corner in new[] { new Vector2(r.X + 1, r.Y + 1), new Vector2(r.Right - 1, r.Y + 1), new Vector2(r.X + 1, r.Bottom - 1), new Vector2(r.Right - 1, r.Bottom - 1) }) {
				Diamond(sb, corner, 9f, GoldDark * alpha);
				Diamond(sb, corner, 6f, (bright ? GoldPale : Gold) * alpha);
			}
		}

		/// <summary>Two gold lines tapering away from a centre diamond.</summary>
		public static void Flourish(SpriteBatch sb, float cx, float y, float half, float alpha = 1f)
		{
			for (int i = 0; i < 14; i++) {
				float f = 1f - i / 14f;
				float x0 = 12 + half * i / 14f;
				float x1 = 12 + half * (i + 1) / 14f;
				Rect(sb, new Rectangle((int)(cx + x0), (int)y, (int)(x1 - x0) + 1, 1), Gold * (f * alpha));
				Rect(sb, new Rectangle((int)(cx - x1), (int)y, (int)(x1 - x0) + 1, 1), Gold * (f * alpha));
			}
			Diamond(sb, new Vector2(cx, y + 0.5f), 8f, GoldDark * alpha);
			Diamond(sb, new Vector2(cx, y + 0.5f), 5f, GoldPale * alpha);
			Diamond(sb, new Vector2(cx - 18, y + 0.5f), 3f, Gold * alpha);
			Diamond(sb, new Vector2(cx + 18, y + 0.5f), 3f, Gold * alpha);
		}

		/// <summary>A slowly turning arcane circle: two rings, rune-marks between them and four gold points.</summary>
		public static void Sigil(SpriteBatch sb, Vector2 c, float radius, Color color, float spin)
		{
			Color line = color * 0.45f;
			line.A = 0;
			for (int i = 0; i < 72; i++) {
				float a = spin + i * MathHelper.TwoPi / 72f;
				var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
				Rect(sb, new Rectangle((int)(c.X + dir.X * radius), (int)(c.Y + dir.Y * radius), 2, 2), line);
				Rect(sb, new Rectangle((int)(c.X + dir.X * radius * 0.84f), (int)(c.Y + dir.Y * radius * 0.84f), 1, 1), line * 0.8f);
			}
			for (int i = 0; i < 12; i++) {
				float a = -spin * 1.6f + i * MathHelper.TwoPi / 12f;
				var dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
				Diamond(sb, c + dir * radius * 0.92f, i % 3 == 0 ? 5f : 3f, i % 3 == 0 ? Gold * 0.7f : line * 1.6f);
			}
		}

		/// <summary>Soft additive glow (premultiplied, alpha 0 = adds light).</summary>
		public static void Glow(SpriteBatch sb, Rectangle r, Color c, float strength)
		{
			c.A = 0;
			sb.Draw(GenTextures.Glow, r, c * strength);
		}

		public static Vector2 Measure(string text, float scale, bool big = false) =>
			(big ? FontAssets.DeathText.Value : FontAssets.MouseText.Value).MeasureString(text) * scale;

		/// <summary>Text with a dark outline. Shrinks to <paramref name="maxWidth"/> if given.</summary>
		public static void Text(SpriteBatch sb, string text, Vector2 at, Color color, float scale, float anchorX = 0f, float maxWidth = 0f, bool big = false)
		{
			if (string.IsNullOrEmpty(text))
				return;
			if (maxWidth > 0) {
				float w = Measure(text, scale, big).X;
				if (w > maxWidth)
					scale *= maxWidth / w;
			}
			if (big)
				Utils.DrawBorderStringBig(sb, text, at, color, scale, anchorX, 0f);
			else
				Utils.DrawBorderString(sb, text, at, color, scale, anchorX, 0f);
		}

		/// <summary>Draws one horizontal band of velvet (folds run vertically).</summary>
		public static void VelvetBand(SpriteBatch sb, Rectangle dest, Color tint, bool flip, int srcX = 0, int srcW = -1)
		{
			Texture2D tex = Velvet;
			sb.Draw(tex, dest, new Rectangle(srcX, 0, srcW < 0 ? tex.Width : srcW, 1), tint, 0f, Vector2.Zero, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
		}

		public static void DrawItem(SpriteBatch sb, int type, Vector2 center, float size, Color color)
		{
			if (type <= 0)
				return;
			Main.instance.LoadItem(type);
			Texture2D tex = TextureAssets.Item[type].Value;
			Rectangle frame = Main.itemAnimations[type] != null ? Main.itemAnimations[type].GetFrame(tex) : tex.Frame();
			float scale = Math.Min(1.6f, size / Math.Max(frame.Width, frame.Height));
			sb.Draw(tex, center, frame, color, 0f, frame.Size() / 2f, scale, SpriteEffects.None, 0f);
		}
	}

	/// <summary>The theatre behind the heirs: a dark crimson stage, spotlights on each card, footlights, gold dust.</summary>
	public class RoyalStage : UIElement
	{
		public bool Visible;
		public string Title = "", Subtitle = "", Fate = "";
		/// <summary>1.3.5: what the new heir inherits (a retirement's blessings), in gold under the late heir's fate.</summary>
		public string Inheritance = "";
		public readonly List<Rectangle> Spots = new();
		public Func<float> Opened = () => 1f;

		private class Mote
		{
			public Vector2 Pos, Vel;
			public float Life, MaxLife, Size, Phase;
		}

		private readonly List<Mote> motes = new();
		public const int FloorHeight = 48;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (!Visible)
				return;
			CalculatedStyle d = GetDimensions();
			var s = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			float o = Opened();

			// Back wall: deep crimson into black, a faint gold lattice.
			Royal.VGradient(sb, s, new Color(46, 8, 20), new Color(10, 2, 6), 24);
			for (int y = s.Y + 120; y < s.Bottom - FloorHeight; y += 64)
				for (int x = s.X + ((y / 64) % 2 == 0 ? 0 : 32); x < s.Right; x += 64)
					Royal.Diamond(sb, new Vector2(x, y), 5f, Royal.Gold * 0.05f);
			sb.Draw(GenTextures.Vignette, s, Color.Black * 0.6f);

			// Spotlights from the fly loft onto each heir.
			foreach (Rectangle spot in Spots) {
				var cone = new Rectangle(spot.Center.X - (int)(spot.Width * 0.85f), s.Y - 80, (int)(spot.Width * 1.7f), spot.Bottom - s.Y + 120);
				Royal.Glow(sb, cone, new Color(255, 214, 150), 0.16f * o);
			}

			// The stage boards, a gold lip and footlights.
			var floor = new Rectangle(s.X, s.Bottom - FloorHeight, s.Width, FloorHeight);
			Royal.VGradient(sb, floor, new Color(62, 30, 16), new Color(16, 8, 4), 8);
			for (int x = s.X + 40; x < s.Right; x += 96)
				Royal.Rect(sb, new Rectangle(x, floor.Y + 3, 1, floor.Height), Color.Black * 0.35f);
			Royal.Rect(sb, new Rectangle(s.X, floor.Y, s.Width, 3), Royal.GoldDeep);
			Royal.Rect(sb, new Rectangle(s.X, floor.Y, s.Width, 1), Royal.GoldPale * 0.7f);
			for (int x = s.X + 60; x < s.Right; x += 120) {
				float flick = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f + x);
				Royal.Glow(sb, new Rectangle(x - 50, floor.Y - 40, 100, 70), new Color(255, 190, 110), 0.3f * flick * o);
				Royal.Rect(sb, new Rectangle(x - 6, floor.Y + 3, 12, 4), Royal.GoldDark);
			}

			DrawMotes(sb, s, o);

			// The bill: title, house and the late heir.
			float t = MathHelper.Clamp((o - 0.55f) / 0.45f, 0f, 1f);
			if (t <= 0f)
				return;
			float cx = s.Center.X;
			float maxW = s.Width * 0.7f;
			float pulse = 0.8f + 0.2f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 1.8f);
			Royal.Glow(sb, new Rectangle((int)cx - 380, s.Y + 54, 760, 90), Royal.Gold, 0.22f * pulse * t);
			Royal.Text(sb, Title, new Vector2(cx, s.Y + 74), Royal.Gold * t, 0.86f, 0.5f, maxW, big: true);
			Royal.Flourish(sb, cx, s.Y + 120, 220, t);
			Royal.Text(sb, Subtitle, new Vector2(cx, s.Y + 128), Royal.Parchment * t, 0.84f, 0.5f, maxW);
			Royal.Text(sb, Fate, new Vector2(cx, s.Y + 150), Royal.Muted * t, 0.74f, 0.5f, maxW);
			Royal.Text(sb, Inheritance, new Vector2(cx, s.Y + 168), Royal.Gold * (t * pulse), 0.74f, 0.5f, maxW);
		}

		private void DrawMotes(SpriteBatch sb, Rectangle s, float o)
		{
			if (!Main.gamePaused) {
				if (motes.Count < 46 && Main.rand.NextBool(4))
					motes.Add(new Mote {
						Pos = new Vector2(s.X + Main.rand.NextFloat(s.Width), s.Y + 70 + Main.rand.NextFloat(40)),
						Vel = new Vector2(Main.rand.NextFloat(-0.15f, 0.15f), Main.rand.NextFloat(0.25f, 0.7f)),
						MaxLife = Main.rand.NextFloat(400, 900),
						Size = Main.rand.NextFloat(0.04f, 0.1f),
						Phase = Main.rand.NextFloat(6.28f),
					});
				foreach (Mote m in motes) {
					m.Life++;
					m.Pos += m.Vel + new Vector2((float)Math.Sin(m.Life * 0.02f + m.Phase) * 0.25f, 0f);
				}
				motes.RemoveAll(m => m.Life >= m.MaxLife || m.Pos.Y > s.Bottom - FloorHeight);
			}
			Texture2D glow = GenTextures.Glow;
			foreach (Mote m in motes) {
				float a = (float)Math.Sin(Math.PI * m.Life / m.MaxLife) * o * (0.6f + 0.4f * (float)Math.Sin(m.Life * 0.12f + m.Phase));
				sb.Draw(glow, m.Pos, null, new Color(255, 214, 120, 0) * a, 0f, glow.Size() / 2f, m.Size, SpriteEffects.None, 0f);
				sb.Draw(glow, m.Pos, null, new Color(255, 250, 220, 0) * a, 0f, glow.Size() / 2f, m.Size * 0.3f, SpriteEffects.None, 0f);
			}
		}
	}

	/// <summary>
	/// The red curtains and gold-fringed valance, drawn over the cards. They part when the screen opens and gather at
	/// gold tiebacks. On the death screen only the gathered side curtains frame the crypt.
	/// </summary>
	public class CurtainOverlay : UIElement
	{
		public bool Visible;
		public bool Valance = true;
		public bool Animate = true;
		public float Shade = 1f;
		private DateTime openedAt = DateTime.UtcNow;

		/// <summary>Curtain rest width as a fraction of the screen.</summary>
		public float RestFraction = 0.075f;

		public void Reset() => openedAt = DateTime.UtcNow;

		/// <summary>0 = closed, 1 = fully parted.</summary>
		public float Opened
		{
			get {
				if (!Animate)
					return 1f;
				float t = (float)(DateTime.UtcNow - openedAt).TotalSeconds;
				float x = MathHelper.Clamp((t - 0.25f) / 1.3f, 0f, 1f);
				return x * x * (3f - 2f * x);
			}
		}

		// While the curtains are still closed they take the clicks (nothing behind them can be chosen unseen).
		public override bool ContainsPoint(Vector2 point) => Visible && Opened < 0.85f && base.ContainsPoint(point);

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (!Visible)
				return;
			CalculatedStyle d = GetDimensions();
			var s = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			float o = Opened;
			float rest = s.Width * RestFraction;
			float w = MathHelper.Lerp(s.Width / 2f + 6f, rest, o);
			float tieY = s.Y + s.Height * 0.6f;
			float tieWidth = 0f;

			for (int y = s.Y; y < s.Bottom; y += 4) {
				float dy = (y - tieY) / (s.Height * 0.2f);
				float pinch = o * 0.45f * (float)Math.Exp(-dy * dy);
				float flare = y > tieY ? o * 0.12f * MathHelper.Clamp((y - tieY) / (s.Height * 0.4f), 0f, 1f) : 0f;
				float wy = w * (1f - pinch + flare);
				if (Math.Abs(y - tieY) < 2.5f)
					tieWidth = wy;
				float v = MathHelper.Clamp((y - s.Y) / 160f, 0.45f, 1f) * (0.8f + 0.2f * MathHelper.Clamp((s.Bottom - y) / 200f, 0f, 1f));
				Color tint = new Color(v, v, v) * Shade;
				tint.A = 255;
				Royal.VelvetBand(sb, new Rectangle(s.X, y, (int)wy + 1, 4), tint, false);
				Royal.VelvetBand(sb, new Rectangle(s.Right - (int)wy - 1, y, (int)wy + 1, 4), tint, true);
				// Gold piping down the leading edges, and a shadow cast onto the stage.
				Royal.Rect(sb, new Rectangle(s.X + (int)wy - 2, y, 3, 4), Royal.GoldDeep * Shade);
				Royal.Rect(sb, new Rectangle(s.Right - (int)wy - 1, y, 3, 4), Royal.GoldDeep * Shade);
				Royal.Rect(sb, new Rectangle(s.X + (int)wy + 1, y, 10, 4), Color.Black * 0.22f);
				Royal.Rect(sb, new Rectangle(s.Right - (int)wy - 11, y, 10, 4), Color.Black * 0.22f);
			}

			// Tiebacks: a gold rope across each gathered curtain with a tassel at the edge.
			if (o > 0.5f && tieWidth > 0f) {
				float a = MathHelper.Clamp((o - 0.5f) / 0.4f, 0f, 1f) * Shade;
				Tieback(sb, s.X, s.X + tieWidth, tieY, a, false);
				Tieback(sb, s.Right - tieWidth, s.Right, tieY, a, true);
			}

			if (Valance)
				DrawValance(sb, s);
		}

		private static void Tieback(SpriteBatch sb, float x0, float x1, float y, float a, bool right)
		{
			Royal.Rect(sb, new Rectangle((int)x0, (int)y - 5, (int)(x1 - x0) + 4, 10), Royal.GoldDark * a);
			Royal.Rect(sb, new Rectangle((int)x0, (int)y - 4, (int)(x1 - x0) + 4, 6), Royal.GoldDeep * a);
			for (float x = x0; x < x1; x += 7)
				Royal.Rect(sb, new Rectangle((int)x, (int)y - 4, 3, 2), Royal.GoldPale * (0.7f * a));
			float tx = right ? x0 - 2 : x1 + 2;
			Royal.Rect(sb, new Rectangle((int)tx - 1, (int)y, 3, 26), Royal.Gold * a);
			Royal.Diamond(sb, new Vector2(tx, y + 28), 9f, Royal.GoldDeep * a);
			for (int i = 0; i < 7; i++)
				Royal.Rect(sb, new Rectangle((int)tx - 6 + i * 2, (int)y + 30, 1, 14 + (i % 2) * 3), (i % 2 == 0 ? Royal.Gold : Royal.GoldDeep) * a);
			Royal.Glow(sb, new Rectangle((int)tx - 20, (int)y + 14, 40, 40), Royal.Gold, 0.25f * a);
		}

		private void DrawValance(SpriteBatch sb, Rectangle s)
		{
			int swags = Math.Max(4, s.Width / 240);
			float swagW = s.Width / (float)swags;
			Texture2D tex = Royal.Velvet;
			for (int x = s.X; x < s.Right; x += 4) {
				float frac = ((x - s.X) / swagW) % 1f;
				int bottom = s.Y + 50 + (int)(20 * Math.Sin(Math.PI * frac));
				int srcX = (int)(frac * tex.Width * 0.5f) % tex.Width;
				float v = 0.75f + 0.25f * (float)Math.Sin(Math.PI * frac);
				Color tint = new Color(v, v, v) * Shade;
				tint.A = 255;
				Royal.VelvetBand(sb, new Rectangle(x, s.Y, 4, bottom - s.Y), tint, false, srcX, 2);
				Royal.Rect(sb, new Rectangle(x, bottom - 12, 4, 12), Color.Black * 0.25f);
				// Gold braid and fringe along the scallop.
				Royal.Rect(sb, new Rectangle(x, bottom - 3, 4, 4), Royal.GoldDeep * Shade);
				Royal.Rect(sb, new Rectangle(x, bottom - 3, 4, 1), Royal.GoldPale * (0.8f * Shade));
				int len = 8 + ((x / 4) % 3);
				Royal.Rect(sb, new Rectangle(x + 1, bottom + 1, 1, len), Royal.Gold * Shade);
				Royal.Rect(sb, new Rectangle(x + 3, bottom + 1, 1, len - 2), Royal.GoldDeep * Shade);
			}
			// The rail and a tassel where the swags meet.
			Royal.Rect(sb, new Rectangle(s.X, s.Y, s.Width, 8), Royal.GoldDark * Shade);
			Royal.Rect(sb, new Rectangle(s.X, s.Y + 2, s.Width, 4), Royal.GoldDeep * Shade);
			Royal.Rect(sb, new Rectangle(s.X, s.Y + 2, s.Width, 1), Royal.GoldPale * (0.7f * Shade));
			for (int i = 0; i <= swags; i++) {
				float x = s.X + i * swagW;
				Royal.Diamond(sb, new Vector2(x, s.Y + 52), 10f, Royal.GoldDeep * Shade);
				Royal.Diamond(sb, new Vector2(x, s.Y + 52), 6f, Royal.GoldPale * Shade);
				for (int k = 0; k < 7; k++)
					Royal.Rect(sb, new Rectangle((int)x - 6 + k * 2, s.Y + 58, 1, 18 + (k % 2) * 4), (k % 2 == 0 ? Royal.Gold : Royal.GoldDeep) * Shade);
			}
		}
	}

	/// <summary>Crimson button with gold trim. The primary one is larger, in the big font, between two gold studs.</summary>
	public class RoyalButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly float scale;
		private readonly bool primary;
		public bool Enabled = true;
		public Color? Accent;

		public RoyalButton(string text, Action onClick, float scale = 0.85f, bool primary = false)
		{
			this.textRaw = text;
			this.scale = scale;
			this.primary = primary;
			OnLeftClick += (_, _) => {
				if (!Enabled)
					return;
				SoundEngine.PlaySound(SoundID.MenuOpen);
				onClick?.Invoke();
			};
			OnMouseOver += (_, _) => {
				if (Enabled)
					SoundEngine.PlaySound(SoundID.MenuTick);
			};
		}

		public RoyalButton WithEnabled(bool enabled)
		{
			Enabled = enabled;
			return this;
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			bool hover = IsMouseHovering && Enabled;
			if (hover)
				Royal.Glow(sb, new Rectangle(r.X - 24, r.Y - 18, r.Width + 48, r.Height + 36), Royal.Gold, 0.3f);
			Color top = !Enabled ? new Color(58, 42, 46) : hover ? new Color(190, 34, 52) : new Color(132, 18, 34);
			Color bottom = !Enabled ? new Color(32, 22, 26) : hover ? new Color(96, 12, 26) : new Color(58, 6, 16);
			Royal.VGradient(sb, r, top, bottom, 8);
			if (Accent is Color accent)
				Royal.Rect(sb, new Rectangle(r.X + 3, r.Y + 3, 4, r.Height - 6), accent);
			global::Terralayer.UI.Draw.Border(sb, r, Enabled ? (hover ? Royal.GoldPale : Royal.Gold) : new Color(120, 104, 80), 2);
			global::Terralayer.UI.Draw.Border(sb, new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), Royal.Gold * (Enabled ? 0.3f : 0.12f), 1);
			Color textColor = Enabled ? (hover ? Color.White : Royal.GoldPale) : new Color(150, 140, 125);

			var c = new Vector2(r.Center.X, r.Center.Y);
			if (primary) {
				float tw = Royal.Measure(text, scale, big: true).X;
				float max = r.Width - 70;
				float sc = tw > max ? scale * max / tw : scale;
				tw = Math.Min(tw, max);
				Royal.Text(sb, text, c + new Vector2(0, -Royal.Measure(text, sc, true).Y * 0.42f), textColor, sc, 0.5f, big: true);
				foreach (float side in new[] { -1f, 1f }) {
					Vector2 g = c + new Vector2(side * (tw / 2f + 18), 0);
					Royal.Diamond(sb, g, 9f, Royal.GoldDark);
					Royal.Diamond(sb, g, 6f, Enabled ? Royal.Gold : Color.Gray);
				}
			}
			else
				Royal.Text(sb, text, c + new Vector2(0, -Royal.Measure(text, scale).Y * 0.38f), textColor, scale, 0.5f, r.Width - 14);
		}
	}

	/// <summary>A velvet panel with a gold frame (the herald's class list).</summary>
	public class RoyalFrame : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			Royal.Rect(sb, new Rectangle(r.X + 6, r.Y + 8, r.Width, r.Height), Color.Black * 0.45f);
			Royal.VGradient(sb, r, new Color(64, 10, 24), new Color(20, 4, 10), 16);
			Royal.GoldFrame(sb, r);
		}
	}

	/// <summary>A gold scrollbar. Vanilla's handles its drag inside its own draw, so this one does both itself.</summary>
	public class RoyalScrollbar : UIScrollbar
	{
		private readonly UIList list;
		private bool dragging;
		public Color Track = Royal.GoldDark * 0.8f, Handle = Royal.GoldDeep, HandleHot = Royal.Gold, Shine = Royal.GoldPale * 0.6f;
		private float dragOffset;

		public RoyalScrollbar(UIList list)
		{
			this.list = list;
			Width.Set(8, 0);
		}

		private bool Metrics(out Rectangle track, out Rectangle handle)
		{
			CalculatedStyle d = GetInnerDimensions();
			track = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			handle = Rectangle.Empty;
			float view = list.GetInnerDimensions().Height;
			float max = list.GetTotalHeight();
			if (max <= view + 1f || track.Height <= 0)
				return false;
			int h = Math.Max(18, (int)(track.Height * view / max));
			int y = track.Y + (int)((track.Height - h) * MathHelper.Clamp(ViewPosition / (max - view), 0f, 1f));
			handle = new Rectangle(track.X, y, track.Width, h);
			return true;
		}

		public override void LeftMouseDown(UIMouseEvent evt)
		{
			if (!Metrics(out Rectangle track, out Rectangle handle))
				return;
			if (handle.Contains(evt.MousePosition.ToPoint())) {
				dragging = true;
				dragOffset = evt.MousePosition.Y - handle.Y;
			}
			else {
				float max = list.GetTotalHeight() - list.GetInnerDimensions().Height;
				ViewPosition = max * MathHelper.Clamp((evt.MousePosition.Y - track.Y) / (float)track.Height, 0f, 1f);
			}
		}

		public override void LeftMouseUp(UIMouseEvent evt) => dragging = false;

		protected override void DrawSelf(SpriteBatch sb)
		{
			if (!Metrics(out Rectangle track, out Rectangle handle))
				return;
			if (dragging) {
				if (!Main.mouseLeft)
					dragging = false;
				else {
					float view = list.GetInnerDimensions().Height;
					float max = list.GetTotalHeight();
					float f = (Main.MouseScreen.Y - dragOffset - track.Y) / Math.Max(1f, track.Height - handle.Height);
					ViewPosition = MathHelper.Clamp(f, 0f, 1f) * (max - view);
					Metrics(out track, out handle);
				}
			}
			Royal.Rect(sb, new Rectangle(track.Center.X - 1, track.Y, 2, track.Height), Track);
			bool hot = dragging || handle.Contains(Main.MouseScreen.ToPoint());
			Royal.Rect(sb, handle, hot ? HandleHot : Handle);
			Royal.Rect(sb, new Rectangle(handle.X + 1, handle.Y + 1, 2, handle.Height - 2), Shine);
		}
	}

	/// <summary>"◆ REGALIA ─────── 12 defense": a gold section heading inside a card.</summary>
	public class RoyalSection : UIElement
	{
		private readonly string title, note;

		public RoyalSection(string title, string note = null)
		{
			this.title = title.ToUpperInvariant();
			this.note = note;
			Width.Set(0, 1f);
			Height.Set(26, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			float y = d.Y + 8;
			Royal.Diamond(sb, new Vector2(d.X + 5, y + 7), 7f, Royal.GoldDeep);
			Royal.Diamond(sb, new Vector2(d.X + 5, y + 7), 4f, Royal.GoldPale);
			Royal.Text(sb, title, new Vector2(d.X + 14, y), Royal.Gold, 0.8f);
			float x = d.X + 20 + Royal.Measure(title, 0.8f).X;
			float right = d.X + d.Width;
			if (!string.IsNullOrEmpty(note)) {
				float nw = Royal.Measure(note, 0.7f).X;
				Royal.Text(sb, note, new Vector2(right, y + 2), Royal.Muted, 0.7f, 1f);
				right -= nw + 8;
			}
			if (right > x + 6) {
				Royal.Rect(sb, new Rectangle((int)x, (int)y + 8, (int)(right - x), 1), Royal.GoldDeep * 0.7f);
				Royal.Diamond(sb, new Vector2(right, y + 8.5f), 3f, Royal.Gold * 0.8f);
			}
		}
	}

	/// <summary>One Attributes line: the effect (green or red), a dotted leader, and its source in muted gold.</summary>
	public class LedgerRow : UIElement
	{
		private readonly string effect, source;
		private readonly bool good;

		public LedgerRow(string effect, bool good, string source)
		{
			this.effect = effect;
			this.good = good;
			this.source = source;
			Width.Set(0, 1f);
			Height.Set(19, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			float scale = 0.74f, sScale = 0.66f;
			float ew = Royal.Measure(effect, scale).X, sw = Royal.Measure(source, sScale).X;
			float room = d.Width - 18;
			if (ew + sw > room) {
				float f = room / (ew + sw);
				scale *= f;
				sScale *= f;
				ew *= f;
				sw *= f;
			}
			Royal.Diamond(sb, new Vector2(d.X + 4, d.Y + 9), 4f, good ? Royal.Boon : Royal.Bane);
			Royal.Text(sb, effect, new Vector2(d.X + 11, d.Y + 1), good ? Royal.Boon : Royal.Bane, scale);
			Royal.Text(sb, source, new Vector2(d.X + d.Width, d.Y + 2), Royal.Muted, sScale, 1f);
			for (float x = d.X + 16 + ew; x < d.X + d.Width - sw - 6; x += 5)
				Royal.Rect(sb, new Rectangle((int)x, (int)d.Y + 13, 1, 1), Royal.Gold * 0.35f);
		}
	}

	/// <summary>An item shown in a gold-trimmed slot. Hover for the item's full tooltip.</summary>
	public class RoyalItemIcon : UIElement
	{
		private readonly Item item;
		private readonly Color? glow;
		private readonly string badge;

		public RoyalItemIcon(Item item, float size, Color? glow = null, string badge = null)
		{
			this.item = item;
			this.glow = glow;
			this.badge = badge;
			Width.Set(size, 0);
			Height.Set(size, 0);
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			CalculatedStyle d = GetDimensions();
			var r = new Rectangle((int)d.X, (int)d.Y, (int)d.Width, (int)d.Height);
			bool has = item != null && !item.IsAir;
			if (glow is Color g && has) {
				float pulse = 0.75f + 0.25f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 2.5f);
				Royal.Glow(sb, new Rectangle(r.X - r.Width / 2, r.Y - r.Height / 2, r.Width * 2, r.Height * 2), g, 0.55f * pulse);
			}
			Royal.VGradient(sb, r, new Color(40, 10, 20) * 0.95f, new Color(14, 3, 8) * 0.95f, 4);
			bool hover = IsMouseHovering && has;
			global::Terralayer.UI.Draw.Border(sb, r, hover ? Royal.GoldPale : Royal.GoldDeep, 1);
			Royal.Rect(sb, new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, 1), Royal.Gold * 0.25f);
			if (has)
				ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, r.Center.ToVector2(), 1f, r.Width * 0.78f, Color.White);
			else
				Royal.Rect(sb, new Rectangle(r.Center.X - 5, r.Center.Y, 10, 1), Royal.GoldDeep * 0.5f);
			if (!string.IsNullOrEmpty(badge))
				Royal.Text(sb, badge, new Vector2(r.Right - 2, r.Bottom - 15), Royal.GoldPale, 0.66f, 1f);
			if (hover) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
				Main.LocalPlayer.mouseInterface = true;
			}
		}
	}

	/// <summary>An item with a title and a wrapped detail line beside it (Armour and Weapon entries).</summary>
	public class RoyalItemRow : UIElement
	{
		private readonly RichText title, detail;
		private const int Icon = 32;

		public RoyalItemRow(Item item, string titleText, string detailText, Color? glow = null)
		{
			Width.Set(0, 1f);
			Height.Set(Icon + 4, 0);
			var icon = new RoyalItemIcon(item, Icon, glow);
			icon.Top.Set(2, 0);
			Append(icon);
			title = new RichText(titleText, 0.8f, Royal.Parchment, true);
			title.Left.Set(Icon + 8, 0);
			title.Width.Set(-Icon - 8, 1f);
			Append(title);
			detail = new RichText(detailText ?? "", 0.7f, Royal.Parchment * 0.8f, true);
			detail.Left.Set(Icon + 8, 0);
			detail.Width.Set(-Icon - 8, 1f);
			Append(detail);
		}

		public override void Recalculate()
		{
			base.Recalculate();
			detail.Top.Set(title.Height.Pixels - 4, 0);
			float h = Math.Max(Icon + 4, detail.Top.Pixels + detail.Height.Pixels);
			Height.Set(h, 0);
			base.Recalculate();
		}
	}
}
