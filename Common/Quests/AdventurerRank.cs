using System;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Quests
{
	/// <summary>One adventurer rank and everything it allows.</summary>
	public record RankInfo(string NameText, int Xp, Color Color, int Slots, int Board, int MaxStars, bool Expert, bool Master, float Gold, int RuneBonus, int ExtraBoons, string PerkText)
	{
		public string Name => Loc.T(NameText);
		public string Perk => Loc.T(PerkText);
	}

	/// <summary>
	/// 1.3.4: the Herald's adventurer ranks. Claiming a quest earns adventurer XP (20 per star, half again on Expert,
	/// double on Master, 200 for a unique quest); each rank widens what the board offers: more quest slots, more
	/// notices, harder quests (more stars, Expert and Master descents) and a richer reward pool.
	/// </summary>
	public static class AdventurerRanks
	{
		public static readonly RankInfo[] All = {
			new(Loc.N("Wanderer"),     0, new Color(176, 164, 140), 3, 5, 3, false, false, 1.00f, 0, 0, Loc.N("3 quest slots; quests up to 3 stars.")),
			new(Loc.N("Scout"),       60, new Color(140, 210, 120), 3, 5, 3, true,  false, 1.10f, 0, 0, Loc.N("Expert quests appear; +10% quest gold.")),
			new(Loc.N("Pathfinder"), 160, new Color(110, 175, 255), 4, 6, 4, true,  false, 1.20f, 0, 0, Loc.N("A 4th quest slot, 4-star quests and a 6th notice.")),
			new(Loc.N("Vanguard"),   320, new Color(195, 135, 255), 4, 6, 4, true,  true,  1.30f, 0, 0, Loc.N("Master quests appear; +30% quest gold.")),
			new(Loc.N("Champion"),   560, new Color(255, 170, 70),  5, 7, 5, true,  true,  1.40f, 0, 0, Loc.N("A 5th quest slot, Legendary quests and a 7th notice.")),
			new(Loc.N("Hero"),       900, new Color(255, 95, 105),  5, 7, 5, true,  true,  1.55f, 1, 0, Loc.N("Quest runes are a grade finer; +55% quest gold.")),
			new(Loc.N("Legend"),    1400, new Color(255, 230, 120), 5, 7, 5, true,  true,  1.75f, 1, 1, Loc.N("Every quest pays an extra Boon; +75% quest gold.")),
		};

		/// <summary>The rank (0-based) a total of <paramref name="xp"/> earns.</summary>
		public static int RankOf(int xp)
		{
			int r = 0;
			while (r + 1 < All.Length && xp >= All[r + 1].Xp)
				r++;
			return r;
		}

		public static RankInfo Get(int rank) => All[Math.Clamp(rank, 0, All.Length - 1)];

		/// <summary>Adventurer XP a claimed quest is worth.</summary>
		public static int XpFor(Quest q) => QuestDefs.IsUnique(q) ? 200
			: (int)Math.Round(20 * q.Stars * (q.Difficulty == DungeonDifficulty.Master ? 2.0 : q.Difficulty == DungeonDifficulty.Expert ? 1.5 : 1.0));

		/// <summary>How far through the current rank (0-1); 1 at the top rank.</summary>
		public static float Progress(int xp)
		{
			int r = RankOf(xp);
			if (r + 1 >= All.Length)
				return 1f;
			return (xp - All[r].Xp) / (float)(All[r + 1].Xp - All[r].Xp);
		}

		public static string Roman(int rank) => (rank + 1) switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", _ => "VII" };
	}
}
