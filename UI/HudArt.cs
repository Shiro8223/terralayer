using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terralayer.Common.Utilities;

namespace Terralayer.UI
{
	/// <summary>
	/// The HUD's look: ornate metal-framed gauges with a liquid fill that shimmers, tick marks, end studs and an
	/// optional medallion; and a round gauge for the grappling hook.
	/// </summary>
	public static class HudArt
	{
		private static readonly Color FrameTop = new(58, 52, 62), FrameBottom = new(18, 16, 22);

		/// <summary>
		/// A framed gauge. <paramref name="ticks"/> marks fractions along it (e.g. one per ability use); <paramref name="glow"/>
		/// lights it up around the frame. Returns the inner (fill) rectangle.
		/// </summary>
		public static Rectangle Bar(SpriteBatch sb, Rectangle r, float frac, Color fill, Color back, string text, Color accent, float glow = 0f, float[] ticks = null, float textOffset = 0f)
		{
			frac = MathHelper.Clamp(frac, 0f, 1f);
			var frame = new Rectangle(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6);
			if (glow > 0f)
				Royal.Glow(sb, new Rectangle(frame.X - 24, frame.Y - 16, frame.Width + 48, frame.Height + 32), fill, glow);
			Draw.Rect(sb, new Rectangle(frame.X + 2, frame.Y + 3, frame.Width, frame.Height), Color.Black * 0.45f);
			Royal.VGradient(sb, frame, FrameTop, FrameBottom, 4);
			Draw.Border(sb, frame, accent * 0.75f, 1);
			Draw.Rect(sb, new Rectangle(frame.X + 1, frame.Y + 1, frame.Width - 2, 1), Color.White * 0.2f);

			Draw.Rect(sb, r, back);
			int w = (int)(r.Width * frac);
			if (w > 0) {
				var f = new Rectangle(r.X, r.Y, w, r.Height);
				Royal.VGradient(sb, f, Color.Lerp(fill, Color.White, 0.3f), Color.Lerp(fill, Color.Black, 0.35f), Math.Max(2, r.Height / 3));
				Draw.Rect(sb, new Rectangle(f.X, f.Y, f.Width, 1), Color.White * 0.35f);
				// A slow shimmer travelling along the liquid.
				float t = Main.GlobalTimeWrappedHourly;
				float sx = (t * 70f) % (r.Width + 60) - 30;
				if (sx < w)
					Royal.Glow(sb, new Rectangle(r.X + (int)sx - 18, r.Y - 4, 36, r.Height + 8), Color.White, 0.25f);
				// The meniscus at the fill's edge.
				if (w < r.Width)
					Draw.Rect(sb, new Rectangle(f.Right - 1, f.Y, 2, f.Height), Color.Lerp(fill, Color.White, 0.6f));
			}
			if (ticks != null)
				foreach (float tick in ticks)
					if (tick > 0f && tick < 1f) {
						int x = r.X + (int)(r.Width * tick);
						Draw.Rect(sb, new Rectangle(x, r.Y, 1, r.Height), Color.Black * 0.6f);
						Draw.Rect(sb, new Rectangle(x + 1, r.Y, 1, r.Height), Color.White * 0.15f);
					}
			Royal.Diamond(sb, new Vector2(frame.X, frame.Center.Y), 9f, FrameBottom);
			Royal.Diamond(sb, new Vector2(frame.X, frame.Center.Y), 6f, accent);
			Royal.Diamond(sb, new Vector2(frame.Right, frame.Center.Y), 9f, FrameBottom);
			Royal.Diamond(sb, new Vector2(frame.Right, frame.Center.Y), 6f, accent);
			if (!string.IsNullOrEmpty(text))
				Utils.DrawBorderString(sb, text, new Vector2(r.Center.X + textOffset, r.Y + r.Height / 2f + 2), Color.White, 0.72f, 0.5f, 0.5f);
			return r;
		}

		private static readonly (int item, long unit, Color color)[] Denominations = {
			(Terraria.ID.ItemID.PlatinumCoin, Common.Utilities.Coins.Platinum, new Color(200, 225, 255)),
			(Terraria.ID.ItemID.GoldCoin, Common.Utilities.Coins.Gold, new Color(255, 215, 80)),
			(Terraria.ID.ItemID.SilverCoin, Common.Utilities.Coins.Silver, new Color(205, 210, 220)),
			(Terraria.ID.ItemID.CopperCoin, 1, new Color(235, 150, 90)),
		};

		/// <summary>
		/// The money panel: a framed plate with the purse (a gold coin) and, when it holds anything, the safe (an iron
		/// strongbox). Each shows its coins largest first, in their metal's colour. <paramref name="flash"/> (0-1) lights
		/// it up gold after a gain. Returns the panel's bottom edge.
		/// </summary>
		public static int Money(SpriteBatch sb, Rectangle panel, long purse, long safe, float flash)
		{
			if (flash > 0f)
				Royal.Glow(sb, new Rectangle(panel.X - 30, panel.Y - 20, panel.Width + 60, panel.Height + 40), new Color(255, 210, 90), 0.45f * flash);
			var frame = new Rectangle(panel.X - 3, panel.Y - 3, panel.Width + 6, panel.Height + 6);
			Draw.Rect(sb, new Rectangle(frame.X + 2, frame.Y + 3, frame.Width, frame.Height), Color.Black * 0.45f);
			Royal.VGradient(sb, frame, FrameTop, FrameBottom, 6);
			Draw.Border(sb, frame, new Color(220, 180, 90) * 0.8f, 1);
			Draw.Rect(sb, new Rectangle(frame.X + 1, frame.Y + 1, frame.Width - 2, 1), Color.White * 0.2f);
			foreach (Vector2 c in new[] { new Vector2(frame.X, frame.Y), new Vector2(frame.Right, frame.Y), new Vector2(frame.X, frame.Bottom), new Vector2(frame.Right, frame.Bottom) }) {
				Royal.Diamond(sb, c, 8f, FrameBottom);
				Royal.Diamond(sb, c, 5f, new Color(230, 190, 100));
			}
			Row(sb, panel.X + 4, panel.Y + 4, panel.Width - 8, Loc.T("PURSE"), Terraria.ID.ItemID.GoldCoin, purse);
			if (safe > 0) {
				Draw.Rect(sb, new Rectangle(panel.X + 8, panel.Y + 31, panel.Width - 16, 1), new Color(220, 180, 90) * 0.25f);
				Row(sb, panel.X + 4, panel.Y + 34, panel.Width - 8, Loc.T("SAFE"), Terraria.ID.ItemID.Safe, safe);
			}
			return frame.Bottom;
		}

		private static void Row(SpriteBatch sb, int x, int y, int width, string label, int icon, long copper)
		{
			var box = new Rectangle(x, y, 24, 24);
			Draw.Rect(sb, box, Color.Black * 0.45f);
			Draw.Border(sb, box, new Color(220, 180, 90) * 0.5f, 1);
			Royal.DrawItem(sb, icon, box.Center.ToVector2(), 18, Color.White);
			Utils.DrawBorderString(sb, label, new Vector2(x + 30, y + 5), new Color(225, 200, 150), 0.62f);
			// Coins from the right edge, largest first; empty denominations are skipped (copper alone shows as 0).
			float cx = x + width;
			bool any = false;
			for (int i = Denominations.Length - 1; i >= 0; i--) {
				var (item, unit, color) = Denominations[i];
				long amount = i == 0 ? copper / unit : copper / unit % 100;
				if (amount <= 0 && !(i == Denominations.Length - 1 && copper == 0))
					continue;
				any = true;
				string n = amount.ToString();
				float tw = FontAssets.MouseText.Value.MeasureString(n).X * 0.78f;
				cx -= tw;
				Utils.DrawBorderString(sb, n, new Vector2(cx, y + 4), color, 0.78f);
				cx -= 15;
				Royal.DrawItem(sb, item, new Vector2(cx + 6, y + 12), 14, Color.White);
				cx -= 8;
			}
			_ = any;
		}

		/// <summary>A round medallion with a short label (the ability key) at <paramref name="c"/>.</summary>
		public static void Medallion(SpriteBatch sb, Vector2 c, float radius, Color color, string label, float pulse)
		{
			if (pulse > 0f)
				Royal.Glow(sb, new Rectangle((int)(c.X - radius * 2.2f), (int)(c.Y - radius * 2.2f), (int)(radius * 4.4f), (int)(radius * 4.4f)), color, pulse);
			SkillArt.DrawDisc(sb, c + new Vector2(1, 2), radius, Color.Black * 0.6f);
			SkillArt.DrawDisc(sb, c, radius, FrameBottom);
			SkillArt.DrawDisc(sb, c, radius - 3, Color.Lerp(FrameBottom, color, 0.35f));
			SkillArt.DrawRing(sb, c, radius, color);
			Utils.DrawBorderString(sb, label, c + new Vector2(0, 2), Color.White, Math.Min(0.8f, radius / 14f), 0.5f, 0.5f);
		}

		/// <summary>
		/// The grappling hook's gauge: a ring around the hook's icon. Latched, a cyan ring drains with the hold time;
		/// recharging, a grey ring fills; a white flash when it's ready again.
		/// </summary>
		public static void HookGauge(SpriteBatch sb, Vector2 c, int hookType, float frac, bool holding, float readyFlash)
		{
			const float r = 11f;
			Color lit = holding ? new Color(110, 220, 255) : new Color(170, 170, 190);
			if (holding)
				Royal.Glow(sb, new Rectangle((int)c.X - 26, (int)c.Y - 26, 52, 52), lit, 0.35f);
			if (readyFlash > 0f)
				Royal.Glow(sb, new Rectangle((int)c.X - 30, (int)c.Y - 30, 60, 60), Color.White, 0.6f * readyFlash);
			SkillArt.DrawDisc(sb, c, r + 3, Color.Black * 0.65f);
			const int segs = 32;
			for (int i = 0; i < segs; i++) {
				float a0 = -MathHelper.PiOver2 + MathHelper.TwoPi * i / segs;
				float a1 = -MathHelper.PiOver2 + MathHelper.TwoPi * (i + 0.8f) / segs;
				Vector2 p0 = c + new Vector2((float)Math.Cos(a0), (float)Math.Sin(a0)) * r;
				Vector2 p1 = c + new Vector2((float)Math.Cos(a1), (float)Math.Sin(a1)) * r;
				Draw.Line(sb, p0, p1, i < frac * segs ? lit : new Color(50, 50, 60), 3f);
			}
			Royal.DrawItem(sb, hookType, c, 13f, holding || readyFlash > 0f ? Color.White : new Color(140, 140, 150));
		}
	}
}
