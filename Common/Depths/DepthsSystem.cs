using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Config;
using Terralayer.Common.Depths.Rooms;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terralayer.Content.NPCs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Depths
{
	public enum GuardianState : byte
	{
		Dormant,
		Awakening,
		Fighting,
		Defeated
	}

	public class RoomState
	{
		public bool Entered;
		public bool Cleared;
		public bool Locked;
		public int Wave;
		public int Planned;
		public int Killed;
		public int LastProgress; // tick of the last kill (or entry), for the softlock failsafe
		public bool Occupied;    // someone is inside right now (server-side only)
		public bool Sprung;      // an ambush's second wave has arrived
		/// <summary>An ambush's second wave, announced by blue omens and waiting to step through (server-side only).</summary>
		public readonly List<(int type, bool champion, Vector2 at)> Incoming = new();
		public int IncomingAt;
		public readonly List<int> Alive = new();
	}

	/// <summary>
	/// The current descent: which floor is built, room progress, ambushes and the guardian fight.
	/// Authoritative on the server (or in singleplayer); clients rebuild the plan from the synced seed.
	/// </summary>
	public class DepthsSystem : ModSystem
	{
		public static DepthsSystem Instance => ModContent.GetInstance<DepthsSystem>();

		/// <summary>Set while Terralayer itself spawns NPCs, so the stray-boss filter lets them through.</summary>
		public static bool Spawning { get; private set; }

		/// <summary>Runs a spawn that the stray-boss filter must let through.</summary>
		public static int SpawnGate(Func<int> spawn)
		{
			Spawning = true;
			try {
				return spawn();
			}
			finally {
				Spawning = false;
			}
		}

		public FloorPlan Plan;
		public int Floor;
		public int Streak;
		public RoomState[] Rooms = Array.Empty<RoomState>();
		public GuardianState Guardian;

		private HeirClass runClass;
		private float runGoldMult = 1f;

		/// <summary>Enemy life multiplier from the run starter's guardian trophies (see LegacyPlayer.EnemyLifeScaling).</summary>
		public float RunLifeMult = 1f;

		/// <summary>
		/// 1.3: the most that family scaling can add to enemy life on each floor (floor 1 x1.10 up to x1.40 from floor 4),
		/// so the early floors stay quick to clear however far the family has come.
		/// </summary>
		public static float FloorLifeCap(int floor) => floor switch { <= 1 => 1.10f, 2 => 1.20f, 3 => 1.30f, _ => 1.40f };

		/// <summary>The family scaling actually applied on the current floor.</summary>
		public float FloorLifeMult => Math.Min(RunLifeMult, FloorLifeCap(Floor));

		private readonly List<Rectangle> builtBounds = new();
		private int guardianTimer;
		private int lastGuardian;
		private bool guardianKilled;
		/// <summary>
		/// 1.3.4.1: the guardian NPCs this fight spawned (slot and type). A guardian whose slot empties with its life at
		/// zero died, whether or not its kill hook reported in; see <see cref="UpdateGuardian"/>.
		/// </summary>
		private readonly List<(int index, int type)> guardianSlots = new();
		private bool forcingNight;
		private bool savedDayTime;
		private double savedTime;
		private int tick;

		public float StreakMultiplier => 1f + 0.25f * Streak;

		/// <summary>1.3.3: this descent's difficulty, set by whoever starts it (always Normal in a speedrun challenge).</summary>
		public DungeonDifficulty Difficulty;

		/// <summary>Enemy strength from the difficulty (life and damage).</summary>
		public float DifficultyStrength => DifficultyDefs.Strength(Difficulty);

		/// <summary>Everything gold the Depths pay: the streak times the difficulty's bonus.</summary>
		public float GoldBonus => StreakMultiplier * DifficultyDefs.Gold(Difficulty);

		public override void ClearWorld()
		{
			Plan = null;
			Floor = 0;
			Streak = 0;
			Rooms = Array.Empty<RoomState>();
			Guardian = GuardianState.Dormant;
			builtBounds.Clear();
			forcingNight = false;
		}

		// ------------------------------------------------------------------ save

		/// <summary>
		/// 1.3: the last floor's room rectangles are saved with the world. They used to live only in memory, so every
		/// save-and-quit left that floor's rooms carved into the world (torches and lava still lit), and the next floor
		/// was built over them, half-rooms showing through the walls. Now they're always filled in before a new floor.
		/// </summary>
		public override void SaveWorldData(TagCompound tag)
		{
			if (builtBounds.Count == 0)
				return;
			tag["builtRooms"] = builtBounds.SelectMany(b => new[] { b.X, b.Y, b.Width, b.Height }).ToArray();
		}

		public override void LoadWorldData(TagCompound tag)
		{
			builtBounds.Clear();
			if (!tag.ContainsKey("builtRooms"))
				return;
			int[] flat = tag.GetIntArray("builtRooms");
			for (int i = 0; i + 3 < flat.Length; i += 4)
				builtBounds.Add(new Rectangle(flat[i], flat[i + 1], flat[i + 2], flat[i + 3]));
		}

		// ------------------------------------------------------------------ sync

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write(Plan != null);
			if (Plan == null)
				return;
			writer.Write(Plan.Seed);
			writer.Write((byte)Floor);
			writer.Write((byte)Streak);
			writer.Write(RunLifeMult);
			writer.Write((byte)Difficulty);
			writer.Write((byte)Guardian);
			// 1.3.5: the guardian and where every room went, so a client's plan is the server's (see FloorPlan.Generate).
			writer.Write((byte)Plan.GuardianPick);
			writer.Write((byte)Plan.Rooms.Count);
			foreach (RoomPlan r in Plan.Rooms) {
				writer.Write((short)r.Interior.X);
				writer.Write((short)r.Interior.Y);
				writer.Write((short)r.Interior.Width);
				writer.Write((short)r.Interior.Height);
				writer.Write((byte)r.Band);
			}
			writer.Write((byte)Rooms.Length);
			foreach (RoomState s in Rooms)
				writer.Write((byte)((s.Entered ? 1 : 0) | (s.Cleared ? 2 : 0) | (s.Locked ? 4 : 0) | (s.Sprung ? 8 : 0)));
		}

		public override void NetReceive(BinaryReader reader)
		{
			if (!reader.ReadBoolean()) {
				Plan = null;
				Rooms = Array.Empty<RoomState>();
				return;
			}
			int seed = reader.ReadInt32();
			int floor = reader.ReadByte();
			Streak = reader.ReadByte();
			RunLifeMult = reader.ReadSingle();
			Difficulty = (DungeonDifficulty)reader.ReadByte();
			Guardian = (GuardianState)reader.ReadByte();
			int guardianPick = reader.ReadByte();
			var placed = new FloorPlan.Placement[reader.ReadByte()];
			for (int i = 0; i < placed.Length; i++)
				placed[i] = new FloorPlan.Placement {
					Interior = new Rectangle(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()),
					Band = (Band)reader.ReadByte()
				};
			if (Plan == null || Plan.Seed != seed || Floor != floor || Plan.GuardianPick != guardianPick || !SamePlacement(Plan, placed)) {
				Floor = floor;
				Plan = FloorPlan.Generate(seed, floor, guardianPick, placed);
			}
			int n = reader.ReadByte();
			if (Rooms.Length != n)
				Rooms = Enumerable.Range(0, n).Select(_ => new RoomState()).ToArray();
			for (int i = 0; i < n; i++) {
				byte b = reader.ReadByte();
				Rooms[i].Entered = (b & 1) != 0;
				Rooms[i].Cleared = (b & 2) != 0;
				Rooms[i].Locked = (b & 4) != 0;
				Rooms[i].Sprung = (b & 8) != 0;
			}
		}

		private static bool SamePlacement(FloorPlan plan, FloorPlan.Placement[] placed)
		{
			if (plan.Rooms.Count != placed.Length)
				return false;
			for (int i = 0; i < placed.Length; i++)
				if (plan.Rooms[i].Interior != placed[i].Interior)
					return false;
			return true;
		}

		private static void Sync()
		{
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.WorldData);
		}

		// ------------------------------------------------------------------ queries

		public RoomPlan RoomOf(Player p) => Plan?.RoomAt(p.Center.ToTileCoordinates());

		public bool InDepths(Player p) => RoomOf(p) != null;

		/// <summary>
		/// Link rifts: an uncleared room lets you fall back to rooms someone has already entered, but every rift into a
		/// room nobody has entered stays sealed until this one is cleared. The guardian's arena counts like any other
		/// room: no need to clear the whole floor first. Nobody leaves the arena mid-fight.
		/// </summary>
		public bool RiftActive(RiftPlan rift)
		{
			if (Plan == null)
				return false;
			switch (rift.Kind) {
				case RiftKind.Link:
					if (rift.Room == Plan.BossRoom && (Guardian == GuardianState.Awakening || Guardian == GuardianState.Fighting))
						return false;
					if (rift.Room < Rooms.Length && Rooms[rift.Room].Locked)
						return rift.Target >= 0 && TargetExplored(rift);
					return true;
				case RiftKind.Retreat:
					return true;
				default:
					return Guardian == GuardianState.Defeated;
			}
		}

		/// <summary>Has anyone already entered the room this link rift leads to?</summary>
		public bool TargetExplored(RiftPlan rift)
		{
			if (Plan == null || rift.Target < 0)
				return false;
			int room = Plan.Rifts[rift.Target].Room;
			return room < Rooms.Length && Rooms[room].Entered;
		}

		/// <summary>Is the player's current room still sealed (so only back-travel works)?</summary>
		/// <summary>
		/// /tl marble clear (and the like): kills the room's enemies so it clears as if fought (with its reward, once
		/// someone is inside), or marks a room nobody has entered yet as cleared. Never the guardian's arena.
		/// </summary>
		public void DevClearRoom(int id)
		{
			if (Plan == null || id < 0 || id >= Rooms.Length || id == Plan.BossRoom)
				return;
			RoomState s = Rooms[id];
			bool fresh = s.Wave == 0;
			s.Incoming.Clear();
			if (Plan.Rooms[id].Kind == RoomKind.Ambush)
				s.Wave = Math.Max(s.Wave, 2); // no second wave
			foreach (int n in s.Alive.ToList())
				if (Main.npc[n].active)
					Main.npc[n].StrikeInstantKill();
			if (fresh) {
				s.Entered = true;
				s.Cleared = true;
				s.Locked = false;
				Sync();
			}
		}

		public bool RoomSealed(RoomPlan room) => room != null && room.Id < Rooms.Length && Rooms[room.Id].Locked;

		/// <summary>Combat and ambush rooms not yet cleared (shown on the HUD; no longer gates the guardian).</summary>
		public int ChambersRemaining()
		{
			if (Plan == null)
				return 0;
			int n = 0;
			for (int i = 0; i < Rooms.Length && i < Plan.Rooms.Count; i++)
				if (Plan.Rooms[i].Kind is RoomKind.Combat or RoomKind.Ambush && !Rooms[i].Cleared)
					n++;
			return n;
		}

		private List<Player> PlayersInDepths(int except = -1)
		{
			var list = new List<Player>();
			foreach (Player p in Main.ActivePlayers)
				if (p.whoAmI != except && !p.dead && InDepths(p))
					list.Add(p);
			return list;
		}

		/// <summary>
		/// 1.3.4.1: everyone on this descent: alive and either in the Depths or still on the run (between floors, say).
		/// Shared quest progress goes to all of them.
		/// </summary>
		public List<Player> RunParty(int except = -1)
		{
			var list = new List<Player>();
			foreach (Player p in Main.ActivePlayers)
				if (p.whoAmI != except && !p.dead && (InDepths(p) || p.GetModPlayer<LegacyPlayer>().InRun))
					list.Add(p);
			return list;
		}

		// ------------------------------------------------------------------ runs

		/// <summary>1.4: a cleared room's chance, on floor 3, to give the Colosseum's Cinder Torch.</summary>
		public const double CinderTorchChance = 0.05;

		/// <summary>1.4: the floor this descent began on (server). Heart of the Wall wants floor 1.</summary>
		public int RunStartFloor;

		/// <summary>Builds (or joins) the Depths for a player starting a descent. Returns where to stand.</summary>
		public Vector2 StartRun(int floor, Player player, HeirClass cls, float goldMult, float lifeMult = 1f, DungeonDifficulty difficulty = DungeonDifficulty.Normal)
		{
			floor = Math.Clamp(floor, 1, TerralayerWorld.Instance.MaxFloorUnlocked);
			if (Plan == null || PlayersInDepths(player.whoAmI).Count == 0 && !Secrets.Colosseum.AnyoneInside(player.whoAmI)) {
				Streak = 0;
				RunStartFloor = floor;
				runClass = cls;
				runGoldMult = goldMult;
				RunLifeMult = Math.Max(1f, lifeMult);
				Difficulty = Speedrun.ChallengeWorld.Active || difficulty >= DungeonDifficulty.Count ? DungeonDifficulty.Normal : difficulty;
				if (Difficulty != DungeonDifficulty.Normal)
					Chat.Announce(Loc.T("A {0} descent: the Depths hit harder and pay {1:0.##}x the gold.", DifficultyDefs.Name(Difficulty), DifficultyDefs.Gold(Difficulty)), DifficultyDefs.Color(Difficulty));
				var world = TerralayerWorld.Instance;
				int seed;
				if (Speedrun.ChallengeWorld.Active)
					// Speedrun challenge: every floor comes from the challenge seed, the same for every player.
					seed = Speedrun.ChallengeWorld.Instance.FloorSeed(floor);
				else {
					seed = world.LayoutPinned && world.PinnedSeed != 0 ? world.PinnedSeed : Main.rand.Next(1, int.MaxValue);
					world.PinnedSeed = seed;
				}
				BuildFloor(floor, seed);
			}
			return FloorPlan.StandPosition(Plan.Rooms[Plan.StartRoom].Feature, player);
		}

		private void BuildFloor(int floor, int seed)
		{
			// 1.3.3: whatever is left of the last floor goes first (rooms skipped on the way to the guardian, a finished
			// run's stragglers). They never despawn, so they used to outlive their floor and roam the new one.
			RemoveDepthsEnemies(includeGuardians: true);
			EndForcedNight();
			Secrets.SecretEvents.Instance.LightChest = -1;
			Floor = floor;
			Plan = FloorPlan.Generate(seed, floor);
			Rooms = Plan.Rooms.Select(_ => new RoomState()).ToArray();
			Rooms[Plan.StartRoom].Entered = true;
			Rooms[Plan.StartRoom].Cleared = true;
			Guardian = GuardianState.Dormant;
			guardianKilled = false;
			guardianSlots.Clear();
			InstancedChests.Clear(); // the last floor's chests (and everyone's share of them) are gone

			DungeonBuilder.BuildFloor(Plan, builtBounds, runClass, runGoldMult * GoldBonus * TerralayerConfig.Instance.GoldMultiplier);
			builtBounds.Clear();
			builtBounds.AddRange(Plan.Rooms.Select(r => r.Bounds));
			Sync();
		}


		/// <summary>After the guardian falls: build the next floor and bring everyone in the Depths along.</summary>
		public void Descend()
		{
			if (Plan == null || Guardian != GuardianState.Defeated || Floor >= FloorDefs.Count)
				return;
			var travellers = PlayersInDepths();
			Streak++;
			BuildFloor(Floor + 1, Speedrun.ChallengeWorld.Active ? Speedrun.ChallengeWorld.Instance.FloorSeed(Floor + 1) : Main.rand.Next(1, int.MaxValue));
			Chat.Announce(Loc.T("Floor {0}: {1}. Gold streak x{2:0.00}!", Floor, Plan.Info.Name, StreakMultiplier) + (Difficulty != DungeonDifficulty.Normal ? Loc.T(" ({0}: x{1:0.00} gold)", DifficultyDefs.Name(Difficulty), GoldBonus) : ""), new Color(120, 220, 255));
			foreach (Player p in travellers)
				TerralayerNet.SendArrive(p, FloorPlan.StandPosition(Plan.Rooms[Plan.StartRoom].Feature, p), Floor);
		}

		// ------------------------------------------------------------------ per tick

		public override void PostUpdateWorld()
		{
			if (!TerralayerWorld.Active)
				return;
			if (Main.GameUpdateCount % 30 == 0)
				SweepStrays();
			if (Plan == null)
				return;

			if (forcingNight) {
				Main.dayTime = false;
				Main.time = 16200;
			}

			var inside = new List<(Player p, RoomPlan room)>();
			foreach (Player p in Main.ActivePlayers) {
				if (p.dead)
					continue;
				RoomPlan room = RoomOf(p);
				if (room != null && room.Interior.Contains(p.Center.ToTileCoordinates()))
					inside.Add((p, room));
			}

			foreach (var (p, room) in inside)
				OnPlayerInRoom(p, room);

			// A sealed room's softlock timer only runs while someone is inside: stepping out to rest doesn't clear it.
			foreach (RoomState rs in Rooms)
				if (rs.Locked)
					rs.Occupied = false;
			foreach (var (_, room) in inside)
				Rooms[room.Id].Occupied = true;
			// The last floor's plan outlives the run, so with nobody down there its room failsafes would keep acting on
			// stale NPC slots, which the homestead's secret bosses (the Moon Lord, Duke Fishron) can end up reusing.
			if (++tick % 20 == 0 && PlayersInDepths().Count > 0)
				UpdateClears(inside);

			UpdateGuardian(inside.Where(x => x.room.Id == Plan.BossRoom).Select(x => x.p).ToList());
		}

		private void OnPlayerInRoom(Player p, RoomPlan room)
		{
			RoomState s = Rooms[room.Id];
			if (!s.Entered) {
				s.Entered = true;
				FloorInfo f = Plan.Info;
				switch (room.Kind) {
					case RoomKind.Combat:
						s.Wave = 1;
						s.Locked = true;
						SpawnWave(room, p, EnemyCount(room), false);
						break;
					case RoomKind.Ambush:
						// Looks like any other chamber until its first wave falls.
						s.Wave = 1;
						s.Locked = true;
						SpawnWave(room, p, (int)(EnemyCount(room) * 0.7f), false);
						break;
					case RoomKind.Treasure:
						if (DungeonBuilder.IsHallowedMimicVault(room, Floor)) {
							s.Wave = 1;
							Spawn(room, NPCID.BigMimicHallow, room.Feature.X * 16 + 16, room.Feature.Y * 16, false, mimic: true);
							if (s.Alive.Count > 0)
								Main.npc[s.Alive[^1]].GetGlobalNPC<DepthsNPC>().HallowedMimic = true;
						}
						else if (DungeonBuilder.IsMimicVault(room, Floor)) {
							s.Wave = 1;
							Spawn(room, NPCID.Mimic, room.Feature.X * 16 + 16, room.Feature.Y * 16, false, mimic: true);
						}
						else {
							s.Cleared = true;
						}
						break;
					case RoomKind.Merchant:
						if (!NPC.AnyNPCs(ModContent.NPCType<Peddler>())) {
							Spawning = true;
							NPC.NewNPC(Entity.GetSource_NaturalSpawn(), room.Feature.X * 16 + 8, room.Feature.Y * 16, ModContent.NPCType<Peddler>());
							Spawning = false;
						}
						s.Cleared = true;
						break;
					case RoomKind.Shrine:
					case RoomKind.Forge:
						s.Cleared = true;
						break;
				}
				s.LastProgress = tick;
				MaybeGoldenCritter(room, p);
				Sync();
			}
		}

		/// <summary>Secret: whoever carries the Angler's Golden Bug Net may find a golden creature in a room (about 1 in 8).</summary>
		private void MaybeGoldenCritter(RoomPlan room, Player p)
		{
			if (room.Kind is RoomKind.Boss or RoomKind.Start || !p.GetModPlayer<Secrets.SecretPlayer>().MetAngler || Main.rand.Next(8) != 0)
				return;
			if (!Rooms_FindSpot(room, new Random(Main.rand.Next()), out Point spot))
				return;
			int type = Secrets.SecretPlayer.GoldenCritters[Main.rand.Next(Secrets.SecretPlayer.GoldenCritters.Length)];
			SpawnGate(() => NPC.NewNPC(Entity.GetSource_NaturalSpawn(), spot.X * 16 + 8, spot.Y * 16, type));
			Chat.Announce(Loc.T("Something golden glints in this room..."), new Color(255, 220, 90));
		}

		private static int EnemyCount(RoomPlan room) => Math.Clamp(room.Area / 1100, 4, 12);

		private void SpawnWave(RoomPlan room, Player trigger, int count, bool withChampion)
		{
			var rng = new Random(Main.rand.Next());
			List<Vector2> players = PlayerTilesIn(room, trigger);
			for (int i = 0; i < count + (withChampion ? 1 : 0); i++) {
				int[] pool = EnemiesFor(room);
				int type = pool[rng.Next(pool.Length)];
				bool champ = withChampion && i == count;
				if (!SafeSpawnSpot(room, rng, players, type, champ, out Vector2 at))
					continue;
				Spawn(room, type, (int)at.X, (int)at.Y, champion: champ);
			}
		}

		/// <summary>
		/// Picks where an ambush's second wave will appear and marks each spot with a blue <see cref="WaveOmen"/> aura
		/// (sized to the enemy coming). The enemies arrive there when the omens run out (see UpdateClears).
		/// </summary>
		private void OmenWave(RoomPlan room, RoomState s, Player trigger, int count, bool withChampion)
		{
			var rng = new Random(Main.rand.Next());
			List<Vector2> players = PlayerTilesIn(room, trigger);
			s.Incoming.Clear();
			for (int i = 0; i < count + (withChampion ? 1 : 0); i++) {
				int[] pool = EnemiesFor(room);
				int type = pool[rng.Next(pool.Length)];
				bool champ = withChampion && i == count;
				if (!SafeSpawnSpot(room, rng, players, type, champ, out Vector2 at))
					continue;
				s.Incoming.Add((type, champ, at));
				float height = ContentSamples.NpcsByNetId.TryGetValue(type, out NPC sample) ? sample.height : 24;
				if (champ)
					height *= DepthsNPC.ChampionScale;
				Projectile.NewProjectile(new Terraria.DataStructures.EntitySource_Misc("TerralayerAmbush"), at - new Vector2(0f, height / 2f), Vector2.Zero,
					ModContent.ProjectileType<Content.Projectiles.WaveOmen>(), 0, 0f, Main.myPlayer, height, champ ? 1f : 0f);
			}
			s.IncomingAt = tick + Content.Projectiles.WaveOmen.Duration;
		}

		/// <summary>1.3: no enemy spawns closer than this (in tiles) to a player in the room, if the room has the space.</summary>
		public const float SafeSpawnDistance = 22f;

		/// <summary>Where every living player in the room stands (tile coordinates), always including the trigger.</summary>
		private List<Vector2> PlayerTilesIn(RoomPlan room, Player trigger)
		{
			var list = new List<Vector2> { trigger.Center / 16f };
			foreach (Player p in Main.ActivePlayers)
				if (p.whoAmI != trigger.whoAmI && !p.dead && room.Bounds.Contains(p.Center.ToTileCoordinates()))
					list.Add(p.Center / 16f);
			return list;
		}

		/// <summary>
		/// A floor spot at least <see cref="SafeSpawnDistance"/> tiles from every player; failing that (a cramped room),
		/// the farthest spot found. It used to settle for any spot after six misses, sometimes right on top of you.
		/// </summary>
		private static bool SafeSpawnSpot(RoomPlan room, Random rng, List<Vector2> players, int type, bool champion, out Vector2 bottom)
		{
			bottom = Vector2.Zero;
			float best = -1f;
			for (int tries = 0; tries < 30; tries++) {
				if (!FindSpotFor(room, rng, type, champion, out Vector2 candidate))
					continue;
				var at = candidate / 16f - new Vector2(0f, 1f);
				float nearest = players.Min(p => Vector2.Distance(p, at));
				if (nearest >= SafeSpawnDistance) {
					bottom = candidate;
					return true;
				}
				if (nearest > best) {
					best = nearest;
					bottom = candidate;
				}
			}
			return best >= 0f;
		}

		/// <summary>
		/// 1.3.3: open floor in a room wide and tall enough for this NPC's body (champions are 30% bigger), with a tile of
		/// clearance either side. A one-tile spot used to drop wide enemies into floor gaps and cave crevices where they
		/// stuck, or half into a wall. Returns the world position for the NPC's bottom-centre.
		/// </summary>
		public static bool FindSpotFor(RoomPlan room, Random rng, int type, bool champion, out Vector2 bottom)
		{
			int pw = 16, ph = 24;
			if (ContentSamples.NpcsByNetId.TryGetValue(type, out NPC sample)) {
				pw = sample.width;
				ph = sample.height;
			}
			return FindSpotFor(room, rng, pw, ph, champion, out bottom);
		}

		public static bool FindSpotFor(RoomPlan room, Random rng, int pixelW, int pixelH, bool champion, out Vector2 bottom)
		{
			float grow = champion ? DepthsNPC.ChampionScale : 1f;
			int w = Math.Max(1, (int)Math.Ceiling(pixelW * grow / 16f));
			int h = Math.Max(2, (int)Math.Ceiling(pixelH * grow / 16f));
			// Roomy first, then exactly the body, so a cramped room still gets its enemy.
			foreach ((int pad, int head) in new[] { (1, h + 1), (0, h) }) {
				int span = w + 2 * pad;
				if (RoomArchetype.FindFloorSpot(room.Interior, rng, span, out Point p, head, allowPlatforms: true)) {
					bottom = new Vector2(p.X * 16 + span * 8, p.Y * 16);
					return true;
				}
			}
			bottom = Vector2.Zero;
			return false;
		}

		/// <summary>Moves an enemy wedged in the tiles back to open floor in its room (server / singleplayer).</summary>
		public void Unstick(NPC npc, int roomId)
		{
			if (Plan == null)
				return;
			RoomPlan room = roomId >= 0 && roomId < Plan.Rooms.Count ? Plan.Rooms[roomId] : Plan.RoomAt(npc.Center.ToTileCoordinates());
			if (room == null)
				return;
			if (!FindSpotFor(room, new Random(Main.rand.Next()), npc.width, npc.height, false, out Vector2 bottom))
				return;
			npc.Bottom = bottom;
			npc.velocity = Vector2.Zero;
			npc.netUpdate = true;
		}

		/// <summary>The monsters a room spawns: a themed room's own, else the floor's.</summary>
		private int[] EnemiesFor(RoomPlan room) => global::Terralayer.Common.Depths.Rooms.RoomArchetype.For(room.Arch).Enemies(Floor) ?? Plan.Info.Enemies;

		private static bool Rooms_FindSpot(RoomPlan room, Random rng, out Point spot) =>
			global::Terralayer.Common.Depths.Rooms.RoomArchetype.FindFloorSpot(room.Interior, rng, 1, out spot, 3, allowPlatforms: true);

		private void Spawn(RoomPlan room, int type, int x, int y, bool champion, bool mimic = false)
		{
			Spawning = true;
			int index = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), x, y, type);
			Spawning = false;
			if (index >= Main.maxNPCs)
				return;

			NPC npc = Main.npc[index];
			FloorInfo f = Plan.Info;
			float strength = TerralayerConfig.Instance.EnemyStrength * DifficultyStrength;
			var g = npc.GetGlobalNPC<DepthsNPC>();
			g.FromDepths = true;
			g.Room = room.Id;
			g.Floor = Floor;
			g.Champion = champion;
			g.Mimic = mimic;

			if (mimic) {
				// Mimics are treasure-room ambushes and keep their own (older) rules.
				npc.lifeMax = Math.Max(1, (int)(npc.lifeMax * f.EnemyLife * strength * FloorLifeMult * 0.8f));
				npc.life = npc.lifeMax;
				npc.damage = (int)(npc.damage * f.EnemyDamage * strength);
			}
			else {
				// 1.3: every room enemy is rescaled into its floor's band (see FloorBalance).
				g.DamageRatio = FloorBalance.Apply(npc, Floor, FloorLifeMult, strength);
			}
			// 1.3.4: casters stand their ground: no knockback juggling them away from their spells.
			if (npc.aiStyle == NPCAIStyleID.Caster)
				npc.knockBackResist = 0f;
			npc.value = f.EnemyValue * (0.8f + Main.rand.NextFloat() * 0.4f) * DifficultyDefs.Gold(Difficulty);
			if (champion)
				MakeChampion(npc, trial: false);
			g.SpawnValue = npc.value;
			npc.netUpdate = true;

			RoomState s = Rooms[room.Id];
			s.Alive.Add(index);
			s.Planned++;
		}

		/// <summary>Shrine of Trials: summon a champion next to the player. Its drop is the reward.</summary>
		public void SpawnTrialChampion(Player p)
		{
			RoomPlan room = RoomOf(p);
			if (room == null)
				return;
			FloorInfo f = Plan.Info;
			int[] pool = EnemiesFor(room);
			int type = pool[Main.rand.Next(pool.Length)];
			// 1.3.3: it used to appear 18 tiles to one side whatever was there, sometimes inside the shrine's wall.
			// Now: open floor that fits it, as near that distance from the player as the room allows.
			var rng = new Random(Main.rand.Next());
			Vector2 at = p.Bottom;
			float bestErr = float.MaxValue;
			for (int tries = 0; tries < 24; tries++) {
				if (!FindSpotFor(room, rng, type, true, out Vector2 c))
					continue;
				float err = Math.Abs(Vector2.Distance(c, p.Bottom) / 16f - 18f);
				if (err < bestErr) {
					bestErr = err;
					at = c;
				}
			}
			Spawning = true;
			int index = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), (int)at.X, (int)at.Y, type);
			Spawning = false;
			if (index >= Main.maxNPCs)
				return;
			NPC npc = Main.npc[index];
			var g = npc.GetGlobalNPC<DepthsNPC>();
			g.FromDepths = true;
			g.Trial = true;
			g.Floor = Floor;
			g.Room = room.Id; // 1.3.3: so a trial champion that strays out of the dungeon is put back, not lost
			g.DamageRatio = FloorBalance.Apply(npc, Floor, FloorLifeMult, DifficultyStrength);
			npc.value = f.EnemyValue * DifficultyDefs.Gold(Difficulty);
			MakeChampion(npc, trial: true);
			g.SpawnValue = npc.value;
			npc.netUpdate = true;
		}

		/// <summary>
		/// Turns an enemy into a champion: seven times the life (eight for a trial), half again the damage, heavy armor,
		/// no knockback, a bigger body, and one affix (Brutal, Armored, Vampiric or Regenerating) shown as a coloured aura.
		/// </summary>
		private void MakeChampion(NPC npc, bool trial)
		{
			var g = npc.GetGlobalNPC<DepthsNPC>();
			g.Champion = true;
			g.Affix = (ChampionAffix)Main.rand.Next((int)ChampionAffix.Count);
			// 1.3.3: a kamikaze bee has half a champion's life: it's a race to shoot it down before it reaches you.
			float life = (trial ? 8f : 7f) * (g.Affix == ChampionAffix.Regenerating ? 0.75f : 1f) * (DepthsNPC.IsBee(npc.type) ? 0.5f : 1f);
			npc.lifeMax = Math.Max(1, (int)(npc.lifeMax * life));
			npc.life = npc.lifeMax;
			ApplyChampionStats(npc, Floor);
			npc.value *= trial ? 6f : 5f;
		}

		/// <summary>
		/// A champion's fighting stats on top of its floor-balanced ones: half again the damage (more if Brutal), heavy
		/// armor, no knockback, a bigger body. Also re-applied when a champion changes form (see DepthsNPC.Transform).
		/// A champion bee (1.3.3) is a kamikaze: always hostile, it hits two and a half times as hard again and spends
		/// itself on the hit.
		/// </summary>
		public static void ApplyChampionStats(NPC npc, int floor)
		{
			var g = npc.GetGlobalNPC<DepthsNPC>();
			npc.damage = (int)(npc.damage * 1.5f * (g.Has(ChampionAffix.Brutal) ? 1.35f : 1f));
			npc.defense += 6 + 4 * floor + (g.Has(ChampionAffix.Armored) ? 15 : 0);
			npc.defDefense = npc.defense;
			npc.knockBackResist = 0f;
			if (DepthsNPC.IsBee(npc.type)) {
				npc.friendly = false;
				npc.damage = (int)(npc.damage * DepthsNPC.KamikazeImpact);
				npc.lavaImmune = true;
			}
			npc.defDamage = npc.damage;
			DepthsNPC.Grow(npc, DepthsNPC.ChampionScale);
		}

		/// <summary>
		/// 1.3.3: Depths enemies never despawn (so you can fall back and return to a fight), but the room failsafes that
		/// keep them in their rooms only ran while someone was down there. Once a descent ended, the leftovers stayed
		/// active for good, and anything that flies through walls followed its target up through the rock to the
		/// homestead. Now, every half second:
		///  - with nobody in the Depths (the descent is over), every Depths enemy is removed;
		///  - otherwise, one that has left the dungeon altogether is put back in its room (a room's own sealed fight is
		///    still handled by <see cref="UpdateClears"/>), or removed if it has no room to go back to.
		/// Guardians are left to the guardian fight, pirates and the secret bosses to their events.
		/// </summary>
		private void SweepStrays()
		{
			// 1.4: heirs in the Colosseum are still on the descent: the floor waits for them.
			bool anyoneDown = Plan != null && (PlayersInDepths().Count > 0 || Secrets.Colosseum.AnyoneInside());
			var rng = new Random(Main.rand.Next());
			for (int i = 0; i < Main.maxNPCs; i++) {
				NPC npc = Main.npc[i];
				if (!npc.active || !npc.TryGetGlobalNPC(out DepthsNPC g) || !g.FromDepths || g.Guardian || g.Pirate || DepthsNPC.IsSecretBoss(npc))
					continue;
				if (anyoneDown) {
					if (Plan.RoomAt(npc.Center.ToTileCoordinates()) != null)
						continue; // still somewhere in the dungeon
					bool hasRoom = g.Room >= 0 && g.Room < Rooms.Length && g.Room < Plan.Rooms.Count;
					if (hasRoom && Rooms[g.Room].Alive.Contains(i) && !Rooms[g.Room].Cleared)
						continue; // a room enemy: UpdateClears puts it back or writes it off
					if (hasRoom && FindSpotFor(Plan.Rooms[g.Room], rng, npc.width, npc.height, false, out Vector2 back)) {
						npc.Bottom = back;
						npc.velocity = Vector2.Zero;
						npc.netUpdate = true;
						continue;
					}
				}
				RemoveNPC(i);
			}
		}

		/// <summary>Removes every Depths enemy (and optionally the guardians), leaving pirates and secret bosses alone.</summary>
		private static void RemoveDepthsEnemies(bool includeGuardians)
		{
			for (int i = 0; i < Main.maxNPCs; i++) {
				NPC npc = Main.npc[i];
				if (!npc.active || !npc.TryGetGlobalNPC(out DepthsNPC g) || !g.FromDepths || g.Pirate || DepthsNPC.IsSecretBoss(npc))
					continue;
				if (g.Guardian && !includeGuardians)
					continue;
				RemoveNPC(i);
			}
		}

		private static void RemoveNPC(int i)
		{
			Main.npc[i].active = false;
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
		}

		/// <summary>Called by <see cref="DepthsNPC"/> when one of a room's enemies dies.</summary>
		public void OnEnemyKilled(int room, int whoAmI)
		{
			if (room < 0 || room >= Rooms.Length || !Rooms[room].Alive.Contains(whoAmI))
				room = Array.FindIndex(Rooms, r => r.Alive.Contains(whoAmI));
			if (room < 0)
				return;
			Rooms[room].Killed++;
			Rooms[room].Alive.Remove(whoAmI);
			Rooms[room].LastProgress = tick;
		}

		private void UpdateClears(List<(Player p, RoomPlan room)> inside)
		{
			for (int i = 0; i < Rooms.Length; i++) {
				RoomState s = Rooms[i];
				if (s.Cleared || s.Wave == 0 || i == Plan.BossRoom)
					continue;

				RoomPlan room = Plan.Rooms[i];
				// A slot that now holds a boss isn't one of this room's enemies any more: never teleport or remove it.
				s.Alive.RemoveAll(n => !Main.npc[n].active || Main.npc[n].boss || DepthsNPC.IsSecretBoss(Main.npc[n]));
				// Some enemies transform (creepers climbing onto walls, for one), which resets their tags: re-tag them so
				// they still count for this room and still don't despawn.
				foreach (int n in s.Alive) {
					var g = Main.npc[n].GetGlobalNPC<DepthsNPC>();
					if (!g.FromDepths) {
						g.FromDepths = true;
						g.Room = i;
						g.Floor = Floor;
					}
				}

				// Failsafe 1: an enemy that drifts out of the room (through walls, say). With someone fighting in the
				// room it's written off; with nobody there it's put back, so leaving can't clear a room for you.
				// 1.3.4 fix: a few tiles of leeway first (flyers like Cursed Skulls pass through walls chasing you), and a
				// champion is never written off: it's always put back. A champion skull used to drift out of an ambush and
				// vanish, clearing the room with no champion drop.
				var rng = new Random(Main.rand.Next());
				Rectangle leash = room.Bounds;
				leash.Inflate(5, 5);
				foreach (int n in s.Alive.ToArray()) {
					NPC npc = Main.npc[n];
					if (leash.Contains(npc.Center.ToTileCoordinates()))
						continue;
					bool champion = npc.GetGlobalNPC<DepthsNPC>().Champion;
					if ((champion || !s.Occupied) && FindSpotFor(room, rng, npc.width, npc.height, false, out Vector2 back)) {
						npc.Bottom = back;
						npc.velocity = Vector2.Zero;
						npc.netUpdate = true;
						continue;
					}
					if (champion)
						continue; // no spot this time: try again on the next sweep
					npc.active = false;
					if (Main.netMode == NetmodeID.Server)
						NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, n);
					s.Alive.Remove(n);
					s.Killed++;
				}
				// Failsafe 2: no kills for 75 seconds while sealed in - the stragglers flee. The clock pauses while the
				// room is empty (players may fall back through an explored rift).
				if (s.Locked && !s.Occupied)
					s.LastProgress += 20; // UpdateClears runs every 20 ticks: this holds the clock still
				if (s.Locked && s.Occupied && s.Alive.Count > 0 && tick - s.LastProgress > 75 * 60) {
					// 1.3.4: a champion never flees (its drop is the room's prize): it's brought back into the fight instead.
					int fled = 0;
					foreach (int n in s.Alive.ToArray()) {
						NPC npc = Main.npc[n];
						if (npc.GetGlobalNPC<DepthsNPC>().Champion) {
							if (FindSpotFor(room, rng, npc.width, npc.height, false, out Vector2 spot)) {
								npc.Bottom = spot;
								npc.velocity = Vector2.Zero;
								npc.netUpdate = true;
							}
							continue;
						}
						npc.active = false;
						if (Main.netMode == NetmodeID.Server)
							NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, n);
						s.Alive.Remove(n);
						fled++;
					}
					s.Killed += fled;
					s.LastProgress = tick;
					if (fled > 0)
						Chat.Announce(Loc.T("The last of the room's defenders flee into the dark."), Color.Gray);
				}

				// An ambush's second wave is showing its omens: it steps through on those spots when they run out.
				if (s.Incoming.Count > 0) {
					if (tick >= s.IncomingAt) {
						foreach (var (type, champion, at) in s.Incoming)
							Spawn(room, type, (int)at.X, (int)at.Y, champion: champion);
						s.Incoming.Clear();
						s.LastProgress = tick;
						Sync();
					}
					continue;
				}

				if (s.Alive.Count > 0)
					continue;
				// Everything tracked is gone. Anything unaccounted for (removed by something else) is written off:
				// only ambushes ever send a second wave.
				s.Killed = Math.Max(s.Killed, s.Planned);

				Player trigger = inside.FirstOrDefault(x => x.room.Id == i).p;

				if (room.Kind == RoomKind.Ambush && s.Wave == 1) {
					if (trigger == null)
						continue; // springs when someone is back inside
					s.Wave = 2;
					s.Sprung = true;
					s.LastProgress = tick;
					OmenWave(room, s, trigger, (int)(EnemyCount(room) * 0.5f), withChampion: true);
					Chat.Announce(Loc.T("Ambush!"), new Color(255, 120, 80));
					Sync();
					continue;
				}

				s.Cleared = true;
				s.Locked = false;
				if (room.Kind == RoomKind.Ambush) {
					// The champion's own drop is the prize: no chest on top of it.
					Chat.Announce(Loc.T("Ambush Cleared!"), new Color(120, 255, 140));
				}
				else if (trigger != null) {
					long bonus = (long)(Plan.Info.EnemyValue * 2 * GoldBonus * TerralayerConfig.Instance.GoldMultiplier);
					Coins.Drop(trigger.GetSource_Misc("Terralayer"), trigger.Hitbox, bonus);
					Chat.Float(trigger.Hitbox, new Color(255, 215, 80), Loc.T("Room cleared!"), true);
				}
				// 1.4: now and then a room on floor 3 gives up the Colosseum's Cinder Torch.
				if (Floor == 3 && trigger != null && room.Kind != RoomKind.Ambush && Main.rand.NextDouble() < CinderTorchChance)
					Item.NewItem(trigger.GetSource_Misc("TerralayerSecret"), trigger.Hitbox, Content.Items.ColosseumTorch.TypeFor(Content.Items.TorchKind.Cinder));
				// Everyone who fought here picks a reward: refine, boon, or the mystery cache.
				foreach (var (p, r) in inside)
					if (r.Id == i)
						TerralayerNet.SendRoomReward(p);

				if (ChambersRemaining() == 0 && Guardian != GuardianState.Defeated)
					Chat.Announce(Loc.T("Every chamber on this floor is cleared. Only the guardian remains."), new Color(255, 120, 80));
				Sync();
			}
		}

		// ------------------------------------------------------------------ guardian

		private void UpdateGuardian(List<Player> inArena)
		{
			RoomPlan arena = Plan.Rooms[Plan.BossRoom];
			switch (Guardian) {
				case GuardianState.Dormant:
					if (inArena.Count > 0) {
						Guardian = GuardianState.Awakening;
						guardianTimer = 180;
						StartForcedNight();
						Chat.Announce(Loc.T("The rifts dim. The guardian of the {0} stirs...", Plan.Info.Name), new Color(255, 120, 80));
						Sync();
					}
					break;

				case GuardianState.Awakening:
					if (inArena.Count == 0) {
						ResetGuardian();
						break;
					}
					if (--guardianTimer <= 0)
						SpawnGuardian(arena, inArena[0]);
					break;

				case GuardianState.Fighting:
					bool alive = Main.npc.Any(n => n.active && n.GetGlobalNPC<DepthsNPC>().Guardian);
					// 1.3.4.1: a guardian that's gone from its slot with no life left was slain, even if its kill hook
					// never reported it. Rarely a dead guardian was taken for one that had fled ("retreats into the
					// dark"): no chest, no rift down, and the fight reset.
					foreach (var (index, type) in guardianSlots) {
						NPC n = Main.npc[index];
						if (!n.active && n.type == type && n.life <= 0)
							guardianKilled = true;
					}
					if (!alive) {
						if (guardianKilled) {
							DefeatGuardian(arena, inArena);
						}
						else {
							Chat.Announce(Loc.T("The guardian retreats into the dark..."), Color.Gray);
							ResetGuardian();
						}
					}
					else if (inArena.Count == 0) {
						DespawnGuardians();
						ResetGuardian();
					}
					break;
			}
		}

		private void SpawnGuardian(RoomPlan arena, Player target)
		{
			int[][] options = Plan.Info.Guardians;
			int[] pick = options[Math.Clamp(Plan.GuardianPick, 0, options.Length - 1)];
			lastGuardian = pick[0];
			Rectangle I = arena.Interior;
			bool bridge = arena.Arch == Archetype.HellBridge;
			// 1.3: the guardian appears at the arena's centre, unless someone is standing there: then on the far side.
			int centerX = I.Center.X;
			guardianSlots.Clear();
			Player near = Main.player.Where(p => p.active && !p.dead && arena.Bounds.Contains(p.Center.ToTileCoordinates()))
				.OrderBy(p => Math.Abs(p.Center.X / 16f - centerX)).FirstOrDefault();
			if (!bridge && near != null && Math.Abs(near.Center.X / 16f - centerX) < 20)
				centerX = Math.Clamp((int)(near.Center.X / 16f) + (near.Center.X / 16f < centerX ? 36 : -36), I.X + 12, I.Right - 12);
			for (int i = 0; i < pick.Length; i++) {
				int x = bridge ? arena.Feature.X * 16 : centerX * 16 + (i - (pick.Length - 1) / 2) * 20 * 16;
				int y = bridge ? (global::Terralayer.Common.Depths.Rooms.HellBridgeRoom.BridgeY(arena) - 14) * 16 : (I.Center.Y - 6) * 16;
				Spawning = true;
				// Start: 1, as vanilla's own boss summons do: a Destroyer head in slot 0 kills its body (its segments
				// read a parent index of 0 as "none").
				int index = NPC.NewNPC(NPC.GetBossSpawnSource(target.whoAmI), x, y, pick[i], Start: 1, Target: target.whoAmI);
				Spawning = false;
				if (index >= Main.maxNPCs)
					continue;
				NPC npc = Main.npc[index];
				var g = npc.GetGlobalNPC<DepthsNPC>();
				g.Guardian = true;
				g.FromDepths = true;
				g.Floor = Floor;
				g.Room = arena.Id;
				guardianSlots.Add((index, pick[i]));
				// 1.3: life comes from the floor's guardian band (see FloorBalance), plus half the family scaling.
				npc.lifeMax = (int)(FloorBalance.GuardianLife(pick[i], pick, Floor, FloorLifeMult, npc) * DifficultyStrength);
				npc.life = npc.lifeMax;
				npc.damage = (int)(npc.damage * DifficultyStrength); // 1.3.3: guardians hit harder on Expert / Master too
				npc.defDamage = npc.damage;
				npc.netUpdate = true;
				Chat.AnnounceKey("Announcement.HasAwoken", new Color(175, 75, 255), npc.TypeName);
			}
			Guardian = GuardianState.Fighting;
			guardianKilled = false;
			Sync();
			Speedrun.SpeedrunPlayer.NotifyGuardianSpawned(Floor, pick[0]);
		}

		public void OnGuardianKilled() => guardianKilled = true;

		private void DefeatGuardian(RoomPlan arena, List<Player> inArena)
		{
			Guardian = GuardianState.Defeated;
			EndForcedNight();

			// The chest appears where you are standing (the hellbridge is far too long to walk back across).
			int floorY = arena.Arch == Archetype.HellBridge ? global::Terralayer.Common.Depths.Rooms.HellBridgeRoom.BridgeY(arena) : arena.FloorY;
			int chestX = inArena.Count > 0 ? (int)(inArena[0].Center.X / 16) + 3 : arena.Feature.X;
			if (DungeonBuilder.PlaceLootChest(chestX, floorY, ChestKind.Guardian, arena.Interior) < 0)
				DungeonBuilder.DropLoot(new Rectangle(chestX * 16, (floorY - 4) * 16, 32, 32), ChestKind.Guardian, Floor, runClass, runGoldMult * GoldBonus);

			// 1.4, Heart of the Wall: a Master descent begun on floor 1 that slays the Wall leaves a Demon Heart for each of
			// the party (an extra accessory slot for the heir who eats it).
			if (lastGuardian == NPCID.WallofFlesh && Difficulty == DungeonDifficulty.Master && RunStartFloor == 1) {
				foreach (Player p in RunParty())
					Item.NewItem(new Terraria.DataStructures.EntitySource_Misc("TerralayerHeart"), new Rectangle(chestX * 16 - 16, (floorY - 4) * 16, 32, 32), ItemID.DemonHeart);
				Chat.Announce(Loc.T("The Wall's heart still beats among its hoard. A Demon Heart!"), new Color(255, 80, 120));
			}

			if (lastGuardian == NPCID.HallowBoss) {
				// Secret: an empty hallowed chest. A Key of Light placed inside becomes the Rod of Discord.
				int lc = DungeonBuilder.PlaceChest(arena.Feature.X, floorY, DungeonBuilder.ChestStyle(ItemID.HallowedChest), arena.Interior);
				Secrets.SecretEvents.Instance.LightChest = lc;
				if (lc >= 0)
					Chat.Announce(Loc.T("A hallowed chest shimmers into being. It looks like it's waiting for a key."), new Color(255, 180, 255));
			}

			Speedrun.SpeedrunPlayer.NotifyGuardianDefeated(Floor, lastGuardian);
			var world = TerralayerWorld.Instance;
			world.RecordBossKill(lastGuardian);
			if (Floor == world.MaxFloorUnlocked && Floor < FloorDefs.Count) {
				world.MaxFloorUnlocked++;
				TerralayerWorld.Sync();
				Chat.Announce(Loc.T("A new floor opens: {0}. The Gatekeeper can now send you there.", FloorDefs.Get(world.MaxFloorUnlocked).Name), new Color(120, 220, 255));
			}

			string next = Floor >= FloorDefs.Count ? Loc.T("the Depths are conquered! Step into the gold rift to return in glory") : Loc.T("step into the purple rift to descend, or the gold rift to bank your spoils and go home");
			Chat.Announce(Loc.T("The guardian of the {0} has fallen! A chest appears; {1}.", Plan.Info.Name, next), new Color(255, 215, 80));
			// 1.3.4.1: the whole party shares the kill for their quests; the trophy still goes to those in the arena.
			foreach (Player p in RunParty())
				TerralayerNet.SendGuardianSlain(p, Floor, inArena.Contains(p));
			guardianSlots.Clear();
			Sync();
		}

		private void ResetGuardian()
		{
			Guardian = GuardianState.Dormant;
			guardianKilled = false;
			EndForcedNight();
			Sync();
		}

		private static void DespawnGuardians()
		{
			for (int i = 0; i < Main.maxNPCs; i++) {
				NPC npc = Main.npc[i];
				if (npc.active && npc.GetGlobalNPC<DepthsNPC>().Guardian) {
					npc.active = false;
					if (Main.netMode == NetmodeID.Server)
						NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
				}
			}
		}

		/// <summary>Several vanilla bosses flee or enrage in daylight. The arena is deep underground, so we hold midnight during the fight.</summary>
		private void StartForcedNight()
		{
			if (forcingNight)
				return;
			forcingNight = true;
			savedDayTime = Main.dayTime;
			savedTime = Main.time;
			// 1.3.4.1: midnight straight away, so the sync that announces the awakening already carries the night (it
			// used to start on the next tick, and clients heard about it only when the guardian spawned).
			Main.dayTime = false;
			Main.time = 16200;
		}

		private void EndForcedNight()
		{
			if (!forcingNight)
				return;
			forcingNight = false;
			Main.dayTime = savedDayTime;
			Main.time = savedTime;
			Sync();
		}
	}
}
