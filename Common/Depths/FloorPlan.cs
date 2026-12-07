using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths.Rooms;
using Terralayer.Common.World;
using Terraria;

namespace Terralayer.Common.Depths
{
	public enum RiftKind
	{
		Link,       // to another room on this floor
		Retreat,    // start room: abandon the descent and go home
		Descend,    // guardian room, after victory: next floor
		ReturnHome  // guardian room, after victory: bank everything and go home
	}

	public class RoomPlan
	{
		public int Id;
		public Point Grid;
		public RoomKind Kind;
		public Archetype Arch;
		public Band Band;
		public int Seed;
		public Rectangle Interior;
		public Rectangle Bounds;
		public readonly int[] Links = { -1, -1, -1, -1 };
		public readonly Point[] Anchors = new Point[4];
		public Point Home, ExitA, ExitB, Feature;
		/// <summary>Extra Return/Descend rift pairs, for arenas too long to walk back across (the hellbridge).</summary>
		public List<Point> ExtraExits = new();
		/// <summary>Boss rooms: the guardian (NPC type) this arena is built for.</summary>
		public int Guardian;
		/// <summary>1.3.6: the floor this room is on (the Legend Shrine only appears from floor 3).</summary>
		public int Floor;
		public object Data;

		public int FloorY => Interior.Bottom;
		public int Area => Interior.Width * Interior.Height;
		public int LinkCount => Links.Count(l => l >= 0);
	}

	public class RiftPlan
	{
		public int Id;
		public int Room;
		public Point Pos;   // bottom-center tile the rift stands on
		public RiftKind Kind;
		public int Target = -1;
		public Dir Side;

		/// <summary>The 3x4 tile area you stand in to use the rift, in world pixels.</summary>
		public Rectangle Hitbox => new((Pos.X - 1) * 16, (Pos.Y - 4) * 16, 48, 64);
	}

	/// <summary>
	/// The layout of one floor: a grid-embedded maze of rooms (for the map), each carved into its own spot somewhere in
	/// the world and linked to its neighbours by rifts. Deterministic from (seed, floor), so clients rebuild it locally.
	/// </summary>
	public class FloorPlan
	{
		public const int Shell = 10;
		private const int GapX = 56;
		private const int GapY = 36;
		/// <summary>How far (in tiles) the hellbridge may stray up or down from the middle of the underworld band.</summary>
		public const int HellBridgeJitter = 4;

		public int Seed;
		public int Floor;
		public List<RoomPlan> Rooms = new();
		public List<RiftPlan> Rifts = new();
		public int StartRoom;
		public int BossRoom;
		/// <summary>Which of the floor's guardians waits in the arena (fixed per layout, so the arena can match it).</summary>
		public int GuardianPick;
		public Dictionary<Point, int> Grid = new();

		public FloorInfo Info => FloorDefs.Get(Floor);

		/// <summary>The deepest floor: beating its guardian ends the descent in glory.</summary>
		public bool IsFinalFloor => Floor >= FloorDefs.Count;

		public static Dir Opposite(Dir d) => d switch { Dir.Left => Dir.Right, Dir.Right => Dir.Left, Dir.Up => Dir.Down, _ => Dir.Up };

		public static Point Step(Dir d) => d switch { Dir.Left => new(-1, 0), Dir.Right => new(1, 0), Dir.Up => new(0, -1), _ => new(0, 1) };

		public RoomPlan RoomAt(Point tile)
		{
			foreach (RoomPlan r in Rooms)
				if (r.Bounds.Contains(tile))
					return r;
			return null;
		}

		/// <summary>Where one room went in the world, as the server sends it (see <see cref="Generate"/>).</summary>
		public struct Placement
		{
			public Rectangle Interior;
			public Band Band;
		}

		/// <summary>
		/// Builds the plan for (<paramref name="seed"/>, <paramref name="floor"/>). The server works out the guardian and
		/// where each room goes itself; a multiplayer client passes what the server sent (<paramref name="guardianPick"/>,
		/// <paramref name="placed"/>). 1.3.5: clients used to work those out too, from world state that isn't always
		/// theirs yet: a player joining mid-descent read the Depths' sync before the homestead's (systems sync in name
		/// order), placed the rooms around a lobby at 0,0, and saw rifts where the server had built nothing, often across
		/// the room or in the rock. Their own copy of the guardian rule (beaten guardians sit out) could also disagree.
		/// </summary>
		public static FloorPlan Generate(int seed, int floor, int guardianPick = -1, Placement[] placed = null)
		{
			var plan = new FloorPlan { Seed = seed, Floor = floor };
			var rng = new Random(seed * 31 + floor);
			FloorInfo info = FloorDefs.Get(floor);

			// The maze itself (rooms, links, kinds, layouts, room seeds) lives in LayoutGraph so it can be tested and
			// checked by the wiki's server; this keeps using the same rng, so world placement continues where it left off.
			plan.Adopt(LayoutGraph.Build(rng, floor, info.RoomsMin, info.RoomsMax, info.Archetypes, info.BossArch));
			if (guardianPick >= 0 && guardianPick < info.Guardians.Length)
				plan.GuardianPick = guardianPick;
			else {
				// A guardian you've already beaten sits out until you've beaten every guardian of this floor.
				// Speedrun challenges skip that rule so every player meets the same guardian.
				var slain = World.TerralayerWorld.Instance.BossesSlain;
				bool challenge = Speedrun.ChallengeWorld.Active;
				plan.GuardianPick = LayoutGraph.PickGuardian(seed, floor, info.Guardians.Length, challenge ? null : i => !slain.Contains(info.Guardians[i][0]));
			}
			plan.Fingerprint = LayoutGraph.Fnv1a(plan.Graph.Canonical(Speedrun.ChallengeGen.Version, floor, seed, plan.GuardianPick));
			plan.Rooms[plan.BossRoom].Guardian = info.Guardians[plan.GuardianPick][0];
			if (placed != null && placed.Length == plan.Rooms.Count)
				plan.Adopt(placed);
			else
				plan.PlaceInWorld(rng, info);
			foreach (RoomPlan r in plan.Rooms)
				RoomArchetype.For(r.Arch).Layout(r, new Random(r.Seed));
			plan.CreateRifts();
			return plan;
		}

		/// <summary>Each room's spot in the world, for the server to send to clients.</summary>
		public Placement[] Placements() => Rooms.Select(r => new Placement { Interior = r.Interior, Band = r.Band }).ToArray();

		private void Adopt(Placement[] placed)
		{
			for (int i = 0; i < Rooms.Count; i++) {
				Rectangle I = placed[i].Interior;
				Rooms[i].Interior = I;
				Rooms[i].Bounds = new Rectangle(I.X - Shell, I.Y - Shell, I.Width + Shell * 2, I.Height + Shell * 2);
				Rooms[i].Band = placed[i].Band;
			}
		}

		/// <summary>The maze this plan was built from (kept for the layout fingerprint).</summary>
		public LayoutGraph Graph { get; private set; }

		/// <summary>FNV-1a of the maze's canonical text: identical for every player on the same seed and generation version.</summary>
		public string Fingerprint { get; private set; } = "";

		private void Adopt(LayoutGraph g)
		{
			Graph = g;
			StartRoom = g.StartRoom;
			BossRoom = g.BossRoom;
			foreach (LayoutRoom lr in g.Rooms) {
				var r = new RoomPlan { Id = lr.Id, Grid = new Point(lr.X, lr.Y), Kind = lr.Kind, Arch = lr.Arch, Seed = lr.Seed, Floor = this.Floor };
				for (int d = 0; d < 4; d++)
					r.Links[d] = lr.Links[d];
				Rooms.Add(r);
				Grid[r.Grid] = r.Id;
			}
		}

		// ------------------------------------------------------------------ world placement

		private static (int top, int bottom) BandRange(Band band)
		{
			int h = Main.maxTilesY;
			int surface = (int)Main.worldSurface;
			return band switch {
				Band.Sky => (55, surface - 30),
				Band.Underworld => (h - 200, h - 45),
				_ => (surface + 50, h - 230)
			};
		}

		private void PlaceInWorld(Random rng, FloorInfo info)
		{
			var placed = new List<Rectangle>();
			Rectangle lobby = TerralayerWorld.Instance.LobbyExclusion;

			// Biggest rooms first so they get the best spots.
			foreach (RoomPlan r in Rooms.OrderByDescending(r => r.Kind == RoomKind.Boss ? 1 : 0)) {
				RoomArchetype arch = RoomArchetype.For(r.Arch);
				var sizeRng = new Random(r.Seed ^ 0x2F6B);
				(int w, int h) = arch.Size(sizeRng);
				r.Band = arch.PreferredBand(info, sizeRng);

				bool done = false;
				for (int shrink = 0; shrink < 4 && !done; shrink++) {
					foreach (Band band in new[] { r.Band, Band.Underground, Band.Sky, Band.Underworld }.Distinct()) {
						(int top, int bottom) = BandRange(band);
						int bw = w + Shell * 2;
						int bh = h + Shell * 2;
						if (bottom - top < bh)
							continue;

						for (int attempt = 0; attempt < 300; attempt++) {
							int x = rng.Next(60, Main.maxTilesX - 60 - bw);
							int yMin = top, yMax = bottom - bh;
							// 1.3: the Wall of Flesh's hellbridge sits at (nearly) the same depth every time, in the
							// middle of the underworld band, instead of anywhere in a ~70-tile range. Falls back to the
							// full range only if the narrow window can't fit.
							if (r.Arch == Archetype.HellBridge && band == Band.Underworld && attempt < 200) {
								int mid = (yMin + yMax) / 2;
								yMin = Math.Max(yMin, mid - HellBridgeJitter);
								yMax = Math.Min(yMax, mid + HellBridgeJitter + 1);
							}
							int y = rng.Next(yMin, Math.Max(yMin + 1, yMax));
							var bounds = new Rectangle(x, y, bw, bh);
							var padded = new Rectangle(x - GapX, y - GapY, bw + GapX * 2, bh + GapY * 2);
							if (padded.Intersects(lobby) || padded.Intersects(Secrets.OceanArena.Exclusion) || placed.Any(p => p.Intersects(padded)))
								continue;

							r.Band = band;
							r.Bounds = bounds;
							r.Interior = new Rectangle(x + Shell, y + Shell, w, h);
							placed.Add(bounds);
							done = true;
							break;
						}
						if (done)
							break;
					}
					w = (int)(w * 0.85f);
					h = (int)(h * 0.85f);
				}

				if (!done)
					throw new InvalidOperationException($"Terralayer: could not fit room {r.Id} ({r.Arch}) into this world. Try a larger world size.");
			}
		}

		// ------------------------------------------------------------------ rifts

		private void CreateRifts()
		{
			var riftAt = new Dictionary<(int room, Dir side), RiftPlan>();
			foreach (RoomPlan r in Rooms) {
				for (int d = 0; d < 4; d++) {
					if (r.Links[d] < 0)
						continue;
					var rift = new RiftPlan { Id = Rifts.Count, Room = r.Id, Pos = r.Anchors[d], Kind = RiftKind.Link, Side = (Dir)d };
					Rifts.Add(rift);
					riftAt[(r.Id, (Dir)d)] = rift;
				}
			}
			foreach (RiftPlan rift in Rifts.ToList()) {
				int other = Rooms[rift.Room].Links[(int)rift.Side];
				rift.Target = riftAt[(other, Opposite(rift.Side))].Id;
			}

			RoomPlan start = Rooms[StartRoom];
			Rifts.Add(new RiftPlan { Id = Rifts.Count, Room = start.Id, Pos = start.Home, Kind = RiftKind.Retreat });

			// The last floor has nowhere deeper to go: one big gold rift home instead of a gold and a purple pair.
			RoomPlan boss = Rooms[BossRoom];
			bool last = IsFinalFloor;
			Rifts.Add(new RiftPlan { Id = Rifts.Count, Room = boss.Id, Pos = boss.ExitA, Kind = RiftKind.ReturnHome });
			if (!last)
				Rifts.Add(new RiftPlan { Id = Rifts.Count, Room = boss.Id, Pos = boss.ExitB, Kind = RiftKind.Descend });
			foreach (Point p in boss.ExtraExits) {
				Rifts.Add(new RiftPlan { Id = Rifts.Count, Room = boss.Id, Pos = p, Kind = RiftKind.ReturnHome });
				if (!last)
					Rifts.Add(new RiftPlan { Id = Rifts.Count, Room = boss.Id, Pos = new Point(p.X + 8, p.Y), Kind = RiftKind.Descend });
			}
		}

		/// <summary>Where a player arriving through a rift should be placed (pixels, top-left of the player hitbox).</summary>
		public static Vector2 StandPosition(Point riftPos, Player player) =>
			new(riftPos.X * 16 + 8 - player.width / 2f, riftPos.Y * 16 - player.height - 1);
	}
}
