using System.Linq;
using Terralayer.Common.Depths;
using Terralayer.Common.World;
using Terralayer.UI;
using Terraria;
using Terraria.ModLoader;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Speedrun
{
	/// <summary>/speedrun: the challenge board, the result screen, status, and a layout check for challenge makers.</summary>
	public class SpeedrunCommand : ModCommand
	{
		public override bool IsLoadingEnabled(Mod mod) => SpeedrunClient.Enabled;

		public override CommandType Type => CommandType.Chat;
		public override string Command => "speedrun";
		public override string Usage => "/speedrun | result | status | fingerprint <seed>";
		public override string Description => "Terralayer speedrun challenges.";

		public override void Action(CommandCaller caller, string input, string[] args)
		{
			string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "";
			var sp = caller.Player.GetModPlayer<SpeedrunPlayer>();
			switch (sub) {
				case "":
					if (!TerralayerWorld.Active) {
						caller.Reply(Loc.T("Speedrun challenges run in Terralayer worlds. Create a new world with the mod enabled."));
						return;
					}
					ModContent.GetInstance<SpeedrunUISystem>().OpenBoard();
					break;
				case "result":
					if (sp.Run == null || !sp.Run.Finished)
						caller.Reply(Loc.T("You have no finished challenge run to submit."));
					else
						ModContent.GetInstance<SpeedrunUISystem>().ShowResult();
					break;
				case "status": {
					var run = sp.Run;
					if (run == null) {
						caller.Reply(ChallengeWorld.Active ? Loc.T("This world is bound to {0}. Your clock starts on the first descent.", ChallengeWorld.Instance.Challenge.Title) : Loc.T("No challenge run."));
						break;
					}
					caller.Reply(Loc.T("{0}: {1}, {2}, floor {3}, {4} events, ", run.ChallengeTitle, run.Status, RunState.FormatTime(run.ElapsedMs), run.CurrentFloor, run.Events.Count)
						+ (run.Qualifying ? Loc.T("qualifying") : Loc.T("not qualifying ({0})", run.InvalidReason)) + (run.LiveCheckpoints ? Loc.T(", registered online") : ""));
					break;
				}
				case "fingerprint" when args.Length > 1 && int.TryParse(args[1], out int seed):
					// What every player on this challenge seed must see, floor by floor (compare with the wiki's admin preview).
					for (int f = 1; f <= FloorDefs.Count; f++) {
						FloorInfo info = FloorDefs.Get(f);
						int fs = ChallengeGen.FloorSeed(seed, f);
						var g = LayoutGraph.Build(new System.Random(unchecked(fs * 31 + f)), f, info.RoomsMin, info.RoomsMax, info.Archetypes, info.BossArch);
						int pick = LayoutGraph.PickGuardian(fs, f, info.Guardians.Length, null);
						caller.Reply($"Floor {f}: seed {fs}, {g.Rooms.Count} rooms, guardian #{pick}, fingerprint {LayoutGraph.Fnv1a(g.Canonical(ChallengeGen.Version, f, fs, pick))}");
					}
					break;
				default:
					caller.Reply(Usage);
					break;
			}
		}
	}
}
