using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Terralayer.Common.Depths
{
	/// <summary>One room of a floor's maze, before it is placed in the world.</summary>
	public sealed class LayoutRoom
	{
		public int Id;
		public int X, Y;
		public readonly int[] Links = { -1, -1, -1, -1 };
		public RoomKind Kind;
		public Archetype Arch;
		public int Seed;

		public int LinkCount => Links.Count(l => l >= 0);
	}

	/// <summary>
	/// The maze of one floor: which rooms exist, how they link, what kind and layout each has, and each room's seed.
	/// Pure (no Terraria types) so the same code can be compiled into tests, and mirrored line for line by the wiki's
	/// server (lib/layout.mjs) to check speedrun submissions. The order of RNG calls here IS the generation format:
	/// changing it changes every layout, so bump <see cref="Speedrun.ChallengeGen.Version"/> when you do.
	/// </summary>
	public sealed class LayoutGraph
	{
		public readonly List<LayoutRoom> Rooms = new();
		public int StartRoom;
		public int BossRoom;
		private readonly Dictionary<(int, int), int> grid = new();

		private static (int x, int y) Step(Dir d) => d switch { Dir.Left => (-1, 0), Dir.Right => (1, 0), Dir.Up => (0, -1), _ => (0, 1) };

		private static Dir Opposite(Dir d) => d switch { Dir.Left => Dir.Right, Dir.Right => Dir.Left, Dir.Up => Dir.Down, _ => Dir.Up };

		private static bool Adjacent((int x, int y) a, (int x, int y) b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) == 1;

		public bool TryGetRoom(int x, int y, out int id) => grid.TryGetValue((x, y), out id);

		/// <summary>Builds the maze from <paramref name="rng"/>, leaving it ready for world placement (which keeps using it).</summary>
		public static LayoutGraph Build(Random rng, int floor, int roomsMin, int roomsMax, IReadOnlyList<(Archetype type, int weight)> archetypes, Archetype bossArch)
		{
			var g = new LayoutGraph();
			g.BuildGraph(rng, roomsMin, roomsMax);
			g.AssignKinds(rng, floor, archetypes, bossArch);
			return g;
		}

		private LayoutRoom AddRoom(int x, int y)
		{
			var r = new LayoutRoom { Id = Rooms.Count, X = x, Y = y };
			Rooms.Add(r);
			grid[(x, y)] = r.Id;
			return r;
		}

		private static void Link(LayoutRoom a, LayoutRoom b)
		{
			int dx = b.X - a.X, dy = b.Y - a.Y;
			Dir dir = dx == 1 ? Dir.Right : dx == -1 ? Dir.Left : dy == 1 ? Dir.Down : Dir.Up;
			a.Links[(int)dir] = b.Id;
			b.Links[(int)Opposite(dir)] = a.Id;
		}

		private static T Weighted<T>(List<(T item, int weight)> options, Random rng)
		{
			int total = options.Sum(o => o.weight);
			int roll = rng.Next(total);
			foreach (var o in options) {
				roll -= o.weight;
				if (roll < 0)
					return o.item;
			}
			return options[0].item;
		}

		private void BuildGraph(Random rng, int roomsMin, int roomsMax)
		{
			int target = rng.Next(roomsMin, roomsMax + 1);
			int mainLength = Math.Clamp(target / 2 + 1, 5, 9);

			LayoutRoom start = AddRoom(0, 0);
			StartRoom = start.Id;

			// Main path: a wandering walk that mostly heads east, ending at the guardian.
			LayoutRoom cur = start;
			for (int i = 1; i < mainLength; i++) {
				var options = new List<(Dir dir, int weight)>();
				foreach (Dir d in new[] { Dir.Right, Dir.Up, Dir.Down }) {
					var s = Step(d);
					if (!grid.ContainsKey((cur.X + s.x, cur.Y + s.y)))
						options.Add((d, d == Dir.Right ? 3 : 1));
				}
				if (options.Count == 0)
					break;
				Dir pick = Weighted(options, rng);
				var ps = Step(pick);
				LayoutRoom next = AddRoom(cur.X + ps.x, cur.Y + ps.y);
				Link(cur, next);
				cur = next;
			}
			BossRoom = cur.Id;
			(int x, int y) bossGrid = (cur.X, cur.Y);

			// Side branches hanging off the main path and each other (never touching the guardian).
			int attempts = 0;
			while (Rooms.Count < target && attempts++ < 600) {
				LayoutRoom from = Rooms[rng.Next(Rooms.Count)];
				if (from.Id == BossRoom)
					continue;
				Dir d = (Dir)rng.Next(4);
				var s = Step(d);
				(int x, int y) g = (from.X + s.x, from.Y + s.y);
				if (grid.ContainsKey(g) || Adjacent(g, bossGrid))
					continue;
				Link(from, AddRoom(g.x, g.y));
			}

			// A few loops so the maze isn't a pure tree.
			foreach (LayoutRoom a in Rooms) {
				if (a.Id == BossRoom)
					continue;
				foreach (Dir d in new[] { Dir.Right, Dir.Down }) {
					if (a.Links[(int)d] >= 0)
						continue;
					var s = Step(d);
					if (grid.TryGetValue((a.X + s.x, a.Y + s.y), out int bId) && bId != BossRoom && rng.NextDouble() < 0.12)
						Link(a, Rooms[bId]);
				}
			}
		}

		private void AssignKinds(Random rng, int floor, IReadOnlyList<(Archetype type, int weight)> archetypes, Archetype bossArch)
		{
			foreach (LayoutRoom r in Rooms)
				r.Kind = RoomKind.Combat;
			Rooms[StartRoom].Kind = RoomKind.Start;
			Rooms[BossRoom].Kind = RoomKind.Boss;

			// Dead ends become special rooms, furthest from the start first.
			var leaves = Rooms.Where(r => r.Kind == RoomKind.Combat && r.LinkCount == 1)
				.OrderByDescending(r => Math.Abs(r.X) + Math.Abs(r.Y)).ToList();
			var specials = new List<RoomKind> { RoomKind.Treasure };
			if (rng.NextDouble() < 0.6) specials.Add(RoomKind.Forge);
			if (rng.NextDouble() < 0.7) specials.Add(RoomKind.Shrine);
			if (floor >= 2 && rng.NextDouble() < 0.75) specials.Add(RoomKind.Merchant);
			if (rng.NextDouble() < 0.5) specials.Add(RoomKind.Treasure);
			for (int i = 0; i < specials.Count && i < leaves.Count; i++)
				leaves[i].Kind = specials[i];

			LayoutRoom startRoom = Rooms[StartRoom];
			var combat = Rooms.Where(r => r.Kind == RoomKind.Combat && !Adjacent((r.X, r.Y), (startRoom.X, startRoom.Y))).ToList();
			// One ambush (and so one champion) a floor; from floor 3 sometimes a second.
			int ambushes = Math.Min(combat.Count, 1 + (floor >= 3 && rng.NextDouble() < 0.35 ? 1 : 0));
			for (int i = 0; i < ambushes; i++) {
				LayoutRoom pick = combat[rng.Next(combat.Count)];
				pick.Kind = RoomKind.Ambush;
				combat.Remove(pick);
			}

			var assigned = new HashSet<int>();
			foreach (LayoutRoom r in Rooms) {
				r.Seed = rng.Next();
				// No two connected rooms share a layout.
				var neighbours = r.Links.Where(l => l >= 0 && assigned.Contains(l)).Select(l => Rooms[l].Arch).ToHashSet();
				var options = archetypes.Where(a => !neighbours.Contains(a.type)).Select(a => (a.type, a.weight)).ToList();
				if (options.Count == 0)
					options = archetypes.Select(a => (a.type, a.weight)).ToList();
				assigned.Add(r.Id);
				r.Arch = r.Kind switch {
					// 1.3: the first floor's portal room (where every descent begins) is the family's Trophy Room.
					RoomKind.Start => floor == 1 ? Archetype.TrophyRoom : Archetype.Start,
					RoomKind.Boss => bossArch,
					RoomKind.Forge => Archetype.Forge,
					RoomKind.Treasure => Archetype.Vault,
					RoomKind.Shrine => Archetype.Shrine,
					RoomKind.Merchant => Archetype.Merchant,
					_ => Weighted(options, rng)
				};
			}
		}

		/// <summary>
		/// Which of a floor's guardians waits in the arena. Outside challenges, guardians the family has beaten sit out
		/// (<paramref name="available"/>); a challenge passes null so every player faces the same one.
		/// </summary>
		public static int PickGuardian(int seed, int floor, int guardianCount, Func<int, bool> available)
		{
			var pool = Enumerable.Range(0, guardianCount).Where(i => available == null || available(i)).ToList();
			if (pool.Count == 0)
				pool = Enumerable.Range(0, guardianCount).ToList();
			return pool[new Random(unchecked(seed * 13 + floor * 101)).Next(pool.Count)];
		}

		/// <summary>The canonical text of a layout: every room's position, links, kind, layout and seed, plus the guardian.</summary>
		public string Canonical(int genVersion, int floor, int seed, int guardianPick)
		{
			var sb = new StringBuilder();
			sb.Append("tl-layout|v").Append(genVersion).Append("|f").Append(floor).Append("|s").Append(seed).Append("|g").Append(guardianPick)
				.Append("|start").Append(StartRoom).Append("|boss").Append(BossRoom);
			foreach (LayoutRoom r in Rooms)
				sb.Append('|').Append(r.Id).Append(':').Append(r.X).Append(',').Append(r.Y).Append(':').Append(r.Kind).Append(':').Append(r.Arch)
					.Append(':').Append(string.Join(",", r.Links)).Append(':').Append(r.Seed);
			return sb.ToString();
		}

		/// <summary>32-bit FNV-1a over the UTF-16 code units, as lowercase hex (mirrored in lib/layout.mjs).</summary>
		public static string Fnv1a(string text)
		{
			uint h = 2166136261;
			foreach (char c in text) {
				h ^= c;
				h = unchecked(h * 16777619);
			}
			return h.ToString("x8");
		}
	}
}
