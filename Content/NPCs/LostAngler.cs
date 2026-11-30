using Microsoft.Xna.Framework;
using Terralayer.Common.Secrets;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.NPCs
{
	/// <summary>
	/// The Angler, waiting at the hidden sea for anyone who makes it past the pirates. Gives the Golden Bug Net, takes
	/// five golden creatures for a Golden Fishing Rod and a Truffle Worm, and trades another worm for each golden
	/// creature after that. Fishing the hidden sea with the worm brings up Duke Fishron (see SecretPlayer.CatchFish).
	/// </summary>
	public class LostAngler : ModNPC
	{
		public override string Texture => $"Terraria/Images/NPC_{NPCID.Angler}";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.Angler];
			NPCID.Sets.ExtraFramesCount[Type] = NPCID.Sets.ExtraFramesCount[NPCID.Angler];
			NPCID.Sets.AttackFrameCount[Type] = NPCID.Sets.AttackFrameCount[NPCID.Angler];
		}

		public override void SetDefaults()
		{
			NPC.friendly = true;
			NPC.width = 18;
			NPC.height = 34;
			NPC.aiStyle = NPCAIStyleID.FaceClosestPlayer;
			NPC.lifeMax = 250;
			NPC.dontTakeDamage = true;
			NPC.dontTakeDamageFromHostiles = true;
			NPC.immortal = true;
			AnimationType = NPCID.Angler;
		}

		public override bool CheckActive() => false;

		public override bool CanChat() => true;

		private static SecretPlayer Me => Main.LocalPlayer.GetModPlayer<SecretPlayer>();

		public override string GetChat()
		{
			SecretPlayer sp = Me;
			if (!sp.MetAngler) {
				sp.MetAngler = true;
				Main.LocalPlayer.QuickSpawnItem(Main.LocalPlayer.GetSource_GiftOrReward(), EternalItem.Make(ItemID.GoldenBugNet));
				Main.NewText("The Angler hands you a Golden Bug Net. Golden creatures will now turn up in the Depths: catch five and bring them here. A rift home has opened behind you, and one at the homestead leads back.", new Color(255, 220, 120));
				SoundEngine.PlaySound(SoundID.Item4);
				return "I never thought someone would make it here. Prove it wasn't a fluke.";
			}
			if (!sp.AnglerRewarded) {
				int have = SecretPlayer.CountGoldenCreatures(Main.LocalPlayer);
				return $"Five golden creatures. Caught with that net, down in those holes you crawl through. You've got {have}.";
			}
			return HasWorm(Main.LocalPlayer)
				? "Put that Truffle Worm on your line and cast it out over the water. He can't resist it."
				: "Out of Truffle Worms? I'll trade you one for a golden creature.";
		}

		private static bool HasWorm(Player p) => System.Array.Exists(p.inventory, i => i.type == ItemID.TruffleWorm && i.stack > 0);

		public override void SetChatButtons(ref string button, ref string button2)
		{
			SecretPlayer sp = Me;
			if (!sp.MetAngler)
				return;
			if (!sp.AnglerRewarded)
				button = $"Hand over {SecretPlayer.GoldenCreaturesNeeded} golden creatures";
			else
				button = "Trade for a Truffle Worm (1 golden creature)";
		}

		public override void OnChatButtonClicked(bool firstButton, ref string shopName)
		{
			if (!firstButton)
				return;
			Player p = Main.LocalPlayer;
			SecretPlayer sp = Me;
			if (!sp.AnglerRewarded) {
				if (!SecretPlayer.TakeGoldenCreatures(p, SecretPlayer.GoldenCreaturesNeeded)) {
					Main.npcChatText = $"That's not five. Come back with {SecretPlayer.GoldenCreaturesNeeded} golden creatures.";
					return;
				}
				sp.AnglerRewarded = true;
				p.QuickSpawnItem(p.GetSource_GiftOrReward(), EternalItem.Make(ItemID.GoldenFishingRod));
				p.QuickSpawnItem(p.GetSource_GiftOrReward(), ItemID.TruffleWorm);
				SoundEngine.PlaySound(SoundID.ResearchComplete);
				Main.npcChatText = "Huh. Not a fluke. Here: a golden rod, and the one bait the Duke can't resist. Put the Truffle Worm on your line and cast it out over the sea.";
				return;
			}
			if (HasWorm(p)) {
				Main.npcChatText = "You've already got one. Go cast it!";
				return;
			}
			if (!SecretPlayer.TakeGoldenCreatures(p, 1)) {
				Main.npcChatText = "No golden creature, no bait. Go catch one.";
				return;
			}
			p.QuickSpawnItem(p.GetSource_GiftOrReward(), ItemID.TruffleWorm);
			SoundEngine.PlaySound(SoundID.Grab);
			Main.npcChatText = "One Truffle Worm. Cast it out over the water and hold on tight.";
		}
	}
}
