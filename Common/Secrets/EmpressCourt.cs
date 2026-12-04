using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Depths.Rooms;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Secrets
{
	/// <summary>
	/// 1.3.3, the Empress's Court: the last secret. Once a family holds the Rod of Discord, the Cartographer's chart of
	/// floor 5 reveals a prismatic rift in one of that floor's rooms. It leads to the Court, a huge hallowed hall far from
	/// the Depths. There the Empress of Light is fought twice: by night, then (the sun forced up) by day, enraged, as in
	/// vanilla. Beating the daytime Empress unlocks the Empress classes; beating her as each of the four unlocks the
	/// Terraprisma Sovereign. Server-authoritative (singleplayer runs it locally); clients learn the state from NetSend.
	/// </summary>
	public class EmpressCourt : ModSystem
	{
		public static EmpressCourt Instance => ModContent.GetInstance<EmpressCourt>();

		public enum CourtState : byte { Idle, Night, Dawn, Day, Won }

		public CourtState State;
		/// <summary>The hall has been carved into this world (saved; it's built once, the first time anyone enters).</summary>
		public bool Built;

		private int timer;
		private int away;
		private int current = -1;
		private bool forcing, savedDay;
		private double savedTime;

		/// <summary>A fight is on (night, dawn or day).</summary>
		public bool Active => State is CourtState.Night or CourtState.Dawn or CourtState.Day;

		public bool Daytime => State is CourtState.Dawn or CourtState.Day;

		// ------------------------------------------------------------------ the hall

		public const int Width = 400;
		public const int Height = 72;

		/// <summary>
		/// Near the world's left edge, in the band Depths rooms never use: sky rooms end 30 tiles above the surface line and
		/// underground rooms start 50 below it, and the hall's shell fills exactly that gap. Floor layouts (and speedrun
		/// seeds) are unchanged.
		/// </summary>
		public static Rectangle Area => new(80, (int)Main.worldSurface - 26, Width, Height);

		public static Rectangle Shell => new(Area.X - 4, Area.Y - 4, Area.Width + 8, Area.Height + 8);

		/// <summary>The top row of the floor (stand on the row above).</summary>
		public static int FloorY => Area.Bottom - 6;

		public static Point ReturnPortal => new(Area.X + 12, FloorY);

		public static Vector2 Arrival(Player p) => new((Area.X + 28) * 16 + 8 - p.width / 2f, FloorY * 16 - p.height - 1);

		private static Vector2 EmpressSpawn => new(Area.Center.X * 16, (Area.Y + 18) * 16);

		/// <summary>The fight's reach: the hall and a margin.</summary>
		public static bool InCourt(Vector2 worldPos)
		{
			Rectangle s = Shell;
			s.Inflate(12, 12);
			return s.Contains(worldPos.ToTileCoordinates());
		}

		private void Build()
		{
			Gen.Run(() => {
				Rectangle shell = Shell, a = Area;
				Gen.ClearEntities(shell);
				Gen.Reset(shell, TileID.PearlstoneBrick, WallID.PearlstoneBrick);
				Gen.Air(a);
				// The floor: pearlstone brick with a crystal inlay every dozen tiles.
				Gen.Solid(new Rectangle(a.X, FloorY, a.Width, a.Bottom - FloorY), TileID.PearlstoneBrick);
				for (int x = a.X + 6; x < a.Right - 6; x += 12)
					Gen.Solid(new Rectangle(x, FloorY, 3, 1), TileID.CrystalBlock);
				// Four tiers of platforms to fight from, staggered.
				for (int tier = 1; tier <= 4; tier++) {
					int y = FloorY - 12 * tier;
					for (int x = a.X + 18 + (tier % 2) * 22; x < a.Right - 30; x += 44)
						Gen.Platform(x, y, 24, 30);
				}
				// Light: torches along the floor, mid-height and under the ceiling.
				for (int x = a.X + 4; x < a.Right - 4; x += 20) {
					Gen.Torch(x, FloorY - 3, 20);
					Gen.Torch(x + 10, FloorY - 30, 20);
					Gen.Torch(x, a.Y + 6, 20);
				}
				Gen.FrameArea(shell);
				Gen.Resync(shell);
			});
		}

		// ------------------------------------------------------------------ the floor-5 rift

		private static int cachedSeed = int.MinValue, cachedRoom = -1;
		private static Point cachedSpot;

		/// <summary>Which room of this floor hides the prismatic rift, and where in it. Floor 5 only; fixed per layout.</summary>
		public static bool PortalSpot(out int room, out Point spot)
		{
			var depths = DepthsSystem.Instance;
			room = -1;
			spot = default;
			if (depths.Plan == null || depths.Floor != FloorDefs.Count)
				return false;
			if (cachedSeed != depths.Plan.Seed) {
				var rng = new Random(depths.Plan.Seed ^ 0x5EC2E7);
				var candidates = depths.Plan.Rooms.Where(r => r.Kind is not (RoomKind.Start or RoomKind.Boss)).ToList();
				if (candidates.Count == 0)
					return false;
				RoomPlan r = candidates[rng.Next(candidates.Count)];
				cachedRoom = r.Id;
				cachedSpot = r.Feature;
				for (int tries = 0; tries < 12; tries++)
					if (RoomArchetype.FindFloorSpot(r.Interior, rng, 3, out Point s, 6) && !ChestNear(s)) {
						cachedSpot = s;
						cachedSeed = depths.Plan.Seed; // only cached once the room's tiles are there to stand on
						break;
					}
			}
			room = cachedRoom;
			spot = cachedSpot;
			return room >= 0;
		}

		/// <summary>Any chest within reach of this spot? (The rift keeps the same clearance chests keep from rifts.)</summary>
		private static bool ChestNear(Point p)
		{
			int r = DungeonBuilder.PortalClearance + 2;
			for (int x = p.X - r; x <= p.X + r; x++)
				for (int y = p.Y - 6; y <= p.Y; y++)
					if (Gen.InWorld(x, y) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Containers)
						return true;
			return false;
		}

		/// <summary>Does this player see the prismatic rift? Floor 5, its chart in use, and the Rod of Discord claimed.</summary>
		public static bool PortalShown(LegacyPlayer lp) =>
			TerralayerWorld.Active && lp.InRun && lp.ChartActive && DepthsSystem.Instance.Floor == FloorDefs.Count
			&& lp.Player.GetModPlayer<SecretPlayer>().RodOfDiscord && !Speedrun.ChallengeWorld.Active;

		// ------------------------------------------------------------------ the fight

		/// <summary>Someone steps through: builds the hall if needed and (if no fight is on) begins the night. Returns where to stand.</summary>
		public Vector2 Start(Player p)
		{
			if (!Built) {
				Build();
				Built = true;
			}
			if (!Active) {
				State = CourtState.Night;
				timer = 5 * 60;
				away = 0;
				current = -1;
				ForceTime(day: false);
				Chat.Announce(Loc.T("The light bends around you. This is the Empress's Court... and night is falling."), new Color(255, 175, 235));
				Sync();
			}
			return Arrival(p);
		}

		public override void PostUpdateWorld()
		{
			if (!TerralayerWorld.Active)
				return;
			if (!Active) {
				EndForcedTime();
				return;
			}
			ForceTime(Daytime);

			var inside = Main.player.Where(pl => pl.active && !pl.dead && InCourt(pl.Center)).ToList();
			if (inside.Count == 0) {
				if (Main.player.Any(pl => pl.active && !pl.dead) && away++ < 5 * 60) {
					if (away == 1)
						Chat.Announce(Loc.T("The Empress's light wavers... return to her Court!"), new Color(255, 175, 235));
					return;
				}
				Reset(Loc.T("The Court's light fades. The Empress will wait for you to return."));
				return;
			}
			away = 0;

			// She fled (or was removed) without falling: she returns shortly.
			if (current >= 0 && (!Main.npc[current].active || Main.npc[current].type != NPCID.HallowBoss)) {
				current = -1;
				timer = 4 * 60;
				Chat.Announce(Loc.T("The Empress withdraws... but the Court is not finished with you."), new Color(255, 175, 235));
			}
			if (current < 0 && --timer <= 0)
				SpawnEmpress(inside[Main.rand.Next(inside.Count)], Daytime ? (byte)2 : (byte)1);
		}

		private void SpawnEmpress(Player target, byte phase)
		{
			if (phase == 2 && State == CourtState.Dawn) {
				State = CourtState.Day;
				Sync();
			}
			Vector2 at = EmpressSpawn;
			int index = DepthsSystem.SpawnGate(() => NPC.NewNPC(NPC.GetBossSpawnSource(target.whoAmI), (int)at.X, (int)at.Y, NPCID.HallowBoss, Target: target.whoAmI));
			if (index >= Main.maxNPCs)
				return;
			NPC npc = Main.npc[index];
			npc.GetGlobalNPC<DepthsNPC>().CourtPhase = phase;
			// A floor-5 guardian's life, by night and by day. By day she hits as hard as vanilla's enraged Empress
			// (capped for heirs in the Court; see LegacyPlayer.HitCap).
			npc.lifeMax = FloorBalance.GuardianLife(NPCID.HallowBoss, new int[] { NPCID.HallowBoss }, FloorDefs.Count, 1f, npc);
			npc.life = npc.lifeMax;
			npc.netUpdate = true;
			current = index;
			Chat.Announce(phase == 1 ? Loc.T("The Empress of Light has awoken!") : Loc.T("The Empress of Light returns, blazing with daylight!"), phase == 1 ? new Color(175, 75, 255) : new Color(255, 230, 120));
		}

		/// <summary>From DepthsNPC.OnKill (server or singleplayer).</summary>
		public void OnEmpressSlain(NPC npc, byte phase)
		{
			current = -1;
			var rng = new Random(Main.rand.Next());
			if (phase == 1) {
				State = CourtState.Dawn;
				timer = 6 * 60;
				ForceTime(day: true);
				Drop(npc, rng, NightDyeChance, NightMaskChance, 0f, 0f, daytime: false);
				Chat.Announce(Loc.T("The Empress falls... and the sun tears through the night. She will rise again, in daylight!"), new Color(255, 230, 120));
				Sync();
				return;
			}
			State = CourtState.Won;
			EndForcedTime();
			Drop(npc, rng, 1f, DayMaskChance, DayWingsChance, DayPetChance, daytime: true);
			Chat.Announce(Loc.T("The daytime Empress of Light is defeated! Her treasures answer your house. The rift home waits at the hall's west end."), Main.DiscoColor);
			foreach (Player p in Main.player.Where(pl => pl.active && InCourt(pl.Center))) {
				if (Main.netMode == NetmodeID.Server)
					TerralayerNet.SendCourtWon(p);
				else if (p.whoAmI == Main.myPlayer)
					p.GetModPlayer<SecretPlayer>().OnCourtVictory();
			}
			Sync();
		}

		// ------------------------------------------------------------------ her themed drops

		public const float NightDyeChance = 0.35f, NightMaskChance = 0.15f;
		public const float DayMaskChance = 0.40f, DayWingsChance = 0.15f, DayPetChance = 0.25f;
		/// <summary>The share of daytime dye drops that are her own Prismatic Dye (the rest are rainbow dyes).</summary>
		public const float PrismaticShare = 0.35f;

		private static readonly int[] RainbowDyes = { ItemID.RainbowDye, ItemID.IntenseRainbowDye, ItemID.LivingRainbowDye, ItemID.MidnightRainbowDye };

		private static void Drop(NPC npc, Random rng, float dyeChance, float maskChance, float wingsChance, float petChance, bool daytime)
		{
			var source = new EntitySource_Misc("TerralayerCourt");
			var got = new List<string>();
			void Give(int type)
			{
				Item.NewItem(source, npc.Hitbox, type);
				got.Add(Lang.GetItemNameValue(type));
			}
			if (rng.NextDouble() < dyeChance)
				Give(daytime && rng.NextDouble() < PrismaticShare ? ItemID.HallowBossDye : RainbowDyes[rng.Next(RainbowDyes.Length)]);
			if (rng.NextDouble() < maskChance)
				Give(ItemID.FairyQueenMask);
			if (rng.NextDouble() < wingsChance)
				Give(ItemID.RainbowWings);
			if (rng.NextDouble() < petChance)
				Give(ItemID.FairyQueenPetItem);
			if (got.Count > 0)
				Chat.Announce(Loc.T("The Empress leaves behind: ") + string.Join(", ", got) + ".", new Color(255, 175, 235));
		}

		// ------------------------------------------------------------------ housekeeping

		private void Reset(string message)
		{
			if (current >= 0 && Main.npc[current].active && Main.npc[current].type == NPCID.HallowBoss) {
				Main.npc[current].active = false;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, current);
			}
			current = -1;
			State = CourtState.Idle;
			EndForcedTime();
			Chat.Announce(message, Color.Gray);
			Sync();
		}

		private void ForceTime(bool day)
		{
			if (!forcing) {
				forcing = true;
				savedDay = Main.dayTime;
				savedTime = Main.time;
			}
			Main.dayTime = day;
			Main.time = day ? 27000 : 16200; // noon (she flees from the evening) or midnight
		}

		private void EndForcedTime()
		{
			if (!forcing)
				return;
			forcing = false;
			Main.dayTime = savedDay;
			Main.time = savedTime;
			Sync();
		}

		private static void Sync()
		{
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.WorldData);
		}

		public override void ClearWorld()
		{
			State = CourtState.Idle;
			Built = false;
			current = -1;
			forcing = false;
			cachedSeed = int.MinValue;
		}

		public override void SaveWorldData(TagCompound tag)
		{
			if (Built)
				tag["courtBuilt"] = true;
		}

		public override void LoadWorldData(TagCompound tag) => Built = tag.ContainsKey("courtBuilt");

		public override void NetSend(BinaryWriter writer)
		{
			writer.Write((byte)State);
			writer.Write(Built);
		}

		public override void NetReceive(BinaryReader reader)
		{
			State = (CourtState)reader.ReadByte();
			Built = reader.ReadBoolean();
		}
	}
}
