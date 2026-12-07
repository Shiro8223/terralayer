using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terralayer.Common.Depths;
using Terralayer.Common.Heirs;
using Terralayer.Common.Items;
using Terralayer.Common.Players;
using Terralayer.Common.Utilities;
using Terralayer.Common.World;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Quests
{
	/// <summary>
	/// The Herald's quest board for one character: posted quests, up to three accepted ones, and the bookkeeping
	/// that judges them during descents. Tracking runs on the local client.
	/// </summary>
	public class QuestPlayer : ModPlayer
	{
		public List<Quest> Board = new();
		public List<Quest> Active = new();
		public int Completed;
		/// <summary>1.3.4: adventurer XP from claimed quests; it sets the adventurer rank (see AdventurerRanks).</summary>
		public int AdventurerXp;

		public int Rank => AdventurerRanks.RankOf(AdventurerXp);
		public RankInfo RankInfo => AdventurerRanks.Get(Rank);
		/// <summary>How many ordinary quests can be accepted at once (unique quests never count).</summary>
		public int Slots => RankInfo.Slots;
		/// <summary>1.3.3: unique quests on the board (tracked without accepting) and the ones already claimed.</summary>
		public List<Quest> Unique = new();
		public HashSet<QuestType> UniqueClaimed = new();

		// ---- this descent (not saved)
		private bool runActive;
		private int runStartFloor;
		private int startWeapon;
		private bool usedOtherWeapon;
		private bool evolved;
		private bool tookBoon;
		private bool drankPotion;
		private int shrines;
		/// <summary>1.3.4.1: the shrines counted this descent (floor * 1000 + room), whoever in the party used them.</summary>
		private readonly HashSet<int> shrinesCounted = new();
		private uint floorArrival;
		private int guardianHits;
		private GuardianState lastGuardian;
		private long runStartPurse;

		public int ShrinesThisRun => runActive ? shrines : 0;

		private LegacyPlayer Legacy => Player.GetModPlayer<LegacyPlayer>();

		public override void SaveData(TagCompound tag)
		{
			tag["questBoard"] = Board.Select(q => q.Save()).ToList();
			tag["questActive"] = Active.Select(q => q.Save()).ToList();
			tag["questsDone"] = Completed;
			tag["adventurerXp"] = AdventurerXp;
			tag["questUnique"] = Unique.Select(q => q.Save()).ToList();
			tag["questUniqueClaimed"] = UniqueClaimed.Select(t => (int)t).ToArray();
		}

		public override void LoadData(TagCompound tag)
		{
			try {
				Board = tag.GetList<TagCompound>("questBoard").Select(Quest.Load).Where(q => q != null).ToList();
				var active = tag.GetList<TagCompound>("questActive").Select(Quest.Load).Where(q => q != null).ToList();
				// Up to three ordinary quests, plus any accepted unique quest (they don't take a slot).
				Completed = tag.GetInt("questsDone");
				// Saves from before ranks: 40 XP for each quest already completed.
				AdventurerXp = tag.ContainsKey("adventurerXp") ? tag.GetInt("adventurerXp") : Completed * 40;
				Active = active.Where(q => !QuestDefs.IsUnique(q)).Take(Slots).Concat(active.Where(QuestDefs.IsUnique)).ToList();
				Unique = tag.GetList<TagCompound>("questUnique").Select(Quest.Load).Where(q => q != null && QuestDefs.IsUnique(q)).ToList();
				UniqueClaimed = new HashSet<QuestType>(tag.GetIntArray("questUniqueClaimed").Select(i => (QuestType)i));
			}
			catch (Exception e) {
				Mod.Logger.Warn("Skipped unreadable quest data: " + e.Message);
				Board = new List<Quest>();
				Active = new List<Quest>();
			}
		}

		// ------------------------------------------------------------------ the board

		private static int MaxFloor => TerralayerWorld.Instance.MaxFloorUnlocked;

		public void EnsureBoard()
		{
			var rng = new Random(Main.rand.Next());
			while (Board.Count < RankInfo.Board)
				Board.Add(QuestDefs.Generate(rng, MaxFloor, Board.Concat(Active), Rank));
		}

		/// <summary>Accepted ordinary quests: the ones that count toward the three-quest limit (unique quests don't).</summary>
		public int SlotsUsed => Active.Count(q => !QuestDefs.IsUnique(q));

		public bool Accept(Quest q)
		{
			// 1.3.3: a unique quest is accepted like any notice, but never takes one of the three slots.
			if (QuestDefs.IsUnique(q)) {
				if (!Unique.Remove(q))
					return false;
				Active.Add(q);
				SoundEngine.PlaySound(SoundID.Unlock);
				Main.NewText(Loc.T("Unique quest accepted: {0}. It doesn't take one of your quest slots.", QuestDefs.Title(q)), Main.DiscoColor);
				UpdateUnique();
				return true;
			}
			if (SlotsUsed >= Slots || !Board.Remove(q))
				return false;
			Active.Add(q);
			EnsureBoard();
			SoundEngine.PlaySound(SoundID.Unlock);
			Main.NewText(Loc.T("Quest accepted: {0} ({1})", QuestDefs.Title(q), new string('*', q.Stars)), QuestDefs.StarColor(q.Stars));
			return true;
		}

		public void Abandon(Quest q)
		{
			if (!Active.Remove(q))
				return;
			// A unique quest goes back on the board rather than away for good.
			if (QuestDefs.IsUnique(q)) {
				q.Complete = false;
				Unique.Add(q);
			}
			Main.NewText(Loc.T("Quest abandoned: {0}.", QuestDefs.Title(q)), Color.Gray);
		}

		public bool Reroll()
		{
			if (!Player.BuyItem(QuestDefs.RerollCost)) {
				Main.NewText(Loc.T("The Herald wants a couple of gold to repost the board."), Color.OrangeRed);
				return false;
			}
			SoundEngine.PlaySound(SoundID.Coins);
			Board.Clear();
			EnsureBoard();
			return true;
		}

		public void Claim(Quest q)
		{
			if (!q.Complete || !Active.Remove(q))
				return;
			List<string> got = GiveRewards(q.Rewards);
			if (QuestDefs.IsUnique(q))
				UniqueClaimed.Add(q.Type);
			Completed++;
			int before = Rank;
			int xp = AdventurerRanks.XpFor(q);
			AdventurerXp += xp;
			EnsureBoard();
			SoundEngine.PlaySound(SoundID.ResearchComplete);
			Main.NewText(Loc.T("Reward claimed for {0}: {1}. [c/FFD75A:+{2} adventurer XP]", QuestDefs.Title(q), string.Join(", ", got), xp), QuestDefs.ColorOf(q));
			if (Rank > before) {
				RankInfo r = RankInfo;
				SoundEngine.PlaySound(SoundID.Item4);
				Main.NewText(Loc.T("Adventurer rank up! You are now a {0} (rank {1}): {2}", r.Name, AdventurerRanks.Roman(Rank), r.Perk), r.Color);
			}
		}

		// ------------------------------------------------------------------ unique quests (1.3.3)

		/// <summary>
		/// Posts the unique quest once its time has come and ticks it off. Nothing appears until the daytime Empress has
		/// fallen once (the Court stays a secret); then the Prismatic Set is pinned to the board. Only an accepted unique
		/// quest can complete. (The Empress's Court notice from earlier 1.3.3 builds is withdrawn.)
		/// </summary>
		public void UpdateUnique()
		{
			if (!TerralayerWorld.Active)
				return;
			var sp = Player.GetModPlayer<Secrets.SecretPlayer>();
			Unique.RemoveAll(q => q.Type == QuestType.EmpressCourt);
			Active.RemoveAll(q => q.Type == QuestType.EmpressCourt && !q.Complete);
			if (sp.EmpressSlain && !Has(QuestType.PrismaticSet))
				Post(QuestType.PrismaticSet);
			// 1.4: Heart of the Wall, once Master quests are open to you and the Wall has fallen once (any difficulty).
			if (RankInfo.Master && TerralayerWorld.Instance.BossesSlain.Contains(NPCID.WallofFlesh) && !Has(QuestType.HeartOfTheWall))
				Post(QuestType.HeartOfTheWall, param: 3, DungeonDifficulty.Master);
			int victories = Heirs.SecretClasses.EmpressVictories(Player);
			foreach (Quest q in Unique.Concat(Active).Where(q => q.Type == QuestType.PrismaticSet))
				q.Progress = Math.Min(victories, QuestDefs.Target(q));
			foreach (Quest q in Active.Where(q => q.Type == QuestType.PrismaticSet && q.Progress >= QuestDefs.Target(q)).ToList())
				Complete(q);
		}

		/// <summary>
		/// /tl heart quest | complete: pins Heart of the Wall whatever your rank (again, if claimed before), and with
		/// <paramref name="complete"/> accepts it and marks it done, ready to claim at the Herald.
		/// </summary>
		public void DevHeart(bool complete)
		{
			Quest q = Unique.Concat(Active).FirstOrDefault(x => x.Type == QuestType.HeartOfTheWall);
			if (q == null) {
				UniqueClaimed.Remove(QuestType.HeartOfTheWall);
				Post(QuestType.HeartOfTheWall, param: 3, DungeonDifficulty.Master);
				q = Unique[^1];
			}
			if (!complete)
				return;
			if (!Active.Contains(q))
				Accept(q);
			Complete(q);
		}

		private bool Has(QuestType t) => UniqueClaimed.Contains(t) || Unique.Any(q => q.Type == t) || Active.Any(q => q.Type == t);

		private void Post(QuestType t, int param = 0, DungeonDifficulty difficulty = DungeonDifficulty.Normal)
		{
			Unique.Add(new Quest { Type = t, Stars = 5, Param = param, Difficulty = difficulty, Rewards = QuestDefs.UniqueRewards(t) });
			Main.NewText(Loc.T("A unique notice is pinned to the Herald's board: {0}.", QuestDefs.Title(Unique[^1])), Main.DiscoColor);
		}

		private List<string> GiveRewards(List<QuestReward> rewards)
		{
			var lp = Legacy;
			var rng = new Random(Main.rand.Next());
			var got = new List<string>();
			foreach (QuestReward r in rewards) {
				switch (r.Kind) {
					case RewardKind.Gold:
						Coins.PutInInventory(Player, r.Amount * Coins.Gold);
						break;
					case RewardKind.WeaponRune:
						Give(Content.Items.RuneItem.Create(RuneDefs.RollType(rng, Player.GetModPlayer<Players.LegacyPlayer>().Class), r.Rarity, rng));
						break;
					case RewardKind.ArmorRune:
						Give(Content.Items.ArmorRuneItem.Create((ArmorRuneType)rng.Next((int)ArmorRuneType.Count), r.Rarity, rng));
						break;
					case RewardKind.Potions:
						Give(Loot.Healing(MaxFloor, r.Amount));
						break;
					case RewardKind.Tempering:
						if (!lp.TemperHeirWeapon(r.Amount))
							Coins.PutInInventory(Player, r.Amount * 10 * Coins.Gold);
						break;
					case RewardKind.Blessing:
						lp.PendingBlessings += r.Amount;
						break;
					case RewardKind.Torch:
						Give(new Item(Content.Items.ColosseumTorch.TypeFor(Content.Items.TorchKind.Prism)));
						break;
				}
				got.Add(QuestDefs.RewardText(r));
			}
			return got;
		}

		private void Give(Item item)
		{
			if (item == null || item.IsAir)
				return;
			for (int i = 0; i < 50; i++)
				if (Player.inventory[i].IsAir) {
					Player.inventory[i] = item;
					return;
				}
			Player.QuickSpawnItem(Player.GetSource_Misc("TerralayerQuest"), item, item.stack);
		}

		// ------------------------------------------------------------------ judging

		private void Complete(Quest q)
		{
			if (q.Complete)
				return;
			q.Complete = true;
			q.Progress = QuestDefs.Target(q);
			SoundEngine.PlaySound(SoundID.AchievementComplete);
			Main.NewText(Loc.T("{0} complete: {1} ({2})! Return to the Herald to claim your reward.", (QuestDefs.IsUnique(q) ? Loc.T("Unique quest") : Loc.T("Quest")), QuestDefs.Title(q), new string('*', q.Stars)), QuestDefs.ColorOf(q));
		}

		private IEnumerable<Quest> Open => Active.Where(q => !q.Complete).ToList();

		/// <summary>The weapon the Purist quest holds you to.</summary>
		public string StartingWeaponName()
		{
			var lp = Legacy;
			if (lp.Heir == null || lp.PendingHeirChoice)
				return Loc.T("your heir's starting weapon");
			return Lang.GetItemNameValue(lp.Heir.WeaponType);
		}

		public void OnArrive(int floor, bool newRun)
		{
			if (Player.whoAmI != Main.myPlayer)
				return;
			var lp = Legacy;
			if (newRun || !runActive) {
				runActive = true;
				runStartFloor = floor;
				startWeapon = lp.Heir?.WeaponType ?? 0;
				usedOtherWeapon = evolved = tookBoon = drankPotion = false;
				shrines = 0;
				shrinesCounted.Clear();
				runStartPurse = Coins.InPurse(Player);
			}
			floorArrival = Main.GameUpdateCount;
			guardianHits = 0;
			foreach (Quest q in Open)
				if (q.Type == QuestType.DeepDive && runStartFloor == 1 && floor >= q.Param && QuestDefs.DifficultyMet(q))
					Complete(q);
		}

		/// <summary>
		/// A floor's guardian fell. 1.3.4.1: every member of the party hears of it, not only those in the arena; Flawless
		/// still needs you to have been in the fight.
		/// </summary>
		public void OnGuardianSlain(int floor, bool inArena = true)
		{
			if (Player.whoAmI != Main.myPlayer || !runActive)
				return;
			var lp = Legacy;
			int burdens = lp.Traits.Count(t => !TraitDefs.Get(t).Positive);
			uint elapsed = Main.GameUpdateCount - floorArrival;
			foreach (Quest q in Open) {
				if (q.Param != floor || !QuestDefs.DifficultyMet(q))
					continue;
				bool done = q.Type switch {
					QuestType.Guardian => true,
					QuestType.Purist => !usedOtherWeapon && !evolved,
					QuestType.Flawless => inArena && guardianHits <= 3,
					QuestType.Swift => elapsed <= QuestDefs.SwiftMinutes(floor) * 3600,
					QuestType.Ascetic => !tookBoon,
					QuestType.Sober => !drankPotion,
					QuestType.Burdened => burdens >= 2,
					QuestType.HeartOfTheWall => runStartFloor == 1, // floor 3 on Master: checked above
					_ => false
				};
				if (done)
					Complete(q);
			}
		}

		public void OnRunEnd(Players.RunEnd how, long purseAtEnd)
		{
			if (Player.whoAmI != Main.myPlayer || !runActive)
				return;
			long earned = purseAtEnd - runStartPurse;
			foreach (Quest q in Open)
				if (q.Type == QuestType.Hoarder && earned >= q.Param * Coins.Gold)
					Complete(q);
			runActive = false;
		}

		public void OnDeath() => runActive = false;

		// ------------------------------------------------------------------ 1.3.3: timers and restriction warnings

		/// <summary>Timed quests running right now (on their floor, this descent), with the ticks left (negative: too late).</summary>
		public List<(Quest quest, int ticksLeft)> Timers()
		{
			var list = new List<(Quest, int)>();
			var depths = DepthsSystem.Instance;
			if (!runActive || !Legacy.InRun || depths.Plan == null)
				return list;
			int elapsed = (int)(Main.GameUpdateCount - floorArrival);
			foreach (Quest q in Open)
				if (q.Type == QuestType.Swift && depths.Floor == q.Param && QuestDefs.DifficultyMet(q))
					list.Add((q, QuestDefs.SwiftMinutes(q.Param) * 3600 - elapsed));
			return list;
		}

		/// <summary>Open quests that taking a Boon now would fail.</summary>
		public List<Quest> FailedByBoon() => !runActive || tookBoon ? new List<Quest>()
			: Open.Where(q => q.Type == QuestType.Ascetic && q.Param >= DepthsSystem.Instance.Floor).ToList();

		/// <summary>Open quests that evolving your weapon now would fail.</summary>
		public List<Quest> FailedByEvolving() => !runActive || evolved ? new List<Quest>()
			: Open.Where(q => q.Type == QuestType.Purist && q.Param >= DepthsSystem.Instance.Floor).ToList();

		/// <summary>Open quests that fighting with a different weapon would fail.</summary>
		public List<Quest> FailedByOtherWeapon() => !runActive || usedOtherWeapon ? new List<Quest>()
			: Open.Where(q => q.Type == QuestType.Purist && q.Param >= DepthsSystem.Instance.Floor).ToList();

		public void OnEvolved() => evolved = true;

		public void OnBoonTaken() => tookBoon = true;

		// ------------------------------------------------------------------ 1.3.4.1: shared progress

		/// <summary>
		/// Quest progress shared by the whole party in multiplayer (any one of you makes it, it counts for everyone on the
		/// descent), and never doubled: a champion counts once however many of you fought it (it used to count only for
		/// whoever landed the last hit), a shrine once however many of you used it.
		/// </summary>
		public void OnSharedEvent(Net.QuestEventKind kind, int key)
		{
			if (Player.whoAmI != Main.myPlayer)
				return;
			switch (kind) {
				case Net.QuestEventKind.ChampionSlain:
					OnChampionSlain();
					break;
				case Net.QuestEventKind.ShrineUsed:
					if (runActive && shrinesCounted.Add(key))
						OnShrineUsed();
					break;
			}
		}

		private void OnChampionSlain()
		{
			foreach (Quest q in Open)
				if (q.Type == QuestType.Slayer) {
					q.Progress++;
					if (q.Progress >= q.Param)
						Complete(q);
				}
		}

		private void OnShrineUsed()
		{
			if (!runActive)
				return;
			shrines = shrinesCounted.Count;
			foreach (Quest q in Open)
				if (q.Type == QuestType.Pilgrim) {
					q.Progress = Math.Max(q.Progress, Math.Min(shrines, q.Param));
					if (shrines >= q.Param)
						Complete(q);
				}
		}

		public override void PostUpdate()
		{
			if (Player.whoAmI == Main.myPlayer && TerralayerWorld.Active && Main.GameUpdateCount % 60 == 45)
				UpdateUnique();
			if (Player.whoAmI != Main.myPlayer || !runActive || !TerralayerWorld.Active)
				return;
			if (Player.HasBuff(BuffID.PotionSickness))
				drankPotion = true;
			// Each attempt at the guardian counts its own hits.
			GuardianState g = DepthsSystem.Instance.Guardian;
			if (g == GuardianState.Awakening && lastGuardian != GuardianState.Awakening)
				guardianHits = 0;
			lastGuardian = g;
			if (Main.GameUpdateCount % 60 != 0)
				return;
			var depths = DepthsSystem.Instance;
			var lp = Legacy;
			if (depths.Plan == null || !lp.InRun)
				return;
			// 1.3.4.1: rooms anyone in the party has entered count.
			int entered = 0;
			for (int i = 0; i < depths.Plan.Rooms.Count; i++)
				if (lp.VisitedRooms.Contains(i) || i < depths.Rooms.Length && depths.Rooms[i].Entered)
					entered++;
			foreach (Quest q in Open)
				if (q.Type == QuestType.Cartographer && depths.Floor == q.Param && entered >= depths.Plan.Rooms.Count && QuestDefs.DifficultyMet(q))
					Complete(q);
		}

		public override void OnHurt(Player.HurtInfo info)
		{
			if (Player.whoAmI != Main.myPlayer || !runActive)
				return;
			var depths = DepthsSystem.Instance;
			if (depths.Plan != null && depths.Guardian == GuardianState.Fighting && depths.RoomOf(Player)?.Id == depths.Plan.BossRoom)
				guardianHits++;
		}

		public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (runActive && item.type != startWeapon && RefinedWeapon.IsWeapon(item))
				usedOtherWeapon = true;
		}

		public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (runActive && proj.TryGetGlobalProjectile(out WeaponSource src) && src.ItemType > 0 && src.ItemType != startWeapon)
				usedOtherWeapon = true;
		}

		/// <summary>
		/// 1.3.4.1, server or singleplayer (from DepthsNPC.OnKill): a champion died. Everyone on the descent gets one
		/// Slayer point for it.
		/// </summary>
		public static void ChampionSlain()
		{
			foreach (Player p in DepthsSystem.Instance.RunParty())
				Net.TerralayerNet.SendQuestEvent(p, Net.QuestEventKind.ChampionSlain, 0);
		}
	}

	/// <summary>Remembers which weapon fired a projectile (or summoned a minion), so the Purist quest can tell.</summary>
	public class WeaponSource : GlobalProjectile
	{
		public override bool InstancePerEntity => true;

		public int ItemType;

		public override void OnSpawn(Projectile projectile, IEntitySource source)
		{
			if (source is EntitySource_ItemUse use && use.Item != null)
				ItemType = use.Item.type;
			else if (source is EntitySource_Parent parent && parent.Entity is Projectile p && p.TryGetGlobalProjectile(out WeaponSource ws))
				ItemType = ws.ItemType;
		}
	}
}
