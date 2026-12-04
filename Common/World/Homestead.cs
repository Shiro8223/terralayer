using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Tile_Entities;
using Terraria.ID;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.World
{
	/// <summary>
	/// Fixtures on the homestead beyond the buildings: training dummies at spawn, the credit sign and the hidden Moon
	/// Lord arena high above the valley. (1.3: the Shrine of Guardians is gone; trophies hang in floor 1's Trophy Room.)
	/// </summary>
	public static class Homestead
	{
		/// <summary>Every guardian (and the Moon Lord), with the Master Mode relic of the old Shrine of Guardians.</summary>
		public static readonly (int boss, int relic, string name)[] Relics = {
			(NPCID.KingSlime, ItemID.KingSlimeMasterTrophy, Loc.N("King Slime")),
			(NPCID.EyeofCthulhu, ItemID.EyeofCthulhuMasterTrophy, Loc.N("Eye of Cthulhu")),
			(NPCID.QueenBee, ItemID.QueenBeeMasterTrophy, Loc.N("Queen Bee")),
			(NPCID.Deerclops, ItemID.DeerclopsMasterTrophy, Loc.N("Deerclops")),
			(NPCID.SkeletronHead, ItemID.SkeletronMasterTrophy, Loc.N("Skeletron")),
			(NPCID.WallofFlesh, ItemID.WallofFleshMasterTrophy, Loc.N("Wall of Flesh")),
			(NPCID.MoonLordCore, ItemID.MoonLordMasterTrophy, Loc.N("Moon Lord")),
			(NPCID.TheDestroyer, ItemID.DestroyerMasterTrophy, Loc.N("The Destroyer")),
			(NPCID.SkeletronPrime, ItemID.SkeletronPrimeMasterTrophy, Loc.N("Skeletron Prime")),
			(NPCID.Retinazer, ItemID.TwinsMasterTrophy, Loc.N("The Twins")),
			(NPCID.QueenSlimeBoss, ItemID.QueenSlimeMasterTrophy, Loc.N("Queen Slime")),
			(NPCID.Plantera, ItemID.PlanteraMasterTrophy, Loc.N("Plantera")),
			(NPCID.Golem, ItemID.GolemMasterTrophy, Loc.N("Golem")),
			(NPCID.HallowBoss, ItemID.FairyQueenMasterTrophy, Loc.N("Empress of Light")),
		};

		public static int GuardianCount => Relics.Length - 1; // everyone but the Moon Lord

		/// <summary>
		/// The Shrine of Guardians floats over the spawn point: two marble tiers of seven relics each, the lower one
		/// 15 tiles above the plaza, reached by a ladder of platforms on its left. It sits between the Founder's Hall and
		/// the Gatehouse roofs.
		/// </summary>
		public const int ShrineHalfWidth = 15;
		public const int TierA = 15;   // lower tier floor: tiles above the ground
		public const int TierB = 25;   // upper tier floor

		public static int ShrineLeft(TerralayerWorld w) => w.LobbyCenterX - ShrineHalfWidth;

		public static int ShrineRight(TerralayerWorld w) => w.LobbyCenterX + ShrineHalfWidth;

		/// <summary>Everything the floating shrine and its ladder occupy.</summary>
		public static Rectangle ShrineArea(TerralayerWorld w) => new(w.LobbyCenterX - 22, w.LobbyGroundY - TierB - 12, 2 * ShrineHalfWidth + 8, TierB + 1);

		public static int RelicX(TerralayerWorld w, int index) => w.LobbyCenterX - 12 + (index % 7) * 4;

		/// <summary>The floor row a relic stands on: the first seven on the lower tier, the rest on the upper.</summary>
		public static int RelicFloor(TerralayerWorld w, int index) => w.LobbyGroundY - (index < 7 ? TierA : TierB);

		public static Rectangle PortalArea(Point p) => new((p.X - 1) * 16, (p.Y - 4) * 16, 48, 64);

		public static bool IsRelicItem(int type) => Array.Exists(Relics, r => r.relic == type) || type == ItemID.DukeFishronMasterTrophy;

		/// <summary>
		/// 1.3: takes the floating Shrine of Guardians down (its two marble tiers, back walls, ladder, torches, banners,
		/// relics and Duke Fishron's pedestal). Its trophies now hang in floor 1's Trophy Room. Nothing drops.
		/// </summary>
		public static void RemoveShrine(TerralayerWorld w)
		{
			Gen.Run(() => {
				int g = w.LobbyGroundY;
				int left = ShrineLeft(w), right = ShrineRight(w), lx = left - 6;
				// From the ladder on the left to Duke Fishron's pedestal on the right, top tier to the plaza.
				var area = new Rectangle(lx - 1, g - TierB - 12, w.LobbyCenterX + 24 - (lx - 1), TierB + 12);
				for (int x = area.Left; x < area.Right; x++)
					for (int y = area.Top; y < area.Bottom; y++) {
						Tile t = Main.tile[x, y];
						if (t.HasTile) {
							ushort type = t.TileType;
							bool piece = type is TileID.MarbleBlock or TileID.Marble or TileID.MasterTrophyBase
								|| type == TileID.Platforms && x >= lx && x < lx + 6 && y >= g - TierB
								|| type == TileID.Torches && (x == left + 1 || x == right - 1) && (y == g - TierA - 6 || y == g - TierB - 6)
								|| type == TileID.Banners && (x == left + 1 || x == right - 1) && y >= g - TierA + 4 && y <= g - TierA + 6;
							if (piece)
								Gen.Air(x, y); // straight to air: breaking a relic would drop it
						}
						if (t.WallType is WallID.Marble or WallID.MarbleBlock)
							Gen.WallAt(x, y, 0);
					}
				Gen.FrameArea(area);
				Gen.Resync(area);
			});
		}

		/// <summary>Older worlds had the shrine 300 tiles east, on the ground: take it down (no items left behind).</summary>
		public static void RemoveOldShrine(TerralayerWorld w)
		{
			Gen.Run(() => {
				int g = w.LobbyGroundY;
				var old = new Rectangle(w.LobbyCenterX + 297, g - 24, 66, 25);
				for (int x = old.Left; x < old.Right; x++) {
					for (int y = old.Top; y < g; y++) {
						Tile t = Main.tile[x, y];
						if (t.HasTile)
							WorldGen.KillTile(x, y, noItem: true);
						t.ClearEverything();
					}
					Gen.Solid(x, g, TileID.Grass);
				}
				Gen.FrameArea(old);
				Gen.Resync(old);
			});
		}

		/// <summary>The rift to the hidden sea, on the plaza past the Gatehouse (bottom-center tile).</summary>
		public static Point SeaPortalPos(TerralayerWorld w) => new(w.LobbyCenterX + 60, w.LobbyGroundY);

		/// <summary>Two target dummies just east of spawn, for trying out gear.</summary>
		public static void PlaceDummies(TerralayerWorld w)
		{
			Gen.Run(() => {
				foreach (int x in new[] { w.LobbyCenterX + 17, w.LobbyCenterX + 21 }) {
					if (HasTileNear(x, w.LobbyGroundY - 1, TileID.TargetDummy))
						continue;
					for (int dx = 0; dx < 2; dx++)
						for (int y = w.LobbyGroundY - 3; y < w.LobbyGroundY; y++)
							Gen.Air(x + dx, y);
					if (!WorldGen.PlaceObject(x, w.LobbyGroundY - 1, TileID.TargetDummy, mute: true))
						continue;
					// The dummy needs its tile entity at its top-left tile.
					for (int ty = w.LobbyGroundY - 4; ty < w.LobbyGroundY; ty++) {
						for (int tx = x - 2; tx <= x + 2; tx++) {
							Tile t = Main.tile[tx, ty];
							if (t.HasTile && t.TileType == TileID.TargetDummy && t.TileFrameX % 36 == 0 && t.TileFrameY == 0) {
								TETrainingDummy.Place(tx, ty);
								ty = w.LobbyGroundY;
								break;
							}
						}
					}
				}
				Gen.Resync(new Rectangle(w.LobbyCenterX + 15, w.LobbyGroundY - 4, 10, 5));
			});
		}

		/// <summary>A wooden sign on the plaza crediting the mod's inspiration. Returns true once it stands.</summary>
		public static bool PlaceCreditSign(TerralayerWorld w)
		{
			bool placed = false;
			Gen.Run(() => {
				int x = w.LobbyCenterX + 8;
				int g = w.LobbyGroundY;
				for (int dx = 0; dx < 2; dx++) {
					Gen.Solid(x + dx, g, TileID.StoneSlab);
					for (int y = g - 2; y < g; y++)
						Gen.Air(x + dx, y);
				}
				Gen.FrameArea(new Rectangle(x - 1, g - 3, 4, 4));
				if (!Gen.PlaceOnFloor(x, g, TileID.Signs))
					return;
				for (int ty = g - 3; ty < g && !placed; ty++)
					for (int tx = x - 1; tx <= x + 2 && !placed; tx++) {
						Tile t = Main.tile[tx, ty];
						if (!t.HasTile || t.TileType != TileID.Signs)
							continue;
						int id = Sign.ReadSign(tx, ty, true);
						if (id >= 0) {
							Sign.TextSign(id, TerralayerWorld.CreditText);
							placed = true;
						}
					}
				Gen.Resync(new Rectangle(x - 1, g - 3, 4, 4));
			});
			return placed;
		}

		private static bool HasTileNear(int x, int y, int type)
		{
			for (int dx = -1; dx <= 2; dx++)
				for (int dy = -3; dy <= 0; dy++)
					if (Main.tile[x + dx, y + dy].HasTile && Main.tile[x + dx, y + dy].TileType == type)
						return true;
			return false;
		}

		/// <summary>
		/// Buildings without a resident must not count as housing, or vanilla keeps spawning (and announcing) townsfolk
		/// into them. Strip their tables and chairs.
		/// </summary>
		public static void RepairStructures(TerralayerWorld w)
		{
			Gen.Run(() => {
				for (int i = 0; i < Structures.All.Count; i++) {
					StructureDef d = Structures.All[i];
					if (d.Resident != null || !d.House || !w.HasBuilt(d.Key))
						continue;
					Rectangle area = Structures.Footprint(d, Structures.PlotCenter(i, w.LobbyCenterX), w.LobbyGroundY);
					for (int x = area.Left; x < area.Right; x++)
						for (int y = area.Top; y < area.Bottom; y++) {
							Tile t = Main.tile[x, y];
							if (t.HasTile && (t.TileType == TileID.Tables || t.TileType == TileID.Chairs || t.TileType == TileID.WorkBenches))
								WorldGen.KillTile(x, y, noItem: true);
						}
					Gen.Resync(area);
				}
			});
		}

		// ------------------------------------------------------------------ Moon Lord arena

		/// <summary>A wide lunar platform high above the valley, in the thin air near space.</summary>
		public static Rectangle MoonArena(TerralayerWorld w)
		{
			int floorY = Math.Clamp(w.LobbyGroundY - 200, 110, w.LobbyGroundY - 120);
			return new Rectangle(w.LobbyCenterX - 170, floorY - 90, 340, 96);
		}

		public static int MoonFloorY(TerralayerWorld w) => MoonArena(w).Bottom - 6;

		public static Point MoonReturnPos(TerralayerWorld w) => new(MoonArena(w).X + 12, MoonFloorY(w));

		public static Vector2 MoonArrival(TerralayerWorld w, Player p) => new(MoonArena(w).X * 16 + 24 * 16, (MoonFloorY(w) - 3) * 16 - 1);

		public static void BuildMoonArena(TerralayerWorld w)
		{
			Gen.Run(() => {
				Rectangle a = MoonArena(w);
				int f = MoonFloorY(w);
				for (int x = a.Left; x < a.Right; x++)
					for (int y = a.Top; y < a.Bottom; y++) {
						Tile t = Main.tile[x, y];
						t.ClearEverything();
					}
				Gen.Solid(new Rectangle(a.X, f, a.Width, 3), TileID.LunarBrick);
				for (int tier = 1; tier <= 4; tier++) {
					int y = f - 14 * tier;
					int seg = a.Width / 3;
					if (tier % 2 == 1) {
						Gen.Platform(a.X + 10, y, seg, 0);
						Gen.Platform(a.Right - 10 - seg, y, seg, 0);
					}
					else {
						Gen.Platform(a.Center.X - seg / 2, y, seg, 0);
					}
				}
				Gen.FrameArea(a);
				Gen.PlaceOnFloor(a.X + 40, f, TileID.Campfire);
				Gen.PlaceOnFloor(a.Right - 40, f, TileID.Campfire);
				Gen.PlaceOnFloor(a.Center.X, f, TileID.Campfire);
				Gen.FrameArea(a);
				Gen.Resync(a);
			});
		}
	}
}
