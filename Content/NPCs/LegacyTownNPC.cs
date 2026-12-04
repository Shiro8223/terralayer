using System;
using System.Collections.Generic;
using Terralayer.Common.World;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Terralayer.Content.NPCs
{
	/// <summary>
	/// Base for the homestead's residents. Each one belongs to a structure and only lives in Terralayer worlds once
	/// that structure is built. Until custom sprites exist they borrow a vanilla NPC's sprite sheet and head icon.
	/// </summary>
	public abstract class LegacyTownNPC : ModNPC
	{
		protected abstract int VanillaTemplate { get; }
		protected abstract int VanillaHeadIndex { get; }
		protected abstract string[] Names { get; }
		protected abstract string Structure { get; }

		public override string Texture => $"Terraria/Images/NPC_{VanillaTemplate}";

		public override string HeadTexture => $"Terraria/Images/NPC_Head_{VanillaHeadIndex}";

		public override void SetStaticDefaults()
		{
			Main.npcFrameCount[Type] = Main.npcFrameCount[VanillaTemplate];
			NPCID.Sets.ExtraFramesCount[Type] = NPCID.Sets.ExtraFramesCount[VanillaTemplate];
			NPCID.Sets.AttackFrameCount[Type] = NPCID.Sets.AttackFrameCount[VanillaTemplate];
			NPCID.Sets.HatOffsetY[Type] = NPCID.Sets.HatOffsetY[VanillaTemplate];
			NPCID.Sets.NoTownNPCHappiness[Type] = true; // no "Happiness" button: they're staff, not tenants
		}

		public override void SetDefaults()
		{
			NPC.townNPC = true;
			NPC.friendly = true;
			NPC.width = 18;
			NPC.height = 40;
			NPC.aiStyle = NPCAIStyleID.Passive;
			NPC.damage = 10;
			NPC.defense = 15;
			NPC.lifeMax = 250;
			NPC.HitSound = SoundID.NPCHit1;
			NPC.DeathSound = SoundID.NPCDeath1;
			NPC.knockBackResist = 0.5f;
			AnimationType = VanillaTemplate;
			// 1.3.4: residents can't be killed. A stray boss (the Destroyer tunnelling through the homestead) used to wipe
			// them out. Hostile NPCs and projectiles don't hit them at all; anything else (lava, a debuff) can't bring
			// them down, and they're kept topped up.
			NPC.immortal = true;
			NPC.dontTakeDamageFromHostiles = true;
		}

		public override bool CanBeHitByNPC(NPC attacker) => false;

		public override bool? CanBeHitByProjectile(Projectile projectile) => projectile.hostile ? false : null;

		public override void PostAI()
		{
			if (NPC.life < NPC.lifeMax)
				NPC.life = NPC.lifeMax;
		}

		/// <summary>The last word: a resident never dies.</summary>
		public override bool CheckDead()
		{
			NPC.life = NPC.lifeMax;
			return false;
		}

		public override bool CanTownNPCSpawn(int numTownNPCs) => TerralayerWorld.Active && TerralayerWorld.Instance.HasBuilt(Structure);

		public override List<string> SetNPCNameList() => new(Names);

		protected static string Pick(params string[] lines) => lines[Main.rand.Next(lines.Length)];

		/// <summary>
		/// 1.3.4: for residents with no talk worth hearing. Called from GetChat (vanilla calls it right after it starts the
		/// conversation): opens their screen at once and ends the conversation, so the chat box never shows. True if the
		/// screen opened; false (say, mid-descent) leaves the usual chat to carry on.
		/// </summary>
		protected bool SkipToScreen(Action open)
		{
			if (Main.dedServ || Main.LocalPlayer.talkNPC != NPC.whoAmI)
				return false;
			open();
			if (!ModContent.GetInstance<Common.Systems.UISystem>().ScreenOpen)
				return false;
			// Straight away is safe here: vanilla only plays the chat sound after GetChat.
			Main.npcChatText = "";
			Main.LocalPlayer.SetTalkNPC(-1);
			return true;
		}

		/// <summary>
		/// Ends the conversation from a chat button. 1.3.4: on the next frame, not at once. Vanilla carries on reading the
		/// NPC being talked to after OnChatButtonClicked returns, and ending it there threw "Index was outside the
		/// bounds of the array" (the quest board, the Estate, the forge...).
		/// </summary>
		public static void CloseChat()
		{
			Main.npcChatText = "";
			Common.Systems.UISystem.CloseChatNextFrame = true;
		}

		protected static string ShopButton => Terraria.Localization.Language.GetTextValue("LegacyInterface.28");

		protected static Item Priced(int type, int gold, int silver = 0) => new(type) { shopCustomPrice = Item.buyPrice(gold: gold, silver: silver) };

		protected static Condition FloorOpened(int floor) =>
			new($"Mods.Terralayer.Conditions.Floor{floor}", () => TerralayerWorld.Instance.MaxFloorUnlocked >= floor);
	}
}
