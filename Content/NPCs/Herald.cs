using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Utilities;
using Terralayer.Common.Players;
using Terralayer.Common.Quests;
using Terralayer.Common.Systems;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.NPCs
{
	/// <summary>
	/// Keeps the quest board on the plaza from day one. Not a townsperson (no house needed): the world keeps exactly
	/// one standing by the spawn point.
	/// </summary>
	public class Herald : ModNPC
	{
		public override string Texture => $"Terraria/Images/NPC_{NPCID.DD2Bartender}";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.DD2Bartender];
			NPCID.Sets.ExtraFramesCount[Type] = NPCID.Sets.ExtraFramesCount[NPCID.DD2Bartender];
			NPCID.Sets.AttackFrameCount[Type] = NPCID.Sets.AttackFrameCount[NPCID.DD2Bartender];
		}

		public override void SetDefaults()
		{
			NPC.friendly = true;
			NPC.width = 18;
			NPC.height = 40;
			NPC.aiStyle = NPCAIStyleID.FaceClosestPlayer;
			NPC.lifeMax = 250;
			NPC.dontTakeDamage = true;
			NPC.dontTakeDamageFromHostiles = true;
			NPC.immortal = true;
			AnimationType = NPCID.DD2Bartender;
		}

		public override bool CheckActive() => false;

		public override bool CanChat() => true;

		public override string GetChat()
		{
			menu = Menu.Main;
			var qp = Main.LocalPlayer.GetModPlayer<QuestPlayer>();
			int ready = qp.Active.FindAll(q => q.Complete).Count;
			if (ready > 0)
				return $"Back in one piece, and with {ready} deed{(ready > 1 ? "s" : "")} worth paying for! Let's see the board.";
			return Main.rand.Next(4) switch {
				0 => "Bounties, wagers, dares. Take up to three. The harder the deed, the more stars beside it, and the fatter the purse.",
				1 => "Every heir thinks they'll be the one to beat the Depths with a copper blade. Prove it, and I'll pay.",
				2 => "The stars on a notice tell you how much it'll hurt. Green's a stroll. Crimson's a funeral.",
				_ => "You don't have to finish a quest in one go. Fail it, die, try again with the next heir. The board waits.",
			};
		}

		// 1.3.3, Bloodline services: retire the heir, or pay to retrain them in another class. The chat buttons step
		// through a small menu; opening the chat afresh always starts at the top.
		private enum Menu { Main, Bloodline, ConfirmRetire }
		private static Menu menu;

		public const string RetrainShop = "Retrain";

		/// <summary>The retraining shop: one Writ of Retraining per class you can retrain as (rebuilt each visit).</summary>
		public override void AddShops() => new NPCShop(Type, RetrainShop).Add(ModContent.ItemType<Items.ClassWrit>()).Register();

		public override void ModifyActiveShop(string shopName, Item[] items)
		{
			// tModLoader passes the shop's full name ("Terralayer/Herald/Retrain"), not the short one.
			if (shopName != NPCShopDatabase.GetShopName(Type, RetrainShop))
				return;
			for (int i = 0; i < items.Length; i++)
				items[i] = new Item();
			var kits = Main.LocalPlayer.GetModPlayer<LegacyPlayer>().ClassChangeOptions();
			for (int i = 0; i < kits.Count && i < items.Length; i++)
				items[i] = Items.ClassWrit.Create(kits[i]);
		}

		public override void SetChatButtons(ref string button, ref string button2)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			switch (menu) {
				case Menu.Bloodline:
					button = "Retire heir";
					button2 = "Change class";
					break;
				case Menu.ConfirmRetire:
					button = $"Retire {lp.HeirTitle}";
					button2 = "Never mind";
					break;
				default:
					button = "Quest Board";
					button2 = "Bloodline";
					break;
			}
		}

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			var lp = Main.LocalPlayer.GetModPlayer<LegacyPlayer>();
			switch (menu) {
				case Menu.Main:
					if (firstButton) {
						Main.npcChatText = "";
						Main.LocalPlayer.SetTalkNPC(-1);
						ModContent.GetInstance<UISystem>().OpenQuestBoard();
						return;
					}
					if (lp.BloodlineBlocked() is string why) {
						Main.npcChatText = why;
						return;
					}
					menu = Menu.Bloodline;
					Main.npcChatText = "Ready to step down? Retire, and your successor keeps your coin and every rune you carry, and "
						+ $"goes into their first descent blessed ({lp.RetirementBlessings} blessings now; more the longer you've served). "
						+ "Or keep your name and pay the heralds to retrain you in another class. It doesn't come cheap.";
					return;

				case Menu.Bloodline:
					if (firstButton) {
						if (lp.RetireBlocked() is string notYet) {
							Main.npcChatText = notYet;
							return;
						}
						menu = Menu.ConfirmRetire;
						Main.npcChatText = $"{lp.HeirTitle} hangs up their gear for good. Your equipment and anything that isn't coin or a rune goes with them. "
							+ $"Your successor gets {lp.RetirementBlessings} blessings. Sure?";
						return;
					}
					if (!LegacyPlayer.HeraldryBuilt) {
						Main.npcChatText = "Retraining takes the heralds of a Heraldry Hall. Have the Steward build one.";
						return;
					}
					if (lp.ClassChangeOptions().Count == 0) {
						Main.npcChatText = "There's no other class in your heir pool to retrain as.";
						return;
					}
					menu = Menu.Main;
					shopName = RetrainShop; // a shop window: every class at a glance, hover for details, buy to retrain
					return;

				case Menu.ConfirmRetire:
					menu = Menu.Main;
					if (firstButton && lp.Retire()) {
						Main.npcChatText = "";
						Main.LocalPlayer.SetTalkNPC(-1);
					}
					else
						Main.npcChatText = "Another day in the Depths, then.";
					return;

			}
		}

		/// <summary>Where the Herald stands: on the plaza, just left of the spawn point.</summary>
		public static void EnsurePresent()
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || !TerralayerWorld.Active || NPC.AnyNPCs(ModContent.NPCType<Herald>()))
				return;
			var w = TerralayerWorld.Instance;
			Common.Depths.DepthsSystem.SpawnGate(() => NPC.NewNPC(Terraria.Entity.GetSource_NaturalSpawn(), (w.LobbyCenterX - 3) * 16 + 8, w.LobbyGroundY * 16, ModContent.NPCType<Herald>()));
		}
	}
}
