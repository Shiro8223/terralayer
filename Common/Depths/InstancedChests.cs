using System;
using System.Collections.Generic;
using System.IO;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// 1.3.4.1, multiplayer: every player gets their own loot from each of Terralayer's loot chests (wooden, treasure
	/// vault and guardian chests), from the same chest. A player's share is rolled the first time they open it (for their
	/// own class, by the chest's usual rules) and kept: closing and reopening shows what's left, never a new roll. Any
	/// number of players can have the same chest open at once.
	///
	/// How: the server keeps the shares. When a player opens a registered chest, the server sends them their share in
	/// place of the chest's contents (vanilla's "only one player at a time" check is skipped), and every slot change
	/// they send back is written to their share. The chest's own contents stay empty, so nothing can be hidden in them.
	/// Singleplayer, and the secret chests (the Pirate Map's, the hallowed chest), are untouched.
	/// </summary>
	public class InstancedChests : ModSystem
	{
		private class Entry
		{
			public ChestKind Kind;
			public int Floor;
			public float GoldMult;
			public int X, Y;
			public readonly Dictionary<string, Item[]> Shares = new();
		}

		private static readonly Dictionary<int, Entry> entries = new();

		/// <summary>Forgets every chest (a new floor is being built, or the world is closing).</summary>
		public static void Clear() => entries.Clear();

		public override void ClearWorld() => entries.Clear();

		/// <summary>Server only: <paramref name="index"/> is a new loot chest, to be shared out per player.</summary>
		public static void Register(int index, ChestKind kind, int floor, float goldMult)
		{
			if (Main.netMode != NetmodeID.Server || index < 0 || index >= Main.maxChests || Main.chest[index] == null)
				return;
			Chest chest = Main.chest[index];
			entries[index] = new Entry { Kind = kind, Floor = floor, GoldMult = goldMult, X = chest.x, Y = chest.y };
			for (int i = 0; i < chest.item.Length; i++)
				chest.item[i] = new Item();
		}

		private static bool TryGet(int index, out Entry entry)
		{
			entry = null;
			if (index < 0 || index >= Main.maxChests || Main.chest[index] == null || !entries.TryGetValue(index, out entry))
				return false;
			if (Main.chest[index].x != entry.X || Main.chest[index].y != entry.Y) {
				entries.Remove(index); // that slot holds some other chest now
				entry = null;
				return false;
			}
			return true;
		}

		/// <summary>
		/// A player's share of a chest, rolled the first time they open it. Keyed by the character's id (1.3.5; it was the
		/// name, so two characters with one name shared a share), which survives a rejoin like the name did.
		/// </summary>
		private static Item[] ShareOf(Entry entry, Player player)
		{
			string id = player.GetModPlayer<LegacyPlayer>().CharacterId;
			string key = string.IsNullOrEmpty(id) ? "name:" + (player.name ?? "") : id;
			if (entry.Shares.TryGetValue(key, out Item[] items))
				return items;
			items = new Item[Chest.maxItems];
			for (int i = 0; i < items.Length; i++)
				items[i] = new Item();
			var lp = player.GetModPlayer<LegacyPlayer>();
			List<Item> loot = Loot.ChestContents(entry.Kind, entry.Floor, lp.Class, entry.GoldMult, new Random(Main.rand.Next()));
			for (int i = 0; i < items.Length && i < loot.Count; i++)
				items[i] = loot[i];
			entry.Shares[key] = items;
			return items;
		}

		public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
		{
			if (Main.netMode != NetmodeID.Server || entries.Count == 0 || playerNumber < 0 || playerNumber >= Main.maxPlayers)
				return false;
			Stream stream = reader.BaseStream;
			long start = stream.Position;

			if (messageType == MessageID.RequestChestOpen) {
				int x = reader.ReadInt16(), y = reader.ReadInt16();
				stream.Position = start;
				int index = Chest.FindChest(x, y);
				if (!TryGet(index, out Entry entry))
					return false;
				Open(index, entry, playerNumber);
				return true;
			}

			if (messageType == MessageID.SyncChestItem) {
				int index = reader.ReadInt16();
				int slot = reader.ReadByte();
				if (slot >= Chest.maxItems || !TryGet(index, out Entry entry)) {
					stream.Position = start;
					return false;
				}
				Item[] share = ShareOf(entry, Main.player[playerNumber]);
				share[slot] ??= new Item();
				ItemIO.Receive(share[slot], reader, readStack: true);
				return true;
			}
			return false;
		}

		/// <summary>Opens the chest for one player with their own share (what vanilla does, minus the one-at-a-time rule).</summary>
		private static void Open(int index, Entry entry, int who)
		{
			Chest chest = Main.chest[index];
			Item[] shared = chest.item;
			chest.item = ShareOf(entry, Main.player[who]);
			try {
				for (int slot = 0; slot < Chest.maxItems; slot++)
					NetMessage.SendData(MessageID.SyncChestItem, who, -1, null, index, slot);
				NetMessage.SendData(MessageID.SyncPlayerChest, who, -1, null, index);
			}
			finally {
				chest.item = shared;
			}
			Main.player[who].chest = index;
			NetMessage.SendData(MessageID.SyncPlayerChestIndex, -1, who, null, who, index);
		}
	}
}
