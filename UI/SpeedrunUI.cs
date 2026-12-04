using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terralayer.Common.Heirs;
using Terralayer.Common.Players;
using Terralayer.Common.Speedrun;
using Terralayer.Common.World;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;
using Terralayer.Common.Utilities;

namespace Terralayer.UI
{
	/// <summary>
	/// The speedrun screens: the challenge board (pick a challenge, choose whether to register online), the account
	/// link code, and the result screen that asks before anything is submitted.
	/// </summary>
	public class SpeedrunUI : UIState
	{
		private enum Mode { Board, Link, Result }

		private UIPanel root;
		private Mode mode;
		private List<ChallengeDef> challenges;
		private string boardError;
		private bool loading;
		private bool registerOnline = true;
		private SpeedrunClient.LinkTicket ticket;
		private string linkStatus = "";
		private int pollTimer;
		private Mode afterLink = Mode.Board;
		private string resultStatus = "";
		private bool resultBusy;

		private static readonly Color Gold = new(255, 215, 80);
		private static readonly Color Rift = new(110, 230, 255);
		private static readonly Color Muted = new(170, 175, 200);

		public override void OnInitialize()
		{
			root = UIFactory.Panel(640, 520, new Color(20, 24, 50) * 0.97f);
			root.BorderColor = Rift * 0.8f;
			Append(root);
		}

		// ------------------------------------------------------------------ entry points

		public void OpenBoard()
		{
			mode = Mode.Board;
			if (challenges == null && !loading) {
				loading = true;
				boardError = null;
				SpeedrunClient.FetchChallenges((list, err) => {
					loading = false;
					challenges = list;
					boardError = err;
					if (mode == Mode.Board)
						Rebuild();
				});
			}
			Rebuild();
		}

		public void OpenLink(bool returnToResult)
		{
			mode = Mode.Link;
			afterLink = returnToResult ? Mode.Result : Mode.Board;
			ticket = null;
			linkStatus = Loc.T("Asking the wiki for a code...");
			SpeedrunClient.StartLink((t, err) => {
				ticket = t;
				linkStatus = err ?? Loc.T("Waiting for you to approve it on the website...");
				pollTimer = 180;
				Rebuild();
			});
			Rebuild();
		}

		public void OpenResult()
		{
			mode = Mode.Result;
			resultStatus = "";
			Rebuild();
		}

		// ------------------------------------------------------------------ layout helpers

		private float y;

		private void Line(string text, float scale = 0.9f, Color? color = null, float gap = 6f)
		{
			var t = UIFactory.Text(text, scale, color ?? Color.White);
			t.Top.Set(y, 0);
			root.Append(t);
			y += t.GetInnerDimensions().Height > 0 ? t.GetInnerDimensions().Height + gap : 22 * scale + gap * 2 + EstimateLines(text, scale) * 20 * scale;
		}

		private static int EstimateLines(string text, float scale) => Math.Max(0, (int)(text.Length * 8.2f * scale / 600f));

		private void Title(string text, Color color)
		{
			var t = new UIText(text, 0.55f, large: true) { HAlign = 0.5f, TextColor = color };
			t.Top.Set(y, 0);
			root.Append(t);
			y += 44;
		}

		private TextButton Button(string text, Action click, float left, float width, float top, bool enabled = true)
		{
			var b = new TextButton(text, click, 0.85f).WithEnabled(enabled);
			b.Left.Set(left, 0);
			b.Width.Set(width, 0);
			b.Height.Set(34, 0);
			b.Top.Set(top, 0);
			root.Append(b);
			return b;
		}

		private void Rebuild()
		{
			root.RemoveAllChildren();
			y = 4;
			switch (mode) {
				case Mode.Board: BuildBoard(); break;
				case Mode.Link: BuildLink(); break;
				case Mode.Result: BuildResult(); break;
			}
		}

		private void Close() => ModContent.GetInstance<SpeedrunUISystem>().Close();

		// ------------------------------------------------------------------ board

		private void BuildBoard()
		{
			Title(Loc.T("Speedrun Challenges"), Rift);
			var acct = SpeedrunClient.Linked;
			Line(acct != null ? Loc.T("Linked to the wiki as [c/6EE6FF:{0}].", acct.DisplayName) : Loc.T("Not linked to a wiki account. You can still play and record a challenge; link to submit runs."), 0.8f, Muted);

			var cw = ChallengeWorld.Instance;
			if (ChallengeWorld.Active) {
				Line(Loc.T("This world is bound to [c/FFD750:{0}] (seed {1}, {2}).", cw.Challenge.Title, cw.Challenge.Seed, cw.Challenge.Ruleset), 0.85f);
				var run = SpeedrunPlayer.Local?.Run;
				Line(run == null || run.ClientRunId != cw.AttemptId ? Loc.T("Your clock starts on your first descent. Talk to the Gatekeeper when you're ready.") : run.Finished ? Loc.T("This world's attempt is over.") : Loc.T("Attempt in progress: {0}.", RunState.FormatTime(run.ElapsedMs)), 0.8f, Muted);
			}
			else if (loading)
				Line(Loc.T("Loading challenges from the wiki..."), 0.85f, Muted);
			else if (boardError != null)
				Line($"[c/FF8080:{boardError}]", 0.85f);
			else if (challenges == null || challenges.Count == 0)
				Line(Loc.T("No challenges are running right now. Check the wiki's Speedruns page."), 0.85f, Muted);
			else {
				foreach (ChallengeDef c in challenges) {
					string why = cw.Ineligible(c, Main.LocalPlayer);
					string paths = c.EligiblePaths.Count == 0 ? Loc.T("any class") : string.Join(", ", c.EligiblePaths);
					Line($"[c/FFD750:{c.Title}]  seed {c.Seed} · {c.Ruleset} · {paths} · ends {c.EndsAt:d MMM yyyy}", 0.85f, null, 2);
					Line(why == null ? c.Description : $"[c/FF9A6A:{why}]", 0.75f, Muted, 2);
					ChallengeDef pick = c;
					Button(Loc.T("Begin this challenge"), () => Begin(pick), 0, 220, y, why == null);
					y += 44;
				}
				string reg = registerOnline ? "[x]" : "[ ]";
				Button(Loc.T("{0} Register my attempt online", reg), () => { registerOnline = !registerOnline; Rebuild(); }, 0, 300, y, acct != null);
				y += 40;
				Line(Loc.T("Registering sends your linked account, this challenge and checkpoints as you play (floors reached, guardians slain, a death, the finish). It's required for Verified status. Your run is recorded either way; nothing else is sent until you choose to submit."), 0.72f, Muted);
			}

			float bottom = 470;
			if (acct == null)
				Button(Loc.T("Link wiki account"), () => OpenLink(false), 0, 200, bottom);
			else
				Button(Loc.T("Unlink this game"), () => { SpeedrunClient.Unlink(); Rebuild(); }, 0, 200, bottom);
			Button(Loc.T("Close"), Close, 420, 190, bottom);
		}

		private void Begin(ChallengeDef def)
		{
			var cw = ChallengeWorld.Instance;
			string why = cw.Ineligible(def, Main.LocalPlayer);
			if (why != null) {
				Main.NewText(why, Color.Orange);
				return;
			}
			cw.Bind(def);
			SpeedrunClient.PendingLive = registerOnline && SpeedrunClient.Linked != null;
			Main.NewText(Loc.T("{0} is locked into this world. Every floor will be generated from seed {1}. Your clock starts on your first descent.", def.Title, def.Seed), Gold);
			Rebuild();
		}

		// ------------------------------------------------------------------ link

		private void BuildLink()
		{
			Title(Loc.T("Link your wiki account"), Rift);
			Line(Loc.T("1. Open the wiki's link page and sign in with Steam."), 0.85f);
			Line($"   [c/6EE6FF:{ticket?.Url ?? SpeedrunClient.Base + "/link"}]", 0.85f);
			Line(Loc.T("2. Enter this code:"), 0.85f);
			var code = new UIText(ticket?.Code ?? "....", 1.1f, large: true) { HAlign = 0.5f, TextColor = Gold };
			code.Top.Set(y, 0);
			root.Append(code);
			y += 64;
			Line(linkStatus, 0.8f, Muted);
			Line(Loc.T("Your Steam identity is checked by the website, never sent from the game. The game only receives a link token, stored in its own file in your Terraria folder (not in any save). You can revoke it on the website any time."), 0.72f, Muted);
			Button(Loc.T("Cancel"), () => { ticket = null; if (afterLink == Mode.Result) OpenResult(); else OpenBoard(); }, 420, 190, 470);
		}

		public override void Update(GameTime gameTime)
		{
			SpeedrunClient.Pump();
			if (mode == Mode.Link && ticket != null && --pollTimer <= 0) {
				pollTimer = 180; // every 3 seconds
				if (DateTime.UtcNow > ticket.Expires) {
					linkStatus = Loc.T("The code expired. Cancel and try again.");
					ticket = null;
					Rebuild();
				}
				else {
					SpeedrunClient.PollLink(ticket, (linked, err, waiting) => {
						if (linked) {
							Main.NewText(Loc.T("Linked to the wiki as {0}.", SpeedrunClient.Linked?.DisplayName), Rift);
							if (afterLink == Mode.Result) OpenResult(); else { challenges = null; OpenBoard(); }
						}
						else if (!waiting) {
							linkStatus = err ?? Loc.T("The code is no longer valid. Cancel and try again.");
							ticket = null;
							Rebuild();
						}
					});
				}
			}
			base.Update(gameTime);
			UIFactory.CaptureMouse(root);
		}

		// ------------------------------------------------------------------ result and consent

		private void BuildResult()
		{
			RunState run = SpeedrunPlayer.Local?.Run;
			if (run == null) {
				Title(Loc.T("No challenge run"), Muted);
				Button(Loc.T("Close"), Close, 420, 190, 470);
				return;
			}
			bool done = run.Status == RunStatus.Completed;
			Title(done ? Loc.T("CHALLENGE COMPLETED") : Loc.T("RUN OVER"), done ? Gold : new Color(255, 140, 110));
			Line($"[c/FFD750:{run.ChallengeTitle}]", 0.95f);
			Line(Loc.T("Time  [c/FFFFFF:{0}]     Floors cleared  [c/FFFFFF:{1}]     Deaths  [c/FFFFFF:{2}]", RunState.FormatTime(run.ElapsedMs), run.FloorsCleared, run.Deaths), 0.85f, Muted);
			Line($"Heir  [c/FFFFFF:{run.HeirName}]  ({run.Path}{(string.IsNullOrEmpty(run.Variant) ? "" : " · " + run.Variant)})     Enemies  [c/FFFFFF:{run.Kills}]", 0.85f, Muted);
			if (!run.Qualifying)
				Line(Loc.T("[c/FF9A6A:Not eligible for the ranked leaderboard: {0}.] You can still submit it to your profile.", run.InvalidReason), 0.78f);
			else if (!run.LiveCheckpoints)
				Line(Loc.T("This attempt wasn't registered online, so a submitted run waits for review before it can rank."), 0.78f, Muted);

			Line(Loc.T("Submitting uploads: your linked wiki account, this challenge, the run log (floors, rooms, guardians, boons, the death if any, and timings), your heir's name and class, and your final equipment. Nothing else from your computer. You can play on normally either way."), 0.72f, Muted);

			if (run.Submit is SubmitState.Accepted or SubmitState.Pending or SubmitState.Rejected)
				Line(run.Submit switch {
					SubmitState.Accepted => Loc.T("[c/6EE66E:Submitted and verified.] It's on the leaderboard."),
					SubmitState.Pending => Loc.T("[c/FFD750:Submitted: pending review.] {0}", run.SubmitMessage),
					_ => Loc.T("[c/FF8080:The wiki rejected this run:] {0}", run.SubmitMessage),
				}, 0.85f);
			if (resultStatus != "")
				Line(resultStatus, 0.82f);

			float bottom = 470;
			bool linked = SpeedrunClient.Linked != null;
			bool sent = run.Submit is SubmitState.Accepted or SubmitState.Pending or SubmitState.Rejected;
			if (!linked && !sent)
				Button(Loc.T("Link account to submit"), () => OpenLink(true), 0, 240, bottom);
			else
				Button(resultBusy ? Loc.T("Submitting...") : Loc.T("Submit Run"), () => SubmitRun(run), 0, 200, bottom, linked && !sent && !resultBusy);
			Button(sent ? Loc.T("Close") : Loc.T("Don't Submit"), () => { if (!sent) run.Submit = SubmitState.Declined; Close(); }, 420, 190, bottom);
		}

		private void SubmitRun(RunState run)
		{
			resultBusy = true;
			resultStatus = Loc.T("Sending...");
			Rebuild();
			SpeedrunClient.Submit(run, (state, msg, url) => {
				resultBusy = false;
				resultStatus = state switch {
					SubmitState.Accepted => Loc.T("[c/6EE66E:Verified!] {0}", url),
					SubmitState.Pending => Loc.T("[c/FFD750:Received, pending review.] {0}", url),
					SubmitState.Rejected => Loc.T("[c/FF8080:Rejected:] {0}", msg),
					_ => Loc.T("[c/FF8080:Not sent:] {0} (Nothing was lost: try again any time with /speedrun result.)", msg),
				};
				Rebuild();
			});
		}
	}

	/// <summary>Hosts <see cref="SpeedrunUI"/> above the game's other screens.</summary>
	public class SpeedrunUISystem : ModSystem
	{
		private UserInterface ui;
		private SpeedrunUI state;

		public override void Load()
		{
			if (Main.dedServ)
				return;
			ui = new UserInterface();
			state = new SpeedrunUI();
			state.Activate();
		}

		public bool IsOpen => ui?.CurrentState != null;

		public void OpenBoard()
		{
			if (!SpeedrunClient.Enabled || ui == null)
				return;
			state.OpenBoard();
			ui.SetState(state);
		}

		public void ShowResult()
		{
			if (!SpeedrunClient.Enabled || ui == null)
				return;
			state.OpenResult();
			ui.SetState(state);
		}

		public void Close() => ui?.SetState(null);

		public override void UpdateUI(GameTime gameTime)
		{
			SpeedrunClient.Pump();
			if (ui?.CurrentState != null)
				ui.Update(gameTime);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int mouse = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
			if (mouse < 0 || ui?.CurrentState == null)
				return;
			layers.Insert(mouse, new LegacyGameInterfaceLayer("Terralayer: Speedrun", () => {
				ui.Draw(Main.spriteBatch, new GameTime());
				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
