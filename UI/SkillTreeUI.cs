using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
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
	/// The family skill tree as one connected map. Everything grows from the bloodline at the centre: the upgrade branches
	/// upward, the eight class paths downward, the secret classes in a chain to the right. Drag to pan, scroll to move
	/// (Shift+scroll sideways), or use the region buttons. A class stays a silhouette ("???") until its floor's guardian
	/// trophy is won; a secret class until its quest is done. Clicking an unlocked class puts it into the heir pool or
	/// takes it out: heirs only ever roll from the pool.
	/// </summary>
	public class SkillTreeUI : UIState
	{
		private SkillFrame root;
		private SkillTreeCanvas canvas;
		private RichText purse;

		public override void OnInitialize()
		{
			var veil = new SkillVeil();
			veil.Width.Set(0, 1f);
			veil.Height.Set(0, 1f);
			Append(veil);

			root = new SkillFrame { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(0, 0.95f);
			root.MaxWidth.Set(1320, 0);
			root.Height.Set(0, 0.93f);
			root.MaxHeight.Set(780, 0);
			Append(root);

			canvas = new SkillTreeCanvas();
			canvas.Left.Set(14, 0);
			canvas.Top.Set(66, 0);
			canvas.Width.Set(-28, 1f);
			canvas.Height.Set(-80, 1f);
			root.Append(canvas);

			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(28, 0);
			close.Height.Set(28, 0);
			close.Left.Set(-44, 1f);
			close.Top.Set(16, 0);
			root.Append(close);

			purse = new RichText("", 0.8f, Royal.Parchment, false);
			purse.Left.Set(26, 0);
			purse.Top.Set(22, 0);
			root.Append(purse);

			// Region buttons: glide the view there.
			string[] names = { Loc.T("Upgrades"), Loc.T("Bloodline"), Loc.T("Classes"), Loc.T("Secrets") };
			for (int i = 0; i < names.Length; i++) {
				int region = i;
				var b = new PillButton(names[i], () => canvas.FocusRegion(region), i == 3);
				// The Secrets button only appears once a secret class is unlocked.
				if (i == 3)
					b.Visible = () => SecretClasses.All.Any(s => (s.Path == HeirClass.Empress
						? SecretClasses.EmpressKits.Append(SecretClasses.TerraprismaKit)
						: new[] { s.KitKey }).Any(k => Main.LocalPlayer.GetModPlayer<LegacyPlayer>().UnlockedKits.Contains(k)));
				b.Width.Set(110, 0);
				b.Height.Set(26, 0);
				b.Left.Set(-235 + i * 118, 0.5f);
				b.Top.Set(-34, 1f);
				root.Append(b);
			}
		}

		public override void OnActivate() => canvas?.FocusRegion(1, instant: true);

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			purse.SetText(Coins.PurseAndSafe(Main.LocalPlayer));
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>The world dims behind the tree.</summary>
	public class SkillVeil : UIElement
	{
		public override bool ContainsPoint(Vector2 point) => false;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			D.Rect(sb, r, Color.Black * 0.6f);
			sb.Draw(GenTextures.Vignette, r, Color.Black * 0.7f);
		}
	}

	/// <summary>Rounded shapes: rectangles with soft corners and pills, filled or outlined.</summary>
	public static class Shapes
	{
		/// <summary>An opaque rounded rectangle (corners are discs, so translucent colours would double up there).</summary>
		public static void RoundRect(SpriteBatch sb, Rectangle r, int radius, Color c)
		{
			radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
			D.Rect(sb, new Rectangle(r.X + radius, r.Y, r.Width - 2 * radius, r.Height), c);
			D.Rect(sb, new Rectangle(r.X, r.Y + radius, radius, r.Height - 2 * radius), c);
			D.Rect(sb, new Rectangle(r.Right - radius, r.Y + radius, radius, r.Height - 2 * radius), c);
			foreach (Vector2 k in Corners(r, radius))
				SkillArt.DrawDisc(sb, k, radius, c);
		}

		/// <summary>A vertical gradient in a rounded rectangle (top colour for the upper corners, bottom for the lower).</summary>
		public static void RoundGradient(SpriteBatch sb, Rectangle r, int radius, Color top, Color bottom)
		{
			radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
			Royal.VGradient(sb, new Rectangle(r.X + radius, r.Y, r.Width - 2 * radius, r.Height), top, bottom, 10);
			Royal.VGradient(sb, new Rectangle(r.X, r.Y + radius, radius, r.Height - 2 * radius), Color.Lerp(top, bottom, 0.1f), Color.Lerp(top, bottom, 0.9f), 8);
			Royal.VGradient(sb, new Rectangle(r.Right - radius, r.Y + radius, radius, r.Height - 2 * radius), Color.Lerp(top, bottom, 0.1f), Color.Lerp(top, bottom, 0.9f), 8);
			Vector2[] k = Corners(r, radius);
			SkillArt.DrawDisc(sb, k[0], radius, top);
			SkillArt.DrawDisc(sb, k[1], radius, top);
			SkillArt.DrawDisc(sb, k[2], radius, bottom);
			SkillArt.DrawDisc(sb, k[3], radius, bottom);
		}

		/// <summary>An outline with soft corners.</summary>
		public static void RoundBorder(SpriteBatch sb, Rectangle r, int radius, Color c, float thickness = 1.5f)
		{
			radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2);
			D.Line(sb, new Vector2(r.X + radius, r.Y), new Vector2(r.Right - radius, r.Y), c, thickness);
			D.Line(sb, new Vector2(r.X + radius, r.Bottom), new Vector2(r.Right - radius, r.Bottom), c, thickness);
			D.Line(sb, new Vector2(r.X, r.Y + radius), new Vector2(r.X, r.Bottom - radius), c, thickness);
			D.Line(sb, new Vector2(r.Right, r.Y + radius), new Vector2(r.Right, r.Bottom - radius), c, thickness);
			Vector2[] k = Corners(r, radius);
			float[] start = { MathHelper.Pi, -MathHelper.PiOver2, MathHelper.PiOver2, 0f };
			for (int i = 0; i < 4; i++)
				for (int s = 0; s < 8; s++) {
					float a0 = start[i] + MathHelper.PiOver2 * s / 8f, a1 = start[i] + MathHelper.PiOver2 * (s + 1) / 8f;
					D.Line(sb, k[i] + new Vector2((float)Math.Cos(a0), (float)Math.Sin(a0)) * radius, k[i] + new Vector2((float)Math.Cos(a1), (float)Math.Sin(a1)) * radius, c, thickness);
				}
		}

		/// <summary>Corner centres: top-left, top-right, bottom-left, bottom-right.</summary>
		private static Vector2[] Corners(Rectangle r, int radius) => new[] {
			new Vector2(r.X + radius, r.Y + radius), new Vector2(r.Right - radius, r.Y + radius),
			new Vector2(r.X + radius, r.Bottom - radius), new Vector2(r.Right - radius, r.Bottom - radius),
		};

		/// <summary>A pill label: a rounded plate with centred text.</summary>
		public static void Pill(SpriteBatch sb, Vector2 center, string text, Color color, float scale = 0.7f)
		{
			Vector2 size = Royal.Measure(text, scale);
			var r = new Rectangle((int)(center.X - size.X / 2 - 12), (int)(center.Y - 11), (int)size.X + 24, 22);
			RoundRect(sb, new Rectangle(r.X + 1, r.Y + 2, r.Width, r.Height), 11, Color.Black * 0.5f);
			RoundGradient(sb, r, 11, Color.Lerp(new Color(20, 14, 26), color, 0.28f), new Color(12, 8, 16));
			RoundBorder(sb, r, 11, color * 0.8f, 1.2f);
			Royal.Text(sb, text, new Vector2(center.X, r.Y + 4), Color.Lerp(color, Color.White, 0.45f), scale, 0.5f);
		}
	}

	/// <summary>The tree's frame: a dark, softly rounded panel with a gold edge and the title.</summary>
	public class SkillFrame : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			Shapes.RoundRect(sb, new Rectangle(r.X + 8, r.Y + 12, r.Width, r.Height), 22, Color.Black * 0.55f);
			Shapes.RoundGradient(sb, r, 22, new Color(24, 18, 30), new Color(7, 5, 10));
			Shapes.RoundBorder(sb, r, 22, Royal.Gold * 0.8f, 2f);
			Shapes.RoundBorder(sb, new Rectangle(r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12), 18, Royal.Gold * 0.2f, 1f);
			float pulse = 0.85f + 0.15f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 1.4f);
			Royal.Glow(sb, new Rectangle(r.Center.X - 300, r.Y - 4, 600, 64), Royal.Gold, 0.2f * pulse);
			Royal.Text(sb, Loc.T("FAMILY SKILL TREE"), new Vector2(r.Center.X, r.Y + 12), Royal.Gold, 0.66f, 0.5f, r.Width * 0.45f, big: true);
		}
	}

	/// <summary>A small rounded button.</summary>
	public class PillButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly bool mystic;
		/// <summary>Shown (and clickable) only while this says so; always, if unset.</summary>
		public Func<bool> Visible;

		public override bool ContainsPoint(Vector2 point) => (Visible?.Invoke() ?? true) && base.ContainsPoint(point);

		public override void Draw(SpriteBatch sb)
		{
			if (Visible?.Invoke() ?? true)
				base.Draw(sb);
		}

		public PillButton(string text, Action onClick, bool mystic)
		{
			this.textRaw = text;
			this.mystic = mystic;
			OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuTick);
				onClick?.Invoke();
			};
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering;
			Color accent = mystic ? new Color(190, 140, 255) : Royal.Gold;
			int rad = r.Height / 2;
			Shapes.RoundGradient(sb, r, rad, hover ? Color.Lerp(new Color(30, 22, 30), accent, 0.3f) : new Color(28, 22, 30), new Color(10, 8, 12));
			Shapes.RoundBorder(sb, r, rad, accent * (hover ? 1f : 0.55f), 1.2f);
			Royal.Text(sb, text, new Vector2(r.Center.X, r.Y + 4), hover ? Color.White : Royal.Parchment * 0.85f, 0.72f, 0.5f, r.Width - 12);
		}
	}

	/// <summary>Anti-aliased disc and ring textures for the tree's medallions.</summary>
	public class SkillArt : ModSystem
	{
		private static Texture2D disc, ring;

		public static Texture2D Disc => disc ??= Make((x, y) => Math.Clamp(64f - Dist(x, y), 0f, 1f));
		public static Texture2D Ring => ring ??= Make((x, y) => {
			float d = Dist(x, y);
			return Math.Clamp(Math.Min(64f - d, d - 54f), 0f, 1f);
		});

		private static float Dist(int x, int y) => Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64f));

		private static Texture2D Make(Func<int, int, float> alpha)
		{
			var tex = new Texture2D(Main.graphics.GraphicsDevice, 128, 128);
			var data = new Color[128 * 128];
			for (int y = 0; y < 128; y++)
				for (int x = 0; x < 128; x++) {
					float a = alpha(x, y);
					data[y * 128 + x] = new Color(a, a, a, a);
				}
			tex.SetData(data);
			return tex;
		}

		public override void Unload()
		{
			Texture2D a = disc, b = ring;
			disc = ring = null;
			Main.QueueMainThreadAction(() => {
				a?.Dispose();
				b?.Dispose();
			});
		}

		public static void DrawDisc(SpriteBatch sb, Vector2 c, float radius, Color color) =>
			sb.Draw(Disc, c, null, color, 0f, new Vector2(64f), radius / 64f, SpriteEffects.None, 0f);

		public static void DrawRing(SpriteBatch sb, Vector2 c, float radius, Color color) =>
			sb.Draw(Ring, c, null, color, 0f, new Vector2(64f), radius / 64f, SpriteEffects.None, 0f);

		/// <summary>
		/// A medallion: a soft aura, a dark face, a ring in <paramref name="ring"/>, the icon, and <paramref name="pips"/>
		/// level pips around it (<paramref name="lit"/> of them lit).
		/// </summary>
		public static void Medallion(SpriteBatch sb, Vector2 c, float r, Color ring, float aura, int icon, bool iconLit, int pips = 0, int lit = 0, bool sigil = false)
		{
			if (aura > 0)
				Royal.Glow(sb, new Rectangle((int)(c.X - r * 2.2f), (int)(c.Y - r * 2.2f), (int)(r * 4.4f), (int)(r * 4.4f)), ring, aura);
			DrawDisc(sb, c + new Vector2(2, 3), r, Color.Black * 0.6f);
			DrawDisc(sb, c, r, Color.Lerp(new Color(14, 10, 18), ring, 0.12f));
			DrawDisc(sb, c - new Vector2(0, r * 0.25f), r * 0.75f, Color.White * 0.04f);
			if (sigil)
				Royal.Sigil(sb, c, r + 9, ring, Main.GlobalTimeWrappedHourly * 0.8f);
			DrawRing(sb, c, r, ring);
			DrawRing(sb, c, r - 4, ring * 0.3f);
			if (icon > 0)
				Royal.DrawItem(sb, icon, c, r * 1.25f, iconLit ? Color.White : new Color(80, 76, 90));
			for (int i = 0; i < pips; i++) {
				float a = -MathHelper.PiOver2 + MathHelper.TwoPi * i / pips;
				Vector2 p = c + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (r + 7);
				DrawDisc(sb, p, 3.2f, Color.Black * 0.8f);
				DrawDisc(sb, p, 2.4f, i < lit ? ring : new Color(60, 56, 70));
			}
		}

		public static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => n.ToString() };
	}

	/// <summary>The map's viewport: clips the map and draws the tooltip on top, unclipped.</summary>
	public class SkillTreeCanvas : UIElement
	{
		private readonly SkillMap map;

		public SkillTreeCanvas()
		{
			OverflowHidden = true;
			map = new SkillMap();
			map.Width.Set(0, 1f);
			map.Height.Set(0, 1f);
			Append(map);
		}

		public void FocusRegion(int region, bool instant = false) => map.Focus(region, instant);

		public override void Draw(SpriteBatch sb)
		{
			base.Draw(sb);
			map.DrawTip(sb);
		}
	}

	/// <summary>The node map itself: world coordinates around the bloodline at (0, 0), a camera that pans.</summary>
	public class SkillMap : UIElement
	{
		private static readonly Color Gold = new(255, 215, 120);
		private static readonly Color Muted = new(150, 150, 170);
		private static readonly Color Secret = new(190, 140, 255);
		private static readonly Color Pool = new(110, 230, 110);
		private static readonly Color Locked = new(70, 64, 84);

		private const float RootR = 36f, UR = 26f, CR = 22f, SR = 22f;
		/// <summary>The eight open paths; the secret classes have their own chain.</summary>
		private const int MainPaths = (int)HeirClass.Fishron;

		private Vector2 cam, camTarget;
		private bool pressed, dragging;
		private Vector2 pressAt, lastMouse;
		private Tip tip;

		// ------------------------------------------------------------------ layout (world space)

		private static Vector2 UpgradePos(UpgradeInfo info) => new((info.Col + info.Shift - 2) * 175f, -200f - info.Row * 132f);
		private static Vector2 ClassPos(ClassKit k) => new((k.Col - 3.5f) * 150f, 220f + k.Tier * 122f);
		private static Vector2 SecretPos(int tier, int index) => new(760f + index * 112f, -300f + (tier - 1) * 150f);

		private static readonly Vector2[] Regions = { new(0, -400), new(0, 0), new(0, 520), new(900, 0) };

		public void Focus(int region, bool instant)
		{
			camTarget = Regions[Math.Clamp(region, 0, Regions.Length - 1)];
			if (instant)
				cam = camTarget;
		}

		private Vector2 Origin => GetDimensions().Center();
		private Vector2 ToScreen(Vector2 world) => Origin + world - cam;

		private static ClassKit[] SecretKits(SecretClass s) => s.Path == HeirClass.Empress
			? SecretClasses.EmpressKits.Append(SecretClasses.TerraprismaKit).Select(ClassKits.Get).ToArray()
			: new[] { ClassKits.Get(s.KitKey) };

		private static bool ParentOk(LegacyPlayer lp, UpgradeInfo info) => info.Parent < 0 || lp.Upgrades[info.Parent] > 0;

		/// <summary>A secret class is only on the tree once it's unlocked.</summary>
		private static bool SecretShown(LegacyPlayer lp, ClassKit k) => lp.UnlockedKits.Contains(k.Key);

		/// <summary>Null when unlocked; "" when it can be bought now; otherwise what stands in the way.</summary>
		private static string KitBlocker(LegacyPlayer lp, ClassKit k)
		{
			if (lp.UnlockedKits.Contains(k.Key))
				return null;
			if (k.Key == SecretClasses.TerraprismaKit)
				return Loc.T("Defeat the daytime Empress as each of her four classes ({0}/4).", SecretClasses.EmpressVictories(lp.Player));
			if (ClassKits.IsSideClass(k))
				return Loc.T("Secret quest: ") + SecretClasses.For(k.Path).HowTo;
			if (k.Parent != null && !lp.UnlockedKits.Contains(k.Parent))
				return Loc.T("Requires the {0} class.", ClassKits.Get(k.Parent).Name);
			int floor = ClassKits.RequiredFloor(k);
			if (floor > 0 && !lp.Trophies.Contains(floor))
				return Loc.T("Requires the trophy from floor {0}'s guardian.", floor);
			return "";
		}

		/// <summary>A class you can't see yet: its floor's trophy isn't won (or, for a secret class, it isn't revealed).</summary>
		private static bool Hidden(LegacyPlayer lp, ClassKit k) => !lp.UnlockedKits.Contains(k.Key)
			&& (ClassKits.IsSideClass(k) || ClassKits.RequiredFloor(k) > 0 && !lp.Trophies.Contains(ClassKits.RequiredFloor(k)));

		// ------------------------------------------------------------------ input

		public override void ScrollWheel(UIScrollWheelEvent evt)
		{
			base.ScrollWheel(evt);
			float step = evt.ScrollWheelValue * 0.6f;
			if (Main.keyState.PressingShift())
				camTarget.X -= step;
			else
				camTarget.Y -= step;
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			Vector2 mouse = Main.MouseScreen;
			bool inside = GetDimensions().ToRectangle().Contains(mouse.ToPoint());
			if (Main.mouseLeft && !pressed && inside) {
				pressed = true;
				dragging = false;
				pressAt = lastMouse = mouse;
			}
			else if (Main.mouseLeft && pressed) {
				if (!dragging && Vector2.Distance(mouse, pressAt) > 5f)
					dragging = true;
				if (dragging) {
					camTarget -= mouse - lastMouse;
					cam = camTarget;
				}
				lastMouse = mouse;
			}
			else if (!Main.mouseLeft && pressed) {
				pressed = false;
				if (!dragging && inside)
					Click(Main.LocalPlayer.GetModPlayer<LegacyPlayer>(), mouse);
				dragging = false;
			}
			camTarget = Vector2.Clamp(camTarget, new Vector2(-800, -760), new Vector2(1400, 980));
			cam = Vector2.Lerp(cam, camTarget, 0.18f);
		}

		private void Click(LegacyPlayer lp, Vector2 mouse)
		{
			for (var t = (UpgradeType)0; t < UpgradeType.Count; t++) {
				UpgradeInfo info = Upgrades.Get(t);
				if (Vector2.Distance(mouse, ToScreen(UpgradePos(info))) <= UR + 4) {
					TryBuy(lp, t, info);
					return;
				}
			}
			foreach (ClassKit k in ClassKits.All)
				if (!ClassKits.IsSideClass(k) && Vector2.Distance(mouse, ToScreen(ClassPos(k))) <= CR + 4) {
					ClickKit(lp, k);
					return;
				}
			foreach (SecretClass s in SecretClasses.All) {
				ClassKit[] kits = SecretKits(s);
				for (int i = 0; i < kits.Length; i++)
					if (SecretShown(lp, kits[i]) && Vector2.Distance(mouse, ToScreen(SecretPos(s.Tier, i))) <= SR + 4) {
						ClickKit(lp, kits[i]);
						return;
					}
			}
		}

		private static void Fail(string why)
		{
			Main.NewText(why, Color.OrangeRed);
			SoundEngine.PlaySound(SoundID.MenuClose);
		}

		/// <summary>An unlocked class toggles in or out of the heir pool; a locked one is bought (or explains why not).</summary>
		private static void ClickKit(LegacyPlayer lp, ClassKit k)
		{
			if (lp.UnlockedKits.Contains(k.Key)) {
				if (!lp.TogglePool(k.Key, out string why)) {
					Fail(why);
					return;
				}
				SoundEngine.PlaySound(SoundID.MenuTick);
				return;
			}
			string blocker = KitBlocker(lp, k);
			if (blocker != "") {
				Fail(Hidden(lp, k) && !ClassKits.IsSideClass(k) ? Loc.T("Win the trophy from floor {0}'s guardian to reveal this class.", ClassKits.RequiredFloor(k)) : blocker);
				return;
			}
			if (!Main.LocalPlayer.BuyItem(k.Cost)) {
				Fail(Loc.T("You cannot afford that."));
				return;
			}
			lp.UnlockedKits.Add(k.Key);
			string retired = "";
			if (k.Parent != null && lp.PoolOff.Add(k.Parent))
				retired = Loc.T(" The {0} leaves the heir pool (click it on the Skill Tree to bring it back).", ClassKits.Get(k.Parent).Name);
			SoundEngine.PlaySound(SoundID.Item37);
			SoundEngine.PlaySound(SoundID.Item4);
			Main.NewText(Loc.T("The {0} class is unlocked! Future heirs may be {1}s.{2}", k.Name, k.Name, retired), ClassDefs.Get(k.Path).Color);
		}

		private static void TryBuy(LegacyPlayer lp, UpgradeType t, UpgradeInfo info)
		{
			int level = lp.Upgrades[(int)t];
			if (level >= info.MaxLevel)
				Fail(Loc.T("Already mastered."));
			else if (!TerralayerWorld.Instance.HasBuilt(info.Structure))
				Fail(Loc.T("Build the {0} first.", Structures.Get(info.Structure).Name));
			else if (!ParentOk(lp, info))
				Fail(Loc.T("Learn {0} first.", Upgrades.Get((UpgradeType)info.Parent).Name));
			else if (!Main.LocalPlayer.BuyItem(Upgrades.CostFor(t, level)))
				Fail(Loc.T("You cannot afford that."));
			else {
				lp.Upgrades[(int)t]++;
				SoundEngine.PlaySound(SoundID.Item37);
				SoundEngine.PlaySound(lp.Upgrades[(int)t] >= info.MaxLevel ? SoundID.Item4 : SoundID.Coins);
			}
		}

		// ------------------------------------------------------------------ drawing

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		/// <summary>
		/// A link between two nodes, from rim to rim. Dark when its source is locked. Lit, it's a soft line carrying
		/// pulses spaced evenly along it (every 28 px) that all travel at the same speed, whatever the link's length.
		/// </summary>
		private static void Link(SpriteBatch sb, Vector2 a, float ra, Vector2 b, float rb, bool lit, Color color)
		{
			Vector2 d = b - a;
			float len = d.Length();
			if (len <= ra + rb + 4)
				return;
			Vector2 dir = d / len;
			Vector2 p0 = a + dir * (ra + 6), p1 = b - dir * (rb + 6);
			float span = Vector2.Distance(p0, p1);
			if (!lit) {
				D.Line(sb, p0, p1, Locked * 0.9f, 2f);
				return;
			}
			Color glow = color;
			glow.A = 0;
			D.Line(sb, p0, p1, glow * 0.18f, 7f);
			D.Line(sb, p0, p1, color * 0.75f, 2f);
			const float spacing = 28f, speed = 34f;
			float offset = Main.GlobalTimeWrappedHourly * speed % spacing;
			for (float s = offset; s < span; s += spacing) {
				Vector2 p = p0 + dir * s;
				float edge = Math.Min(1f, Math.Min(s, span - s) / 14f); // fade in and out at the ends
				Royal.Glow(sb, new Rectangle((int)p.X - 6, (int)p.Y - 6, 12, 12), color, 0.75f * edge);
			}
		}

		/// <summary>A node you can't see yet: a dark face with the icon as a black silhouette.</summary>
		private static void Silhouette(SpriteBatch sb, Vector2 c, float r, int icon, Color ring, bool hover)
		{
			SkillArt.DrawDisc(sb, c + new Vector2(2, 3), r, Color.Black * 0.6f);
			SkillArt.DrawDisc(sb, c, r, new Color(34, 30, 42));
			SkillArt.DrawDisc(sb, c - new Vector2(0, r * 0.25f), r * 0.7f, Color.White * 0.03f);
			if (icon > 0)
				Royal.DrawItem(sb, icon, c, r * 1.25f, Color.Black * 0.95f);
			SkillArt.DrawRing(sb, c, r, ring * (hover ? 0.9f : 0.45f));
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			var world = TerralayerWorld.Instance;
			Rectangle area = GetDimensions().ToRectangle();
			float t = Main.GlobalTimeWrappedHourly;
			Vector2 mouse = Main.MouseScreen;
			bool canHover = area.Contains(mouse.ToPoint()) && !dragging;
			tip = null;

			// The sky: a dark gradient and two layers of stars drifting with the view (slower than the map: depth).
			Royal.VGradient(sb, area, new Color(16, 12, 28), new Color(5, 4, 10), 16);
			for (int layer = 0; layer < 2; layer++) {
				float par = layer == 0 ? 0.15f : 0.35f;
				for (int i = 0; i < 90; i++) {
					float x = (Hash(i + layer * 200, 1) * 1600 - cam.X * par) % 1600;
					float y = (Hash(i + layer * 200, 2) * 1000 - cam.Y * par) % 1000;
					if (x < 0) x += 1600;
					if (y < 0) y += 1000;
					var p = new Vector2(area.X + x * area.Width / 1600f, area.Y + y * area.Height / 1000f);
					float tw = 0.4f + 0.6f * Math.Abs((float)Math.Sin(t * (0.5f + Hash(i, 3)) + i));
					D.Rect(sb, new Rectangle((int)p.X, (int)p.Y, layer + 1, layer + 1), Color.White * (0.4f * tw));
				}
			}

			// Soft region glows in world space.
			Vector2 up = ToScreen(new Vector2(0, -400)), cl = ToScreen(new Vector2(0, 520)), se = ToScreen(new Vector2(980, 0));
			Royal.Glow(sb, new Rectangle((int)up.X - 520, (int)up.Y - 320, 1040, 640), Gold, 0.07f);
			Royal.Glow(sb, new Rectangle((int)cl.X - 680, (int)cl.Y - 420, 1360, 840), new Color(255, 150, 110), 0.06f);
			Royal.Glow(sb, new Rectangle((int)se.X - 420, (int)se.Y - 480, 840, 960), Secret, 0.09f);

			Vector2 rootAt = ToScreen(Vector2.Zero);

			// ---- links first, so nodes sit on top
			for (var u = (UpgradeType)0; u < UpgradeType.Count; u++) {
				UpgradeInfo info = Upgrades.Get(u);
				Vector2 b = ToScreen(UpgradePos(info));
				if (info.Parent < 0)
					Link(sb, rootAt, RootR, b, UR, world.HasBuilt(info.Structure), Gold);
				else
					Link(sb, ToScreen(UpgradePos(Upgrades.Get((UpgradeType)info.Parent))), UR, b, UR, lp.Upgrades[info.Parent] > 0, Gold);
			}
			foreach (ClassKit k in ClassKits.All) {
				if (ClassKits.IsSideClass(k))
					continue;
				Color pc = ClassDefs.Get(k.Path).Color;
				if (k.Parent == null)
					Link(sb, rootAt, RootR, ToScreen(ClassPos(k)), CR, true, pc);
				else
					Link(sb, ToScreen(ClassPos(ClassKits.Get(k.Parent))), CR, ToScreen(ClassPos(k)), CR, lp.UnlockedKits.Contains(k.Parent), pc);
			}
			// Only revealed secret classes appear at all: the chain links whichever of them you have, in tier order.
			Vector2? prevAt = null;
			foreach (SecretClass s in SecretClasses.All.OrderBy(x => x.Tier)) {
				ClassKit[] kits = SecretKits(s);
				int lastShown = -1;
				for (int i = 0; i < kits.Length; i++) {
					if (!SecretShown(lp, kits[i]))
						continue;
					Vector2 at = ToScreen(SecretPos(s.Tier, i));
					if (lastShown >= 0)
						Link(sb, ToScreen(SecretPos(s.Tier, lastShown)), SR, at, SR, true, Secret);
					else
						Link(sb, prevAt ?? rootAt, prevAt.HasValue ? SR : RootR, at, SR, true, Secret);
					if (lastShown < 0)
						prevAt = at;
					lastShown = i;
				}
			}

			// ---- region and branch labels
			Shapes.Pill(sb, ToScreen(new Vector2(0, -720)), Loc.T("UPGRADES"), Gold, 0.82f);
			for (int c = 0; c < Upgrades.Branches.Length; c++)
				Shapes.Pill(sb, ToScreen(new Vector2((c - 2) * 175f, -655)), Loc.T(Upgrades.Branches[c]).ToUpperInvariant(), Gold * 0.85f, 0.64f);
			Shapes.Pill(sb, ToScreen(new Vector2(0, 108)), Loc.T("CLASSES"), new Color(255, 170, 120), 0.82f);
			for (int p = 0; p < MainPaths; p++) {
				ClassInfo info = ClassDefs.Get((HeirClass)p);
				Vector2 at = ToScreen(ClassPos(ClassKits.Starter((HeirClass)p)) - new Vector2(0, 50));
				Shapes.Pill(sb, at, info.Name.ToUpperInvariant(), info.Color, 0.6f);
				if (canHover && Vector2.Distance(mouse, at) < 40)
					tip = new Tip(Loc.T("The {0} path", info.Name), info.Color).Add(Loc.T("Passive"), info.Passive).Add(Loc.T("Ability"), $"{info.AbilityName}: {info.AbilityDescription}");
			}
			for (int tier = 1; tier <= 5; tier++) {
				Vector2 at = ToScreen(new Vector2(-650, 220f + tier * 122f));
				bool won = lp.Trophies.Contains(tier);
				Shapes.Pill(sb, at, Loc.T("FLOOR {0}", SkillArt.Roman(tier)), won ? Gold : Muted, 0.6f);
			}
			Shapes.Pill(sb, ToScreen(new Vector2(760, -390)), Loc.T("SECRETS"), Secret, 0.82f);
			if (!SecretClasses.All.Any(x => SecretKits(x).Any(k => SecretShown(lp, k))))
				Shapes.Pill(sb, ToScreen(new Vector2(760, -350)), Loc.T("Nothing discovered... yet"), Secret * 0.7f, 0.6f);

			// ---- the bloodline at the centre: your face in a gold medallion
			Royal.Glow(sb, new Rectangle((int)rootAt.X - 90, (int)rootAt.Y - 90, 180, 180), Gold, 0.35f);
			SkillArt.DrawDisc(sb, rootAt + new Vector2(2, 3), RootR, Color.Black * 0.6f);
			SkillArt.DrawDisc(sb, rootAt, RootR, new Color(30, 22, 18));
			SkillArt.DrawRing(sb, rootAt, RootR, Gold);
			SkillArt.DrawRing(sb, rootAt, RootR - 5, Gold * 0.35f);
			// The head art sits right of its draw point; nudged left to sit in the middle of the medallion.
			Main.MapPlayerRenderer.DrawPlayerHead(Main.Camera, lp.Player, rootAt + new Vector2(-4f, 0), 1f, 1.8f, Gold);
			Shapes.Pill(sb, rootAt + new Vector2(0, RootR + 18), Loc.T("HOUSE {0}", lp.Player.name.ToUpperInvariant()), Gold, 0.66f);
			if (canHover && Vector2.Distance(mouse, rootAt) <= RootR)
				tip = new Tip(Loc.T("The House of {0}", lp.Player.name), Gold)
					.Add(Loc.T("Generation"), lp.Generation.ToString())
					.Add(Loc.T("Learned"), Loc.T("{0} upgrade levels", lp.Upgrades.Sum()))
					.Add(Loc.T("Heir pool"), Loc.T("{0} classes", lp.HeirPool().Count))
					.Status(Loc.T("Everything here is shared by every heir."), Gold);

			// ---- upgrades
			for (var u = (UpgradeType)0; u < UpgradeType.Count; u++) {
				UpgradeInfo info = Upgrades.Get(u);
				int level = lp.Upgrades[(int)u];
				bool built = world.HasBuilt(info.Structure);
				bool parentOk = ParentOk(lp, info);
				bool maxed = level >= info.MaxLevel;
				bool available = built && parentOk && !maxed;
				Vector2 c = ToScreen(UpgradePos(info));
				if (!area.Intersects(new Rectangle((int)c.X - 80, (int)c.Y - 80, 160, 160)))
					continue;
				float pulse = 0.6f + 0.4f * (float)Math.Sin(t * 3f + (int)u);
				bool hover = canHover && Vector2.Distance(mouse, c) <= UR + 4;
				Color ring = maxed ? Gold : level > 0 ? new Color(130, 190, 255) : available ? Color.Lerp(new Color(255, 190, 90), Color.White, 0.3f * pulse) : Locked;
				float aura = maxed ? 0.45f : level > 0 ? 0.25f : available ? 0.25f * pulse : 0f;
				SkillArt.Medallion(sb, c, UR, ring, hover ? aura + 0.25f : aura, info.Icon, built && parentOk, info.MaxLevel, level);
				Utils.DrawBorderString(sb, info.Name, c + new Vector2(0, UR + 18), built && parentOk ? Color.White : Color.Gray, 0.66f, 0.5f, 0.5f);
				Utils.DrawBorderString(sb, maxed ? Loc.T("MASTERED") : $"{level}/{info.MaxLevel}", c + new Vector2(0, UR + 33), ring, 0.58f, 0.5f, 0.5f);
				if (hover) {
					string status = maxed ? Loc.T("Mastered.")
						: !built ? Loc.T("Requires the {0} (build it at the Estate).", Structures.Get(info.Structure).Name)
						: !parentOk ? Loc.T("Requires {0}.", Upgrades.Get((UpgradeType)info.Parent).Name)
						: Loc.T("Next level: {0}. Click to learn.", Coins.FormatPlain(Upgrades.CostFor(u, level)));
					tip = new Tip(info.Name, Gold)
						.Add(Loc.T("Effect"), info.Description)
						.Add(Loc.T("Level"), $"{level} of {info.MaxLevel}")
						.Add(Loc.T("Building"), Structures.Get(info.Structure).Name)
						.Status(status, maxed ? Pool : available ? Gold : new Color(240, 120, 110));
				}
			}

			// ---- classes
			foreach (ClassKit k in ClassKits.All)
				if (!ClassKits.IsSideClass(k))
					KitNode(sb, lp, k, ToScreen(ClassPos(k)), CR, ClassDefs.Get(k.Path).Color, area, canHover);

			// ---- secrets
			foreach (SecretClass s in SecretClasses.All) {
				ClassKit[] kits = SecretKits(s);
				if (!kits.Any(k => SecretShown(lp, k)))
					continue; // a secret class stays off the tree entirely until it's unlocked
				bool open = SecretClasses.Unlocked(s, lp);
				Color accent = s.Path == HeirClass.Empress && open ? Main.DiscoColor : ClassDefs.Get(s.Path).Color;
				for (int i = 0; i < kits.Length; i++)
					if (SecretShown(lp, kits[i]))
						KitNode(sb, lp, kits[i], ToScreen(SecretPos(s.Tier, i)), SR, accent, area, canHover, s);
				Vector2 seal = ToScreen(SecretPos(s.Tier, 0) - new Vector2(64, 0));
				SkillArt.DrawDisc(sb, seal, 13, new Color(18, 12, 26));
				SkillArt.DrawRing(sb, seal, 13, (open ? accent : Secret) * 0.7f);
				Utils.DrawBorderString(sb, SkillArt.Roman(s.Tier), seal + new Vector2(0, 2), open ? Color.White : Secret, 0.62f, 0.5f, 0.5f);
			}
		}

		/// <summary>A class node. Hidden classes are silhouettes titled ???; revealed ones show their medallion and pool gem.</summary>
		private void KitNode(SpriteBatch sb, LegacyPlayer lp, ClassKit k, Vector2 c, float r, Color accent, Rectangle area, bool canHover, SecretClass secret = null)
		{
			if (!area.Intersects(new Rectangle((int)c.X - 80, (int)c.Y - 80, 160, 160)))
				return;
			string blocker = KitBlocker(lp, k);
			bool owned = blocker == null;
			bool available = blocker == "";
			bool inPool = owned && lp.InPool(k.Key);
			bool hidden = Hidden(lp, k);
			bool hover = canHover && Vector2.Distance(Main.MouseScreen, c) <= r + 4;
			int icon = k.Armor[1] > 0 ? k.Armor[1] : k.Weapon;
			float pulse = 0.6f + 0.4f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f + k.Col);

			if (hidden) {
				Silhouette(sb, c, r, icon, secret != null ? Secret : Muted, hover);
				Utils.DrawBorderString(sb, "???", c + new Vector2(0, r + 12), secret != null ? Secret : Muted, 0.64f, 0.5f, 0.5f);
				if (hover)
					tip = secret != null
						? new Tip("???", Secret).Add(Loc.T("Whisper"), secret.Quest).Add(Loc.T("Hint"), secret.HowTo).Status(Loc.T("Sealed. No gold opens it: it reveals itself when its quest is done."), Muted)
						: new Tip("???", Muted).Add(Loc.T("Unlock"), Loc.T("Win the trophy from floor {0}'s guardian to reveal this class.", ClassKits.RequiredFloor(k))).Status(Loc.T("Hidden."), Muted);
				return;
			}

			Color ring = inPool ? Pool : owned ? Color.Lerp(accent, Color.White, 0.25f) : available ? Color.Lerp(Gold, Color.White, 0.3f * pulse) : Locked;
			float aura = inPool ? 0.35f : owned ? 0.18f : available ? 0.3f * pulse : 0f;
			SkillArt.Medallion(sb, c, r, ring, hover ? aura + 0.25f : aura, icon, owned || available);
			if (owned) {
				var gem = c + new Vector2(r * 0.72f, -r * 0.72f);
				SkillArt.DrawDisc(sb, gem, 6.5f, Color.Black * 0.9f);
				if (inPool) {
					SkillArt.DrawDisc(sb, gem, 5f, Pool);
					SkillArt.DrawDisc(sb, gem - new Vector2(1.5f, 1.5f), 1.6f, Color.White);
				}
				else
					SkillArt.DrawRing(sb, gem, 5f, Muted);
			}
			string label = secret != null && secret.Path == HeirClass.Empress ? k.Name.Split(' ')[0] : k.Name;
			Utils.DrawBorderString(sb, label, c + new Vector2(0, r + 12), owned ? accent : available ? Gold : Color.Gray, 0.6f, 0.5f, 0.5f);
			if (available)
				Utils.DrawBorderString(sb, Coins.FormatPlain(k.Cost), c + new Vector2(0, r + 26), new Color(255, 210, 90), 0.54f, 0.5f, 0.5f);
			if (hover)
				tip = KitTip(lp, k, blocker);
		}

		// ------------------------------------------------------------------ tooltips

		private static Tip KitTip(LegacyPlayer lp, ClassKit k, string blocker)
		{
			ClassInfo path = ClassDefs.Get(k.Path);
			SecretClass secret = SecretClasses.For(k.Path);
			string armor = string.Join(", ", k.Armor.Where(a => a > 0).Select(a => Lang.GetItemNameValue(a)));
			string weapons = string.Join(" / ", ClassKits.VariantsOf(k).Select(v => v.Name == k.Name ? Lang.GetItemNameValue(v.Weapon) : $"{Lang.GetItemNameValue(v.Weapon)} ({v.Name})"));
			var t = new Tip(k.Name, secret?.Path == HeirClass.Empress ? Main.DiscoColor : path.Color)
				.Add(Loc.T("Path"), secret != null ? Loc.T("{0}, secret class (tier {1})", path.Name, secret.Tier) : Loc.T("{0}, tier {1}", path.Name, k.Tier))
				.Add(Loc.T("Armor"), armor + Loc.T(" (no set bonuses in Terralayer)"));
			if (k.Accessories.Length > 0)
				t.Add(Loc.T("Accessories"), string.Join(", ", k.Accessories.Select(a => Lang.GetItemNameValue(a))));
			t.Add(Loc.T("Starts with"), weapons)
				.Add(Loc.T("Passive"), path.Passive)
				.Add(Loc.T("Ability"), $"{path.AbilityName}: {path.AbilityDescription}");
			if (blocker == null) {
				bool inPool = lp.InPool(k.Key);
				t.Status(inPool ? Loc.T("In the heir pool. Click to take it out.") : Loc.T("Out of the heir pool. Click to put it back in."), inPool ? Pool : Muted);
			}
			else if (blocker == "")
				t.Status(Loc.T("Unlock for {0}. Click to buy.", Coins.FormatPlain(k.Cost)), Gold);
			else
				t.Status(blocker, new Color(240, 120, 110));
			return t;
		}

		/// <summary>A tooltip: a coloured title, labelled lines and a status line, wrapped to one width.</summary>
		private class Tip
		{
			public readonly string Title;
			public readonly Color Color;
			public readonly List<(string label, string text)> Lines = new();
			public string StatusText;
			public Color StatusColor;

			public Tip(string title, Color color)
			{
				Title = title;
				Color = color;
			}

			public Tip Add(string label, string text)
			{
				Lines.Add((label, text));
				return this;
			}

			public Tip Status(string text, Color color)
			{
				StatusText = text;
				StatusColor = color;
				return this;
			}
		}

		private const float TipWidth = 430f;
		private const float TipScale = 0.76f;

		private static List<string> Wrap(string text, float width, float scale)
		{
			var font = FontAssets.MouseText.Value;
			var lines = new List<string>();
			string line = "";
			foreach (string word in text.Split(' ')) {
				string attempt = line.Length == 0 ? word : line + " " + word;
				if (line.Length > 0 && font.MeasureString(attempt).X * scale > width) {
					lines.Add(line);
					line = word;
				}
				else
					line = attempt;
			}
			if (line.Length > 0)
				lines.Add(line);
			return lines;
		}

		/// <summary>Drawn by the canvas after the clipped map, so it can spill past the map's edge.</summary>
		public void DrawTip(SpriteBatch sb)
		{
			if (tip == null)
				return;
			Tip t = tip;
			const float pad = 14f, labelWidth = 96f, lineH = 19f;
			float textWidth = TipWidth - pad * 2 - labelWidth;
			var rows = new List<(string label, List<string> lines)>();
			float height = pad + 28 + 8;
			foreach (var (label, text) in t.Lines) {
				var wrapped = Wrap(text, textWidth, TipScale);
				rows.Add((label, wrapped));
				height += wrapped.Count * lineH + 4;
			}
			List<string> status = t.StatusText != null ? Wrap(t.StatusText, TipWidth - pad * 2, TipScale) : new List<string>();
			if (status.Count > 0)
				height += 10 + status.Count * lineH;
			height += pad;

			float x = Main.mouseX + 22, y = Main.mouseY + 22;
			if (x + TipWidth > UISystem.UIWidth - 8)
				x = Main.mouseX - TipWidth - 14;
			if (y + height > UISystem.UIHeight - 8)
				y = Math.Max(8, UISystem.UIHeight - 8 - height);
			var box = new Rectangle((int)x, (int)y, (int)TipWidth, (int)height);

			Royal.Glow(sb, new Rectangle(box.X - 30, box.Y - 30, box.Width + 60, box.Height + 60), t.Color, 0.15f);
			Shapes.RoundRect(sb, new Rectangle(box.X + 5, box.Y + 6, box.Width, box.Height), 14, Color.Black * 0.5f);
			Shapes.RoundGradient(sb, box, 14, Color.Lerp(new Color(16, 12, 22), t.Color, 0.12f), new Color(7, 5, 11));
			Shapes.RoundBorder(sb, box, 14, t.Color * 0.85f, 1.6f);

			float cy = box.Y + pad;
			Utils.DrawBorderString(sb, t.Title, new Vector2(box.X + pad, cy), t.Color, 1.02f);
			cy += 28;
			D.Rect(sb, new Rectangle(box.X + (int)pad, (int)cy, box.Width - (int)pad * 2, 1), t.Color * 0.4f);
			cy += 8;
			foreach (var (label, lines) in rows) {
				Utils.DrawBorderString(sb, label.ToUpperInvariant(), new Vector2(box.X + pad, cy + 1), t.Color * 0.75f, TipScale * 0.85f);
				foreach (string line in lines) {
					Utils.DrawBorderString(sb, line, new Vector2(box.X + pad + labelWidth, cy), new Color(235, 232, 245), TipScale);
					cy += lineH;
				}
				cy += 4;
			}
			if (status.Count > 0) {
				cy += 4;
				D.Rect(sb, new Rectangle(box.X + (int)pad, (int)cy - 2, box.Width - (int)pad * 2, 1), t.Color * 0.4f);
				cy += 6;
				foreach (string line in status) {
					Utils.DrawBorderString(sb, line, new Vector2(box.X + pad, cy), t.StatusColor, TipScale);
					cy += lineH;
				}
			}
		}
	}
}
