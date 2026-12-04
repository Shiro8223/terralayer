using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terralayer.Common.Depths;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace Terralayer.UI
{
	/// <summary>
	/// The map's art: a living background for each floor (stone halls, jungle, cinders, prism sky, drowned temple),
	/// rooms drawn as mosaics of the block they're built from with an icon for what's inside, and glowing rifts between
	/// them. Everything is drawn in code and animated from the clock (no particle state to keep).
	/// </summary>
	public static class MapArt
	{
		public record Theme(string Name, Color Top, Color Bottom, Color Accent, Color Rift);

		public static Theme For(int floor) => floor switch {
			1 => new("halls", new Color(36, 40, 52), new Color(10, 11, 16), new Color(176, 194, 214), new Color(150, 170, 220)),
			2 => new("verdant", new Color(18, 44, 26), new Color(4, 14, 8), new Color(140, 232, 120), new Color(170, 255, 140)),
			3 => new("cinder", new Color(46, 12, 8), new Color(10, 2, 2), new Color(255, 130, 60), new Color(255, 120, 50)),
			4 => new("prism", new Color(28, 20, 60), new Color(6, 8, 26), new Color(190, 170, 255), new Color(140, 230, 255)),
			5 => new("temple", new Color(14, 38, 36), new Color(4, 12, 12), new Color(232, 176, 80), new Color(110, 230, 210)),
			_ => new("home", new Color(40, 30, 22), new Color(12, 8, 6), new Color(236, 200, 140), new Color(255, 210, 140)),
		};

		private static float Hash(int i, int salt) => (float)((Math.Sin(i * 12.9898 + salt * 78.233) * 43758.5453) % 1 + 1) % 1;

		private static void R(SpriteBatch sb, Rectangle r, Color c) => Draw.Rect(sb, r, c);

		private static void Glow(SpriteBatch sb, Vector2 at, float size, Color c, float strength)
		{
			c.A = 0;
			Texture2D g = GenTextures.Glow;
			sb.Draw(g, at, null, c * strength, 0f, g.Size() / 2f, size / g.Width, SpriteEffects.None, 0f);
		}

		// ------------------------------------------------------------------ backgrounds

		/// <summary>1.3.4: while set, the art is drawn still (the Cartographer's charts don't move).</summary>
		public static bool Still;

		private static float Time => Still ? 0f : Main.GlobalTimeWrappedHourly;

		/// <summary>Fills <paramref name="r"/> with the floor's backdrop.</summary>
		public static void Background(SpriteBatch sb, Rectangle r, int floor)
		{
			Theme th = For(floor);
			Royal.VGradient(sb, r, th.Top, th.Bottom, 20);
			float t = Time;
			switch (floor) {
				case 1: Halls(sb, r, t); break;
				case 2: Verdant(sb, r, t); break;
				case 3: Cinder(sb, r, t); break;
				case 4: Prism(sb, r, t); break;
				case 5: Temple(sb, r, t); break;
				default: Home(sb, r, t); break;
			}
			sb.Draw(GenTextures.Vignette, r, Color.Black * 0.55f);
		}

		private static void Halls(SpriteBatch sb, Rectangle r, float t)
		{
			// Faint stone brickwork, cobwebs in the top corners, dust drifting down.
			for (int y = r.Y, row = 0; y < r.Bottom; y += 26, row++) {
				R(sb, new Rectangle(r.X, y, r.Width, 1), Color.Black * 0.25f);
				for (int x = r.X + (row % 2 == 0 ? 0 : 30); x < r.Right; x += 60)
					R(sb, new Rectangle(x, y, 1, 26), Color.Black * 0.2f);
			}
			foreach (bool right in new[] { false, true }) {
				var c = new Vector2(right ? r.Right : r.X, r.Y);
				for (int i = 0; i < 6; i++) {
					float a = MathHelper.PiOver2 * (i + 0.5f) / 6f;
					var dir = new Vector2(right ? -(float)Math.Cos(a) : (float)Math.Cos(a), (float)Math.Sin(a));
					Draw.Line(sb, c, c + dir * 110, Color.White * 0.08f, 1f);
				}
				for (int k = 1; k <= 4; k++)
					for (int i = 0; i < 5; i++) {
						float a0 = MathHelper.PiOver2 * (i + 0.5f) / 6f, a1 = MathHelper.PiOver2 * (i + 1.5f) / 6f;
						Vector2 p0 = c + new Vector2(right ? -(float)Math.Cos(a0) : (float)Math.Cos(a0), (float)Math.Sin(a0)) * 24 * k;
						Vector2 p1 = c + new Vector2(right ? -(float)Math.Cos(a1) : (float)Math.Cos(a1), (float)Math.Sin(a1)) * 24 * k;
						Draw.Line(sb, p0, p1, Color.White * 0.06f, 1f);
					}
			}
			for (int i = 0; i < 40; i++) {
				float x = r.X + Hash(i, 1) * r.Width + (float)Math.Sin(t * 0.5f + i) * 10;
				float y = r.Y + (Hash(i, 2) * r.Height + t * (8 + 10 * Hash(i, 3))) % r.Height;
				Glow(sb, new Vector2(x, y), 6, new Color(200, 210, 230), 0.25f);
			}
		}

		private static void Verdant(SpriteBatch sb, Rectangle r, float t)
		{
			// Vines hanging from the top with leaves, and fireflies blinking among them.
			for (int v = 0; v * 64 < r.Width + 64; v++) {
				float x0 = r.X + v * 64 + Hash(v, 4) * 40;
				float len = 60 + Hash(v, 5) * r.Height * 0.45f;
				Vector2 prev = new(x0, r.Y);
				for (float y = 8; y < len; y += 8) {
					var p = new Vector2(x0 + (float)Math.Sin(y * 0.05f + t * 0.8f + v) * 6 * (y / len), r.Y + y);
					Draw.Line(sb, prev, p, new Color(40, 90, 40) * 0.8f, 2f);
					if ((int)(y / 8) % 3 == 0)
						Royal.Diamond(sb, p + new Vector2((int)(y / 8) % 2 == 0 ? 4 : -4, 0), 5f, new Color(60, 140, 60) * 0.8f);
					prev = p;
				}
			}
			for (int i = 0; i < 34; i++) {
				float x = r.X + (Hash(i, 6) * r.Width + (float)Math.Sin(t * 0.4f + i * 2) * 30);
				float y = r.Y + (Hash(i, 7) * r.Height + (float)Math.Cos(t * 0.3f + i) * 20);
				float blink = Math.Max(0f, (float)Math.Sin(t * (1.5f + Hash(i, 8)) + i * 3));
				Glow(sb, new Vector2(x, y), 22, new Color(200, 255, 120), 0.5f * blink);
				Glow(sb, new Vector2(x, y), 5, Color.White, 0.8f * blink);
			}
		}

		private static void Cinder(SpriteBatch sb, Rectangle r, float t)
		{
			// Lava along the bottom with a rolling surface, its glow, cracks of fire and embers rising.
			int lavaH = r.Height / 7;
			Glow(sb, new Vector2(r.Center.X, r.Bottom), r.Width * 1.4f, new Color(255, 80, 20), 0.55f);
			for (int x = r.X; x < r.Right; x += 4) {
				float surf = r.Bottom - lavaH + (float)Math.Sin(x * 0.03f + t * 1.5f) * 4 + (float)Math.Sin(x * 0.011f - t) * 3;
				R(sb, new Rectangle(x, (int)surf, 4, r.Bottom - (int)surf), new Color(200, 60, 16) * 0.75f);
				R(sb, new Rectangle(x, (int)surf, 4, 2), new Color(255, 200, 90) * 0.9f);
			}
			for (int i = 0; i < 7; i++) {
				var a = new Vector2(r.X + Hash(i, 9) * r.Width, r.Y + Hash(i, 10) * r.Height * 0.7f);
				Vector2 p = a;
				for (int k = 0; k < 4; k++) {
					Vector2 n = p + new Vector2((Hash(i * 7 + k, 11) - 0.5f) * 50, 14 + Hash(i * 7 + k, 12) * 20);
					Draw.Line(sb, p, n, new Color(255, 90, 30) * 0.25f, 2f);
					p = n;
				}
			}
			for (int i = 0; i < 60; i++) {
				float speed = 20 + 30 * Hash(i, 13);
				float y = r.Bottom - (Hash(i, 14) * r.Height + t * speed) % r.Height;
				float x = r.X + Hash(i, 15) * r.Width + (float)Math.Sin(t + i) * 8;
				float life = (r.Bottom - y) / r.Height;
				Glow(sb, new Vector2(x, y), 10, new Color(255, 140, 40), 0.8f * (1f - life));
			}
		}

		private static void Prism(SpriteBatch sb, Rectangle r, float t)
		{
			// Stars, a slow aurora, crystal shards drifting.
			for (int i = 0; i < 120; i++) {
				float tw = 0.4f + 0.6f * Math.Abs((float)Math.Sin(t * (0.8f + Hash(i, 16)) + i));
				var p = new Vector2(r.X + Hash(i, 17) * r.Width, r.Y + Hash(i, 18) * r.Height);
				R(sb, new Rectangle((int)p.X, (int)p.Y, Hash(i, 19) > 0.85f ? 2 : 1, Hash(i, 19) > 0.85f ? 2 : 1), Color.White * (0.6f * tw));
			}
			for (int b = 0; b < 3; b++)
				for (int x = r.X; x < r.Right; x += 24) {
					float y = r.Y + r.Height * (0.25f + 0.1f * b) + (float)Math.Sin(x * 0.006f + t * 0.3f + b * 2) * 30;
					Color c = Main.hslToRgb((0.45f + 0.1f * b + x * 0.0003f + t * 0.02f) % 1f, 0.8f, 0.6f);
					Glow(sb, new Vector2(x, y), 70, c, 0.07f);
				}
			for (int i = 0; i < 18; i++) {
				float x = r.X + (Hash(i, 20) * r.Width + t * (6 + 8 * Hash(i, 21))) % r.Width;
				float y = r.Y + Hash(i, 22) * r.Height + (float)Math.Sin(t * 0.7f + i) * 12;
				Color c = i % 2 == 0 ? new Color(140, 230, 255) : new Color(255, 170, 235);
				Glow(sb, new Vector2(x, y), 26, c, 0.25f);
				Royal.Diamond(sb, new Vector2(x, y), 6 + 4 * Hash(i, 23), c * 0.7f);
			}
		}

		private static void Temple(SpriteBatch sb, Rectangle r, float t)
		{
			// Sunlight rippling through water, carved glyph bands, bubbles rising.
			for (int i = 0; i < 26; i++) {
				float x = r.X + Hash(i, 24) * r.Width + (float)Math.Sin(t * 0.6f + i) * 40;
				float y = r.Y + Hash(i, 25) * r.Height + (float)Math.Cos(t * 0.5f + i * 2) * 30;
				Glow(sb, new Vector2(x, y), 120 + 60 * Hash(i, 26), new Color(90, 220, 200), 0.08f);
			}
			foreach (float fy in new[] { 0.18f, 0.82f }) {
				int y = r.Y + (int)(r.Height * fy);
				R(sb, new Rectangle(r.X, y - 9, r.Width, 18), new Color(232, 176, 80) * 0.05f);
				for (int x = r.X; x < r.Right; x += 18) {
					Draw.Line(sb, new Vector2(x, y + 6), new Vector2(x + 9, y - 6), new Color(232, 176, 80) * 0.15f, 2f);
					Draw.Line(sb, new Vector2(x + 9, y - 6), new Vector2(x + 18, y + 6), new Color(232, 176, 80) * 0.15f, 2f);
				}
			}
			for (int i = 0; i < 36; i++) {
				float speed = 14 + 20 * Hash(i, 27);
				float y = r.Bottom - (Hash(i, 28) * r.Height + t * speed) % r.Height;
				float x = r.X + Hash(i, 29) * r.Width + (float)Math.Sin(t * 2 + i) * 5;
				float s = 3 + 4 * Hash(i, 30);
				Draw.Border(sb, new Rectangle((int)(x - s), (int)(y - s), (int)(2 * s), (int)(2 * s)), new Color(200, 255, 245) * 0.25f, 1);
			}
		}

		private static void Home(SpriteBatch sb, Rectangle r, float t)
		{
			Glow(sb, new Vector2(r.Center.X, r.Y + r.Height * 0.3f), r.Width, new Color(255, 190, 110), 0.15f);
			for (int i = 0; i < 30; i++) {
				float x = r.X + Hash(i, 31) * r.Width;
				float y = r.Bottom - (Hash(i, 32) * r.Height + t * 12) % r.Height;
				Glow(sb, new Vector2(x, y), 8, new Color(255, 200, 120), 0.3f);
			}
		}

		// ------------------------------------------------------------------ rooms

		/// <summary>The block a room is built from, for its mosaic.</summary>
		public static ushort TileFor(RoomPlan r, FloorInfo f) => r.Arch switch {
			Archetype.GraniteCave or Archetype.GraniteGrotto => TileID.Granite,
			Archetype.MarbleCave or Archetype.HopliteBarracks => TileID.Marble,
			Archetype.IceCave => TileID.IceBlock,
			Archetype.DesertCave => TileID.Sandstone,
			Archetype.MushroomCave => TileID.MushroomGrass,
			Archetype.CrystalCave => TileID.CrystalBlock,
			Archetype.Hive => TileID.Hive,
			Archetype.Ossuary => TileID.BoneBlock,
			Archetype.Library or Archetype.Workshop or Archetype.Merchant => TileID.WoodBlock,
			Archetype.LihzahrdSanctum => TileID.LihzahrdBrick,
			Archetype.SlimePit => TileID.SlimeBlock,
			Archetype.UnicornMeadow => TileID.Pearlstone,
			Archetype.ImpDen => TileID.Hellstone,
			Archetype.LavaForge => TileID.HellstoneBrick,
			Archetype.SkyGarden => TileID.Cloud,
			Archetype.Forge or Archetype.HellBridge => TileID.ObsidianBrick,
			Archetype.Start or Archetype.TrophyRoom or Archetype.Shrine or Archetype.Vault => TileID.GoldBrick,
			Archetype.Arena => f.ArenaFloor,
			Archetype.Cavern or Archetype.Shaft => f.Rock,
			_ => f.Brick,
		};

		/// <summary>A mosaic of the block's own texture filling <paramref name="rect"/>, shaded inward at the edges.</summary>
		public static void Mosaic(SpriteBatch sb, Rectangle rect, ushort tile, float brightness, int seed)
		{
			if (tile >= TextureAssets.Tile.Length)
				return;
			Main.instance.LoadTiles(tile);
			Texture2D tex = TextureAssets.Tile[tile].Value;
			int ts = rect.Height >= 34 ? 16 : rect.Height >= 18 ? 10 : 6;
			var tint = new Color(brightness, brightness, brightness);
			for (int y = rect.Y, j = 0; y < rect.Bottom; y += ts, j++)
				for (int x = rect.X, i = 0; x < rect.Right; x += ts, i++) {
					int w = Math.Min(ts, rect.Right - x), h = Math.Min(ts, rect.Bottom - y);
					int v = (int)(Hash(i * 31 + j * 17 + seed, 33) * 3);
					var src = new Rectangle(18 + 18 * v, 18, 16 * w / ts, 16 * h / ts);
					if (src.Right > tex.Width || src.Bottom > tex.Height)
						src = new Rectangle(18, 18, Math.Min(16, tex.Width - 18), Math.Min(16, tex.Height - 18));
					sb.Draw(tex, new Rectangle(x, y, w, h), src, tint);
				}
			for (int k = 0; k < 4; k++)
				Draw.Border(sb, new Rectangle(rect.X + k, rect.Y + k, rect.Width - 2 * k, rect.Height - 2 * k), Color.Black * (0.35f - 0.08f * k), 1);
		}

		/// <summary>An unexplored room: dark, with fog drifting through it.</summary>
		public static void Fog(SpriteBatch sb, Rectangle rect, int seed)
		{
			R(sb, rect, new Color(14, 14, 20) * 0.95f);
			float t = Time;
			for (int i = 0; i < 3; i++) {
				float x = rect.X + rect.Width * ((Hash(seed + i, 34) + t * 0.05f * (i + 1)) % 1f);
				Glow(sb, new Vector2(x, rect.Center.Y + (i - 1) * rect.Height * 0.25f), rect.Width * 0.9f, new Color(120, 120, 140), 0.12f);
			}
		}

		/// <summary>The item drawn on a room for what it holds (0 = nothing).</summary>
		public static int IconFor(RoomKind kind) => kind switch {
			RoomKind.Start => ItemID.Torch,
			RoomKind.Ambush => ItemID.BoneSword,
			RoomKind.Treasure => ItemID.GoldChest,
			RoomKind.Shrine => ItemID.LifeCrystal,
			RoomKind.Merchant => ItemID.GoldCoin,
			RoomKind.Forge => ItemID.MythrilAnvil,
			RoomKind.Boss => ItemID.Skull,
			_ => 0
		};

		public static void Icon(SpriteBatch sb, int item, Vector2 at, float size, Color glow)
		{
			if (item <= 0)
				return;
			Glow(sb, at, size * 2.2f, glow, 0.45f);
			Glow(sb, at, size * 1.3f, Color.Black, 0f);
			Royal.DrawItem(sb, item, at + new Vector2(1, 2), size, Color.Black * 0.6f);
			Royal.DrawItem(sb, item, at, size, Color.White);
		}

		/// <summary>A green tick.</summary>
		public static void Tick(SpriteBatch sb, Vector2 at, float size)
		{
			var c = new Color(130, 255, 150);
			Draw.Line(sb, at + new Vector2(-size * 0.5f, 0), at + new Vector2(-size * 0.1f, size * 0.4f), c, Math.Max(2f, size * 0.18f));
			Draw.Line(sb, at + new Vector2(-size * 0.1f, size * 0.4f), at + new Vector2(size * 0.55f, -size * 0.45f), c, Math.Max(2f, size * 0.18f));
		}

		// ------------------------------------------------------------------ rifts

		/// <summary>A rift between two rooms: a soft glow, a bright core, and sparks travelling along it.</summary>
		public static void Rift(SpriteBatch sb, Vector2 a, Vector2 b, Color c, bool big, int seed, bool faint)
		{
			float alpha = faint ? 0.35f : 1f;
			Color glow = c;
			glow.A = 0;
			Draw.Line(sb, a, b, glow * (0.25f * alpha), big ? 9f : 5f);
			Draw.Line(sb, a, b, c * (0.85f * alpha), big ? 2f : 1f);
			if (faint)
				return;
			float t = Time;
			int sparks = big ? 3 : 1;
			for (int i = 0; i < sparks; i++) {
				float f = (t * 0.35f + Hash(seed, 35) + i / (float)sparks) % 1f;
				Vector2 p = Vector2.Lerp(a, b, f);
				Glow(sb, p, big ? 18 : 10, c, 0.9f);
				Glow(sb, p, big ? 6 : 4, Color.White, 0.9f);
			}
		}
	}
}
