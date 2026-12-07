using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Systems;
using Terralayer.Common.World;
using Terralayer.Content.Projectiles;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Players
{
	/// <summary>
	/// The eight class abilities. Each is meant to change how a fight plays, not just add a number:
	/// Aegis Charge (dash + guard), Arrowstorm (zone denial), Arcane Orbit (orbiting turrets), Shade Step (blink +
	/// ambush crit), Earthshatter (slam + shockwaves + rage), Spirit Pack (temporary wolves), Rift Jump (travel to any
	/// explored room) and Rewind (undo the last three seconds).
	/// </summary>
	public partial class LegacyPlayer
	{
		// Guardian
		private int chargeTicks;
		private int chargeDir;
		private readonly HashSet<int> chargeHit = new();
		public int BulwarkTicks;

		// Marksman
		private int stormTicks;
		private Vector2 stormTarget;
		private float stormTop;

		// Shadow
		public int AmbushTicks;

		// Warrior
		private int slamTicks;
		public int RageTicks;
		private int rageHealCooldown;
		private readonly List<(uint at, Vector2 pos, int damage)> quakes = new();

		// Beastmaster
		public int PackTicks;

		// Riftwalker
		/// <summary>What the room picker on the map is choosing for: a Rift Jump, or a Wayshard's channel (1.3.2).</summary>
		public enum RiftPickMode { None, Ability, Wayshard }
		private RiftPickMode riftPick;
		public RiftPickMode PickMode => riftPick;

		/// <summary>The floor map is open waiting for a destination (Rift Jump or Wayshard). Setting it false closes it.</summary>
		public bool RiftSelecting
		{
			get => riftPick != RiftPickMode.None;
			set => riftPick = value ? (riftPick == RiftPickMode.None ? RiftPickMode.Ability : riftPick) : RiftPickMode.None;
		}

		private int surgeTicks;

		// Corsair (secret, 1.3.3)
		public int BroadsideTicks;

		// Lunarch (secret, 1.3.3)
		public int MoonfallTicks;
		private int moonfallRain;
		private Vector2 moonfallTarget;
		private float moonfallTop;

		// Empress (secret, 1.3.3)
		public int RadianceTicks;

		// Clarity (room reward, 1.3.3): charge builds faster for a while.
		public const int ClarityDuration = 2 * 60 * 60;
		public const int ClarityCharge = 25;
		public const float ClarityRate = 2f;
		public int ClarityTicks;

		// Spelunker (1.3.3)
		public const float SpelunkerGold = 0.25f;
		public const float GoldRushGold = 0.5f;
		public int GoldRushTicks;

		// Wayshard (1.3.2)
		private int wayshardChannel;
		private int wayshardTarget = -1;

		// Chronomancer: a ring of snapshots, one every 6 ticks, covering the last 3 seconds.
		private const int TrailLength = 30;
		private const int TrailInterval = 6;
		private readonly Vector2[] trailPos = new Vector2[TrailLength];
		private readonly int[] trailLife = new int[TrailLength];
		private readonly int[] trailMana = new int[TrailLength];
		private int trailHead;
		private int trailCount;

		public const string AbilitySourceContext = "TerralayerAbility";

		private IEntitySource AbilitySource => Player.GetSource_Misc(AbilitySourceContext);

		private int AbilityDamage(DamageClass cls)
		{
			int floor = Math.Max(1, InRun ? RunFloor : 1);
			return (int)Player.GetDamage(cls).ApplyTo(12 + 12 * (floor - 1));
		}

		public void ResetAbilityState()
		{
			chargeTicks = stormTicks = slamTicks = 0;
			BulwarkTicks = AmbushTicks = RageTicks = PackTicks = surgeTicks = GoldRushTicks = 0;
			BroadsideTicks = MoonfallTicks = moonfallRain = RadianceTicks = 0;
			RiftSelecting = false;
			wayshardChannel = 0;
			wayshardTarget = -1;
			quakes.Clear();
			trailCount = 0;
			Player.immuneNoBlink = false;
		}

		// ------------------------------------------------------------------ activation

		private void ToggleAbility()
		{
			if (Player.dead || PendingHeirChoice || Heir == null || Player.CCed || abilityTapCooldown > 0)
				return;
			abilityTapCooldown = 12;
			if (RiftSelecting) {
				RiftSelecting = false; // pressing it again closes the map
				return;
			}
			ClassInfo info = AbilityInfo;

			if (info.Kind == AbilityKind.Sustained) {
				if (AbilityOn) {
					AbilityOn = false;
					return;
				}
				if (Charge < ClassDefs.SustainMinimum) {
					CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Not enough charge"));
					return;
				}
				AbilityOn = true;
				RelicEffects.OnAbility(this, ClassDefs.SustainMinimum); // 1.4: Cracked Hourglass
			}
			else {
				if (Charge < info.Cost) {
					CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Not enough charge"));
					return;
				}
				bool used = AbilityClass switch {
					HeirClass.Knight => AegisCharge(),
					HeirClass.Ranger => Arrowstorm(),
					HeirClass.Shadowblade => ShadeStep(),
					HeirClass.Berserker => Earthshatter(),
					HeirClass.Beastcaller => SpiritPack(),
					HeirClass.Riftwalker => RiftJump(),
					HeirClass.Chronomancer => Rewind(),
					HeirClass.Fishron => Typhoon(),
					HeirClass.Spelunker => GoldRush(),
					HeirClass.Corsair => Broadside(),
					HeirClass.Discordant => Discord(),
					HeirClass.Lunarch => Moonfall(),
					HeirClass.Empress => PrismaticRain(),
					_ => false
				};
				if (!used)
					return;
				Charge -= info.Cost;
				RelicEffects.OnAbility(this, info.Cost); // 1.4: Cracked Hourglass
			}
			Announce(info);
		}

		private void Announce(ClassInfo info)
		{
			CombatText.NewText(Player.Hitbox, info.Color, info.AbilityName + "!");
			SoundEngine.PlaySound(SoundID.Item4, Player.Center);
			for (int i = 0; i < 16; i++) {
				Dust d = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.MagicMirror);
				d.velocity *= 1.5f;
				d.noGravity = true;
			}
		}

		// ------------------------------------------------------------------ Guardian: Aegis Charge

		private bool AegisCharge()
		{
			chargeDir = Main.MouseWorld.X >= Player.Center.X ? 1 : -1;
			chargeTicks = 20;
			chargeHit.Clear();
			Player.direction = chargeDir;
			SoundEngine.PlaySound(SoundID.Item74, Player.Center);
			return true;
		}

		private void TickCharge()
		{
			if (chargeTicks <= 0)
				return;
			chargeTicks--;
			Player.immune = true;
			Player.immuneTime = Math.Max(Player.immuneTime, 6);
			Player.immuneNoBlink = true;

			Rectangle hit = Player.Hitbox;
			hit.Inflate(14, 8);
			int damage = (int)(AbilityDamage(DamageClass.Melee) * 2.5f);
			foreach (NPC n in Main.ActiveNPCs) {
				if (n.friendly || n.dontTakeDamage || n.lifeMax <= 5 || chargeHit.Contains(n.whoAmI) || !hit.Intersects(n.Hitbox))
					continue;
				chargeHit.Add(n.whoAmI);
				Player.ApplyDamageToNPC(n, damage, 10f, chargeDir, crit: false, DamageClass.Melee);
				SoundEngine.PlaySound(SoundID.NPCHit4, n.Center);
			}
			for (int i = 0; i < 3; i++) {
				Dust d = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.BlueTorch);
				d.velocity = new Vector2(-chargeDir * Main.rand.NextFloat(2f, 5f), Main.rand.NextFloat(-1f, 1f));
				d.noGravity = true;
				d.scale = 1.6f;
			}
			if (chargeTicks == 0) {
				Player.immuneNoBlink = false;
				BulwarkTicks = 180;
				CombatText.NewText(Player.Hitbox, new Color(150, 180, 255), Loc.T("Bulwark!"));
			}
		}

		// ------------------------------------------------------------------ Marksman: Arrowstorm

		private bool Arrowstorm()
		{
			Vector2 target = Main.MouseWorld;
			if (Vector2.Distance(target, Player.Center) > 60 * 16)
				target = Player.Center + Player.DirectionTo(target) * 60 * 16;
			stormTarget = target;
			stormTicks = 120;

			// Arrows fall from just under whatever ceiling is above the target.
			Point t = target.ToTileCoordinates();
			int up = 1;
			while (up < 40 && !WorldGen.SolidTile(t.X, t.Y - up))
				up++;
			stormTop = target.Y - (up - 1) * 16 + 8;

			int away = Main.MouseWorld.X >= Player.Center.X ? -1 : 1;
			Player.velocity = new Vector2(away * 7.5f, -7f);
			Player.immune = true;
			Player.immuneTime = Math.Max(Player.immuneTime, 20);
			return true;
		}

		private void TickStorm()
		{
			if (stormTicks <= 0)
				return;
			stormTicks--;
			if (stormTicks % 3 != 0)
				return;
			var from = new Vector2(stormTarget.X + Main.rand.Next(-150, 151), stormTop);
			if (Collision.SolidCollision(from - new Vector2(4), 8, 8))
				return;
			var to = new Vector2(stormTarget.X + Main.rand.Next(-80, 81), stormTarget.Y);
			Vector2 vel = Vector2.Normalize(to - from) * 18f;
			Projectile.NewProjectile(AbilitySource, from, vel, ProjectileID.FireArrow, (int)(AbilityDamage(DamageClass.Ranged) * 0.75f), 2f, Player.whoAmI);
		}

		// ------------------------------------------------------------------ Shadow: Shade Step

		private bool ShadeStep()
		{
			if (!Blink(20 * 16, 45))
				return false;
			AmbushTicks = 120;
			return true;
		}

		/// <summary>Teleports toward the cursor, stopping at walls. False if there was no room to move.</summary>
		private bool Blink(float range, int immunity)
		{
			Vector2 dir = Player.DirectionTo(Main.MouseWorld);
			float maxDist = Math.Min(range, Vector2.Distance(Player.Center, Main.MouseWorld));
			Vector2 target = Player.position;
			for (float d = 8; d <= maxDist; d += 8) {
				Vector2 next = Player.position + dir * d;
				if (Collision.SolidCollision(next, Player.width, Player.height))
					break;
				target = next;
			}
			if (Vector2.Distance(target, Player.position) < 16)
				return false;
			Teleport(target, TeleportationStyleID.RodOfDiscord);
			Player.immune = true;
			Player.immuneTime = Math.Max(Player.immuneTime, immunity);
			return true;
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			if (AmbushTicks <= 0 || target.friendly)
				return;
			AmbushTicks = 0;
			modifiers.SetCrit();
			modifiers.FinalDamage *= 1.5f;
			for (int i = 0; i < 20; i++) {
				Dust d = Dust.NewDustDirect(target.position, target.width, target.height, DustID.Shadowflame);
				d.velocity *= 2f;
				d.noGravity = true;
			}
			CombatText.NewText(target.Hitbox, new Color(200, 160, 255), Loc.T("Ambush!"), true);
		}

		// ------------------------------------------------------------------ Warrior: Earthshatter

		private bool Earthshatter()
		{
			if (Player.velocity.Y == 0f)
				Shatter();
			else
				slamTicks = 60; // plunge first; the shockwave hits on landing
			return true;
		}

		private void Shatter()
		{
			int damage = (int)(AbilityDamage(DamageClass.Melee) * 1.6f);
			Main.instance.CameraModifiers.Add(new PunchCameraModifier(Player.Center, new Vector2(0f, 1f), 12f, 6f, 24, 1200f, "TerralayerEarthshatter"));
			SoundEngine.PlaySound(SoundID.Item14, Player.Center);
			for (int i = 0; i < 30; i++) {
				Dust d = Dust.NewDustDirect(Player.BottomLeft - new Vector2(16, 8), Player.width + 32, 10, DustID.Smoke);
				d.velocity = new Vector2(Main.rand.NextFloat(-6f, 6f), Main.rand.NextFloat(-3f, 0f));
			}

			// Shockwaves roll outward along the ground both ways, stopping at walls and drops.
			uint now = Main.GameUpdateCount;
			int footY = (int)(Player.Bottom.Y / 16);
			foreach (int dir in new[] { -1, 1 }) {
				int groundY = footY;
				for (int k = 1; k <= 7; k++) {
					int x = (int)(Player.Center.X / 16) + dir * k * 3;
					if (WorldGen.SolidTile(x, groundY - 1) && WorldGen.SolidTile(x, groundY - 2))
						break; // a wall
					int found = -1;
					for (int dy = -2; dy <= 4; dy++)
						if (WorldGen.SolidOrSlopedTile(x, groundY + dy) && !WorldGen.SolidTile(x, groundY + dy - 1)) {
							found = groundY + dy;
							break;
						}
					if (found < 0)
						break; // a drop
					groundY = found;
					quakes.Add((now + (uint)(k * 4), new Vector2(x * 16 + 8, groundY * 16 - 12), damage));
				}
			}
			quakes.Add((now, Player.Bottom - new Vector2(0, 12), damage));
			RageTicks = 300;
			CombatText.NewText(Player.Hitbox, new Color(255, 110, 90), Loc.T("Rage!"));
		}

		private void TickSlam()
		{
			if (slamTicks > 0) {
				slamTicks--;
				Player.immune = true;
				Player.immuneTime = Math.Max(Player.immuneTime, 6);
				if (Player.velocity.Y == 0f || slamTicks == 0) {
					slamTicks = 0;
					Shatter();
				}
			}
			for (int i = quakes.Count - 1; i >= 0; i--) {
				if (quakes[i].at > Main.GameUpdateCount)
					continue;
				Projectile.NewProjectile(AbilitySource, quakes[i].pos, Vector2.Zero, ProjectileID.SolarWhipSwordExplosion, quakes[i].damage, 7f, Player.whoAmI, 0f, 1.1f);
				quakes.RemoveAt(i);
			}
		}

		// ------------------------------------------------------------------ Beastmaster: Spirit Pack

		/// <summary>1.3.3: 8 seconds (was 10), and the pack's own bites no longer refill the charge that summoned it.</summary>
		public const int PackDuration = 8 * 60;

		private bool SpiritPack()
		{
			// 1.3.3: 0.8x ability damage a bite (was 1.1x), and each wolf bites twice a second (was three times).
			int damage = (int)(AbilityDamage(DamageClass.Summon) * 0.8f);
			int type = ModContent.ProjectileType<SpiritWolf>();
			// A fresh howl replaces the pack rather than adding to it: never more than three wolves.
			foreach (Projectile p in Main.ActiveProjectiles)
				if (p.owner == Player.whoAmI && p.type == type)
					p.Kill();
			for (int i = 0; i < 3; i++)
				Projectile.NewProjectile(AbilitySource, Player.Center + new Vector2((i - 1) * 24, -8), new Vector2((i - 1) * 3f, -4f), type, damage, 3f, Player.whoAmI, i);
			PackTicks = PackDuration;
			SoundEngine.PlaySound(SoundID.Item44, Player.Center);
			return true;
		}

		// ------------------------------------------------------------------ Riftwalker: Rift Jump

		private bool RiftJump()
		{
			var depths = DepthsSystem.Instance;
			RoomPlan room = depths.Plan != null ? depths.RoomOf(Player) : null;
			if (!InRun || room == null)
				return Blink(12 * 16, 30); // at home there are no rooms to jump between

			if (room.Id == depths.Plan.BossRoom && depths.Guardian is GuardianState.Awakening or GuardianState.Fighting) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("The arena holds you fast"));
				return false;
			}
			if (!depths.Plan.Rooms.Any(r => CanRiftTo(r.Id))) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("No other explored rooms yet"));
				return false;
			}
			RiftSelecting = true; // opens the full map in pick-a-room mode
			CombatText.NewText(Player.Hitbox, ClassDefs.Get(HeirClass.Riftwalker).Color, Loc.T("Choose a room on the map"));
			return false; // the charge is paid once a room is picked
		}

		/// <summary>Can a Rift Jump land in this room right now? Any room someone has entered, except the one you're in.</summary>
		public bool CanRiftTo(int id)
		{
			var depths = DepthsSystem.Instance;
			if (depths.Plan == null || id < 0 || id >= depths.Rooms.Length)
				return false;
			RoomPlan here = depths.RoomOf(Player);
			if (here == null || here.Id == id || !depths.Rooms[id].Entered)
				return false;
			return !(id == depths.Plan.BossRoom && depths.Guardian is GuardianState.Awakening or GuardianState.Fighting);
		}

		public void CompleteRiftJump(int id)
		{
			RiftSelecting = false;
			ClassInfo info = AbilityInfo;
			if (AbilityClass != HeirClass.Riftwalker || !CanRiftTo(id) || Charge < info.Cost || Player.dead)
				return;
			var depths = DepthsSystem.Instance;
			RiftPlan landing = depths.Plan.Rifts.FirstOrDefault(r => r.Room == id && r.Kind == RiftKind.Link)
				?? depths.Plan.Rifts.FirstOrDefault(r => r.Room == id);
			Point at = landing?.Pos ?? depths.Plan.Rooms[id].Feature;
			Charge -= info.Cost;
			RelicEffects.OnAbility(this, info.Cost); // 1.4: Cracked Hourglass
			Teleport(FloorPlan.StandPosition(at, Player), TeleportationStyleID.TeleporterTile);
			Player.immune = true;
			Player.immuneTime = Math.Max(Player.immuneTime, 60);
			riftCooldown = 30;
			Announce(info);
			if (Class == HeirClass.Riftwalker)
				RiftSurge();
		}

		/// <summary>Riftwalker passive: stepping out of a rift gives two seconds of extra speed.</summary>
		private void RiftSurge() => surgeTicks = 120;

		private void TickRiftSelect()
		{
			if (!RiftSelecting)
				return;
			if (Player.dead || !InRun || Main.playerInventory || Main.mapFullscreen
				|| riftPick == RiftPickMode.Ability && AbilityClass != HeirClass.Riftwalker)
				RiftSelecting = false;
		}

		/// <summary>Is <paramref name="id"/> a valid destination for whatever the picker is open for?</summary>
		public bool CanPickRoom(int id) => riftPick == RiftPickMode.Wayshard ? CanWayshardTo(id) : CanRiftTo(id);

		/// <summary>The player clicked a room on the picker.</summary>
		public void CompletePick(int id)
		{
			if (riftPick == RiftPickMode.Wayshard)
				ChooseWayshardRoom(id);
			else
				CompleteRiftJump(id);
		}

		// ------------------------------------------------------------------ Wayshard (1.3.2)
		// A slow, fragile, single-use Rift Jump for everyone else, so Riftwalkers keep what makes them special: instant,
		// reusable jumps that work even from a sealed room, reach any explored room, and give the speed surge.

		/// <summary>Rooms a Wayshard can reach: explored and cleared, not this one, not a guardian's live arena.</summary>
		public bool CanWayshardTo(int id) => CanRiftTo(id) && DepthsSystem.Instance.Rooms[id].Cleared;

		public bool WayshardChanneling => wayshardChannel > 0;

		/// <summary>Called when a Wayshard is used. Returns true only when the shard was spent right away (attunement).</summary>
		public bool TryUseWayshard()
		{
			if (Player.dead || PendingHeirChoice || Heir == null)
				return false;
			// Anyone with Rift Jump is attuned: the shard becomes a free jump's worth of charge.
			if (AbilityClass == HeirClass.Riftwalker) {
				if (Charge >= MaxCharge - 0.5f) {
					CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Your charge is already full"));
					return false;
				}
				if (!ConsumeWayshard())
					return false;
				Charge = Math.Min(MaxCharge, Charge + Content.Items.Wayshard.AttunedCharge);
				CombatText.NewText(Player.Hitbox, ClassDefs.Get(HeirClass.Riftwalker).Color, Loc.T("+{0} charge", (int)Content.Items.Wayshard.AttunedCharge));
				SoundEngine.PlaySound(SoundID.Item29, Player.Center);
				return true;
			}
			var depths = DepthsSystem.Instance;
			RoomPlan room = depths.Plan != null ? depths.RoomOf(Player) : null;
			if (!InRun || room == null) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Wayshards only work in the Depths"));
				return false;
			}
			if (wayshardChannel > 0 || RiftSelecting)
				return false;
			if (depths.Rooms[room.Id].Locked) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("The rift won't open while this room is sealed"));
				return false;
			}
			if (room.Id == depths.Plan.BossRoom && depths.Guardian is GuardianState.Awakening or GuardianState.Fighting) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("The arena holds you fast"));
				return false;
			}
			if (!depths.Plan.Rooms.Any(r => CanWayshardTo(r.Id))) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("No other cleared rooms yet"));
				return false;
			}
			riftPick = RiftPickMode.Wayshard;
			CombatText.NewText(Player.Hitbox, ClassDefs.Get(HeirClass.Riftwalker).Color, Loc.T("Choose a cleared room on the map"));
			return false; // spent only when the channel completes
		}

		private void ChooseWayshardRoom(int id)
		{
			riftPick = RiftPickMode.None;
			if (!CanWayshardTo(id) || Player.dead)
				return;
			wayshardTarget = id;
			wayshardChannel = Content.Items.Wayshard.ChannelTicks;
			CombatText.NewText(Player.Hitbox, ClassDefs.Get(HeirClass.Riftwalker).Color, Loc.T("The rift opens..."));
			SoundEngine.PlaySound(SoundID.Item46, Player.Center);
		}

		private void CancelWayshard(string why)
		{
			if (wayshardChannel <= 0)
				return;
			wayshardChannel = 0;
			wayshardTarget = -1;
			CombatText.NewText(Player.Hitbox, Color.OrangeRed, why);
			SoundEngine.PlaySound(SoundID.Item10, Player.Center);
		}

		private void TickWayshard()
		{
			if (wayshardChannel <= 0)
				return;
			var depths = DepthsSystem.Instance;
			RoomPlan here = depths.Plan != null ? depths.RoomOf(Player) : null;
			if (Player.dead || !InRun || here == null) {
				CancelWayshard(Loc.T("The rift collapses"));
				return;
			}
			if (depths.Rooms[here.Id].Locked) {
				CancelWayshard(Loc.T("The room seals: the rift collapses"));
				return;
			}
			// A shrinking ring of rift light while it opens.
			float progress = 1f - wayshardChannel / (float)Content.Items.Wayshard.ChannelTicks;
			for (int i = 0; i < 2; i++) {
				Vector2 off = Main.rand.NextVector2CircularEdge(1f, 1f) * (48f - 30f * progress);
				Dust d = Dust.NewDustPerfect(Player.Center + off, DustID.Electric, -off * 0.04f, 0, ClassDefs.Get(HeirClass.Riftwalker).Color, 0.9f);
				d.noGravity = true;
			}
			if (--wayshardChannel > 0)
				return;
			int target = wayshardTarget;
			wayshardTarget = -1;
			if (!CanWayshardTo(target)) {
				CombatText.NewText(Player.Hitbox, Color.OrangeRed, Loc.T("That room can't be reached any more"));
				return;
			}
			if (!ConsumeWayshard()) {
				CombatText.NewText(Player.Hitbox, Color.OrangeRed, Loc.T("You no longer carry a Wayshard"));
				return;
			}
			RiftPlan landing = depths.Plan.Rifts.FirstOrDefault(r => r.Room == target && r.Kind == RiftKind.Link)
				?? depths.Plan.Rifts.FirstOrDefault(r => r.Room == target);
			Point at = landing?.Pos ?? depths.Plan.Rooms[target].Feature;
			Teleport(FloorPlan.StandPosition(at, Player), TeleportationStyleID.TeleporterTile);
			Player.immune = true;
			Player.immuneTime = Math.Max(Player.immuneTime, 60);
			riftCooldown = 30;
			// No Rift Surge: that stays the Riftwalker's.
		}

		private bool ConsumeWayshard()
		{
			int type = ModContent.ItemType<Content.Items.Wayshard>();
			for (int i = 0; i < Player.inventory.Length; i++) {
				Item it = Player.inventory[i];
				if (it.type != type || it.stack <= 0)
					continue;
				if (--it.stack <= 0)
					it.TurnToAir(fullReset: true);
				return true;
			}
			return false;
		}

		/// <summary>A hit breaks a Wayshard's channel (the shard isn't spent).</summary>
		public override void OnHurt(Player.HurtInfo info)
		{
			if (Player.whoAmI == Main.myPlayer)
				TrialsHurt();
			if (Player.whoAmI == Main.myPlayer && wayshardChannel > 0)
				CancelWayshard(Loc.T("Hit! The rift collapses"));
		}

		// ------------------------------------------------------------------ Chronomancer: Rewind

		private void RecordTrail()
		{
			if (Player.dead) {
				trailCount = 0;
				return;
			}
			if (Main.GameUpdateCount % TrailInterval != 0)
				return;
			trailPos[trailHead] = Player.position;
			trailLife[trailHead] = Player.statLife;
			trailMana[trailHead] = Player.statMana;
			trailHead = (trailHead + 1) % TrailLength;
			trailCount = Math.Min(trailCount + 1, TrailLength);
		}

		private bool Rewind()
		{
			if (trailCount < 5) {
				CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Nothing to rewind yet"));
				return false;
			}
			var depths = DepthsSystem.Instance;
			RoomPlan here = depths.Plan != null ? depths.RoomOf(Player) : null;

			// The oldest snapshot first (about three seconds ago), newer ones if that spot is now somewhere else.
			for (int k = trailCount; k >= 5; k--) {
				int idx = ((trailHead - k) % TrailLength + TrailLength) % TrailLength;
				Vector2 pos = trailPos[idx];
				Point tile = (pos + Player.Size / 2f).ToTileCoordinates();
				if (here != null && depths.Plan.RoomAt(tile)?.Id != here.Id)
					continue;
				if (Collision.SolidCollision(pos, Player.width, Player.height))
					continue;

				for (float t = 0; t <= 1f; t += 0.05f) {
					Dust d = Dust.NewDustPerfect(Vector2.Lerp(Player.Center, pos + Player.Size / 2f, t), DustID.GoldFlame, Vector2.Zero, 100, default, 1.4f);
					d.noGravity = true;
				}
				Teleport(pos, TeleportationStyleID.PotionOfReturn);
				if (trailLife[idx] > Player.statLife) {
					int heal = trailLife[idx] - Player.statLife;
					Player.statLife = Math.Min(Player.statLifeMax2, trailLife[idx]);
					Player.HealEffect(heal);
				}
				if (trailMana[idx] > Player.statMana) {
					int mana = trailMana[idx] - Player.statMana;
					Player.statMana = Math.Min(Player.statManaMax2, trailMana[idx]);
					Player.ManaEffect(mana);
				}
				for (int b = Player.buffType.Length - 1; b >= 0; b--) {
					int type = Player.buffType[b];
					if (type > 0 && Main.debuff[type] && type != BuffID.PotionSickness && type != BuffID.ManaSickness && !BuffID.Sets.NurseCannotRemoveDebuff[type])
						Player.DelBuff(b);
				}
				Player.immune = true;
				Player.immuneTime = Math.Max(Player.immuneTime, 45);
				SoundEngine.PlaySound(SoundID.Item6, Player.Center);
				trailCount = 0;
				return true;
			}
			CombatText.NewText(Player.Hitbox, Color.Gray, Loc.T("Time won't bend here"));
			return false;
		}

		// ------------------------------------------------------------------ Tidecaller: Typhoon

		private bool Typhoon()
		{
			Vector2 aim = Player.DirectionTo(Main.MouseWorld);
			int damage = (int)(AbilityDamage(DamageClass.Magic) * 0.9f);
			for (int i = -3; i < 3; i++)
				Projectile.NewProjectile(AbilitySource, Player.Center, aim.RotatedBy(MathHelper.ToRadians(12 * i + 6)) * 9f, ProjectileID.Typhoon, damage, 4f, Player.whoAmI);
			SoundEngine.PlaySound(SoundID.Item84, Player.Center);
			return true;
		}

		// ------------------------------------------------------------------ Spelunker: Gold Rush (1.3.3)

		private bool GoldRush()
		{
			Vector2 aim = Player.DirectionTo(Main.MouseWorld);
			int damage = (int)(AbilityDamage(DamageClass.Melee) * 0.8f);
			for (int i = 0; i < 7; i++) {
				Vector2 v = aim.RotatedBy(MathHelper.ToRadians(-24 + 8 * i)) * Main.rand.NextFloat(10f, 13f);
				Projectile.NewProjectile(AbilitySource, Player.Center, v, ProjectileID.GoldCoin, damage, 3f, Player.whoAmI);
			}
			// Gild everything close by: Midas makes them drop more coins.
			foreach (NPC n in Main.ActiveNPCs)
				if (!n.friendly && !n.townNPC && n.lifeMax > 5 && Vector2.Distance(n.Center, Player.Center) < 25 * 16)
					n.AddBuff(BuffID.Midas, 600);
			GoldRushTicks = 8 * 60;
			for (int i = 0; i < 30; i++) {
				Dust d = Dust.NewDustPerfect(Player.Center, DustID.GoldCoin, Main.rand.NextVector2Circular(6f, 6f), 0, default, 1.2f);
				d.noGravity = true;
			}
			SoundEngine.PlaySound(SoundID.Coins, Player.Center);
			SoundEngine.PlaySound(SoundID.Item37, Player.Center);
			return true;
		}

		// ------------------------------------------------------------------ Corsair: Broadside (secret, 1.3.3)

		private bool Broadside()
		{
			Vector2 aim = Player.DirectionTo(Main.MouseWorld);
			int damage = (int)(AbilityDamage(DamageClass.Ranged) * 1.4f);
			for (int i = 0; i < 6; i++) {
				Vector2 v = aim.RotatedBy(MathHelper.ToRadians(-15 + 6 * i)) * Main.rand.NextFloat(13f, 16f);
				Projectile.NewProjectile(AbilitySource, Player.Center, v, ProjectileID.CannonballFriendly, damage, 8f, Player.whoAmI);
			}
			BroadsideTicks = 5 * 60;
			for (int i = 0; i < 24; i++) {
				Dust d = Dust.NewDustPerfect(Player.Center + aim * 16f, DustID.Smoke, aim.RotatedByRandom(0.6f) * Main.rand.NextFloat(2f, 6f), 80, default, 1.6f);
				d.noGravity = true;
			}
			Main.instance.CameraModifiers.Add(new PunchCameraModifier(Player.Center, -aim, 6f, 6f, 14, 800f, "TerralayerBroadside"));
			SoundEngine.PlaySound(SoundID.Item14, Player.Center);
			SoundEngine.PlaySound(SoundID.Item38, Player.Center);
			return true;
		}

		// ------------------------------------------------------------------ Discordant: Discord (secret, 1.3.3)

		private bool Discord()
		{
			Vector2 from = Player.Center;
			if (!Blink(25 * 16, 60))
				return false;
			ChaosBurst(from, confuse: false);
			ChaosBurst(Player.Center, confuse: true);
			SoundEngine.PlaySound(SoundID.Item8, Player.Center);
			return true;
		}

		private void ChaosBurst(Vector2 at, bool confuse)
		{
			int damage = (int)(AbilityDamage(DamageClass.Magic) * 0.7f);
			for (int i = 0; i < 8; i++) {
				Vector2 v = (MathHelper.TwoPi * i / 8f).ToRotationVector2() * 7f;
				Projectile.NewProjectile(AbilitySource, at, v, ProjectileID.CrystalShard, damage, 2f, Player.whoAmI);
			}
			for (int i = 0; i < 30; i++) {
				Dust d = Dust.NewDustPerfect(at, i % 2 == 0 ? DustID.PinkTorch : DustID.CrystalPulse, Main.rand.NextVector2CircularEdge(5f, 5f), 0, default, 1.4f);
				d.noGravity = true;
			}
			if (!confuse)
				return;
			foreach (NPC n in Main.ActiveNPCs)
				if (!n.friendly && !n.townNPC && n.lifeMax > 5 && !n.boss && Vector2.Distance(n.Center, at) < 12 * 16)
					n.AddBuff(BuffID.Confused, 3 * 60);
		}

		// ------------------------------------------------------------------ Lunarch: Moonfall (secret, 1.3.3)

		private bool Moonfall()
		{
			Vector2 target = Main.MouseWorld;
			if (Vector2.Distance(target, Player.Center) > 60 * 16)
				target = Player.Center + Player.DirectionTo(target) * 60 * 16;
			moonfallTarget = target;
			moonfallRain = 90;
			// Arrows fall from just under whatever ceiling is above the target, as Arrowstorm's do.
			Point t = target.ToTileCoordinates();
			int up = 1;
			while (up < 40 && !WorldGen.SolidTile(t.X, t.Y - up))
				up++;
			moonfallTop = target.Y - (up - 1) * 16 + 8;
			MoonfallTicks = 90 + 5 * 60;
			SoundEngine.PlaySound(SoundID.Item105, Player.Center);
			return true;
		}

		private void TickMoonfall()
		{
			if (moonfallRain <= 0)
				return;
			moonfallRain--;
			if (moonfallRain % 3 != 0)
				return;
			var from = new Vector2(moonfallTarget.X + Main.rand.Next(-110, 111), moonfallTop);
			if (Collision.SolidCollision(from - new Vector2(4), 8, 8))
				return;
			var to = new Vector2(moonfallTarget.X + Main.rand.Next(-50, 51), moonfallTarget.Y);
			Vector2 vel = Vector2.Normalize(to - from) * 20f;
			Projectile.NewProjectile(AbilitySource, from, vel, ProjectileID.MoonlordArrow, (int)(AbilityDamage(DamageClass.Ranged) * 0.85f), 3f, Player.whoAmI);
		}

		// ------------------------------------------------------------------ Empress: Prismatic Rain (secret, 1.3.3)

		private bool PrismaticRain()
		{
			Vector2 cursor = Main.MouseWorld;
			var near = new List<NPC>();
			foreach (NPC n in Main.ActiveNPCs)
				if (n.CanBeChasedBy() && Vector2.Distance(n.Center, cursor) < 30 * 16)
					near.Add(n);
			var targets = near.OrderBy(n => Vector2.Distance(n.Center, cursor)).Take(10).Select(n => n.Center).ToList();
			if (targets.Count == 0)
				targets.Add(cursor);
			int damage = (int)(AbilityDamage(DamageClass.Magic) * 1.6f);
			foreach (Vector2 to in targets) {
				// From just under the ceiling above the target (at most 24 tiles up), so it never starts inside rock.
				Point t = to.ToTileCoordinates();
				int up = 1;
				while (up < 24 && !WorldGen.SolidTile(t.X, t.Y - up))
					up++;
				var from = new Vector2(to.X + Main.rand.Next(-48, 49), to.Y - (up - 1) * 16 + 8);
				Vector2 vel = Vector2.Normalize(to - from + new Vector2(0.01f, 0f)) * 18f;
				Projectile.NewProjectile(AbilitySource, from, vel, ProjectileID.HallowStar, damage, 4f, Player.whoAmI);
				for (int i = 0; i < 8; i++) {
					Dust d = Dust.NewDustPerfect(from, DustID.RainbowMk2, Main.rand.NextVector2Circular(3f, 3f), 0, Main.hslToRgb(Main.rand.NextFloat(), 1f, 0.7f), 1.1f);
					d.noGravity = true;
				}
			}
			RadianceTicks = 5 * 60;
			SoundEngine.PlaySound(SoundID.Item105, Player.Center);
			return true;
		}

		// ------------------------------------------------------------------ per tick

		/// <summary>Local player, every tick (from PostUpdate).</summary>
		private void UpdateAbilities()
		{
			TickCharge();
			TickStorm();
			TickSlam();
			TickRiftSelect();
			TickWayshard();
			TickMoonfall();
			RecordTrail();
			if (BulwarkTicks > 0) BulwarkTicks--;
			if (AmbushTicks > 0) AmbushTicks--;
			if (RageTicks > 0) RageTicks--;
			if (PackTicks > 0) PackTicks--;
			if (GoldRushTicks > 0) GoldRushTicks--;
			if (ClarityTicks > 0) ClarityTicks--;
			if (BroadsideTicks > 0) BroadsideTicks--;
			if (MoonfallTicks > 0) MoonfallTicks--;
			if (RadianceTicks > 0) RadianceTicks--;
			if (surgeTicks > 0) surgeTicks--;
			if (rageHealCooldown > 0) rageHealCooldown--;

			if (AbilityOn && AbilityClass == HeirClass.Arcanist && !Player.dead)
				KeepOrbs();
			if (RageTicks > 0 && Main.rand.NextBool(3)) {
				Dust d = Dust.NewDustDirect(Player.position, Player.width, Player.height, DustID.Blood);
				d.velocity *= 0.5f;
			}
			if (BulwarkTicks > 0 && Main.rand.NextBool(2)) {
				Dust d = Dust.NewDustDirect(Player.position - new Vector2(6), Player.width + 12, Player.height + 12, DustID.BlueCrystalShard);
				d.velocity *= 0.2f;
				d.noGravity = true;
			}
		}

		private void KeepOrbs()
		{
			int type = ModContent.ProjectileType<ArcaneOrb>();
			var have = new bool[3];
			foreach (Projectile p in Main.ActiveProjectiles)
				if (p.owner == Player.whoAmI && p.type == type && p.ai[0] is >= 0 and < 3)
					have[(int)p.ai[0]] = true;
			int damage = (int)(AbilityDamage(DamageClass.Magic) * 0.6f);
			for (int i = 0; i < 3; i++)
				if (!have[i])
					Projectile.NewProjectile(AbilitySource, Player.Center, Vector2.Zero, type, damage, 2f, Player.whoAmI, i);
		}

		public override void PreUpdateMovement()
		{
			if (Player.whoAmI != Main.myPlayer)
				return;
			if (HoldForTiles())
				return;
			if (chargeTicks > 0) {
				Player.velocity.X = chargeDir * 15f;
				if (Player.velocity.Y > 0f)
					Player.velocity.Y *= 0.4f;
			}
			if (slamTicks > 0) {
				Player.velocity.X *= 0.85f;
				Player.velocity.Y = 22f;
			}
		}

		/// <summary>Stat effects of the timed abilities (from PostUpdateEquips).</summary>
		private void ApplyAbilityEffects()
		{
			if (BulwarkTicks > 0) {
				Player.endurance += 0.4f;
				Player.noKnockback = true;
			}
			if (RageTicks > 0) {
				Player.GetDamage(DamageClass.Generic) += 0.20f;
				Player.GetAttackSpeed(DamageClass.Melee) += 0.15f;
			}
			if (PackTicks > 0)
				Player.GetDamage(DamageClass.Summon) += 0.25f;
			if (surgeTicks > 0)
				Player.moveSpeed += 0.35f;
			if (BroadsideTicks > 0)
				Player.GetAttackSpeed(DamageClass.Generic) += 0.25f;
			if (MoonfallTicks > 0 && moonfallRain <= 0)
				Player.GetDamage(DamageClass.Generic) += 0.15f;
			if (RadianceTicks > 0) {
				Player.GetDamage(DamageClass.Generic) += 0.10f;
				Player.noKnockback = true;
			}
		}

		/// <summary>Rage's lifesteal (from OnHitNPC).</summary>
		private void OnAbilityHit(NPC target, int damageDone)
		{
			if (RageTicks > 0 && rageHealCooldown <= 0) {
				rageHealCooldown = 15;
				Player.Heal(Math.Clamp(damageDone / 20, 1, 8));
			}
		}
	}
}
