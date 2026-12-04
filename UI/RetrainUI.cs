using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Systems;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using D = Terralayer.UI.Draw;

namespace Terralayer.UI
{
	/// <summary>
	/// 1.3.4: the Class Changer, for retraining your heir in another class (it replaces the Herald's shop window of
	/// writs). A dark stone wall hung with plain cloth banners, one per class you can take, each in its path's colour.
	/// Pick one and an iron-bound panel on the right gives its kit, passive, ability and fee, then Switch Class. Same
	/// rules and fee as before (LegacyPlayer.ChangeClass).
	/// </summary>
	public class RetrainUI : UIState
	{
		private const int PanelW = 340;
		private RetrainWall root;
		private UIList banners;
		private UIElement detail;
		private string selected;
		private bool needsRebuild;

		public override void OnInitialize()
		{
			root = new RetrainWall { HAlign = 0.5f, VAlign = 0.5f };
			root.Width.Set(0, 0.9f);
			root.MaxWidth.Set(980, 0);
			root.Height.Set(0, 0.86f);
			root.MaxHeight.Set(600, 0);
			Append(root);

			banners = new UIList { ListPadding = 12f, ManualSortMethod = _ => { } };
			banners.Left.Set(24, 0);
			banners.Top.Set(78, 0);
			banners.Width.Set(-24 - PanelW - 44, 1f);
			banners.Height.Set(-78 - 18, 1f);
			root.Append(banners);
			var bar = new RoyalScrollbar(banners) {
				Track = new Color(16, 15, 15), Handle = Tavern.Iron, HandleHot = Tavern.IronLight, Shine = Tavern.IronLight * 0.4f,
			};
			bar.Left.Set(-PanelW - 40, 1f);
			bar.Top.Set(82, 0);
			bar.Height.Set(-82 - 22, 1f);
			root.Append(bar);
			banners.SetScrollbar(bar);

			detail = new UIElement();
			detail.Left.Set(-PanelW - 18, 1f);
			detail.Top.Set(74, 0);
			detail.Width.Set(PanelW, 0);
			detail.Height.Set(-74 - 18, 1f);
			root.Append(detail);

			var close = new CloseX(() => ModContent.GetInstance<UISystem>().CloseAll());
			close.Width.Set(28, 0);
			close.Height.Set(28, 0);
			close.Left.Set(-46, 1f);
			close.Top.Set(18, 0);
			root.Append(close);
		}

		public void Rebuild()
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			List<ClassKit> kits = lp.ClassChangeOptions();
			if (kits.All(k => k.Key != selected))
				selected = kits.FirstOrDefault()?.Key;

			banners.Clear();
			const int perRow = 4;
			for (int i = 0; i < kits.Count; i += perRow) {
				var row = new UIElement();
				row.Width.Set(0, 1f);
				row.Height.Set(196, 0);
				for (int j = 0; j < perRow && i + j < kits.Count; j++) {
					ClassKit kit = kits[i + j];
					var banner = new ClassBanner(kit, () => selected == kit.Key, () => {
						selected = kit.Key;
						needsRebuild = true;
						SoundEngine.PlaySound(SoundID.MenuTick);
					});
					banner.Left.Set(0, j / (float)perRow);
					banner.Width.Set(-12, 1f / perRow);
					banner.Height.Set(196, 0);
					row.Append(banner);
				}
				banners.Add(row);
			}

			detail.RemoveAllChildren();
			ClassKit chosen = ClassKits.Get(selected ?? "");
			if (chosen != null) {
				var panel = new RetrainDetail(chosen);
				panel.Width.Set(0, 1f);
				panel.Height.Set(0, 1f);
				detail.Append(panel);

				// The kit's armour, accessories and weapon in plain iron slots; hover for each one's tooltip.
				var items = chosen.Armor.Where(a => a > 0).Concat(chosen.Accessories).Append(chosen.Weapon).Where(t => t > 0).Take(7).ToList();
				for (int i = 0; i < items.Count; i++) {
					var slot = new IronSlot(new Item(items[i]));
					slot.Width.Set(38, 0);
					slot.Height.Set(38, 0);
					slot.Left.Set(18 + i * 43, 0);
					slot.Top.Set(RetrainDetail.KitTop, 0);
					panel.Append(slot);
				}

				long fee = LegacyPlayer.ClassChangeFee(chosen);
				var change = new IronButton(Loc.T("SWITCH CLASS"), () => {
					if (Main.LocalPlayer.GetModPlayer<LegacyPlayer>().ChangeClass(chosen)) {
						SoundEngine.PlaySound(SoundID.Item37); // the anvil's ring
						ModContent.GetInstance<UISystem>().CloseAll();
					}
				}) { Enabled = Main.LocalPlayer.CanAfford(fee) && lp.BloodlineBlocked() == null, Accent = ClassDefs.Get(chosen.Path).Color };
				change.Left.Set(16, 0);
				change.Width.Set(-32, 1f);
				change.Height.Set(40, 0);
				change.Top.Set(-56, 1f);
				panel.Append(change);
			}
			Recalculate();
		}

		public override void Update(GameTime gameTime)
		{
			if (needsRebuild) {
				needsRebuild = false;
				Rebuild();
			}
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}
	}

	/// <summary>Shared look: rough dungeon stone and riveted iron.</summary>
	public static class Dungeon
	{
		public static readonly Color Bone = new(214, 204, 184);
		public static readonly Color Ash = new(150, 144, 136);
		public static readonly Color Mortar = new(10, 9, 9);
		public static readonly Color Gold = new(236, 196, 92);
		public static readonly Color Poor = new(230, 96, 84);

		private static int Hash(int a, int b) => (int)((uint)(a * 73856093 ^ b * 19349663) % 1000u);

		/// <summary>A wall of dark, uneven stone blocks in staggered courses.</summary>
		public static void Stone(SpriteBatch sb, Rectangle r, int brickW = 70, int brickH = 30)
		{
			D.Rect(sb, r, Mortar);
			for (int row = 0, y = r.Y; y < r.Bottom; row++, y += brickH) {
				int offset = row % 2 == 0 ? 0 : -brickW / 2;
				for (int col = 0, x = r.X + offset; x < r.Right; col++, x += brickW) {
					int x0 = Math.Max(x + 2, r.X), x1 = Math.Min(x + brickW - 1, r.Right);
					int y0 = y + 2, y1 = Math.Min(y + brickH - 1, r.Bottom);
					if (x1 <= x0 || y1 <= y0)
						continue;
					int h = Hash(row, col);
					int g = 30 + h % 12;
					var face = new Color(g + 2, g, g - 2);
					D.Rect(sb, new Rectangle(x0, y0, x1 - x0, y1 - y0), face);
					D.Rect(sb, new Rectangle(x0, y0, x1 - x0, 1), Color.White * 0.05f); // a worn top edge
					D.Rect(sb, new Rectangle(x0, y1 - 2, x1 - x0, 2), Color.Black * 0.25f);
					if (h % 7 == 0) // a crack here and there
						D.Line(sb, new Vector2(x0 + h % 30 + 6, y0 + 3), new Vector2(x0 + h % 30 + 16, y1 - 5), Color.Black * 0.35f, 1f);
				}
			}
		}

		/// <summary>An iron band round a rectangle, riveted at the corners.</summary>
		public static void IronFrame(SpriteBatch sb, Rectangle r, int t = 4)
		{
			var outer = new Rectangle(r.X - t, r.Y - t, r.Width + 2 * t, r.Height + 2 * t);
			D.Border(sb, outer, new Color(46, 46, 50), t);
			D.Border(sb, outer, Color.Black * 0.8f, 1);
			D.Rect(sb, new Rectangle(outer.X + 1, outer.Y + 1, outer.Width - 2, 1), Tavern.IronLight * 0.35f);
			D.Border(sb, r, Color.Black * 0.7f, 1);
			foreach (var c in new[] { new Vector2(r.X - t / 2f, r.Y - t / 2f), new Vector2(r.Right + t / 2f, r.Y - t / 2f),
				new Vector2(r.X - t / 2f, r.Bottom + t / 2f), new Vector2(r.Right + t / 2f, r.Bottom + t / 2f) })
				Tavern.Nail(sb, c, 5f);
		}

		/// <summary>A small heading: bone-coloured caps with a scratched rule after it. Returns the height it takes.</summary>
		public static float Heading(SpriteBatch sb, string text, Vector2 at, float width)
		{
			Royal.Text(sb, text, at, Bone, 0.66f, 0f, width);
			float w = Math.Min(Royal.Measure(text, 0.66f).X, width);
			if (width - w - 8 > 4)
				D.Rect(sb, new Rectangle((int)(at.X + w + 8), (int)at.Y + 9, (int)(width - w - 8), 1), Ash * 0.4f);
			return 20f;
		}
	}

	/// <summary>The wall: stone in an iron frame, a heavy lintel with the title across it.</summary>
	public class RetrainWall : UIElement
	{
		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			D.Rect(sb, new Rectangle(r.X + 8, r.Y + 10, r.Width, r.Height), Color.Black * 0.6f);
			Dungeon.Stone(sb, r);
			// Darker towards the floor.
			Royal.VGradient(sb, new Rectangle(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2), Color.Transparent, Color.Black * 0.55f, 10);

			// The lintel: a long dark beam across the top.
			var lintel = new Rectangle(r.X, r.Y, r.Width, 60);
			D.Rect(sb, lintel, new Color(22, 20, 20));
			D.Rect(sb, new Rectangle(lintel.X, lintel.Bottom - 3, lintel.Width, 3), Color.Black * 0.8f);
			D.Rect(sb, new Rectangle(lintel.X, lintel.Bottom, lintel.Width, 6), Color.Black * 0.35f);
			Royal.Text(sb, Loc.T("CLASS CHANGER"), new Vector2(r.Center.X, r.Y + 13), Dungeon.Bone, 0.62f, 0.5f, r.Width * 0.5f, big: true);

			Dungeon.IronFrame(sb, r, 5);
		}
	}

	/// <summary>
	/// One class as a plain cloth banner in its path's colour: an iron rod, a solid cloth with a swallowtail cut, the
	/// class's chest piece on it, then its name and fee beneath. The chosen banner is brighter, edged in bone and hangs
	/// a little lower.
	/// </summary>
	public class ClassBanner : UIElement
	{
		private readonly ClassKit kit;
		private readonly Func<bool> selected;

		public ClassBanner(ClassKit kit, Func<bool> selected, Action onPick)
		{
			this.kit = kit;
			this.selected = selected;
			OnLeftClick += (_, _) => onPick();
			OnMouseOver += (_, _) => SoundEngine.PlaySound(SoundID.MenuTick);
		}

		private const int Tail = 22;

		/// <summary>The banner's silhouette: <paramref name="body"/> with the swallowtail hanging below it.</summary>
		private static void Cloth(SpriteBatch sb, Rectangle body, Color color)
		{
			D.Rect(sb, body, color);
			for (int y = 0; y < Tail; y++) {
				int side = body.Width / 2 - (int)(body.Width / 2f * (y + 1) / Tail);
				if (side <= 0)
					break;
				D.Rect(sb, new Rectangle(body.X, body.Bottom + y, side, 1), color);
				D.Rect(sb, new Rectangle(body.Right - side, body.Bottom + y, side, 1), color);
			}
		}

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool sel = selected(), hover = IsMouseHovering;
			ClassInfo info = ClassDefs.Get(kit.Path);
			Color hue = kit.Path == HeirClass.Empress ? Main.DiscoColor : info.Color;
			Color cloth = Color.Lerp(hue, Color.Black, sel ? 0.25f : hover ? 0.35f : 0.48f);
			int drop = sel ? 5 : 0;

			int clothW = r.Width - 28;
			var body = new Rectangle(r.X + 14, r.Y + 14 + drop, clothW, r.Height - 14 - Tail - 50 - drop);

			// The selection traces the whole banner, swallowtail and all: the banner's silhouette drawn a few pixels
			// out in every direction under the cloth (bone when chosen, a fainter edge on hover).
			D.Rect(sb, new Rectangle(body.X + 5, body.Y + 5, body.Width, body.Height), Color.Black * 0.35f);
			if (sel || hover) {
				int o = sel ? 3 : 2;
				Color edge = sel ? Dungeon.Bone : Dungeon.Bone * 0.45f;
				foreach (var d in new[] { new Point(-o, 0), new Point(o, 0), new Point(0, -o), new Point(0, o),
					new Point(-o, -o), new Point(o, -o), new Point(-o, o), new Point(o, o) })
					Cloth(sb, new Rectangle(body.X + d.X, body.Y + d.Y, body.Width, body.Height), edge);
			}
			// Cloth: a solid body, then the swallowtail (a V cut up into the middle of the bottom edge).
			Cloth(sb, body, cloth);
			// Stitched hems down the sides.
			Color hem = Color.Lerp(cloth, Color.Black, 0.35f);
			D.Rect(sb, new Rectangle(body.X + 4, body.Y + 4, 1, body.Height - 4), hem);
			D.Rect(sb, new Rectangle(body.Right - 5, body.Y + 4, 1, body.Height - 4), hem);

			// The iron rod it hangs from, with end caps.
			var rod = new Rectangle(r.X + 6, body.Y - 6, r.Width - 12, 5);
			D.Rect(sb, rod, new Color(40, 40, 44));
			D.Rect(sb, new Rectangle(rod.X, rod.Y, rod.Width, 1), Tavern.IronLight * 0.5f);
			D.Rect(sb, new Rectangle(rod.X - 2, rod.Y - 2, 5, 9), Tavern.Iron);
			D.Rect(sb, new Rectangle(rod.Right - 3, rod.Y - 2, 5, 9), Tavern.Iron);

			// The class's chest piece (or weapon), straight on the cloth.
			int icon = kit.Armor[1] > 0 ? kit.Armor[1] : kit.Weapon;
			Royal.DrawItem(sb, icon, body.Center.ToVector2(), 40, Color.White);

			// Name and fee, below.
			int textY = r.Bottom - 44;
			Royal.Text(sb, kit.Name, new Vector2(r.Center.X, textY), sel || hover ? Color.White : Dungeon.Bone, 0.8f, 0.5f, r.Width - 8);
			long fee = LegacyPlayer.ClassChangeFee(kit);
			Royal.Text(sb, Coins.FormatPlain(fee), new Vector2(r.Center.X, textY + 22), Main.LocalPlayer.CanAfford(fee) ? Dungeon.Gold : Dungeon.Poor, 0.68f, 0.5f, r.Width - 8);
		}
	}

	/// <summary>
	/// A heavy iron plate for a button: dark riveted metal with a worn top edge and a strip of <see cref="Accent"/>
	/// beneath the lettering. Pressing sinks it a pixel; disabled, it's dull and the lettering greyed.
	/// </summary>
	public class IronButton : UIElement
	{
		private readonly string textRaw;
		/// <summary>1.3.4: read in the current language each time (labels made while the mod loads, or before a language change).</summary>
		private string text => Loc.T(textRaw);
		private readonly Action onClick;
		public bool Enabled = true;
		public Color Accent = Dungeon.Bone;

		public IronButton(string text, Action onClick)
		{
			this.textRaw = text;
			this.onClick = onClick;
			OnLeftClick += (_, _) => {
				if (Enabled)
					this.onClick();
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
			bool down = hover && Main.mouseLeft;
			if (down)
				r.Y += 1;
			D.Rect(sb, new Rectangle(r.X + 3, r.Y + 4, r.Width, r.Height), Color.Black * 0.5f);
			Color plate = !Enabled ? new Color(34, 33, 33) : hover ? new Color(66, 64, 66) : new Color(50, 49, 52);
			D.Rect(sb, r, plate);
			D.Rect(sb, new Rectangle(r.X, r.Y, r.Width, 2), Color.White * (Enabled ? 0.12f : 0.05f)); // the worn top edge
			D.Rect(sb, new Rectangle(r.X, r.Bottom - 3, r.Width, 3), Color.Black * 0.35f);
			D.Border(sb, r, Color.Black * 0.85f, 2);
			// Rivets in the corners and a strip of the class's colour under the lettering.
			foreach (var p in new[] { new Vector2(r.X + 9, r.Y + 9), new Vector2(r.Right - 9, r.Y + 9), new Vector2(r.X + 9, r.Bottom - 9), new Vector2(r.Right - 9, r.Bottom - 9) })
				Tavern.Nail(sb, p, 4f);
			float tw = Royal.Measure(text, 0.9f).X;
			if (Enabled)
				D.Rect(sb, new Rectangle((int)(r.Center.X - tw / 2), r.Bottom - 10, (int)tw, 2), Accent * (hover ? 0.95f : 0.6f));
			Royal.Text(sb, text, new Vector2(r.Center.X, r.Y + r.Height / 2f - 11), !Enabled ? new Color(110, 106, 100) : hover ? Color.White : Dungeon.Bone, 0.9f, 0.5f, r.Width - 40);
		}
	}

	/// <summary>A plain iron-rimmed item slot; hover for the item's tooltip.</summary>
	public class IronSlot : UIElement
	{
		private readonly Item item;
		public IronSlot(Item item) => this.item = item;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			bool hover = IsMouseHovering;
			D.Rect(sb, r, hover ? new Color(38, 36, 36) : new Color(18, 17, 17));
			D.Border(sb, r, hover ? Tavern.IronLight : Tavern.Iron, 1);
			D.Rect(sb, new Rectangle(r.X + 1, r.Bottom - 2, r.Width - 2, 1), Color.Black * 0.6f);
			ItemSlot.DrawItemIcon(item, ItemSlot.Context.InventoryItem, sb, r.Center.ToVector2(), 1f, r.Width * 0.78f, Color.White);
			if (hover) {
				Main.HoverItem = item.Clone();
				Main.hoverItemName = item.Name;
				Main.LocalPlayer.mouseInterface = true;
			}
		}
	}

	/// <summary>The chosen class in full, on an iron-bound slab: name, path, kit (slots added by RetrainUI), passive, ability, weapons and fee.</summary>
	public class RetrainDetail : UIElement
	{
		public const int KitTop = 100;
		private readonly ClassKit kit;
		public RetrainDetail(ClassKit kit) => this.kit = kit;

		protected override void DrawSelf(SpriteBatch sb)
		{
			Rectangle r = GetDimensions().ToRectangle();
			ClassInfo info = ClassDefs.Get(kit.Path);
			SecretClass secret = SecretClasses.For(kit.Path);
			Color hue = kit.Path == HeirClass.Empress ? Main.DiscoColor : info.Color;

			D.Rect(sb, new Rectangle(r.X + 6, r.Y + 8, r.Width, r.Height), Color.Black * 0.5f);
			D.Rect(sb, r, new Color(20, 19, 19));
			D.Rect(sb, new Rectangle(r.X, r.Y, r.Width, 5), Color.Lerp(hue, Color.Black, 0.3f)); // the class's colour, a strip along the top
			Dungeon.IronFrame(sb, r, 3);

			float x = r.X + 18, w = r.Width - 36;
			Royal.Text(sb, kit.Name.ToUpperInvariant(), new Vector2(x, r.Y + 20), Color.Lerp(hue, Color.White, 0.25f), 0.48f, 0f, w, big: true);
			Royal.Text(sb, secret != null ? Loc.T("{0} path  -  secret class", info.Name) : Loc.T("{0} path  -  tier {1}", info.Name, kit.Tier), new Vector2(x, r.Y + 56), Dungeon.Ash, 0.72f);

			Dungeon.Heading(sb, Loc.T("KIT"), new Vector2(x, r.Y + KitTop - 22), w);

			float y = r.Y + KitTop + 52;
			void Section(string title, string body, Color bodyColor)
			{
				y += Dungeon.Heading(sb, title, new Vector2(x, y), w);
				foreach (string line in UIFactory.Wrap(body, (int)(w / 0.74f)).Split('\n')) {
					Royal.Text(sb, line, new Vector2(x, y), bodyColor, 0.74f);
					y += 18;
				}
				y += 10;
			}
			Section(Loc.T("PASSIVE"), info.Passive, Color.White * 0.9f);
			Section(Loc.T("ABILITY [{0}]  {1}", KeybindSystem.KeyName(KeybindSystem.Ability), info.AbilityName.ToUpperInvariant()), info.AbilityDescription, new Color(190, 215, 240));
			Section(Loc.T("STARTS WITH"), string.Join(" / ", ClassKits.VariantsOf(kit).Select(v => Lang.GetItemNameValue(v.Weapon))), Color.White * 0.85f);

			// The fee, just above the button.
			long fee = LegacyPlayer.ClassChangeFee(kit);
			bool afford = Main.LocalPlayer.CanAfford(fee);
			float fy = r.Bottom - 100;
			D.Rect(sb, new Rectangle((int)x, (int)fy - 6, (int)w, 1), Dungeon.Ash * 0.35f);
			Royal.Text(sb, Loc.T("FEE"), new Vector2(x, fy + 2), Dungeon.Bone, 0.7f);
			string amount = Coins.FormatPlain(fee);
			float aw = Royal.Measure(amount, 0.84f).X;
			Royal.DrawItem(sb, ItemID.GoldCoin, new Vector2(x + w - aw - 14, fy + 11), 18, Color.White);
			Royal.Text(sb, amount, new Vector2(x + w, fy), afford ? Dungeon.Gold : Dungeon.Poor, 0.84f, 1f);
			Royal.Text(sb, Loc.T("Keeps your name, traits and generation."), new Vector2(x, fy + 24), Dungeon.Ash * 0.9f, 0.64f, 0f, w);
		}
	}
}
