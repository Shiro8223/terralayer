using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.World
{
	/// <summary>
	/// 1.3.5: a chest on the homestead plaza, left of spawn, for swapping items with other players. A world chest isn't
	/// wiped when an heir dies, so on its own it would let a player park gear there and dodge the death rule. So
	/// everything put in it is tagged with the heir who put it there (the character's id and the heir's generation; the
	/// name is kept only to show in the tooltip), and when that heir
	/// dies or retires, whatever of theirs is still in the chest is destroyed. Once another player takes an item out,
	/// it's theirs: the tag is cleared, and it's re-tagged with whoever puts it in next. Coins, vanity, dyes and Eternal
	/// rewards survive a death anyway, so the chest never destroys those.
	///
	/// Tagging is done by the client that has the chest open (vanilla lets only one player have a chest open at once);
	/// the purge is done where the chest's contents live (the server, or the singleplayer game).
	/// </summary>
	public static class ExchangeChest
	{
		/// <summary>Left tile of the chest; it rests on the plaza (the row at LobbyGroundY).</summary>
		public static Point Spot(TerralayerWorld w) => new(w.LobbyCenterX - 4, w.LobbyGroundY);

		/// <summary>The chest's index in Main.chest, or -1 if it isn't there.</summary>
		public static int Index
		{
			get {
				var w = TerralayerWorld.Instance;
				if (w == null || !w.IsTerralayerWorld)
					return -1;
				Point s = Spot(w);
				return Chest.FindChest(s.X, s.Y - 2);
			}
		}

		public static bool Is(int chestIndex) => chestIndex >= 0 && chestIndex == Index;

		/// <summary>Places the chest if it's missing (new worlds, and older worlds on load). Server or singleplayer.</summary>
		public static void Ensure(TerralayerWorld w)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || Index >= 0)
				return;
			Point s = Spot(w);
			Gen.Run(() => {
				for (int dx = 0; dx < 2; dx++) {
					Gen.Solid(s.X + dx, s.Y, TileID.StoneSlab);
					for (int y = s.Y - 2; y < s.Y; y++)
						Gen.Air(s.X + dx, y);
				}
				int index = WorldGen.PlaceChest(s.X, s.Y - 1, TileID.Containers, false, 1); // a gold chest
				if (index >= 0)
					Main.chest[index].name = Loc.T("Exchange Chest");
				Gen.FrameArea(new Rectangle(s.X - 1, s.Y - 3, 4, 4));
				Gen.Resync(new Rectangle(s.X - 1, s.Y - 3, 4, 4));
			});
		}

		/// <summary>Would an heir's death take this item? (Coins, vanity, dyes and Eternal rewards stay in the family.)</summary>
		public static bool Perishable(Item item) => item != null && !item.IsAir && Coins.ValueOf(item) == 0
			&& !Secrets.EternalItem.Is(item) && !LegacyPlayer.IsCosmetic(item);

		/// <summary>
		/// Client with the chest open: anything in it without an owner was just put in by us. Tag it, and in multiplayer
		/// send the tagged slot to the server.
		/// </summary>
		public static void TagDeposits(Player player, int generation)
		{
			int index = player.chest;
			if (!Is(index))
				return;
			Item[] items = Main.chest[index].item;
			for (int slot = 0; slot < items.Length; slot++) {
				if (items[slot] == null || items[slot].IsAir || !items[slot].TryGetGlobalItem(out ExchangeTag tag) || tag.OwnerId != null)
					continue;
				tag.OwnerId = player.GetModPlayer<LegacyPlayer>().EnsureCharacterId();
				tag.OwnerName = player.name;
				tag.Generation = generation;
				if (Main.netMode == NetmodeID.MultiplayerClient)
					NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, index, slot);
			}
		}

		/// <summary>
		/// The local player's heirs before generation <paramref name="keepFrom"/> are gone (died or retired): their deposits
		/// go. In multiplayer the server does it, for the sender's own character only.
		/// </summary>
		public static void HeirsGone(Player player, int keepFrom)
		{
			if (!TerralayerWorld.Active || player.whoAmI != Main.myPlayer)
				return;
			string id = player.GetModPlayer<LegacyPlayer>().EnsureCharacterId();
			if (Main.netMode == NetmodeID.MultiplayerClient)
				Net.TerralayerNet.SendExchangePurge(keepFrom, id);
			else if (Purge(id, keepFrom) > 0)
				Main.NewText(Loc.T("What your heir left in the Exchange Chest is gone with them."), new Color(230, 200, 140));
		}

		/// <summary>
		/// Destroys what the heirs of character <paramref name="ownerId"/> before generation <paramref name="keepFrom"/> left
		/// in the chest. Server or singleplayer. Returns how many stacks went.
		/// </summary>
		public static int Purge(string ownerId, int keepFrom)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient)
				return 0;
			int index = Index;
			if (index < 0 || string.IsNullOrEmpty(ownerId))
				return 0;
			int gone = 0;
			Item[] items = Main.chest[index].item;
			for (int slot = 0; slot < items.Length; slot++) {
				Item it = items[slot];
				if (it == null || it.IsAir || !it.TryGetGlobalItem(out ExchangeTag tag) || tag.OwnerId != ownerId || tag.Generation >= keepFrom || !Perishable(it))
					continue;
				it.TurnToAir(fullReset: true);
				gone++;
				if (Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, index, slot);
			}
			return gone;
		}
	}

	/// <summary>1.3.5: who left an item in the Exchange Chest (see <see cref="ExchangeChest"/>). Cleared once it's carried.</summary>
	public class ExchangeTag : GlobalItem
	{
		/// <summary>1.3.5: the depositing character's id (see LegacyPlayer.CharacterId), or null when untagged.</summary>
		public string OwnerId;
		/// <summary>Their name, for the tooltip only.</summary>
		public string OwnerName;
		/// <summary>Which of their heirs (the family's generation number) put it there.</summary>
		public int Generation;

		public override bool InstancePerEntity => true;

		public override GlobalItem Clone(Item from, Item to)
		{
			var c = (ExchangeTag)base.Clone(from, to);
			c.OwnerId = OwnerId;
			c.OwnerName = OwnerName;
			c.Generation = Generation;
			return c;
		}

		/// <summary>Carried, it's the carrier's: the tag goes.</summary>
		public override void UpdateInventory(Item item, Player player)
		{
			OwnerId = null;
			OwnerName = null;
		}

		public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
		{
			if (OwnerId == null || !TerralayerWorld.Active || Main.LocalPlayer.chest < 0 || !ExchangeChest.Is(Main.LocalPlayer.chest))
				return;
			// The short id tells apart two characters with the same name.
			string who = $"{OwnerName} ({LegacyPlayer.ShortId(OwnerId)})";
			tooltips.Add(new TooltipLine(Mod, "Exchange", ExchangeChest.Perishable(item)
				? Loc.T("Left here by {0}. Lost if their heir dies before someone takes it.", who)
				: Loc.T("Left here by {0}.", who)) { OverrideColor = new Color(230, 200, 140) });
		}

		public override void SaveData(Item item, TagCompound tag)
		{
			if (OwnerId == null)
				return;
			tag["xId"] = OwnerId;
			tag["xOwner"] = OwnerName ?? "";
			tag["xGen"] = Generation;
		}

		public override void LoadData(Item item, TagCompound tag)
		{
			OwnerId = tag.ContainsKey("xId") ? tag.GetString("xId") : null;
			OwnerName = OwnerId != null ? tag.GetString("xOwner") : null;
			Generation = tag.GetInt("xGen");
		}

		public override void NetSend(Item item, BinaryWriter writer)
		{
			writer.Write(OwnerId != null);
			if (OwnerId != null) {
				writer.Write(OwnerId);
				writer.Write(OwnerName ?? "");
				writer.Write(Generation);
			}
		}

		public override void NetReceive(Item item, BinaryReader reader)
		{
			if (reader.ReadBoolean()) {
				OwnerId = reader.ReadString();
				OwnerName = reader.ReadString();
				Generation = reader.ReadInt32();
			}
			else {
				OwnerId = null;
				OwnerName = null;
			}
		}
	}
}
