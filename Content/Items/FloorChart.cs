using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Content.Items
{
	/// <summary>
	/// 1.3.3: a chart of one floor, sold by the Cartographer (the homestead's artist). Carry it into the Depths and the
	/// first time you arrive on that floor it fills itself in: every room and rift on the map. Used up when it does.
	/// One per floor, dearer the deeper it goes. The chart of floor 5 shows more than rooms to those who hold the
	/// Rod of Discord...
	/// </summary>
	public class FloorChart : ModItem
	{
		public int Floor = 1;

		/// <summary>3, 6, 11, 18 and 27 gold for floors 1 to 5.</summary>
		public static long Price(int floor) => (2 + floor * floor) * Coins.Gold;

		/// <summary>1.3.4: the Atlas of Fixed Ways (pins the layout) costs more than any chart.</summary>
		public static long AtlasPrice => 60 * Coins.Gold;

		/// <summary>One thing the Cartographer wants to see you've done before drawing a floor: progress and target.</summary>
		public record Condition(string Text, int Have, int Need)
		{
			public bool Met => Have >= Need;
		}

		private static readonly int[] RoomsNeeded = { 0, 15, 30, 35, 45, 55 };
		private const int RoomKinds = 8; // entrance, chamber, ambush, treasure, shrine, merchant, guardian, runeforge

		/// <summary>
		/// 1.3.4: what the Cartographer needs before she'll sell a floor's chart. The floor must be open; you must have
		/// explored enough of its rooms (across every heir); floor 3 wants every kind of room seen somewhere, floor 4 the
		/// trophy from floor 3's guardian, and floor 5 every kind of room seen on floor 5 itself.
		/// </summary>
		public static List<Condition> Conditions(int floor, Common.Players.LegacyPlayer lp)
		{
			var list = new List<Condition> {
				new(Loc.T("Open floor {0}", floor), TerralayerWorld.Instance.MaxFloorUnlocked >= floor ? 1 : 0, 1),
				new(Loc.T("Explore {0} rooms on floor {1}", RoomsNeeded[floor], floor), lp.RoomsExplored[floor], RoomsNeeded[floor]),
			};
			if (floor == 3)
				list.Add(new(Loc.T("Set foot in every kind of room (any floor)"), lp.KindsSeenOn(0), RoomKinds));
			if (floor == 4)
				list.Add(new(Loc.T("Win the trophy from floor 3's guardian"), lp.Trophies.Contains(3) ? 1 : 0, 1));
			if (floor == 5)
				list.Add(new(Loc.T("Set foot in every kind of room on floor 5"), lp.KindsSeenOn(5), RoomKinds));
			return list;
		}

		public override string Texture => $"Terraria/Images/Item_{ItemID.TreasureMap}";

		public static Item Create(int floor)
		{
			var item = new Item(ModContent.ItemType<FloorChart>());
			if (item.ModItem is FloorChart c)
				c.Floor = Math.Clamp(floor, 1, FloorDefs.Count);
			item.shopCustomPrice = (int)Price(floor);
			return item;
		}

		public override void SetStaticDefaults() => Item.ResearchUnlockCount = 0;

		public override void SetDefaults()
		{
			Item.width = 32;
			Item.height = 28;
			Item.maxStack = 1;
			Item.value = 0; // worth nothing to a shop: no buying low and selling high
			Item.rare = ItemRarityID.Green;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.RemoveAll(t => t.Mod == "Terraria" && t.Name.StartsWith("Tooltip"));
			TooltipLine name = tooltips.Find(t => t.Name == "ItemName" && t.Mod == "Terraria");
			if (name != null)
				name.Text = Loc.T("Chart of Floor {0}: {1}", Floor, FloorDefs.Get(Floor).Name);
			tooltips.Add(new TooltipLine(Mod, "Chart", Loc.T("The next time you arrive on floor {0}, it fills itself in: every room and every rift on your map.", Floor)) { OverrideColor = new Color(200, 230, 160) });
			tooltips.Add(new TooltipLine(Mod, "Used", Loc.T("Used up when it does. Keep it in your inventory.")) { OverrideColor = new Color(170, 170, 190) });
			if (Floor == FloorDefs.Count && Main.LocalPlayer.GetModPlayer<Common.Secrets.SecretPlayer>().RodOfDiscord)
				tooltips.Add(new TooltipLine(Mod, "Prism", Loc.T("Held up to the light, one corner shimmers in every colour...")) { OverrideColor = Main.DiscoColor });
		}

		public override void SaveData(TagCompound tag) => tag["floor"] = Floor;

		public override void LoadData(TagCompound tag) => Floor = Math.Clamp(tag.GetInt("floor"), 1, FloorDefs.Count);

		public override void NetSend(BinaryWriter writer) => writer.Write((byte)Floor);

		public override void NetReceive(BinaryReader reader) => Floor = reader.ReadByte();
	}
}
