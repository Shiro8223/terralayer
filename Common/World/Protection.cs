using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.World
{
	/// <summary>
	/// In a Terralayer world the terrain is fixed: nothing can be mined, bombed, hammered or built.
	/// Pots and "cuttable" scenery (grass, vines, cobwebs) can still be broken.
	/// </summary>
	public class ProtectedTiles : GlobalTile
	{
		private static bool Locked => TerralayerWorld.Active && !Gen.Editing && !WorldGen.gen;

		private static bool Breakable(int type) => type == TileID.Pots || Main.tileCut[type];

		public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => !Locked || Breakable(type);

		public override bool CanExplode(int i, int j, int type) => !Locked || Breakable(type);

		/// <summary>
		/// 1.3.3: breaking scenery drops nothing (grass seeds, glowing mushrooms, herbs, cobwebs, vines...). Loot comes from
		/// Terralayer's own sources. Pots still break open as usual. 1.3.4: nor while the Depths are being rebuilt: furniture
		/// knocked out as rooms were redone (a room's Hellforges, say) used to drop as items.
		/// </summary>
		public override bool CanDrop(int i, int j, int type) => !TerralayerWorld.Active || (Locked && type == TileID.Pots);

		public override bool CanPlace(int i, int j, int type) => !Locked;

		public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => !Locked;

		public override bool Slope(int i, int j, int type) => !Locked;
	}

	public class ProtectedWalls : GlobalWall
	{
		private static bool Locked => TerralayerWorld.Active && !Gen.Editing && !WorldGen.gen;

		public override bool CanExplode(int i, int j, int type) => !Locked;

		public override bool CanPlace(int i, int j, int type) => !Locked;

		public override void KillWall(int i, int j, int type, ref bool fail)
		{
			if (Locked)
				fail = true;
		}
	}

	/// <summary>
	/// 1.3.4: a backstop for the above. A Hellforge knocked out of a room (it's decoration in the hell-themed rooms)
	/// never turns up as an item in a Terralayer world.
	/// </summary>
	public class NoFurnitureDrops : GlobalItem
	{
		public override bool AppliesToEntity(Item item, bool lateInstantiation) => item.type == ItemID.Hellforge || item.type == ItemID.RecallPotion;

		public override void OnSpawn(Item item, IEntitySource source)
		{
			if (!TerralayerWorld.Active)
				return;
			// 1.3.4: Recall Potions (vanilla pots and chests hand them out) would skip the descent's rules: none in the Depths.
			if (item.type == ItemID.RecallPotion || source is EntitySource_TileBreak)
				item.active = false;
		}
	}
}
