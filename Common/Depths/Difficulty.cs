using Microsoft.Xna.Framework;
using Terraria;

namespace Terralayer.Common.Depths
{
	/// <summary>1.3.3: how hard a descent is, chosen at the Gatekeeper. Harder descents pay more gold.</summary>
	public enum DungeonDifficulty : byte
	{
		Normal,
		Expert,
		Master,
		Count
	}

	public static class DifficultyDefs
	{
		public static string Name(DungeonDifficulty d) => d switch {
			DungeonDifficulty.Expert => "Expert",
			DungeonDifficulty.Master => "Master",
			_ => "Normal"
		};

		public static Color Color(DungeonDifficulty d) => d switch {
			DungeonDifficulty.Expert => new Color(255, 165, 60),
			DungeonDifficulty.Master => new Color(255, 70, 95),
			_ => new Color(200, 200, 215)
		};

		/// <summary>Multiplies every Depths enemy's life and damage (room enemies, champions, guardians and their shots).</summary>
		public static float Strength(DungeonDifficulty d) => d switch {
			DungeonDifficulty.Expert => 2f,
			DungeonDifficulty.Master => 4f,
			_ => 1f
		};

		/// <summary>
		/// Raises the per-hit caps (the most of your max life one hit may take), so the extra damage actually lands.
		/// Never above 90%: outside champions, nothing one-shots you even on Master.
		/// </summary>
		public static float HitCapScale(DungeonDifficulty d) => d switch {
			DungeonDifficulty.Expert => 1.4f,
			DungeonDifficulty.Master => 1.8f,
			_ => 1f
		};

		/// <summary>Multiplies every coin the Depths pay out: enemy drops, chests, guardian hoards.</summary>
		public static float Gold(DungeonDifficulty d) => d switch {
			DungeonDifficulty.Expert => 1.5f,
			DungeonDifficulty.Master => 2.25f,
			_ => 1f
		};

		public static string Tag(DungeonDifficulty d) => $"[c/{Color(d).Hex3()}:{Name(d)}]";

		public static string Describe(DungeonDifficulty d) => d == DungeonDifficulty.Normal
			? "Normal: the Depths as they come."
			: $"{Name(d)}: enemies and guardians have {Strength(d):0}x life and hit {Strength(d):0}x as hard; every coin pays {Gold(d):0.##}x.";

		public static DungeonDifficulty Next(DungeonDifficulty d) => (DungeonDifficulty)(((int)d + 1) % (int)DungeonDifficulty.Count);
	}
}
