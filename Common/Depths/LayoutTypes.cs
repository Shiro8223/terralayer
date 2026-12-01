namespace Terralayer.Common.Depths
{
	// Pure enums shared by the floor generator and its tests. Their names are part of the layout fingerprint
	// (and mirrored in the wiki's lib/layout.mjs): rename or reorder only together with ChallengeGen.Version.

	public enum RoomKind
	{
		Start, Combat, Ambush, Treasure, Shrine, Merchant, Boss, Forge
	}

	public enum Dir
	{
		Left, Right, Up, Down
	}

	public enum Archetype
	{
		Start, Hall, Cavern, Shaft, Flooded, LavaForge, SkyGarden, Trap, Workshop, Vault, Shrine, Merchant, Arena, HellBridge, Forge,
		// Themed combat halls with their own monsters
		HopliteBarracks, GraniteCave, Ossuary, Library, Hive, SpiderNest, ImpDen, UnicornMeadow, LihzahrdSanctum, SlimePit,
		// Natural caves in other materials
		MushroomCave, IceCave, DesertCave, CrystalCave, MarbleCave, GraniteGrotto,
		// 1.3: floor 1's start room
		TrophyRoom
	}
}
