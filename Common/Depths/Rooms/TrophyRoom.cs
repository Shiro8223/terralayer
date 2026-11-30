using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;

namespace Terralayer.Common.Depths.Rooms
{
	/// <summary>
	/// 1.3: floor 1's portal room, where every descent begins, is the family's Trophy Room (it replaces the old Shrine
	/// of Guardians over the homestead). Every guardian the family has felled hangs as a trophy on the back wall, in
	/// floor order, with dark empty frames for those still to beat. Duke Fishron and the Moon Lord are secrets: their
	/// frames only appear once they're slain. When every guardian has fallen, the Moon Lord's portal opens here.
	/// The retreat rift home still stands in the middle.
	/// </summary>
	public class TrophyRoom : RoomArchetype
	{
		/// <summary>Each frame on the wall: the guardian and the trophy it earns, in floor order.</summary>
		public static readonly (int boss, int trophy)[] Slots = {
			(NPCID.KingSlime, ItemID.KingSlimeTrophy),
			(NPCID.EyeofCthulhu, ItemID.EyeofCthulhuTrophy),
			(NPCID.QueenBee, ItemID.QueenBeeTrophy),
			(NPCID.Deerclops, ItemID.DeerclopsTrophy),
			(NPCID.SkeletronHead, ItemID.SkeletronTrophy),
			(NPCID.WallofFlesh, ItemID.WallofFleshTrophy),
			(NPCID.TheDestroyer, ItemID.DestroyerTrophy),
			(NPCID.SkeletronPrime, ItemID.SkeletronPrimeTrophy),
			(NPCID.Retinazer, ItemID.RetinazerTrophy),
			(NPCID.QueenSlimeBoss, ItemID.QueenSlimeTrophy),
			(NPCID.Plantera, ItemID.PlanteraTrophy),
			(NPCID.Golem, ItemID.GolemTrophy),
			(NPCID.HallowBoss, ItemID.FairyQueenTrophy),
			(NPCID.DukeFishron, ItemID.DukeFishronTrophy),
			(NPCID.MoonLordCore, ItemID.MoonLordTrophy),
		};

		private const int SlotSpacing = 6;

		/// <summary>Secret guardians whose frame stays hidden until they fall.</summary>
		public static bool IsSecret(int boss) => boss is NPCID.DukeFishron or NPCID.MoonLordCore;

		/// <summary>Has the family earned this trophy? (Duke Fishron counts once he's been slain at the hidden sea.)</summary>
		public static bool Earned(TerralayerWorld world, int boss) =>
			world.BossesSlain.Contains(boss) || boss == NPCID.DukeFishron && world.DukeRelic;

		/// <summary>The frames on the wall: every guardian, plus each secret one already slain.</summary>
		public static List<int> VisibleSlots(TerralayerWorld world)
		{
			var list = new List<int>();
			for (int i = 0; i < Slots.Length; i++)
				if (!IsSecret(Slots[i].boss) || Earned(world, Slots[i].boss))
					list.Add(i);
			return list;
		}

		/// <summary>Where the Moon Lord's portal opens (right of the central ledge; the campfire is on the left).</summary>
		public static Point MoonPortalSpot(RoomPlan r) => new(r.Interior.Center.X + 28, r.FloorY);

		public override (int w, int h) Size(Random rng) => (Rand(rng, 104, 116), Rand(rng, 44, 48));

		public override void Layout(RoomPlan r, Random rng) => StandardAnchors(r, r.FloorY - 14);

		/// <summary>Centre tile of the n-th visible frame: two rows, the upper one holding the extra frame if odd.</summary>
		private static Point SlotCenter(RoomPlan r, int n, int count)
		{
			int upperCount = (count + 1) / 2;
			bool upper = n < upperCount;
			int rowCount = upper ? upperCount : count - upperCount;
			int i = upper ? n : n - upperCount;
			int x = r.Interior.Center.X - (rowCount - 1) * SlotSpacing / 2 + i * SlotSpacing;
			int y = r.Interior.Y + (upper ? 9 : 17);
			return new Point(x, y);
		}

		public override void Build(RoomPlan r, FloorInfo f, Random rng)
		{
			Rectangle I = r.Interior;
			UpLedge(I.Center.X, r.FloorY - 14, r.FloorY, f.PlatformStyle);

			// A gilded floor and a wood-panelled trophy wall.
			Gen.Solid(new Rectangle(I.X, r.FloorY, I.Width, 1), TileID.GoldBrick);
			var world = TerralayerWorld.Instance;
			List<int> visible = VisibleSlots(world);
			int upperCount = (visible.Count + 1) / 2;
			int left = SlotCenter(r, 0, visible.Count).X - 4, right = SlotCenter(r, upperCount - 1, visible.Count).X + 4;
			Gen.Wall(new Rectangle(left, I.Y + 5, right - left + 1, 17), WallID.Planked);
			for (int n = 0; n < visible.Count; n++) {
				Point c = SlotCenter(r, n, visible.Count);
				// Earned trophies get a gold frame, empty ones a dark one.
				Gen.Wall(new Rectangle(c.X - 2, c.Y - 2, 5, 5), Earned(world, Slots[visible[n]].boss) ? WallID.GoldBrick : WallID.Wood);
			}
		}

		public override void Decorate(RoomPlan r, FloorInfo f, Random rng)
		{
			base.Decorate(r, f, rng);
			Rectangle I = r.Interior;
			Gen.PlaceOnFloor(I.Center.X - 28, r.FloorY, TileID.Campfire);
			Gen.Place(I.X + 6, I.Y, TileID.Banners, rng.Next(4));
			Gen.Place(I.Right - 7, I.Y, TileID.Banners, rng.Next(4));

			var world = TerralayerWorld.Instance;
			List<int> visible = VisibleSlots(world);
			for (int n = 0; n < visible.Count; n++) {
				var (boss, trophyType) = Slots[visible[n]];
				if (!Earned(world, boss))
					continue;
				var trophy = new Item(trophyType);
				Point c = SlotCenter(r, n, visible.Count);
				// 3x3 paintings are placed by their centre tile.
				Gen.Place(c.X, c.Y, trophy.createTile, trophy.placeStyle);
			}
		}
	}
}
