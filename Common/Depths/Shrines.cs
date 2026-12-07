using System;
using Microsoft.Xna.Framework;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terraria.ID;

namespace Terralayer.Common.Depths
{
	public enum ShrineType
	{
		Blood,      // give max life for a powerful rune
		Fortune,    // pay gold for gear
		Change,     // swap your ability for another path's
		Wayward,    // fling yourself into a random room
		Trial,      // summon a champion now; it drops a strong weapon
		Spring,     // full heal and protective blessings
		Gamble,     // stake part of your purse on a coin flip
		Refinement, // +1 refinement on your held weapon, paid in max life
		Legend,     // 1.3.6: an Epic weapon at max refinement becomes Legendary, for materials and gold (floors 3-5, rare)
		Count
	}

	public record ShrineInfo(string NameText, Color Color)
	{
		public string Name => Loc.T(NameText);
	}

	/// <summary>
	/// What a shrine's chamber is built from. <paramref name="Floor2"/> alternates with <paramref name="Floor"/> in a
	/// checker pattern when they differ.
	/// </summary>
	public record ShrineTheme(ushort Floor, ushort Floor2, ushort Dais, ushort Trim, ushort Wall, ushort Wall2, int Torch, int Banner, int Platform = 0);

	public static class Shrines
	{
		private static readonly ShrineInfo[] Infos = {
			new(Loc.N("Blood Altar"), new Color(255, 110, 110)),
			new(Loc.N("Fortune Altar"), new Color(255, 215, 90)),
			new(Loc.N("Altar of Change"), new Color(190, 140, 255)),
			new(Loc.N("Wayward Shrine"), new Color(120, 220, 255)),
			new(Loc.N("Shrine of Trials"), new Color(255, 150, 60)),
			new(Loc.N("Healing Spring"), new Color(120, 255, 160)),
			new(Loc.N("Gambler's Shrine"), new Color(255, 240, 140)),
			new(Loc.N("Shrine of Refinement"), new Color(220, 220, 255)),
			new(Loc.N("Legend Shrine"), new Color(255, 170, 60)),
		};

		private static readonly ShrineTheme[] Themes = {
			// Blood: crimtane and flesh, red light
			new(TileID.CrimtaneBrick, TileID.CrimtaneBrick, TileID.FleshBlock, TileID.CrimstoneBrick, WallID.CrimtaneBrick, WallID.Flesh, 19, 0, 34),
			// Fortune: gold and platinum
			new(TileID.GoldBrick, TileID.GoldBrick, TileID.PlatinumBrick, TileID.GoldBrick, WallID.GoldBrick, WallID.PlatinumBrick, 6, 3, 31),
			// Change: glowing amethyst and crystal
			new(TileID.AmethystGemspark, TileID.AmethystGemspark, TileID.CrystalBlock, TileID.PearlstoneBrick, WallID.AmethystGemspark, WallID.PearlstoneBrick, 4, 2, 30),
			// Wayward: sky stone and clouds
			new(TileID.Sunplate, TileID.Sunplate, TileID.Cloud, TileID.Sunplate, WallID.DiscWall, WallID.Cloud, 23, 2, 22),
			// Trial: hellstone and obsidian
			new(TileID.HellstoneBrick, TileID.HellstoneBrick, TileID.ObsidianBrick, TileID.ObsidianBrick, WallID.ObsidianBrick, WallID.HellstoneBrick, 10, 0, 13),
			// Spring: marble and water
			new(TileID.MarbleBlock, TileID.MarbleBlock, TileID.Marble, TileID.MarbleBlock, WallID.MarbleBlock, WallID.Marble, 9, 2, 29),
			// Gamble: a red-and-black checkerboard
			new(TileID.RubyGemspark, TileID.ObsidianBrick, TileID.GoldBrick, TileID.ObsidianBrick, WallID.ObsidianBrick, WallID.RubyGemspark, 2, 0, 31),
			// Refinement: cold forged metal
			new(TileID.CobaltBrick, TileID.CobaltBrick, TileID.SilverBrick, TileID.SilverBrick, WallID.CobaltBrick, WallID.SilverBrick, 5, 2, 9),
			// Legend: sunplate and gold, an amber glow
			new(TileID.Sunplate, TileID.GoldBrick, TileID.AmberGemspark, TileID.GoldBrick, WallID.GoldBrick, WallID.AmberGemspark, 11, 3, 31),
		};

		/// <summary>The Legend Shrine's chance to replace a shrine from floor 3 down (rarer than any other shrine).</summary>
		public const double LegendChance = 0.12;
		public const int LegendFloor = 3;

		/// <summary>
		/// A shrine room's type, from its seed. The first roll is the same as before 1.3.6 (so a seed keeps its shrine);
		/// from floor 3 a second roll can turn it into the Legend Shrine.
		/// </summary>
		public static ShrineType TypeOf(RoomPlan room)
		{
			var rng = new Random(room.Seed);
			var type = (ShrineType)rng.Next((int)ShrineType.Legend);
			if (ForceLegend || room.Floor >= LegendFloor && rng.NextDouble() < LegendChance)
				return ShrineType.Legend;
			return type;
		}

		/// <summary>/tl legend: every shrine is a Legend Shrine (until the mod reloads). For testing only.</summary>
		public static bool ForceLegend;

		public static ShrineTheme Theme(ShrineType t) => Themes[(int)t];

		public static ShrineInfo Get(ShrineType t) => Infos[(int)t];

		public static long FortunePrice(int floor) => Coins.Gold * 2 * Math.Max(1, floor);

		public static string Offer(ShrineType t, int floor) => t switch {
			ShrineType.Blood => Loc.T("give 15% max life (this descent) for a powerful rune"),
			ShrineType.Fortune => Loc.T("offer {0} for gear from deeper down", Coins.FormatPlain(FortunePrice(floor))),
			ShrineType.Change => Loc.T("trade your ability for another path's (until this heir dies)"),
			ShrineType.Wayward => Loc.T("be flung into a random room on this floor"),
			ShrineType.Trial => Loc.T("summon a champion; defeat it for a strong weapon"),
			ShrineType.Spring => Loc.T("restore your life and mana, and gain protective blessings"),
			ShrineType.Gamble => Loc.T("stake 20% of your purse: win 2.5x, or lose it"),
			ShrineType.Refinement => Loc.T("+1 refinement on your held weapon, for 10% max life (this descent)"),
			ShrineType.Legend => Loc.T("raise your held Epic weapon at +{0} to Legendary, for {1} of each floor's material and {2}", RefinedWeapon.MaxLevel - 1, ForgeDefs.LegendMaterials, Coins.FormatPlain(ForgeDefs.LegendGold)),
			_ => ""
		};
	}
}
