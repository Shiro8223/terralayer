using System.IO;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.World;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Terralayer.Common.Net
{
	public enum PacketType : byte
	{
		RequestRun,     // client -> server: floor, class, gold multiplier, enemy life multiplier
		Arrive,         // server -> client: x, y, floor
		WorldAction,    // client -> server: action, arg, text
		RequestDescend, // client -> server
		GuardianSlain,  // server -> client: floor
		SyncPlayer,     // both ways
		RequestTrial,   // client -> server: a Shrine of Trials was used
		RequestMoon,    // client -> server: the secret portal was used
		MoonArrive,     // server -> client: x, y
		RoomReward,     // server -> client: you cleared a room, pick a reward
		RequestCourt,   // client -> server: the prismatic rift was used (1.3.3)
		CourtWon,       // server -> client: the daytime Empress fell with you in her Court (1.3.3)
		SecretFlag,     // server -> client: a secret milestone for your save (1.3.3)
		RequestSiege,   // client -> server: the Pirate Map was used (1.3.3)
		SiegeReply,     // server -> client: did the siege start? (1.3.3)
		QuestEvent,     // both ways (1.3.4.1): kind, key. Shared quest progress for everyone on the run
		NeedTiles,      // client -> server (1.3.4.1): x, y. Send me the tiles where I just teleported
		TilesReady,     // server -> client (1.3.4.1): they're sent (and arrive before this)
		ExchangePurge,  // client -> server (1.3.5): keepFrom, character id. My heirs before this generation are gone; clear their Exchange Chest deposits
		TrialsEvent,    // client -> server (1.4): kind, arg. Something only the attacker saw (a Frost rune on the Eye)
	}

	/// <summary>1.4: what a <see cref="PacketType.TrialsEvent"/> reports.</summary>
	public enum TrialsEvent : byte
	{
		FrostEye, // arg: the Eye of Cthulhu's NPC index. A Frost rune struck it
		ColosseumBomb, // arg: y * 9000 + x, the tile a bomb went off at (see Colosseum)
		Spent,    // arg: NPC index. A kamikaze (champion bee, Master probe) spent itself on me
		PlantTorch, // arg: ((y * 9000) + x) * 8 + torch kind. A Colosseum torch planted at tile (x, y)
		EnterColosseum, // arg: unused. Let me through the Colosseum's portal (the reply is a teleport)
	}

	/// <summary>1.3.4.1: quest progress shared by everyone on a descent (see QuestPlayer.OnSharedEvent).</summary>
	public enum QuestEventKind : byte
	{
		ChampionSlain, // key: unused
		ShrineUsed,    // key: floor * 1000 + room id (one count per shrine, however many use it)
	}

	public enum WorldAction : byte
	{
		Build,
		TogglePin,
		SetMaxFloor,
		BuildAll,
		ToggleAllBosses,
		// 1.4 test commands (/tl colosseum, /tl marble clear, /tl bluefire): append only.
		ColosseumOpen,  // arg: room id
		ColosseumSkip,
		ColosseumReset,
		ClearRoom,      // arg: room id
		Bluefire
	}

	public static class TerralayerNet
	{
		private static Mod Mod => ModContent.GetInstance<Terralayer>();

		public static void Handle(BinaryReader reader, int whoAmI)
		{
			var type = (PacketType)reader.ReadByte();
			switch (type) {
				case PacketType.RequestRun: {
					int floor = reader.ReadByte();
					var cls = (HeirClass)reader.ReadByte();
					float gold = reader.ReadSingle();
					float life = reader.ReadSingle();
					var difficulty = (DungeonDifficulty)reader.ReadByte();
					if (Main.netMode != NetmodeID.Server)
						return;
					Player p = Main.player[whoAmI];
					Vector2 pos = DepthsSystem.Instance.StartRun(floor, p, cls, gold, life, difficulty);
					SendArrive(p, pos, DepthsSystem.Instance.Floor);
					break;
				}

				case PacketType.Arrive: {
					var pos = new Vector2(reader.ReadSingle(), reader.ReadSingle());
					int floor = reader.ReadByte();
					Main.LocalPlayer.GetModPlayer<LegacyPlayer>().ArriveInDepths(pos, floor);
					break;
				}

				case PacketType.WorldAction: {
					var action = (WorldAction)reader.ReadByte();
					int arg = reader.ReadInt32();
					string text = reader.ReadString();
					if (Main.netMode == NetmodeID.Server)
						TerralayerWorld.Instance.ApplyAction(action, arg, text);
					break;
				}

				case PacketType.RequestDescend:
					if (Main.netMode == NetmodeID.Server)
						DepthsSystem.Instance.Descend();
					break;

				case PacketType.GuardianSlain: {
					int floor = reader.ReadByte();
					bool inArena = reader.ReadBoolean();
					Main.LocalPlayer.GetModPlayer<LegacyPlayer>().OnGuardianSlain(floor, inArena);
					break;
				}

				case PacketType.QuestEvent: {
					var kind = (QuestEventKind)reader.ReadByte();
					int key = reader.ReadInt32();
					if (Main.netMode == NetmodeID.Server) {
						// A client's own event (a shrine it used): pass it on to the rest of its party.
						foreach (Player p in DepthsSystem.Instance.RunParty(except: whoAmI))
							SendQuestEvent(p, kind, key);
					}
					else
						Main.LocalPlayer.GetModPlayer<Quests.QuestPlayer>().OnSharedEvent(kind, key);
					break;
				}

				case PacketType.NeedTiles: {
					var at = new Vector2(reader.ReadSingle(), reader.ReadSingle());
					if (Main.netMode != NetmodeID.Server)
						break;
					PushTiles(whoAmI, at);
					ModPacket reply = Mod.GetPacket();
					reply.Write((byte)PacketType.TilesReady);
					reply.Send(whoAmI);
					break;
				}

				case PacketType.TilesReady:
					Main.LocalPlayer.GetModPlayer<LegacyPlayer>().OnTilesReady();
					break;

				case PacketType.ExchangePurge: {
					int keepFrom = reader.ReadInt32();
					string id = reader.ReadString();
					if (Main.netMode != NetmodeID.Server)
						break;
					// The sender's own deposits, never anyone else's: the server goes by the id this client gave for its slot
					// (with its first sync), and takes the one in the packet only if no sync has arrived yet.
					var sender = Main.player[whoAmI].GetModPlayer<LegacyPlayer>();
					if (string.IsNullOrEmpty(sender.CharacterId))
						sender.CharacterId = id;
					ExchangeChest.Purge(sender.CharacterId, keepFrom);
					break;
				}

				case PacketType.TrialsEvent: {
					var kind = (TrialsEvent)reader.ReadByte();
					int arg = reader.ReadInt32();
					if (Main.netMode != NetmodeID.Server)
						break;
					if (kind == TrialsEvent.FrostEye && arg >= 0 && arg < Main.maxNPCs)
						MasterGuardian.FrostTouch(Main.npc[arg]);
					else if (kind == TrialsEvent.ColosseumBomb)
						Secrets.Colosseum.Instance.Bomb(new Vector2(arg % 9000 * 16 + 8, arg / 9000 * 16 + 8));
					else if (kind == TrialsEvent.PlantTorch && arg >= 0) {
						int tile = arg / 8;
						Secrets.Colosseum.Instance.Plant((Content.Items.TorchKind)(arg % 8), new Point(tile % 9000, tile / 9000));
					}
					else if (kind == TrialsEvent.EnterColosseum && Secrets.Colosseum.PortalIn(DepthsSystem.Instance.RoomOf(Main.player[whoAmI]))) {
						Vector2 pos = Secrets.Colosseum.Instance.Enter(Main.player[whoAmI]);
						PushTiles(whoAmI, pos);
						ModPacket reply = Mod.GetPacket();
						reply.Write((byte)PacketType.MoonArrive); // just a teleport
						reply.Write(pos.X);
						reply.Write(pos.Y);
						reply.Send(whoAmI);
					}
					else if (kind == TrialsEvent.Spent && arg >= 0 && arg < Main.maxNPCs && Main.npc[arg].active) {
						NPC n = Main.npc[arg];
						if (n.type == NPCID.Probe)
							MasterGuardian.SpendProbe(n);
						else
							DepthsNPC.SpendOnServer(n);
					}
					break;
				}

				case PacketType.RequestTrial:
					if (Main.netMode == NetmodeID.Server)
						DepthsSystem.Instance.SpawnTrialChampion(Main.player[whoAmI]);
					break;

				case PacketType.RequestMoon:
					if (Main.netMode == NetmodeID.Server) {
						Vector2 pos = TerralayerWorld.Instance.StartMoonFight(Main.player[whoAmI]);
						PushTiles(whoAmI, pos);
						ModPacket reply = Mod.GetPacket();
						reply.Write((byte)PacketType.MoonArrive);
						reply.Write(pos.X);
						reply.Write(pos.Y);
						reply.Send(whoAmI);
					}
					break;

				case PacketType.MoonArrive:
					Main.LocalPlayer.GetModPlayer<LegacyPlayer>().Teleport(new Vector2(reader.ReadSingle(), reader.ReadSingle()), TeleportationStyleID.TeleporterTile);
					break;

				case PacketType.RoomReward:
					Main.LocalPlayer.GetModPlayer<LegacyPlayer>().OnRoomCleared();
					break;

				case PacketType.RequestCourt:
					if (Main.netMode == NetmodeID.Server) {
						Vector2 pos = Secrets.EmpressCourt.Instance.Start(Main.player[whoAmI]);
						PushTiles(whoAmI, pos);
						ModPacket reply = Mod.GetPacket();
						reply.Write((byte)PacketType.MoonArrive); // just a teleport
						reply.Write(pos.X);
						reply.Write(pos.Y);
						reply.Send(whoAmI);
					}
					break;

				case PacketType.CourtWon:
					Main.LocalPlayer.GetModPlayer<Secrets.SecretPlayer>().OnCourtVictory();
					break;

				case PacketType.SecretFlag:
					Main.LocalPlayer.GetModPlayer<Secrets.SecretPlayer>().Set((Secrets.SecretFlag)reader.ReadByte(), grant: true);
					break;

				case PacketType.RequestSiege:
					if (Main.netMode == NetmodeID.Server) {
						bool ok = Secrets.SecretEvents.Instance.TryStartSiege(Main.player[whoAmI], out string why);
						ModPacket reply = Mod.GetPacket();
						reply.Write((byte)PacketType.SiegeReply);
						reply.Write(ok);
						reply.Write(why ?? "");
						reply.Send(whoAmI);
					}
					break;

				case PacketType.SiegeReply: {
					bool ok = reader.ReadBoolean();
					string why = reader.ReadString();
					Player me = Main.LocalPlayer;
					if (!ok) {
						Main.NewText(why, new Color(230, 200, 150));
						break;
					}
					for (int i = 0; i < me.inventory.Length; i++)
						if (me.inventory[i].type == ItemID.PirateMap) {
							if (--me.inventory[i].stack <= 0)
								me.inventory[i].TurnToAir(fullReset: true);
							break;
						}
					break;
				}

				case PacketType.SyncPlayer: {
					int player = reader.ReadByte();
					// 1.3.5: a client speaks only for itself. The server used to take the slot from the packet, so one
					// client could overwrite another player's class, gold find and run state everywhere.
					if (Main.netMode == NetmodeID.Server)
						player = whoAmI;
					var lp = Main.player[player].GetModPlayer<LegacyPlayer>();
					lp.ReceiveSync(reader);
					if (Main.netMode == NetmodeID.Server)
						lp.SyncPlayer(-1, whoAmI, false);
					break;
				}
			}
		}

		public static void RequestRun(int floor, HeirClass cls, float goldMult, float lifeMult, DungeonDifficulty difficulty)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestRun);
			p.Write((byte)floor);
			p.Write((byte)cls);
			p.Write(goldMult);
			p.Write(lifeMult);
			p.Write((byte)difficulty);
			p.Send();
		}

		public static void SendExchangePurge(int keepFrom, string characterId)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.ExchangePurge);
			p.Write(keepFrom);
			p.Write(characterId ?? "");
			p.Send();
		}

		public static void SendTrialsEvent(TrialsEvent kind, int arg)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.TrialsEvent);
			p.Write((byte)kind);
			p.Write(arg);
			p.Send();
		}

		public static void RequestTrial()
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestTrial);
			p.Send();
		}

		public static void SendSecretFlag(Player player, Secrets.SecretFlag flag)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.SecretFlag);
			p.Write((byte)flag);
			p.Send(player.whoAmI);
		}

		public static void RequestSiege()
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestSiege);
			p.Send();
		}

		public static void RequestCourt()
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestCourt);
			p.Send();
		}

		public static void SendCourtWon(Player player)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.CourtWon);
			p.Send(player.whoAmI);
		}

		public static void RequestMoonFight()
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestMoon);
			p.Send();
		}

		public static void RequestDescend()
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RequestDescend);
			p.Send();
		}

		/// <summary>Teleports a player into the Depths (server or singleplayer).</summary>
		private static bool Connected(Player player) => Netplay.Clients[player.whoAmI].IsActive;

		/// <summary>
		/// 1.3.4.1: sends a client the world around <paramref name="at"/> that it doesn't have yet, or has only as it was
		/// before the floor there was rebuilt (a rebuild marks its sections unsent). It used to arrive only after the
		/// client had already teleported there, so a player landing on a new floor (following the host down, or joining
		/// a descent already under way) stood on stale or missing tiles and could fall through the floor. Sent before
		/// the arrival, it gets there first.
		/// </summary>
		public static void PushTiles(int client, Vector2 at)
		{
			if (Main.netMode != NetmodeID.Server || client < 0 || client >= Main.maxPlayers || !Netplay.Clients[client].IsActive)
				return;
			RemoteClient.CheckSection(client, at, 1);
		}

		public static void SendArrive(Player player, Vector2 pos, int floor)
		{
			if (Main.netMode == NetmodeID.SinglePlayer) {
				player.GetModPlayer<LegacyPlayer>().ArriveInDepths(pos, floor);
				return;
			}
			if (!Connected(player))
				return;
			PushTiles(player.whoAmI, pos);
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.Arrive);
			p.Write(pos.X);
			p.Write(pos.Y);
			p.Write((byte)floor);
			p.Send(player.whoAmI);
		}

		public static void SendGuardianSlain(Player player, int floor, bool inArena)
		{
			if (Main.netMode == NetmodeID.SinglePlayer) {
				player.GetModPlayer<LegacyPlayer>().OnGuardianSlain(floor, inArena);
				return;
			}
			if (!Connected(player))
				return;
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.GuardianSlain);
			p.Write((byte)floor);
			p.Write(inArena);
			p.Send(player.whoAmI);
		}

		/// <summary>1.3.4.1: server (or singleplayer) to one player: a shared quest event.</summary>
		public static void SendQuestEvent(Player player, QuestEventKind kind, int key)
		{
			if (Main.netMode == NetmodeID.SinglePlayer) {
				player.GetModPlayer<Quests.QuestPlayer>().OnSharedEvent(kind, key);
				return;
			}
			if (Main.netMode != NetmodeID.Server || !Connected(player))
				return;
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.QuestEvent);
			p.Write((byte)kind);
			p.Write(key);
			p.Send(player.whoAmI);
		}

		/// <summary>1.3.4.1: a client's own quest event, for the server to pass on to the rest of the party.</summary>
		public static void ShareQuestEvent(QuestEventKind kind, int key)
		{
			if (Main.netMode != NetmodeID.MultiplayerClient)
				return;
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.QuestEvent);
			p.Write((byte)kind);
			p.Write(key);
			p.Send();
		}

		/// <summary>1.3.4.1: a client that just teleported asks for the tiles where it landed (see LegacyPlayer.Teleport).</summary>
		public static void RequestTiles(Vector2 at)
		{
			if (Main.netMode != NetmodeID.MultiplayerClient)
				return;
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.NeedTiles);
			p.Write(at.X);
			p.Write(at.Y);
			p.Send();
		}

		public static void SendRoomReward(Player player)
		{
			if (Main.netMode == NetmodeID.SinglePlayer) {
				player.GetModPlayer<LegacyPlayer>().OnRoomCleared();
				return;
			}
			if (!Connected(player))
				return;
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.RoomReward);
			p.Send(player.whoAmI);
		}

		/// <summary>Moves a player somewhere (server or singleplayer); reuses the Moon-arrival message.</summary>
		public static void SendTeleport(Player player, Vector2 pos)
		{
			if (Main.netMode == NetmodeID.SinglePlayer) {
				player.GetModPlayer<LegacyPlayer>().Teleport(pos, TeleportationStyleID.TeleporterTile);
				return;
			}
			if (!Connected(player))
				return;
			PushTiles(player.whoAmI, pos);
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.MoonArrive);
			p.Write(pos.X);
			p.Write(pos.Y);
			p.Send(player.whoAmI);
		}

		public static void SendWorldAction(WorldAction action, int arg, string text)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.WorldAction);
			p.Write((byte)action);
			p.Write(arg);
			p.Write(text ?? "");
			p.Send();
		}

		public static ModPacket StartPlayerSync(int player)
		{
			ModPacket p = Mod.GetPacket();
			p.Write((byte)PacketType.SyncPlayer);
			p.Write((byte)player);
			return p;
		}
	}

	public static class Chat
	{
		/// <summary>
		/// 1.3.5: floating text over someone, from the server too. CombatText does nothing on a server, so "Room cleared!"
		/// never showed in multiplayer; the server sends vanilla's combat-text message instead.
		/// </summary>
		public static void Float(Rectangle at, Color color, string text, bool dramatic = false)
		{
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.CombatTextString, -1, -1, NetworkText.FromLiteral(text), (int)color.PackedValue, at.Center.X, at.Y);
			else
				CombatText.NewText(at, color, text, dramatic);
		}

		public static void Announce(string text, Color color)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				Main.NewText(text, color);
			else if (Main.netMode == NetmodeID.Server)
				ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), color);
		}

		public static void AnnounceKey(string key, Color color, params object[] args)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				Main.NewText(Language.GetTextValue(key, args), color);
			else if (Main.netMode == NetmodeID.Server)
				ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key, args), color);
		}
	}
}
