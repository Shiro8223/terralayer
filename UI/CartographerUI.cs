using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terralayer.Common.Depths;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// The Cartographer's table: a great map spread on oak, quill and ink. Five chart scrolls, one per floor, each with
	/// a still sketch of its floor, what she wants to see you've done before she draws it (ticked off as you go), its
	/// price and a Buy button. Below, the gilded Atlas of Fixed Ways, which pins the layout in place for a larger fee
	/// (releasing the pin is free). 1.3.4: a bought chart (or the pinned Atlas) rolls itself up and stays rolled until
	/// you come back from the Depths, through the portal or by dying (LegacyPlayer.ChartsTaken / AtlasTaken).
	/// </summary>
	public class CartographerUI : UIState
	{
		private CartoTable root;
		private bool needsRebuild;

		public override void OnInitialize()
		{
			root = new CartoTable { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(0, 0.92f);
			root.MaxWidth.Set(1080, 0);
			root.Height.Set(0, 0.9f);
			root.MaxHeight.Set(640, 0);
			Append(root);
		}

		public void Rebuild()
		{
			root.RemoveAllChildren();
			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(28, 0);
			close.Height.Set(28, 0);
			close.Left.Set(-44, 1f);
			close.Top.Set(14, 0);
			root.Append(close);


			// The five chart scrolls in a row.
			var row = new UIElement();
			row.Left.Set(28, 0);
			row.Top.Set(70, 0);
			row.Width.Set(-56, 1f);
			row.Height.Set(-70 - 168, 1f);
			root.Append(row);
			for (int f = 1; f <= FloorDefs.Count; f++) {
				int floor = f;
				var card = new ChartScroll(floor);
				card.Left.Set(6, (f - 1) / (float)FloorDefs.Count);
				card.Width.Set(-12, 1f / FloorDefs.Count);
				card.Height.Set(0, 1f);
				var buy = new ScrollButton(Loc.T("Buy chart"), () => BuyChart(floor));
				buy.Width.Set(-24, 1f);
				buy.Left.Set(12, 0);
				buy.Height.Set(30, 0);
				buy.Top.Set(-48, 1f);
				card.Append(buy);
				card.Buy = buy;
				row.Append(card);
			}

			var atlas = new AtlasScroll();
			atlas.Left.Set(28, 0);
			atlas.Top.Set(-160, 1f);
			atlas.Width.Set(-56, 1f);
			atlas.Height.Set(140, 0);
			root.Append(atlas);
			bool pinned = TerralayerWorld.Instance.LayoutPinned;
			// The price is on the button itself (nothing to pay to release the pin).
			var pin = new ScrollButton(pinned ? Loc.T("Release the pin") : Loc.T("Pin the Atlas"), () => TogglePin()) {
				Price = pinned ? null : FloorChart.AtlasPrice,
			};
			pin.Width.Set(236, 0);
			pin.Height.Set(30, 0);
			pin.Left.Set(-258, 1f);
			pin.Top.Set(-56, 1f);
			atlas.Append(pin);
			atlas.Button = pin;
			Recalculate();
		}

		private void BuyChart(int floor)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			if (lp.ChartsTaken.Contains(floor)) {
				Main.NewText(Loc.T("The Cartographer has already drawn you that one. Come back after your next descent."), Color.OrangeRed);
				SoundEngine.PlaySound(SoundID.MenuClose);
				return;
			}
			foreach (FloorChart.Condition c in FloorChart.Conditions(floor, lp))
				if (!c.Met) {
					Main.NewText(Loc.T("The Cartographer shakes her head: \"{0} first, and I'll draw it.\"", c.Text), Color.OrangeRed);
					SoundEngine.PlaySound(SoundID.MenuClose);
					return;
				}
			if (!Main.LocalPlayer.BuyItem(FloorChart.Price(floor))) {
				Main.NewText(Loc.T("You cannot afford that."), Color.OrangeRed);
				return;
			}
			Item chart = FloorChart.Create(floor);
			chart.shopCustomPrice = null;
			Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_Misc("TerralayerChart"), chart);
			SoundEngine.PlaySound(SoundID.Coins);
			SoundEngine.PlaySound(SoundID.Item64 with { Volume = 0.5f });
			lp.ChartsTaken.Add(floor);
			RollAge[floor] = 0f; // the scroll rolls up, and stays rolled until you're back from the Depths
			Main.NewText(Loc.T("The Cartographer rolls up the chart of floor {0}: {1}. It fills itself in when you arrive.", floor, FloorDefs.Get(floor).Name), new Color(200, 230, 160));
			needsRebuild = true;
		}

		private void TogglePin()
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool pinned = TerralayerWorld.Instance.LayoutPinned;
			if (lp.AtlasTaken)
				return; // rolled up until the next return from the Depths
			if (!pinned && !Main.LocalPlayer.BuyItem(FloorChart.AtlasPrice)) {
				Main.NewText(Loc.T("You cannot afford the Atlas."), Color.OrangeRed);
				return;
			}
			if (Main.netMode == NetmodeID.MultiplayerClient)
				TerralayerNet.SendWorldAction(WorldAction.TogglePin, 0, "");
			else
				TerralayerWorld.Instance.ApplyAction(WorldAction.TogglePin, 0, "");
			SoundEngine.PlaySound(pinned ? SoundID.Item64 : SoundID.Item4);
			if (!pinned) {
				lp.AtlasTaken = true;
				AtlasRollAge = 0f;
			}
			Main.NewText(pinned ? Loc.T("The pin comes out. The Depths will shift again.") : Loc.T("The Atlas is pinned: your next descents will keep this layout (the Gatekeeper's toll rises while it's pinned)."), new Color(230, 200, 140));
			pinnedShown = !pinned;
			needsRebuild = true;
		}

		private bool? pinnedShown;

		/// <summary>When each floor's chart was last bought (its scroll plays the roll-up), by floor.</summary>
		/// <summary>
		/// How long each floor's scroll (and the Atlas) has been rolling up, in seconds of UI frames since it was bought.
		/// Counted in frames, not by the clock: the purchase's own hitch (the item, sounds, chat) used to eat part of the
		/// roll, so the scroll's contents vanished before the paper reached them. Long since rolled: a large number.
		/// </summary>
		public static readonly float[] RollAge = Enumerable.Repeat(999f, 8).ToArray();
		public static float AtlasRollAge = 999f;

		private const float RollTime = 0.6f;

		/// <summary>
		/// Draws a scroll that's been bought: rolling up from the bottom (just after the purchase), or already rolled up
		/// at the top of where it lay, with a note beneath saying it unrolls when you're back from the Depths.
		/// </summary>
		public static void DrawRolled(SpriteBatch sb, UIElement el, Action drawOpen, float since, string title, string note)
		{
			Rectangle r = el.GetDimensions().ToRectangle();
			float Ease(float x) => x * x * (3f - 2f * x);
			float v = since < RollTime ? 1f - Ease(since / RollTime) : 0f;
			int visible = (int)(20 + (r.Height - 20) * v);
			if (visible > 22) {
				var clip = Clip.Begin(sb, new Rectangle(r.X - 8, r.Y - 4, r.Width + 16, visible));
				drawOpen();
				Clip.End(sb, clip);
			}
			// The rolled paper: thicker the more is rolled.
			int thick = 18 + (int)(14 * (1f - v));
			var roll = new Rectangle(r.X - 6, r.Y + visible - thick / 2, r.Width + 12, thick);
			D.Rect(sb, new Rectangle(roll.X + 3, roll.Y + 4, roll.Width, roll.Height), Color.Black * 0.35f);
			Royal.VGradient(sb, roll, new Color(225, 200, 150), new Color(120, 90, 54), 8);
			D.Rect(sb, new Rectangle(roll.X, roll.Y + 3, roll.Width, 2), Color.White * 0.3f);
			D.Border(sb, roll, new Color(90, 60, 30), 1);
			// A ribbon tied round it, and the note.
			D.Rect(sb, new Rectangle(roll.Center.X - 5, roll.Y - 1, 10, roll.Height + 2), new Color(150, 30, 30));
			D.Rect(sb, new Rectangle(roll.Center.X - 5, roll.Y - 1, 10, 2), Color.White * 0.25f);
			if (v <= 0f) {
				float a = MathHelper.Clamp((since - RollTime) / 0.2f, 0f, 1f);
				int y = roll.Bottom + 12;
				Royal.Text(sb, title, new Vector2(r.Center.X, y), Color.White * a, 0.8f, 0.5f, r.Width + 8);
				foreach (string line in UIFactory.Wrap(note, (int)((r.Width + 4) / 0.66f)).Split('\n')) {
					y += 20;
					Royal.Text(sb, line, new Vector2(r.Center.X, y), new Color(236, 226, 205) * a, 0.66f, 0.5f);
				}
			}
		}

		public override void Update(GameTime gameTime)
		{
			// In multiplayer the pin changes when the server says so: rebuild when it does.
			if (pinnedShown.HasValue && pinnedShown.Value == TerralayerWorld.Instance.LayoutPinned) {
				pinnedShown = null;
				needsRebuild = true;
			}
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			for (int i = 0; i < RollAge.Length; i++)
				if (RollAge[i] < 999f)
					RollAge[i] += 1f / 60f;
			if (AtlasRollAge < 999f)
				AtlasRollAge += 1f / 60f;
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>The table: dark oak, a great parchment map with an ink grid and coastlines, a compass rose, quill and ink.</summary>
	public class CartoTable : UIElement
	{

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			D.Rect(sb, new Rectangle(r.X + 10, r.Y + 14, r.Width, r.Height), Color.Black * 0.55f);
			Tavern.Wood(sb, r, new Color(120, 90, 72), 11);
			D.Border(sb, r, Tavern.OakDeep, 3);

			// The great map underneath everything.
			var map = new Rectangle(r.X + 16, r.Y + 54, r.Width - 32, r.Height - 70);
			Royal.VGradient(sb, map, new Color(232, 214, 172), new Color(206, 180, 132), 10);
			for (int i = 0; i < 10; i++)
				D.Border(sb, new Rectangle(map.X + i, map.Y + i, map.Width - 2 * i, map.Height - 2 * i), new Color(120, 80, 40) * (0.3f * (1f - i / 10f)), 1);
			for (int x = map.X + 40; x < map.Right; x += 40)
				D.Rect(sb, new Rectangle(x, map.Y, 1, map.Height), new Color(110, 80, 50) * 0.08f);
			for (int y = map.Y + 40; y < map.Bottom; y += 40)
				D.Rect(sb, new Rectangle(map.X, y, map.Width, 1), new Color(110, 80, 50) * 0.08f);
			// A wandering coastline across it.
			Vector2 prev = new(map.X, map.Y + map.Height * 0.55f);
			for (int i = 1; i <= 40; i++) {
				float x = map.X + map.Width * i / 40f;
				var p = new Vector2(x, map.Y + map.Height * (0.55f + 0.12f * (float)Math.Sin(i * 0.6f) + 0.05f * (Hash(i, 1) - 0.5f)));
				D.Line(sb, prev, p, new Color(90, 60, 30) * 0.18f, 2f);
				prev = p;
			}

			// Quill and ink on the table edge, and the title.
			ForgeScene.DrawBig(sb, ItemID.Feather, new Vector2(r.Right - 140, r.Y + 30), 1.6f, Color.White);
			ForgeScene.DrawBig(sb, ItemID.BlackInk, new Vector2(r.Right - 100, r.Y + 32), 1.4f, Color.White);
			Royal.Text(sb, Loc.T("THE CARTOGRAPHER'S TABLE"), new Vector2(r.Center.X, r.Y + 12), Color.White, 0.56f, 0.5f, r.Width * 0.5f, big: true);
		}
	}

	/// <summary>
	/// One floor's chart as a scroll: rolled ends, the floor's name, an ink sketch of its rooms washed in its colour,
	/// the Cartographer's conditions ticked off with progress, and the price. Unopened floors are blank and fogged.
	/// </summary>
	public class ChartScroll : UIElement
	{
		public readonly int Floor;
		public ScrollButton Buy;

		public ChartScroll(int floor) => Floor = floor;

		/// <summary>Once bought, the scroll rolls up from the bottom and stays rolled until you're back from the Depths.</summary>
		public override void Draw(SpriteBatch sb)
		{
			if (!Main.LocalPlayer.GetModPlayer<LegacyPlayer>().ChartsTaken.Contains(Floor)) {
				base.Draw(sb);
				return;
			}
			CartographerUI.DrawRolled(sb, this, () => base.Draw(sb), CartographerUI.RollAge[Floor], Loc.T("Floor {0} charted", Floor),
				Loc.T("A fresh copy after your next descent."));
		}

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			bool open = TerralayerWorld.Instance.MaxFloorUnlocked >= Floor;
			List<FloorChart.Condition> conds = FloorChart.Conditions(Floor, lp);
			bool ready = conds.TrueForAll(c => c.Met);
			bool hover = IsMouseHovering;
			MapArt.Theme theme = MapArt.For(Floor);
			if (Buy != null)
				Buy.Enabled = ready && !lp.ChartsTaken.Contains(Floor);

			// The scroll: paper between two rolled ends.
			var paper = new Rectangle(r.X, r.Y + 10, r.Width, r.Height - 20);
			if (hover && open)
				Royal.Glow(sb, new Rectangle(r.X - 20, r.Y - 10, r.Width + 40, r.Height + 20), ready ? new Color(255, 220, 140) : theme.Accent, 0.3f);
			D.Rect(sb, new Rectangle(paper.X + 4, paper.Y + 6, paper.Width, paper.Height), Color.Black * 0.35f);
			Royal.VGradient(sb, paper, open ? new Color(240, 226, 190) : new Color(190, 180, 160), open ? new Color(216, 194, 150) : new Color(160, 150, 130), 8);
			for (int i = 0; i < 5; i++)
				D.Border(sb, new Rectangle(paper.X + i, paper.Y + i, paper.Width - 2 * i, paper.Height - 2 * i), new Color(120, 80, 40) * (0.3f * (1f - i / 5f)), 1);
			foreach (int y in new[] { r.Y, r.Bottom - 20 }) {
				var roll = new Rectangle(r.X - 4, y, r.Width + 8, 20);
				Royal.VGradient(sb, roll, new Color(200, 172, 120), new Color(120, 90, 54), 6);
				D.Rect(sb, new Rectangle(roll.X, roll.Y + 3, roll.Width, 2), Color.White * 0.25f);
				D.Border(sb, roll, new Color(90, 60, 30), 1);
			}

			float y0 = paper.Y + 10;
			Royal.Text(sb, Loc.T("FLOOR {0}", Floor), new Vector2(r.Center.X, y0), new Color(120, 70, 30), 0.68f, 0.5f);
			Royal.Text(sb, open ? FloorDefs.Get(Floor).Name : Loc.T("Uncharted"), new Vector2(r.Center.X, y0 + 18), open ? theme.Accent : new Color(140, 130, 120), 0.82f, 0.5f, r.Width - 16);

			// The sketch: a filled-in chart of that floor, in its own colours. Its backdrop, rooms laid in its stone on a
			// little grid, and the rifts between them glowing in its rift colour.
			var sketch = new Rectangle(paper.X + 12, (int)y0 + 44, paper.Width - 24, 96);
			if (open) {
				var clip = Clip.Begin(sb, sketch);
				MapArt.Still = true; // a drawn chart: nothing moves on it
				MapArt.Background(sb, sketch, Floor);
				FloorInfo fi = FloorDefs.Get(Floor);
				const int cols = 4, rows = 3;
				float cw = sketch.Width / (float)cols, ch = sketch.Height / (float)rows;
				var cells = new List<Rectangle>();
				for (int gy = 0; gy < rows; gy++)
					for (int gx = 0; gx < cols; gx++)
						if (Hash(Floor * 50 + gy * cols + gx, 6) < 0.72f) {
							int w = (int)(cw * 0.62f), h = (int)(ch * 0.58f);
							cells.Add(new Rectangle((int)(sketch.X + gx * cw + (cw - w) / 2), (int)(sketch.Y + gy * ch + (ch - h) / 2), w, h));
						}
				for (int i = 1; i < cells.Count; i++)
					MapArt.Rift(sb, cells[i - 1].Center.ToVector2(), cells[i].Center.ToVector2(), theme.Rift, false, Floor * 10 + i, false);
				for (int i = 0; i < cells.Count; i++) {
					MapArt.Mosaic(sb, cells[i], i % 3 == 0 ? fi.Rock : fi.Brick, 0.8f, Floor * 10 + i);
					D.Border(sb, cells[i], theme.Accent * 0.8f, 1);
				}
				MapArt.Still = false;
				Clip.End(sb, clip);
				D.Border(sb, sketch, new Color(90, 60, 30), 2);
			}
			else {
				D.Rect(sb, sketch, Color.Gray * 0.12f);
				D.Border(sb, sketch, new Color(90, 60, 30) * 0.4f, 1);
				Royal.Glow(sb, sketch, Color.Gray, 0.5f);
				Utils.DrawBorderString(sb, "?", sketch.Center.ToVector2(), new Color(120, 110, 100), 1.6f, 0.5f, 0.5f);
			}

			// The conditions, ticked off.
			float cy = sketch.Bottom + 10;
			foreach (FloorChart.Condition c in conds) {
				var mark = new Vector2(paper.X + 18, cy + 8);
				if (c.Met)
					MapArt.Tick(sb, mark, 11);
				else {
					D.Line(sb, mark + new Vector2(-5, -5), mark + new Vector2(5, 5), new Color(180, 50, 40), 2f);
					D.Line(sb, mark + new Vector2(-5, 5), mark + new Vector2(5, -5), new Color(180, 50, 40), 2f);
				}
				string text = c.Need > 1 ? $"{c.Text} ({Math.Min(c.Have, c.Need)}/{c.Need})" : c.Text;
				var lines = UIFactory.Wrap(text, (int)((paper.Width - 40) / 0.66f)).Split('\n');
				foreach (string line in lines) {
					sb.DrawString(FontAssets.MouseText.Value, line, new Vector2(paper.X + 30, cy), c.Met ? new Color(40, 90, 40) : Tavern.InkSoft, 0f, Vector2.Zero, 0.66f, SpriteEffects.None, 0f);
					cy += 16;
				}
				cy += 4;
			}

			Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(r.Center.X - Royal.Measure(Coins.FormatPlain(FloorChart.Price(Floor)), 0.78f).X / 2f - 12, paper.Bottom - 70), 14, Color.White);
			Royal.Text(sb, Coins.FormatPlain(FloorChart.Price(Floor)), new Vector2(r.Center.X, paper.Bottom - 78), new Color(255, 215, 90), 0.78f, 0.5f);
		}
	}

	/// <summary>A button inked onto the scroll itself: an ink-ruled label with a red wax seal; the ink fades when it can't be used.</summary>
	public class ScrollButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		public bool Enabled = true;
		/// <summary>1.3.4: a price inked at the right end of the button, with a coin (none: nothing to pay).</summary>
		public long? Price;

		public ScrollButton(string text, Action onClick)
		{
			this.textRaw = text;
			OnLeftClick += (_, _) => {
				if (Enabled)
					onClick();
				else
					SoundEngine.PlaySound(SoundID.MenuClose);
			};
			OnMouseOver += (_, _) => {
				if (Enabled)
					SoundEngine.PlaySound(SoundID.MenuTick);
			};
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering && Enabled;
			Color ink = Enabled ? new Color(70, 40, 20) : new Color(150, 130, 110);
			if (hover)
				D.Rect(sb, r, new Color(120, 70, 30) * 0.12f);
			// Ink rules above and below, with little flourishes at the ends.
			D.Rect(sb, new Rectangle(r.X + 10, r.Y + 2, r.Width - 20, 1), ink * 0.8f);
			D.Rect(sb, new Rectangle(r.X + 10, r.Bottom - 3, r.Width - 20, 1), ink * 0.8f);
			Royal.Diamond(sb, new Vector2(r.X + 8, r.Y + 2), 4f, ink);
			Royal.Diamond(sb, new Vector2(r.Right - 8, r.Y + 2), 4f, ink);
			Royal.Diamond(sb, new Vector2(r.X + 8, r.Bottom - 3), 4f, ink);
			Royal.Diamond(sb, new Vector2(r.Right - 8, r.Bottom - 3), 4f, ink);
			// The wax seal.
			var seal = new Vector2(r.X + 22, r.Center.Y);
			if (hover)
				Royal.Glow(sb, new Rectangle((int)seal.X - 20, (int)seal.Y - 20, 40, 40), new Color(220, 60, 50), 0.5f);
			SkillArt.DrawDisc(sb, seal, 10, Enabled ? new Color(170, 30, 30) : new Color(140, 110, 100));
			SkillArt.DrawRing(sb, seal, 10, Enabled ? new Color(220, 70, 60) : new Color(160, 130, 120));
			SkillArt.DrawDisc(sb, seal - new Vector2(3, 3), 2.5f, Color.White * (Enabled ? 0.5f : 0.2f));
			var font = FontAssets.MouseText.Value;
			float scale = Price.HasValue ? 0.78f : 0.86f;
			Vector2 size = font.MeasureString(text) * scale;
			float textX = r.Center.X + 10 - size.X / 2f;
			if (Price is long price) {
				// The price at the right, after a thin ink divider; the label centres in what's left.
				string amount = Coins.FormatPlain(price);
				float aw = Royal.Measure(amount, 0.8f).X;
				int priceX = (int)(r.Right - 16 - aw - 20);
				D.Rect(sb, new Rectangle(priceX - 10, r.Y + 7, 1, r.Height - 14), ink * 0.6f);
				Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(priceX + 6, r.Center.Y), 14, Enabled ? Color.White : Color.Gray);
				Royal.Text(sb, amount, new Vector2(priceX + 18, r.Center.Y - 9), Enabled ? new Color(255, 215, 90) : new Color(170, 160, 140), 0.8f);
				float room = priceX - 10 - (r.X + 34) - 8;
				if (size.X > room) {
					scale *= room / size.X;
					size *= room / size.X;
				}
				textX = (r.X + 34 + priceX - 10) / 2f - size.X / 2f;
			}
			sb.DrawString(font, text, new Vector2(textX, r.Center.Y - size.Y * 0.42f), hover ? new Color(140, 30, 20) : ink, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
		}
	}

	/// <summary>The Atlas of Fixed Ways: a wide gilded map. Pins the Depths' layout in place, for a larger fee.</summary>
	public class AtlasScroll : UIElement
	{
		public ScrollButton Button;

		/// <summary>Once pinned, the Atlas rolls up and stays rolled until you're back from the Depths.</summary>
		public override void Draw(SpriteBatch sb)
		{
			bool taken = Main.LocalPlayer.GetModPlayer<LegacyPlayer>().AtlasTaken;
			if (Button != null)
				Button.Enabled = !taken;
			if (!taken) {
				base.Draw(sb);
				return;
			}
			CartographerUI.DrawRolled(sb, this, () => base.Draw(sb), CartographerUI.AtlasRollAge, Loc.T("The Atlas is pinned"),
				Loc.T("Every descent keeps the same rooms and rifts. It unrolls again when you're back from the Depths, if you want to pull the pin."));
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool pinned = TerralayerWorld.Instance.LayoutPinned;
			Royal.Glow(sb, new Rectangle(r.X - 30, r.Y - 20, r.Width + 60, r.Height + 40), Royal.Gold, pinned ? 0.35f : 0.18f);
			D.Rect(sb, new Rectangle(r.X + 5, r.Y + 6, r.Width, r.Height), Color.Black * 0.4f);
			Royal.VGradient(sb, r, new Color(70, 44, 24), new Color(36, 20, 10), 8);
			var page = new Rectangle(r.X + 10, r.Y + 10, r.Width - 20, r.Height - 20);
			Royal.VGradient(sb, page, new Color(236, 218, 172), new Color(210, 184, 130), 8);
			D.Border(sb, page, Royal.GoldDeep, 2);
			D.Border(sb, new Rectangle(page.X + 5, page.Y + 5, page.Width - 10, page.Height - 10), Royal.Gold * 0.5f, 1);
			foreach (Vector2 c in new[] { new Vector2(page.X, page.Y), new Vector2(page.Right, page.Y), new Vector2(page.X, page.Bottom), new Vector2(page.Right, page.Bottom) }) {
				Royal.Diamond(sb, c, 12f, new Color(70, 44, 24));
				Royal.Diamond(sb, c, 8f, Royal.Gold);
			}

			// A pin through the map: gold when it's in.
			var pinAt = new Vector2(page.X + 60, page.Center.Y);
			ForgeScene.DrawBig(sb, ItemID.TreasureMap, pinAt, 2.2f, Color.White);
			float bob = pinned ? 0f : -4f; // held just above the map until it's pinned
			D.Line(sb, pinAt + new Vector2(10, -26 + bob), pinAt + new Vector2(2, -2 + bob), new Color(120, 120, 130), 3f);
			SkillArt.DrawDisc(sb, pinAt + new Vector2(11, -28 + bob), 7, pinned ? new Color(220, 60, 50) : new Color(150, 60, 50));
			SkillArt.DrawDisc(sb, pinAt + new Vector2(9, -30 + bob), 2.4f, Color.White * 0.8f);

			float x = page.X + 120;
			Royal.Text(sb, Loc.T("ATLAS OF FIXED WAYS"), new Vector2(x, page.Y + 12), new Color(120, 70, 20), 0.5f, 0f, page.Width - 420, big: true);
			string body = pinned
				? Loc.T("The Atlas is pinned: every descent keeps the same rooms and rifts. The Gatekeeper's toll stays higher while it's pinned. Pull the pin to let the Depths shift again.")
				: Loc.T("A map of the Depths drawn to hold them still. Pin it and every descent keeps the same rooms and rifts, so you can learn the way. It costs more than any chart, and the Gatekeeper's toll rises while it's pinned.");
			float y = page.Y + 46;
			foreach (string line in UIFactory.Wrap(body, (int)((page.Width - 420) / 0.7f)).Split('\n')) {
				sb.DrawString(FontAssets.MouseText.Value, line, new Vector2(x, y), Tavern.InkSoft, 0f, Vector2.Zero, 0.7f, SpriteEffects.None, 0f);
				y += 17;
			}
			if (pinned)
				Royal.Text(sb, Loc.T("PINNED"), new Vector2(page.Right - 166, page.Y + 16), new Color(200, 60, 50), 0.9f, 0.5f);
		}
	}
}
