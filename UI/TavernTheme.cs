using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace Terralayer.UI
{
	/// <summary>
	/// The tavern look (quest board): oak planks, a dark frame with iron brackets, a carved hanging sign, lantern light,
	/// parchment. Colours, a baked wood-plank texture and drawing helpers.
	/// </summary>
	public class Tavern : ModSystem
	{
		public static readonly Color Oak = new(126, 84, 50);
		public static readonly Color OakDark = new(58, 36, 22);
		public static readonly Color OakDeep = new(30, 18, 10);
		public static readonly Color Iron = new(70, 70, 76);
		public static readonly Color IronLight = new(150, 150, 160);
		public static readonly Color Brass = new(222, 178, 96);
		public static readonly Color Cream = new(246, 230, 196);
		public static readonly Color Parchment = new(238, 222, 180);
		public static readonly Color ParchmentDark = new(214, 188, 140);
		public static readonly Color Ink = new(56, 36, 20);
		public static readonly Color InkSoft = new(92, 66, 42);
		public static readonly Color Lamp = new(255, 180, 90);

		private static Texture2D planks;

		/// <summary>Four horizontal oak planks (48 px each) with grain, knots and dark seams.</summary>
		public static Texture2D Planks => planks ??= MakePlanks();

		private static float Noise(int x, int y, int seed)
		{
			unchecked {
				int n = x * 374761393 + y * 668265263 + seed * 2147483647;
				n = (n ^ (n >> 13)) * 1274126177;
				return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
			}
		}

		/// <summary>Value noise that repeats every <paramref name="period"/> lattice cells across, so the texture tiles seamlessly.</summary>
		private static float Smooth(float x, float y, int seed, int period)
		{
			int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
			float fx = x - xi, fy = y - yi;
			fx = fx * fx * (3 - 2 * fx);
			fy = fy * fy * (3 - 2 * fy);
			int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
			float a = MathHelper.Lerp(Noise(x0, yi, seed), Noise(x1, yi, seed), fx);
			float b = MathHelper.Lerp(Noise(x0, yi + 1, seed), Noise(x1, yi + 1, seed), fx);
			return MathHelper.Lerp(a, b, fy);
		}

		private static Texture2D MakePlanks()
		{
			const int W = 512, H = 192, Plank = 48;
			var data = new Color[W * H];
			var rng = new Random(11);
			var knots = new Vector3[10];
			for (int i = 0; i < knots.Length; i++)
				knots[i] = new Vector3(rng.Next(W), rng.Next(H), 4 + rng.Next(6));
			for (int y = 0; y < H; y++) {
				int plank = y / Plank;
				float tint = 0.86f + 0.14f * Noise(plank, 0, 3);
				for (int x = 0; x < W; x++) {
					// 1.3.4 fix: every noise term repeats across the texture's width (8 and 128 cells), and knots wrap,
					// so tiles butt together with no visible split.
					float warp = Smooth(x / 64f, y * 0.08f, plank + 1, 8) * 7f;
					// Knots bend the grain around them.
					foreach (Vector3 k in knots) {
						float dx = WrapDx(x - k.X, W), dy = (y - k.Y) * 2.2f;
						float d = (float)Math.Sqrt(dx * dx + dy * dy);
						if (d < k.Z * 5)
							warp += (k.Z * 5 - d) * 0.25f;
					}
					float grain = 0.5f + 0.5f * (float)Math.Sin(y * 0.9f + warp * 2.2f);
					float fine = Smooth(x / 4f, y * 1.4f, 7, 128) * 0.25f;
					float v = 0.72f + 0.2f * grain + 0.12f * fine;
					foreach (Vector3 k in knots) {
						float dx = WrapDx(x - k.X, W), dy = (y - k.Y) * 2.2f;
						float d = (float)Math.Sqrt(dx * dx + dy * dy);
						if (d < k.Z)
							v *= 0.55f + 0.45f * d / k.Z;
					}
					int inPlank = y % Plank;
					if (inPlank < 2)
						v *= 0.35f;          // the seam
					else if (inPlank < 4)
						v *= 1.12f;          // a lit top edge
					else if (inPlank > Plank - 4)
						v *= 0.8f;           // shade under the next plank
					v *= tint;
					data[y * W + x] = new Color((int)Math.Min(255, 150 * v), (int)Math.Min(255, 98 * v), (int)Math.Min(255, 58 * v), 255);
				}
			}
			var tex = new Texture2D(Main.graphics.GraphicsDevice, W, H);
			tex.SetData(data);
			return tex;
		}

		private static float WrapDx(float dx, int w) => dx > w / 2f ? dx - w : dx < -w / 2f ? dx + w : dx;

		public override void Unload()
		{
			Texture2D p = planks;
			planks = null;
			Main.QueueMainThreadAction(() => p?.Dispose());
		}

		// ------------------------------------------------------------------ drawing helpers

		/// <summary>Fills a rectangle with tiled planks, tinted (darker for frames, lighter for signs).</summary>
		public static void Wood(SpriteBatch sb, Rectangle r, Color tint, int seed = 0)
		{
			Texture2D tex = Planks;
			int row = 0;
			for (int y = r.Y; y < r.Bottom; y += tex.Height, row++) {
				int h = Math.Min(tex.Height, r.Bottom - y);
				int offset = ((row + seed) * 173) % tex.Width;
				for (int x = r.X; x < r.Right;) {
					int srcX = (x == r.X) ? offset : 0;
					int w = Math.Min(tex.Width - srcX, r.Right - x);
					sb.Draw(tex, new Rectangle(x, y, w, h), new Rectangle(srcX, 0, w, h), tint);
					x += w;
				}
			}
		}

		/// <summary>A vertical board (beam): planks turned on end.</summary>
		public static void Beam(SpriteBatch sb, Rectangle r, Color tint)
		{
			Texture2D tex = Planks;
			// Continuous along the beam (the texture tiles), so its segments don't show a split.
			for (int y = r.Y; y < r.Bottom;) {
				int srcX = (y - r.Y) % tex.Width;
				int h = Math.Min(Math.Min(120, tex.Width - srcX), r.Bottom - y);
				sb.Draw(tex, new Rectangle(r.X + r.Width, y, h, r.Width), new Rectangle(srcX, 4, h, 42), tint, MathHelper.PiOver2, Vector2.Zero, SpriteEffects.None, 0f);
				y += h;
			}
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X, r.Y, 1, r.Height), Color.Black * 0.5f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.Right - 1, r.Y, 1, r.Height), Color.Black * 0.5f);
		}

		public static void Nail(SpriteBatch sb, Vector2 at, float size = 5f)
		{
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(at.X - size / 2 + 1), (int)(at.Y - size / 2 + 1), (int)size, (int)size), Color.Black * 0.5f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(at.X - size / 2), (int)(at.Y - size / 2), (int)size, (int)size), Iron);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(at.X - size / 2), (int)(at.Y - size / 2), (int)size - 1, 1), IronLight);
		}

		/// <summary>An L-shaped iron bracket on a corner, with rivets.</summary>
		public static void Bracket(SpriteBatch sb, Rectangle r, bool right, bool bottom, int len = 46, int t = 12)
		{
			int x = right ? r.Right - len : r.X, y = bottom ? r.Bottom - t : r.Y;
			int vx = right ? r.Right - t : r.X, vy = bottom ? r.Bottom - len : r.Y;
			foreach (Rectangle plate in new[] { new Rectangle(x, y, len, t), new Rectangle(vx, vy, t, len) }) {
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(plate.X + 2, plate.Y + 2, plate.Width, plate.Height), Color.Black * 0.45f);
				global::Terralayer.UI.Draw.Rect(sb, plate, Iron);
				global::Terralayer.UI.Draw.Border(sb, plate, new Color(36, 36, 40), 1);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(plate.X + 1, plate.Y + 1, plate.Width - 2, 1), IronLight * 0.6f);
			}
			int cx = right ? r.Right - t / 2 : r.X + t / 2, cy = bottom ? r.Bottom - t / 2 : r.Y + t / 2;
			Nail(sb, new Vector2(cx, cy), 4);
			Nail(sb, new Vector2(cx + (right ? -len + 8 : len - 8), cy), 4);
			Nail(sb, new Vector2(cx, cy + (bottom ? -len + 8 : len - 8)), 4);
		}

		/// <summary>A heavy frame: dark planks with a bevel, iron brackets on the corners.</summary>
		public static void Frame(SpriteBatch sb, Rectangle r, int thickness)
		{
			Wood(sb, new Rectangle(r.X, r.Y, r.Width, thickness), new Color(120, 110, 100), 3);
			Wood(sb, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), new Color(110, 100, 90), 5);
			Beam(sb, new Rectangle(r.X, r.Y + thickness, thickness, r.Height - 2 * thickness), new Color(115, 105, 95));
			Beam(sb, new Rectangle(r.Right - thickness, r.Y + thickness, thickness, r.Height - 2 * thickness), new Color(115, 105, 95));
			global::Terralayer.UI.Draw.Border(sb, r, OakDeep, 2);
			var inner = new Rectangle(r.X + thickness, r.Y + thickness, r.Width - 2 * thickness, r.Height - 2 * thickness);
			global::Terralayer.UI.Draw.Border(sb, new Rectangle(inner.X - 2, inner.Y - 2, inner.Width + 4, inner.Height + 4), OakDeep, 2);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 1), Cream * 0.18f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(inner.X, inner.Y, inner.Width, 6), Color.Black * 0.3f); // shadow under the top rail
			Bracket(sb, r, false, false);
			Bracket(sb, r, true, false);
			Bracket(sb, r, false, true);
			Bracket(sb, r, true, true);
		}

		/// <summary>A small carved plaque with a burnt-in label, nailed at both ends.</summary>
		public static void Plaque(SpriteBatch sb, Rectangle r, string text, float scale = 0.85f, Color? textColor = null)
		{
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 3, r.Y + 4, r.Width, r.Height), Color.Black * 0.45f);
			Wood(sb, r, new Color(205, 180, 150), r.X);
			global::Terralayer.UI.Draw.Border(sb, r, OakDeep, 2);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 1), Cream * 0.35f);
			Nail(sb, new Vector2(r.X + 9, r.Center.Y), 4);
			Nail(sb, new Vector2(r.Right - 9, r.Center.Y), 4);
			if (textColor is Color tc)
				Royal.Text(sb, text, new Vector2(r.Center.X, r.Center.Y - Royal.Measure(text, scale).Y * 0.38f), tc, scale, 0.5f, r.Width - 30);
			else
				Carved(sb, text, new Vector2(r.Center.X, r.Center.Y - Royal.Measure(text, scale).Y * 0.38f), scale, r.Width - 30);
		}

		/// <summary>Text cut into wood: a dark recess with a pale lip beneath.</summary>
		public static void Carved(SpriteBatch sb, string text, Vector2 at, float scale, float maxWidth = 0f, bool big = false)
		{
			if (maxWidth > 0) {
				float w = Royal.Measure(text, scale, big).X;
				if (w > maxWidth)
					scale *= maxWidth / w;
			}
			var font = big ? FontAssets.DeathText.Value : FontAssets.MouseText.Value;
			Vector2 size = font.MeasureString(text) * scale;
			Vector2 pos = at - new Vector2(size.X / 2f, 0);
			sb.DrawString(font, text, pos + new Vector2(0, 1.5f), Cream * 0.35f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
			sb.DrawString(font, text, pos, new Color(40, 22, 10), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
		}

		/// <summary>
		/// A lantern hanging on a chain from <paramref name="anchor"/> (the top of the screen), swinging gently like a
		/// pendulum, with warm flickering light around its bulb. <paramref name="extraSwing"/> adds a wider swing (it
		/// settles as the caller lets it decay) and <paramref name="light"/> fades the light in (0-1).
		/// </summary>
		public static void Lantern(SpriteBatch sb, Vector2 anchor, float length, float phase, float extraSwing = 0f, float light = 1f)
		{
			float t = Main.GlobalTimeWrappedHourly;
			float swing = (float)Math.Sin(t * 1.4f + phase) * 0.07f + (float)Math.Sin(t * 4.2f + phase) * extraSwing;
			var dir = new Vector2((float)Math.Sin(swing), (float)Math.Cos(swing));
			Vector2 at = anchor + dir * length;
			Main.instance.LoadItem(ItemID.ChainLantern);
			Texture2D tex = TextureAssets.Item[ItemID.ChainLantern].Value;
			Rectangle frame = Main.itemAnimations[ItemID.ChainLantern] != null ? Main.itemAnimations[ItemID.ChainLantern].GetFrame(tex) : tex.Frame();
			// The light comes from the bulb, a little below where the chain meets the lantern.
			Vector2 bulb = at + dir * (frame.Height * 1.4f * 0.62f);
			float flick = (0.85f + 0.1f * (float)Math.Sin(t * 7f + phase) + 0.05f * (float)Math.Sin(t * 19f + phase)) * light;
			Royal.Glow(sb, new Rectangle((int)bulb.X - 160, (int)bulb.Y - 130, 320, 260), Lamp, 0.35f * flick);
			// The chain: alternating links all the way up.
			for (float d = 0; d < length - 12; d += 7) {
				Vector2 p = anchor + dir * d;
				bool flat = (int)(d / 7) % 2 == 0;
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)p.X - (flat ? 2 : 1), (int)p.Y, flat ? 4 : 2, 6), Iron);
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)p.X - (flat ? 2 : 1), (int)p.Y, 1, 6), IronLight * 0.6f);
			}
			Royal.Glow(sb, new Rectangle((int)bulb.X - 36, (int)bulb.Y - 36, 72, 72), new Color(255, 220, 150), 0.6f * flick);
			sb.Draw(tex, at, frame, Color.White, -swing, new Vector2(frame.Width / 2f, 4), 1.4f, SpriteEffects.None, 0f);
		}

		/// <summary>A soft brown ring: where a tankard once stood on the notice.</summary>
		public static void Stain(SpriteBatch sb, Vector2 c, float r, float alpha)
		{
			sb.Draw(GenTextures.Glow, new Rectangle((int)(c.X - r), (int)(c.Y - r), (int)(2 * r), (int)(2 * r)), new Color(120, 80, 40) * (0.16f * alpha));
			for (int i = 0; i < 40; i++) {
				float a = i * MathHelper.TwoPi / 40f;
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle((int)(c.X + Math.Cos(a) * r * 0.8f), (int)(c.Y + Math.Sin(a) * r * 0.8f), 2, 2), new Color(110, 70, 34) * (0.18f * alpha));
			}
		}

		/// <summary>An inked stamp, rotated, in a box.</summary>
		public static void Stamp(SpriteBatch sb, string text, Vector2 center, Color color, float rotation, float scale = 0.5f)
		{
			var font = FontAssets.DeathText.Value;
			Vector2 size = font.MeasureString(text) * scale;
			sb.DrawString(font, text, center, color, rotation, font.MeasureString(text) / 2f, scale, SpriteEffects.None, 0f);
			// The stamp's box, as four rotated bars.
			Vector2 half = size / 2f + new Vector2(10, 2);
			var corners = new[] { new Vector2(-half.X, -half.Y), new Vector2(half.X, -half.Y), new Vector2(half.X, half.Y), new Vector2(-half.X, half.Y) };
			var m = Matrix.CreateRotationZ(rotation);
			for (int i = 0; i < 4; i++)
				global::Terralayer.UI.Draw.Line(sb, center + Vector2.Transform(corners[i], m), center + Vector2.Transform(corners[(i + 1) % 4], m), color, 3f);
		}
	}

	/// <summary>A plank button with iron nails. Lighter and lamp-lit on hover.</summary>
	public class WoodButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly float scale;
		public bool Enabled = true;
		public Color? Accent;

		public WoodButton(string text, Action onClick, float scale = 0.85f)
		{
			this.textRaw = text;
			this.scale = scale;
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

		public WoodButton WithEnabled(bool enabled)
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
				Royal.Glow(sb, new Rectangle(r.X - 20, r.Y - 16, r.Width + 40, r.Height + 32), Tavern.Lamp, 0.35f);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 2, r.Y + 3, r.Width, r.Height), Color.Black * 0.45f);
			Color tint = !Enabled ? new Color(90, 85, 80) : hover ? new Color(255, 225, 190) : new Color(200, 170, 140);
			Tavern.Wood(sb, r, tint, r.X / 7);
			if (Accent is Color accent)
				global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 3, r.Y + 3, 4, r.Height - 6), accent);
			global::Terralayer.UI.Draw.Border(sb, r, Tavern.OakDeep, 2);
			global::Terralayer.UI.Draw.Rect(sb, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 1), Tavern.Cream * (hover ? 0.5f : 0.3f));
			if (r.Width > 60) {
				Tavern.Nail(sb, new Vector2(r.X + 7, r.Y + 7), 3);
				Tavern.Nail(sb, new Vector2(r.Right - 7, r.Y + 7), 3);
				Tavern.Nail(sb, new Vector2(r.X + 7, r.Bottom - 7), 3);
				Tavern.Nail(sb, new Vector2(r.Right - 7, r.Bottom - 7), 3);
			}
			Color tc = Enabled ? (hover ? Color.White : Tavern.Cream) : new Color(160, 150, 140);
			Royal.Text(sb, text, new Vector2(r.Center.X, r.Center.Y - Royal.Measure(text, scale).Y * 0.38f), tc, scale, 0.5f, r.Width - 20);
		}
	}
}
