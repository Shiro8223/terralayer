using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;
using Terraria.UI.Chat;
using ReLogic.Graphics;

namespace Terralayer.UI
{
	/// <summary>A text panel that behaves like a button: hover highlight, click sound, optional disabled state.</summary>
	public class TextButton : UITextPanel<string>
	{
		private static readonly Color Normal = new Color(63, 82, 151) * 0.9f;
		private static readonly Color Hover = new Color(90, 115, 200);
		private static readonly Color Disabled = new Color(50, 50, 60) * 0.8f;

		public bool Enabled = true;
		private readonly Action onClick;

		public TextButton(string text, Action onClick, float scale = 0.9f) : base(text, scale)
		{
			this.onClick = onClick;
			BackgroundColor = Normal;
			OnLeftClick += (_, _) => {
				if (!Enabled)
					return;
				SoundEngine.PlaySound(SoundID.MenuOpen);
				this.onClick?.Invoke();
			};
			OnMouseOver += (_, _) => {
				if (Enabled) {
					BackgroundColor = Hover;
					SoundEngine.PlaySound(SoundID.MenuTick);
				}
			};
			OnMouseOut += (_, _) => BackgroundColor = Enabled ? Normal : Disabled;
		}

		public TextButton WithEnabled(bool enabled)
		{
			Enabled = enabled;
			BackgroundColor = enabled ? Normal : Disabled;
			return this;
		}
	}

	public static class UIFactory
	{
		public static RichText Text(string text, float scale = 0.9f, Color? color = null, bool wrapped = true)
		{
			var t = new RichText(text, scale, color ?? Color.White, wrapped);
			if (wrapped)
				t.Width.Set(0, 1f);
			return t;
		}

		public static UIPanel Panel(float width, float height, Color? color = null)
		{
			var p = new UIPanel { HAlign = 0.5f, VAlign = 0.5f };
			p.Width.Set(width, 0);
			p.Height.Set(height, 0);
			p.BackgroundColor = color ?? new Color(33, 30, 52) * 0.96f;
			return p;
		}

		/// <summary>
		/// Word-wraps plain multi-line text (hover tooltips) so no line is wider than <paramref name="maxWidth"/> pixels
		/// in the mouse-text font. Vanilla's hover text never wraps, so long class descriptions ran off the screen.
		/// </summary>
		public static string Wrap(string text, int maxWidth)
		{
			if (string.IsNullOrEmpty(text))
				return text;
			DynamicSpriteFont font = FontAssets.MouseText.Value;
			var lines = new System.Collections.Generic.List<string>();
			foreach (string line in text.Split('\n')) {
				if (font.MeasureString(line).X <= maxWidth) {
					lines.Add(line);
					continue;
				}
				string current = "";
				foreach (string word in line.Split(' ')) {
					string next = current.Length == 0 ? word : current + " " + word;
					if (current.Length > 0 && font.MeasureString(next).X > maxWidth) {
						lines.Add(current);
						current = word;
					}
					else
						current = next;
				}
				if (current.Length > 0)
					lines.Add(current);
			}
			return string.Join("\n", lines);
		}

		/// <summary>Blocks clicks from reaching the world while the mouse is over <paramref name="panel"/>.</summary>
		public static void CaptureMouse(UIElement panel)
		{
			if (panel.ContainsPoint(Main.MouseScreen))
				Main.LocalPlayer.mouseInterface = true;
		}
	}

	/// <summary>
	/// Text that understands chat tags ([c/RRGGBB:coloured text], [i:item]) and wraps without breaking them.
	/// Vanilla's UIText splits tags apart when it wraps, which is where raw "[c/..." codes came from.
	/// Its height follows its content, so it lays out correctly in lists.
	/// </summary>
	public class RichText : UIElement
	{
		private string text;
		private TextSnippet[] snippets;
		private readonly float scale;
		private readonly Color color;
		private readonly bool wrap;
		/// <summary>Draw with vanilla's dark shadow (light text on dark panels). Off for ink on parchment.</summary>
		public bool Shadow = true;
		/// <summary>1.3.4: 0-1, for fading in. Coloured words and the shadow fade with it.</summary>
		public float Opacity = 1f;

		public RichText(string text, float scale, Color color, bool wrap)
		{
			this.scale = scale;
			this.color = color;
			this.wrap = wrap;
			SetText(text);
		}

		public void SetText(string value)
		{
			if (value == text && parsedCulture == Terraria.Localization.Language.ActiveCulture?.Name)
				return;
			text = value ?? "";
			parsedCulture = Terraria.Localization.Language.ActiveCulture?.Name;
			// 1.3.4: through Loc.T (idempotent for text already translated), so text set while the mod loads
			// follows the language once it's known, and after a language change.
			snippets = ChatManager.ParseMessage(global::Terralayer.Common.Utilities.Loc.T(text), color).ToArray();
			outline = null;
			Measure();
		}

		private string parsedCulture;

		private TextSnippet[] outline;

		/// <summary>
		/// A copy of the text for the outline pass: bright coloured words in black, everything else invisible. Empty
		/// when there's nothing bright to outline, or when the text holds item icons (their widths wouldn't match).
		/// </summary>
		private TextSnippet[] BuildOutline()
		{
			bool any = false;
			var copy = new TextSnippet[snippets.Length];
			for (int i = 0; i < snippets.Length; i++) {
				TextSnippet s = snippets[i];
				if (s.GetType() != typeof(TextSnippet))
					return System.Array.Empty<TextSnippet>();
				Color c = s.Color;
				bool bright = c != color && (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f > 0.55f;
				any |= bright;
				copy[i] = new ExactSnippet(s.Text, bright ? Color.Black : Color.Transparent, s.Scale);
			}
			return any ? copy : System.Array.Empty<TextSnippet>();
		}

		/// <summary>
		/// A snippet drawn in exactly its colour. Vanilla's snippets pass through ChatManager.WaveColor, which forces
		/// the alpha opaque, so the "invisible" ordinary words of the outline pass came out black and the whole line
		/// got outlined, not just the coloured word.
		/// </summary>
		private class ExactSnippet : TextSnippet
		{
			public ExactSnippet(string text, Color color, float scale) : base(text, color, scale) { }

			public override Color GetVisibleColor() => Color;
		}

		private DynamicSpriteFont Font => FontAssets.MouseText.Value;

		private void Measure()
		{
			float maxWidth = wrap ? GetInnerDimensions().Width : -1f;
			if (wrap && maxWidth <= 1f)
				return; // not laid out yet
			Vector2 size = ChatManager.GetStringSize(Font, snippets, new Vector2(scale), maxWidth);
			MinHeight.Set(size.Y + 4, 0);
			Height.Set(size.Y + 4, 0);
			if (!wrap) {
				MinWidth.Set(size.X, 0);
				Width.Set(size.X, 0);
			}
		}

		public override void Recalculate()
		{
			base.Recalculate();
			float before = Height.Pixels;
			Measure();
			if (System.Math.Abs(Height.Pixels - before) > 0.5f || !wrap)
				base.Recalculate();
		}

		protected override void DrawSelf(SpriteBatch spriteBatch)
		{
			if (parsedCulture != Terraria.Localization.Language.ActiveCulture?.Name)
				SetText(text);
			CalculatedStyle d = GetInnerDimensions();
			if (Opacity <= 0.01f)
				return;
			if (Opacity < 0.99f && Shadow) {
				// Fading: the same text with every colour (and the shadow) scaled down. Vanilla's own pass would
				// force each coloured word back to full opacity.
				var faded = new TextSnippet[snippets.Length];
				for (int i = 0; i < snippets.Length; i++) {
					TextSnippet s = snippets[i];
					faded[i] = s.GetType() == typeof(TextSnippet) ? new ExactSnippet(s.Text, s.Color * Opacity, s.Scale) : s;
				}
				var at = new Vector2(d.X, d.Y + 2);
				ChatManager.DrawColorCodedStringShadow(spriteBatch, Font, faded, at, Color.Black * Opacity, 0f, Vector2.Zero, new Vector2(scale), wrap ? d.Width : -1f);
				ChatManager.DrawColorCodedString(spriteBatch, Font, faded, at, Color.White * Opacity, 0f, Vector2.Zero, new Vector2(scale), out _, wrap ? d.Width : -1f);
				return;
			}
			if (Shadow)
				ChatManager.DrawColorCodedStringWithShadow(spriteBatch, Font, snippets, new Vector2(d.X, d.Y + 2), 0f, Vector2.Zero,
					new Vector2(scale), out _, wrap ? d.Width : -1f);
			else {
				// 1.3.4: ink text has no shadow, but a bright coloured word in it (a yellow "Expert", a red "Master")
				// gets a black outline so it stays legible on parchment.
				var pos = new Vector2(d.X, d.Y + 2);
				if (outline == null)
					outline = BuildOutline();
				if (outline.Length > 0)
					foreach (Vector2 o in new[] { new Vector2(-1.5f, 0), new Vector2(1.5f, 0), new Vector2(0, -1.5f), new Vector2(0, 1.5f) })
						ChatManager.DrawColorCodedString(spriteBatch, Font, outline, pos + o, Color.White, 0f, Vector2.Zero, new Vector2(scale), out _, wrap ? d.Width : -1f);
				ChatManager.DrawColorCodedString(spriteBatch, Font, snippets, pos, Color.White, 0f, Vector2.Zero,
					new Vector2(scale), out _, wrap ? d.Width : -1f);
			}
		}
	}

	/// <summary>
	/// 1.3.4: clips drawing to a rectangle (UI space) for reveal and roll animations. Clips nest: an inner one is cut
	/// to the outer one, and ending it puts the outer one back. The active clips are kept on our own stack rather than
	/// read back from the graphics device: with deferred sprite batches the device's state lags behind (it's only set
	/// when a batch flushes), so an inner clip used to "restore" no clip at all and everything drawn after it (a
	/// chart's text, say) escaped the roll-up.
	/// </summary>
	public static class Clip
	{
		private static readonly RasterizerState Scissor = new() { CullMode = CullMode.None, ScissorTestEnable = true };
		private static readonly Stack<Rectangle> stack = new();
		private static (Rectangle scissor, RasterizerState raster) outside;

		public static (Rectangle scissor, RasterizerState raster) Begin(SpriteBatch sb, Rectangle ui)
		{
			GraphicsDevice gd = sb.GraphicsDevice;
			if (stack.Count == 0)
				outside = (gd.ScissorRectangle, gd.RasterizerState);
			sb.End();
			Vector2 tl = Vector2.Transform(new Vector2(ui.X, ui.Y), Main.UIScaleMatrix);
			Vector2 br = Vector2.Transform(new Vector2(ui.Right, ui.Bottom), Main.UIScaleMatrix);
			var r = new Rectangle((int)tl.X, (int)tl.Y, Math.Max(0, (int)(br.X - tl.X)), Math.Max(0, (int)(br.Y - tl.Y)));
			r = Rectangle.Intersect(r, gd.Viewport.Bounds);
			if (stack.Count > 0)
				r = Rectangle.Intersect(r, stack.Peek());
			stack.Push(r);
			gd.ScissorRectangle = r;
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Scissor, null, Main.UIScaleMatrix);
			return outside;
		}

		public static void End(SpriteBatch sb, (Rectangle scissor, RasterizerState raster) saved)
		{
			sb.End();
			if (stack.Count > 0)
				stack.Pop();
			if (stack.Count > 0) {
				sb.GraphicsDevice.ScissorRectangle = stack.Peek();
				sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Scissor, null, Main.UIScaleMatrix);
				return;
			}
			sb.GraphicsDevice.ScissorRectangle = outside.scissor;
			RasterizerState raster = outside.raster != null && !outside.raster.ScissorTestEnable ? outside.raster : RasterizerState.CullCounterClockwise;
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, raster, null, Main.UIScaleMatrix);
		}
	}

	/// <summary>Immediate-mode drawing helpers for the HUD and the map.</summary>
	public static class Draw
	{
		public static void Rect(SpriteBatch sb, Rectangle r, Color c) => sb.Draw(TextureAssets.MagicPixel.Value, r, c);

		public static void Border(SpriteBatch sb, Rectangle r, Color c, int t = 2)
		{
			Rect(sb, new Rectangle(r.X, r.Y, r.Width, t), c);
			Rect(sb, new Rectangle(r.X, r.Bottom - t, r.Width, t), c);
			Rect(sb, new Rectangle(r.X, r.Y, t, r.Height), c);
			Rect(sb, new Rectangle(r.Right - t, r.Y, t, r.Height), c);
		}

		public static void Line(SpriteBatch sb, Vector2 a, Vector2 b, Color c, float thickness = 2f)
		{
			Vector2 d = b - a;
			sb.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), c, (float)Math.Atan2(d.Y, d.X), Vector2.Zero, new Vector2(d.Length(), thickness), SpriteEffects.None, 0f);
		}

		/// <summary>A labelled bar: background, fill, border and centered text.</summary>
		public static void Bar(SpriteBatch sb, Rectangle r, float fraction, Color fill, Color back, string text)
		{
			Rect(sb, r, back);
			Rect(sb, new Rectangle(r.X, r.Y, (int)(r.Width * MathHelper.Clamp(fraction, 0f, 1f)), r.Height), fill);
			Border(sb, r, Color.Black * 0.8f, 2);
			Utils.DrawBorderString(sb, text, new Vector2(r.Center.X, r.Y + r.Height / 2f + 2), Color.White, 0.75f, 0.5f, 0.5f);
		}
	}
}
