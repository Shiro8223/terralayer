using System.Collections.Generic;
using System.Linq;
using Terralayer.Common.Depths;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.Buffs
{
	/// <summary>
	/// 1.3.5: the family's blessings, where you can see them. At home it shows the Boons waiting for the next descent
	/// (a retirement's among them); on a descent, the Boons the descent started with. It is only a display: the Boons
	/// themselves live in LegacyPlayer, and the buff is put back every tick while there is something to show.
	/// </summary>
	public class LineBlessing : ModBuff
	{
		public override string Texture => "Terralayer/Assets/Buffs/LineBlessing";

		public override void SetStaticDefaults()
		{
			Main.buffNoTimeDisplay[Type] = true;
			Main.buffNoSave[Type] = true;
			BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
		}

		/// <summary>Right-clicking it away would do nothing (it comes straight back), so it can't be.</summary>
		public override bool RightClick(int buffIndex) => false;

		public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			buffName = Loc.T("Blessings of the Line");
			rare = ItemRarityID.Yellow;
			tip = string.Join("\n", Lines(lp));
		}

		public static IEnumerable<string> Lines(LegacyPlayer lp)
		{
			if (lp.InRun) {
				int total = lp.LineBoons.Sum();
				yield return Loc.T("This descent began with {0} {^1:Boon;Boons} from the family:", total, total);
				for (int i = 0; i < lp.LineBoons.Length; i++)
					if (lp.LineBoons[i] > 0)
						yield return $"  {Boons.Get((BoonStat)i).Name} x{lp.LineBoons[i]} ({Boons.Get((BoonStat)i).PerStack})";
				if (lp.LineFromRetire > 0)
					yield return Loc.T("{0} of them from {1}'s retirement", lp.LineFromRetire, string.IsNullOrEmpty(lp.LineRetiredBy) ? Loc.T("an ancestor") : lp.LineRetiredBy);
				yield break;
			}
			int pending = lp.PendingBlessings;
			yield return Loc.T("{0} random {^1:Boon;Boons} go with you into your next descent", pending, pending);
			if (lp.PendingRetireBlessings > 0)
				yield return Loc.T("{0} from {1}'s retirement", lp.PendingRetireBlessings, string.IsNullOrEmpty(lp.RetiredBy) ? Loc.T("an ancestor") : lp.RetiredBy);
			if (pending > lp.PendingRetireBlessings)
				yield return Loc.T("{0} from quest rewards", pending - lp.PendingRetireBlessings);
			if (lp.Upgrades[(int)UpgradeType.AncestralBlessing] > 0)
				yield return Loc.T("+1 more from the Reliquary's Ancestral Blessing");
		}

		/// <summary>Is there anything to show? (Local player, every tick.)</summary>
		public static bool Shown(LegacyPlayer lp) => TerralayerWorld.Active && lp.Heir != null
			&& (lp.InRun ? lp.LineBoons.Any(b => b > 0) : lp.PendingBlessings > 0);
	}
}
