namespace Terralayer.Common.Speedrun
{
	/// <summary>
	/// The deterministic part of speedrun challenges. Pure (no Terraria types): compiled into the layout tests and
	/// mirrored by the wiki's server in lib/layout.mjs.
	/// </summary>
	public static class ChallengeGen
	{
		/// <summary>
		/// Generation format. Bump whenever anything that shapes a floor's maze changes (LayoutGraph, the floor tables in
		/// FloorDefs, the archetype list, or this file). Challenges name the version they were made for; a client on a
		/// different version can't enter them, and the server rejects runs whose layouts don't match.
		/// </summary>
		public const int Version = 1;

		/// <summary>Version of the run log and submission format exchanged with the wiki.</summary>
		public const int ContractVersion = 1;

		/// <summary>Each floor of a challenge gets its own seed, derived from the challenge seed (murmur3 finaliser).</summary>
		public static int FloorSeed(int challengeSeed, int floor)
		{
			unchecked {
				uint h = (uint)challengeSeed ^ (uint)(floor * (int)0x9E3779B1);
				h ^= h >> 16;
				h *= 0x85EBCA6B;
				h ^= h >> 13;
				h *= 0xC2B2AE35;
				h ^= h >> 16;
				int s = (int)(h & 0x7FFFFFFF);
				return s == 0 ? 1 : s;
			}
		}
	}
}
