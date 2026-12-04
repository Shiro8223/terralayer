using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Net;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terralayer.Content.NPCs;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Secrets
{
	/// <summary>
	/// Each character's progress through the secret quests:
	/// Key of Light (Hallowed Mimic) -> Empress of Light's chest -> Rod of Discord;
	/// Pirate Map (Wall of Flesh bridge) -> pirate siege -> the hidden sea -> the Angler's Golden Bug Net ->
	/// five golden creatures -> Golden Fishing Rod and Truffle Worm -> Duke Fishron -> the Tidecaller class.
	/// </summary>
	/// <summary>Secret milestones the server witnesses but each player's own save must record (multiplayer, 1.3.3).</summary>
	public enum SecretFlag : byte { SiegeWon, DukeSlain, MoonLordSlain }

	public class SecretPlayer : ModPlayer
	{
		/// <summary>Records a milestone for <paramref name="p"/>: directly in singleplayer, by packet to that client from a server.</summary>
		public static void Award(Player p, SecretFlag flag)
		{
			if (Main.netMode == NetmodeID.Server) {
				p.GetModPlayer<SecretPlayer>().Set(flag, grant: false);
				TerralayerNet.SendSecretFlag(p, flag);
			}
			else {
				p.GetModPlayer<SecretPlayer>().Set(flag, grant: true);
			}
		}

		public void Set(SecretFlag flag, bool grant)
		{
			switch (flag) {
				case SecretFlag.SiegeWon: SiegeWon = true; break;
				case SecretFlag.DukeSlain: DukeSlain = true; break;
				case SecretFlag.MoonLordSlain: MoonLordSlain = true; break;
			}
			if (grant)
				Heirs.SecretClasses.Grant(Player);
		}

		public bool MetAngler;
		public bool RodOfDiscord;
		public bool AnglerRewarded;
		public bool DukeSlain;
		/// <summary>1.3.3: won the pirate siege (unlocks the Corsair).</summary>
		public bool SiegeWon;
		/// <summary>1.3.3: slew the Moon Lord (unlocks the Lunarch).</summary>
		public bool MoonLordSlain;
		/// <summary>1.3.3: defeated the daytime Empress in her Court (unlocks the Empress classes).</summary>
		public bool EmpressSlain;
		/// <summary>1.3.3: the Empress classes (kit keys) that have defeated the daytime Empress (four unlock the Terraprisma Sovereign).</summary>
		public HashSet<string> EmpressVictories = new();

		public const int GoldenCreaturesNeeded = 5;

		public override void SaveData(TagCompound tag)
		{
			tag["metAngler"] = MetAngler;
			tag["rodOfDiscord"] = RodOfDiscord;
			tag["anglerRewarded"] = AnglerRewarded;
			tag["dukeSlain"] = DukeSlain;
			tag["siegeWon"] = SiegeWon;
			tag["moonLordSlain"] = MoonLordSlain;
			tag["empressSlain"] = EmpressSlain;
			tag["empressVictories"] = EmpressVictories.ToList();
		}

		public override void LoadData(TagCompound tag)
		{
			MetAngler = tag.GetBool("metAngler");
			RodOfDiscord = tag.GetBool("rodOfDiscord");
			AnglerRewarded = tag.GetBool("anglerRewarded");
			DukeSlain = tag.GetBool("dukeSlain");
			SiegeWon = tag.GetBool("siegeWon");
			MoonLordSlain = tag.GetBool("moonLordSlain");
			EmpressSlain = tag.GetBool("empressSlain");
			EmpressVictories = new HashSet<string>(tag.GetList<string>("empressVictories"));
		}

		/// <summary>The item types the secret quests hand out as eternal rewards.</summary>
		public static readonly int[] EternalTypes = { ItemID.GoldenBugNet, ItemID.RodofDiscord, ItemID.GoldenFishingRod };

		/// <summary>The rewards are eternal: if one has gone missing (death, a dropped item), it comes back.</summary>
		public void EnsureEternals()
		{
			if (MetAngler)
				Ensure(ItemID.GoldenBugNet);
			if (RodOfDiscord)
				Ensure(ItemID.RodofDiscord);
			if (AnglerRewarded)
				Ensure(ItemID.GoldenFishingRod);
		}

		/// <summary>
		/// One copy, wherever it is: carried, held, worn or in any of the banks. (1.3.3: it used to look only at the
		/// inventory, so a reward put in the safe, or dropped on the floor, was replaced, and the spare could be sold.)
		/// Extra carried copies of an eternal reward are folded away.
		/// </summary>
		private void Ensure(int type)
		{
			var carried = Player.inventory.Where(i => i.type == type && EternalItem.Is(i)).ToList();
			for (int k = 1; k < carried.Count; k++)
				carried[k].TurnToAir(fullReset: true);
			if (Has(type))
				return;
			Player.QuickSpawnItem(Player.GetSource_Misc("TerralayerSecret"), EternalItem.Make(type));
		}

		private bool Has(int type)
		{
			bool In(Item[] items) => items.Any(i => i != null && i.type == type);
			return Main.mouseItem.type == type || In(Player.inventory) || In(Player.armor) || In(Player.miscEquips)
				|| In(Player.bank.item) || In(Player.bank2.item) || In(Player.bank3.item) || In(Player.bank4.item);
		}

		/// <summary>
		/// 1.3.3: the daytime Empress fell with this player in her Court (local player; from the server in multiplayer).
		/// Unlocks the Empress classes; the heir's own Empress class counts toward the Terraprisma Sovereign.
		/// </summary>
		public void OnCourtVictory()
		{
			EmpressSlain = true;
			var lp = Player.GetModPlayer<LegacyPlayer>();
			string kit = lp.Heir?.KitKey;
			if (kit != null && Heirs.SecretClasses.EmpressKits.Contains(kit) && EmpressVictories.Add(kit))
				Main.NewText(Loc.T("The Empress has fallen to a {0}: {1}/4 toward the Terraprisma Sovereign.", Heirs.ClassKits.Get(kit).Name, Heirs.SecretClasses.EmpressVictories(Player)), Main.DiscoColor);
			Heirs.SecretClasses.Grant(Player);
		}

		/// <summary>1.3.3: secret rewards can't be sold. They come back whenever they go missing, so each sale paid out again.</summary>
		public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) =>
			!TerralayerWorld.Active || !(EternalItem.Is(item) || EternalTypes.Contains(item.type));

		public override void OnEnterWorld()
		{
			if (!TerralayerWorld.Active)
				return;
			EnsureEternals();
			Heirs.SecretClasses.Grant(Player);
		}

		public override void PostUpdate()
		{
			if (!TerralayerWorld.Active || Player.whoAmI != Main.myPlayer || Player.dead)
				return;
			if (Main.GameUpdateCount % 120 == 0)
				EnsureEternals();
			if (Main.GameUpdateCount % 60 == 30)
				Heirs.SecretClasses.Grant(Player); // 1.3.3: a finished secret quest unlocks its secret class

			// The Empress's chest: put the Key of Light in it and it turns into the Rod of Discord.
			int chest = Player.chest;
			if (chest >= 0 && chest == SecretEvents.Instance.LightChest && Main.chest[chest] is Chest c) {
				int key = Array.FindIndex(c.item, i => i.type == ItemID.LightKey);
				if (key >= 0 && !RodOfDiscord) {
					c.item[key] = EternalItem.Make(ItemID.RodofDiscord);
					if (Main.netMode == NetmodeID.MultiplayerClient)
						NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, chest, key); // the server's chest too
					RodOfDiscord = true;
					SoundEngine.PlaySound(SoundID.Unlock, Player.Center);
					Main.NewText(Loc.T("The Key of Light melts into the chest... and leaves behind the Rod of Discord. It is yours for good."), new Color(255, 180, 255));
				}
			}
		}

		/// <summary>
		/// Duke Fishron is fished up, as in vanilla: the Truffle Worm cast into the hidden sea brings him up (and the
		/// worm is used up). Only for someone the Angler has rewarded; nowhere else, and never while he's already out.
		/// </summary>
		public override void CatchFish(FishingAttempt attempt, ref int itemDrop, ref int npcSpawn, ref AdvancedPopupRequest sonar, ref Vector2 sonarPosition)
		{
			if (!TerralayerWorld.Active)
				return;
			// 1.3.3: fishing exists for one thing only, Duke Fishron. Nothing else ever bites: no fish, crates or quest fish.
			itemDrop = -1;
			if (attempt.playerFishingConditions.BaitItemType != ItemID.TruffleWorm || attempt.playerFishingConditions.PoleItemType != ItemID.GoldenFishingRod) {
				npcSpawn = -1;
				return;
			}
			bool atSea = OceanArena.InReach(new Vector2(attempt.X * 16 + 8, attempt.Y * 16 + 8));
			if (AnglerRewarded && atSea && !attempt.inLava && !attempt.inHoney && !NPC.AnyNPCs(NPCID.DukeFishron)) {
				npcSpawn = NPCID.DukeFishron;
				itemDrop = -1;
			}
			else if (npcSpawn == NPCID.DukeFishron) {
				npcSpawn = -1; // he'd only be turned away (and the worm wasted)
			}
		}

		public static int CountGoldenCreatures(Player p) => p.inventory.Where(i => GoldenCreatureItems.Contains(i.type)).Sum(i => i.stack);

		public static bool TakeGoldenCreatures(Player p, int count)
		{
			if (CountGoldenCreatures(p) < count)
				return false;
			for (int i = 0; i < p.inventory.Length && count > 0; i++) {
				Item it = p.inventory[i];
				if (!GoldenCreatureItems.Contains(it.type))
					continue;
				int take = Math.Min(count, it.stack);
				it.stack -= take;
				count -= take;
				if (it.stack <= 0)
					it.TurnToAir(fullReset: true);
			}
			return true;
		}

		/// <summary>Golden critters (as NPCs) that may turn up in the Depths for a holder of the Golden Bug Net.</summary>
		public static readonly int[] GoldenCritters = {
			NPCID.GoldBunny, NPCID.GoldBird, NPCID.GoldButterfly, NPCID.GoldFrog, NPCID.GoldGrasshopper,
			NPCID.GoldMouse, NPCID.GoldWorm, NPCID.SquirrelGold, NPCID.GoldLadyBug, NPCID.GoldDragonfly,
		};

		private static HashSet<int> goldenItems;

		/// <summary>The items those critters become when caught.</summary>
		public static HashSet<int> GoldenCreatureItems => goldenItems ??= GoldenCritters
			.Select(t => ContentSamples.NpcsByNetId.TryGetValue(t, out NPC n) ? n.catchItem : 0).Where(t => t > 0).ToHashSet();
	}

	/// <summary>World-side state for the secrets: the Empress's chest, the pirate siege, the hidden sea and the Duke.</summary>
	public class SecretEvents : ModSystem
	{
		public static SecretEvents Instance => ModContent.GetInstance<SecretEvents>();

		/// <summary>The chest index of the Empress of Light's hallowed chest on this floor (-1 if none).</summary>
		public int LightChest = -1;

		public bool SiegeActive;
		public int SiegeKills;
		private int siegeSpawned;
		private int siegeTimer;
		private readonly List<int> pirates = new();

		public const int SiegeGoal = 50;

		private static readonly int[] PirateTypes = {
			NPCID.PirateDeckhand, NPCID.PirateDeckhand, NPCID.PirateDeckhand, NPCID.PirateCorsair, NPCID.PirateCorsair,
			NPCID.PirateDeadeye, NPCID.PirateDeadeye, NPCID.PirateCrossbower, NPCID.PirateCrossbower, NPCID.Parrot,
		};

		// 1.3.3: clients need the hallowed chest's index (the Rod of Discord quest happens on their side).
		public override void NetSend(System.IO.BinaryWriter writer) => writer.Write((short)LightChest);

		public override void NetReceive(System.IO.BinaryReader reader) => LightChest = reader.ReadInt16();

		public override void ClearWorld()
		{
			LightChest = -1;
			SiegeActive = false;
			SiegeKills = 0;
			pirates.Clear();
		}

		// ------------------------------------------------------------------ the pirate siege

		/// <summary>Using the Pirate Map: only on the Wall of Flesh's bridge, once the Wall is dead.</summary>
		public bool TryStartSiege(Player p, out string why)
		{
			var depths = DepthsSystem.Instance;
			RoomPlan room = depths.Plan != null ? depths.RoomOf(p) : null;
			why = "";
			if (room == null || room.Id != depths.Plan.BossRoom || room.Arch != Archetype.HellBridge) {
				why = Loc.T("The X on the map marks the far end of a bridge over a lake of fire...");
				return false;
			}
			if (depths.Guardian != GuardianState.Defeated) {
				why = Loc.T("Not while the Wall still stands.");
				return false;
			}
			if (SiegeActive) {
				why = Loc.T("The pirates are already here!");
				return false;
			}
			SiegeActive = true;
			SiegeKills = 0;
			siegeSpawned = 0;
			siegeTimer = 0;
			pirates.Clear();
			Chat.Announce(Loc.T("A ghostly ship's bell rings over the lava... PIRATES are boarding the bridge! Defeat 50 of them."), new Color(255, 200, 80));
			return true;
		}

		public void OnPirateKilled()
		{
			if (!SiegeActive)
				return;
			SiegeKills++;
			if (SiegeKills % 10 == 0 && SiegeKills < SiegeGoal)
				Chat.Announce(Loc.T("Pirates defeated: {0}/{1}", SiegeKills, SiegeGoal), new Color(255, 200, 80));
		}

		public override void PostUpdateWorld()
		{
			if (!TerralayerWorld.Active || !SiegeActive)
				return;
			var depths = DepthsSystem.Instance;
			RoomPlan arena = depths.Plan?.Rooms[depths.Plan.BossRoom];
			var inside = arena == null ? new List<Player>() : Main.player.Where(pl => pl.active && !pl.dead && arena.Bounds.Contains(pl.Center.ToTileCoordinates())).ToList();
			if (inside.Count == 0) {
				EndSiege(false);
				return;
			}
			pirates.RemoveAll(i => !Main.npc[i].active || !Main.npc[i].GetGlobalNPC<DepthsNPC>().Pirate);
			if (SiegeKills >= SiegeGoal) {
				EndSiege(true, inside);
				return;
			}
			if (++siegeTimer % 40 == 0 && pirates.Count < 8 && siegeSpawned < SiegeGoal + 25)
				SpawnPirate(arena, inside[Main.rand.Next(inside.Count)]);
		}

		private void SpawnPirate(RoomPlan arena, Player near)
		{
			int bridge = Depths.Rooms.HellBridgeRoom.BridgeY(arena);
			int dir = Main.rand.NextBool() ? 1 : -1;
			int x = (int)(near.Center.X / 16) + dir * Main.rand.Next(28, 48);
			x = Math.Clamp(x, arena.Interior.X + 4, arena.Interior.Right - 4);
			int type = PirateTypes[Main.rand.Next(PirateTypes.Length)];
			int index = DepthsSystem.SpawnGate(() => NPC.NewNPC(Entity.GetSource_NaturalSpawn(), x * 16 + 8, (bridge - 2) * 16, type));
			if (index >= Main.maxNPCs)
				return;
			NPC npc = Main.npc[index];
			var g = npc.GetGlobalNPC<DepthsNPC>();
			g.FromDepths = true;
			g.Pirate = true;
			g.Floor = DepthsSystem.Instance.Floor;
			npc.lifeMax = Math.Max(1, (int)(npc.lifeMax * 0.6f * DepthsSystem.Instance.FloorLifeMult));
			npc.life = npc.lifeMax;
			npc.damage = (int)(npc.damage * 0.75f);
			npc.netUpdate = true;
			pirates.Add(index);
			siegeSpawned++;
		}

		private void EndSiege(bool won, List<Player> inside = null)
		{
			SiegeActive = false;
			foreach (int i in pirates)
				if (Main.npc[i].active) {
					Main.npc[i].active = false;
					if (Main.netMode == NetmodeID.Server)
						NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
				}
			pirates.Clear();
			if (!won) {
				Chat.Announce(Loc.T("The pirates sail back into the smoke..."), Color.Gray);
				return;
			}
			foreach (Player p in inside)
				SecretPlayer.Award(p, SecretFlag.SiegeWon);
			Chat.Announce(Loc.T("The last pirate falls. A salt wind blows across the bridge... and carries you away. A secret class answers: the Corsair."), new Color(120, 220, 255));
			OpenSea();
			foreach (Player p in inside)
				TerralayerNet.SendTeleport(p, OceanArena.Arrival(p));
		}

		// ------------------------------------------------------------------ the hidden sea

		/// <summary>Makes sure the hidden sea is carved and the Angler is waiting there.</summary>
		public void OpenSea()
		{
			var w = TerralayerWorld.Instance;
			if (!w.SeaBuilt) {
				OceanArena.Build();
				w.SeaBuilt = true;
			}
			if (!NPC.AnyNPCs(ModContent.NPCType<LostAngler>())) {
				Point a = OceanArena.AnglerSpot;
				DepthsSystem.SpawnGate(() => NPC.NewNPC(Entity.GetSource_NaturalSpawn(), a.X * 16 + 8, a.Y * 16, ModContent.NPCType<LostAngler>()));
			}
		}

		/// <summary>Is anyone at the hidden sea? (Duke Fishron may only appear while someone is.)</summary>
		public static bool SomeoneAtSea() => Main.player.Any(p => p.active && !p.dead && OceanArena.InReach(p.Center));

		public void OnDukeSlain()
		{
			var w = TerralayerWorld.Instance;
			foreach (Player p in Main.player.Where(pl => pl.active && OceanArena.InReach(pl.Center)))
				SecretPlayer.Award(p, SecretFlag.DukeSlain);
			if (!w.DukeRelic) {
				w.DukeRelic = true; // his trophy now hangs in floor 1's Trophy Room
				TerralayerWorld.Sync();
			}
			Chat.Announce(Loc.T("Duke Fishron sinks beneath the waves! A secret frame in the Trophy Room fills, and a secret class answers the tide: the Tidecaller."), new Color(90, 220, 255));
		}
	}

	/// <summary>
	/// 1.3.3: in a Terralayer world the only rod that casts is the Golden Fishing Rod, and only with a Truffle Worm as its
	/// bait, to fish up Duke Fishron at the hidden sea. No other rod, no generic bait, no fishing for loot.
	/// </summary>
	public class FishingRules : GlobalItem
	{
		private static uint lastMessage;

		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.fishingPole > 0;

		/// <summary>The bait a cast would use: vanilla takes the first bait in the ammo slots, then the inventory.</summary>
		private static int NextBait(Player p)
		{
			for (int i = 54; i < 58; i++)
				if (!p.inventory[i].IsAir && p.inventory[i].bait > 0)
					return p.inventory[i].type;
			for (int i = 0; i < 50; i++)
				if (!p.inventory[i].IsAir && p.inventory[i].bait > 0)
					return p.inventory[i].type;
			return 0;
		}

		public override bool CanUseItem(Item item, Player player)
		{
			if (!TerralayerWorld.Active)
				return true;
			bool golden = item.type == ItemID.GoldenFishingRod;
			if (golden && NextBait(player) == ItemID.TruffleWorm)
				return true;
			if (player.whoAmI == Main.myPlayer && Main.GameUpdateCount - lastMessage > 90) {
				lastMessage = Main.GameUpdateCount;
				Main.NewText(golden
					? Loc.T("Nothing down here bites on common bait. Only a Truffle Worm will do (first in your bait slots).")
					: Loc.T("Only the Golden Fishing Rod casts in these waters, and only with a Truffle Worm."), new Color(150, 200, 230));
			}
			return false;
		}
	}

	/// <summary>The Pirate Map can't start a vanilla invasion here: on the hellbridge it calls the pirate siege instead.</summary>
	public class SecretItems : GlobalItem
	{
		private static uint lastMessage;

		public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.type == ItemID.PirateMap;

		public override bool CanUseItem(Item item, Player player)
		{
			if (!TerralayerWorld.Active)
				return true;
			// 1.3.3: a multiplayer client asks the server, which runs the siege (and answers with SiegeReply).
			if (player.whoAmI == Main.myPlayer && Main.netMode == NetmodeID.MultiplayerClient) {
				if (Main.GameUpdateCount - lastMessage > 60) {
					lastMessage = Main.GameUpdateCount;
					TerralayerNet.RequestSiege();
				}
				return false;
			}
			if (player.whoAmI == Main.myPlayer && Main.netMode != NetmodeID.MultiplayerClient) {
				if (SecretEvents.Instance.TryStartSiege(player, out string why)) {
					if (--item.stack <= 0)
						item.TurnToAir(fullReset: true);
				}
				else if (Main.GameUpdateCount - lastMessage > 60) {
					lastMessage = Main.GameUpdateCount;
					Main.NewText(why, new Color(230, 200, 150));
				}
			}
			return false;
		}
	}
}
