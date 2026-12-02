using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Players;
using Terralayer.Common.Secrets;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;

namespace Terralayer.Common.Heirs
{
	/// <summary>A secret class: its slot in the Secrets branch, its kit, and the secret quest that unlocks it.</summary>
	public record SecretClass(int Tier, HeirClass Path, string KitKey, string Quest, string HowTo);

	/// <summary>
	/// 1.3.3: the Secrets branch of the skill tree (Upgrades page). Five secret classes, one per tier, each unlocked by
	/// finishing its secret quest, never with gold. Their power climbs with the tier: the Spelunker starts like a
	/// tier-0 class, the Lunarch like a tier-5 one.
	/// </summary>
	public static class SecretClasses
	{
		public static readonly SecretClass[] All = {
			new(1, HeirClass.Spelunker, "Spelunker", "The Spelunker's Charter",
				"Buy a Spelunker's Charter from the Peddler (merchant rooms from floor 2; it turns up rarely) and use it."),
			new(2, HeirClass.Corsair, "Corsair", "The Pirate Siege",
				"Find the Pirate Map in the crimson chest at the far end of the Wall of Flesh's hellbridge, use it on the bridge once the Wall is dead, and defeat 50 pirates."),
			new(3, HeirClass.Fishron, "Tidecaller", "The Hidden Sea",
				"Win the pirate siege, help the Angler at the hidden sea, fish up Duke Fishron with a Truffle Worm, and slay him."),
			new(4, HeirClass.Discordant, "Discordant", "The Key of Light",
				"Take the Key of Light from a Hallowed Mimic (treasure rooms, floors 4-5) to the hallowed chest that appears when the Empress of Light falls."),
			new(5, HeirClass.Lunarch, "Lunarch", "The Moon Lord",
				"Slay every floor's guardian to open the Moon Lord's portal in the Trophy Room, then slay the Moon Lord."),
			new(6, HeirClass.Empress, "EmpressStarlight", "The Empress's Court",
				"Claim the Rod of Discord, buy the Cartographer's chart of floor 5, step through the prismatic rift it reveals, and defeat the Empress of Light by night and then by day."),
		};

		/// <summary>The four Empress classes her Court unlocks together.</summary>
		public static readonly string[] EmpressKits = { "EmpressStarlight", "EmpressEventide", "EmpressKaleidoscope", "EmpressNightglow" };

		/// <summary>Joins the Empress's set once the daytime Empress has fallen to each of the four.</summary>
		public const string TerraprismaKit = "EmpressTerraprisma";

		/// <summary>Every kit a secret quest unlocks (one, except the Empress's four).</summary>
		public static string[] KitsOf(SecretClass s) => s.Path == HeirClass.Empress ? EmpressKits : new[] { s.KitKey };

		/// <summary>How many of the four Empress classes have beaten the daytime Empress.</summary>
		public static int EmpressVictories(Player p) => EmpressKits.Count(k => p.GetModPlayer<SecretPlayer>().EmpressVictories.Contains(k));

		public static SecretClass For(HeirClass path) => Array.Find(All, s => s.Path == path);

		public static bool IsSecret(HeirClass path) => For(path) != null;

		/// <summary>
		/// Has this family finished the quest? World-wide milestones count too, so multiplayer clients (and saves from
		/// before 1.3.3) see them. The Spelunker has no quest flag: its charter unlocks it directly.
		/// </summary>
		public static bool QuestDone(SecretClass s, Player p)
		{
			var sp = p.GetModPlayer<SecretPlayer>();
			var world = TerralayerWorld.Instance;
			return s.Path switch {
				HeirClass.Corsair => sp.SiegeWon || sp.MetAngler || sp.DukeSlain, // the sea only opens to the siege's victors
				HeirClass.Fishron => sp.DukeSlain,
				HeirClass.Discordant => sp.RodOfDiscord,
				HeirClass.Lunarch => sp.MoonLordSlain || world.BossesSlain.Contains(NPCID.MoonLordCore),
				HeirClass.Empress => sp.EmpressSlain,
				_ => false
			};
		}

		public static bool Unlocked(SecretClass s, LegacyPlayer lp) => lp.UnlockedKits.Contains(s.KitKey);

		/// <summary>Unlocks every secret class whose quest the family has finished. Local player only.</summary>
		public static void Grant(Player p)
		{
			if (!TerralayerWorld.Active || p.whoAmI != Main.myPlayer)
				return;
			var lp = p.GetModPlayer<LegacyPlayer>();
			foreach (SecretClass s in All.Where(s => !Unlocked(s, lp) && QuestDone(s, p))) {
				foreach (string kit in KitsOf(s))
					lp.UnlockedKits.Add(kit);
				ClassInfo info = ClassDefs.Get(s.Path);
				string names = string.Join(", ", KitsOf(s).Select(k => ClassKits.Get(k).Name));
				Main.NewText(s.Path == HeirClass.Empress
					? $"The Empress of Light yields her treasures to your house: {names} (Secrets, tier {s.Tier}). (Skill Tree > Upgrades)"
					: $"A secret class answers your house: the {names} (Secrets, tier {s.Tier}). Future heirs may be {names}s. (Skill Tree > Upgrades)", info.Color);
				Terraria.Audio.SoundEngine.PlaySound(SoundID.Item4);
			}
			// The Terraprisma Sovereign: the daytime Empress has fallen to each of her four classes.
			if (!lp.UnlockedKits.Contains(TerraprismaKit) && EmpressVictories(p) >= EmpressKits.Length) {
				lp.UnlockedKits.Add(TerraprismaKit);
				Main.NewText("The Empress's last treasure answers: the Terraprisma Sovereign joins her set. (Skill Tree > Upgrades)", ClassDefs.Get(HeirClass.Empress).Color);
				Terraria.Audio.SoundEngine.PlaySound(SoundID.Item4);
			}
		}
	}
}
