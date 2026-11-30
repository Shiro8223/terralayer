using Microsoft.Xna.Framework;
using Terralayer.Common.Depths.Rooms;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Common.Depths
{
	/// <summary>
	/// 1.3: keeps the Wall of Flesh lined up with the hellbridge arena. Vanilla works out the wall's height by scanning
	/// for solid ground above and below it, then clamps it to rows 120-190 tiles above the world's bottom, a band the
	/// hellbridge sits below. So the mouth and eyes floated over the bridge instead of spanning the fight. Every tick
	/// (after vanilla's AI, on the server and every client alike) this sets the wall's top and bottom to the arena's
	/// fightable height (<see cref="HellBridgeRoom.FightBand"/>), so the mouth is centred and the eyes sit evenly above
	/// and below it, on every bridge that ever generates.
	/// </summary>
	public class WallOfFleshArena : GlobalNPC
	{
		public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => npc.type == NPCID.WallofFlesh;

		public override void PostAI(NPC npc)
		{
			if (!TerralayerWorld.Active || !InBridgeArena(npc, out RoomPlan arena))
				return;
			(int top, int bottom) = HellBridgeRoom.FightBand(arena);
			Main.wofDrawAreaTop = top;
			Main.wofDrawAreaBottom = bottom;
			npc.position.Y = (top + bottom) / 2f - npc.height / 2f;
			npc.velocity.Y = 0f;
		}

		/// <summary>Is this wall in (or within a screen or so of either end of) the current floor's hellbridge?</summary>
		public static bool InBridgeArena(NPC npc, out RoomPlan arena)
		{
			arena = null;
			FloorPlan plan = DepthsSystem.Instance.Plan;
			if (plan == null)
				return false;
			RoomPlan boss = plan.Rooms[plan.BossRoom];
			if (boss.Arch != Archetype.HellBridge)
				return false;
			Rectangle reach = boss.Bounds;
			reach.Inflate(120, 40);
			if (!reach.Contains(npc.Center.ToTileCoordinates()))
				return false;
			arena = boss;
			return true;
		}
	}
}
