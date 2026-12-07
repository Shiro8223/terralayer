using Terralayer.Common.Players;
using Terraria.ModLoader;

namespace Terralayer.Common.Commands
{
	/// <summary>1.4, Trials: test commands (filled in with the 1.4 systems).</summary>
	public partial class TerralayerCommand
	{
		private static readonly string[] TrialsHelp = {
			"(1.4 commands arrive with the Trials update.)",
		};

		/// <summary>Handles the 1.4 commands; false if <paramref name="sub"/> isn't one of them.</summary>
		private static bool Trials(CommandCaller caller, LegacyPlayer lp, string sub, string[] args) => false;
	}
}
