using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terralayer.Common.Utilities;

namespace Terralayer.Common.Speedrun
{
	[Autoload(SpeedrunClient.Enabled)]
	public class SpeedrunConfig : ModConfig
	{
		public override ConfigScope Mode => ConfigScope.ClientSide;

		[DefaultValue("https://terralayer-wiki.vercel.app")]
		public string WikiAddress = "https://terralayer-wiki.vercel.app";

		public static SpeedrunConfig Instance => ModContent.GetInstance<SpeedrunConfig>();
	}

	/// <summary>
	/// Talks to the Terralayer wiki. Nothing leaves the game unless the player asked for it:
	///  - reading the public challenge list (no personal data),
	///  - linking this game to a wiki account (the player starts it and approves it on the website),
	///  - registering an attempt and sending live checkpoints (only if the player opted in when starting),
	///  - submitting a finished run (only after the player presses Submit on the result screen).
	/// Calls run on worker threads; their results are handed back to the game thread through <see cref="Pump"/>.
	/// </summary>
	public static class SpeedrunClient
	{
		/// <summary>BENCHED: the wiki speedrun backend is not deployed yet. While false, nothing touches the network,
		/// the /speedrun command and config are not loaded, and the board/result screens and Resident button are hidden.
		/// Flip to true once the wiki API is live.</summary>
		public const bool Enabled = false;

		private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
		private static readonly ConcurrentQueue<Action> MainThread = new();
		private static bool sendingCheckpoints;

		/// <summary>The player's choice on the start screen: register the next attempt online and send live checkpoints.</summary>
		public static bool PendingLive;

		private static string ModVersion => ModContent.GetInstance<global::Terralayer.Terralayer>().Version.ToString();

		public static string Base => (SpeedrunConfig.Instance?.WikiAddress ?? "https://terralayer-wiki.vercel.app").TrimEnd('/');

		/// <summary>Runs queued callbacks on the game thread (called every UI update).</summary>
		public static void Pump()
		{
			while (MainThread.TryDequeue(out Action a)) {
				try {
					a();
				}
				catch (Exception e) {
					ModContent.GetInstance<global::Terralayer.Terralayer>().Logger.Warn("Speedrun callback failed", e);
				}
			}
		}

		// ------------------------------------------------------------------ the linked account (its own file, never in a save)

		public class Account
		{
			public string Token = "";
			public string DisplayName = "";
			public string ProfileUrl = "";
		}

		private static string AccountPath => Path.Combine(Main.SavePath, "Terralayer", "speedrun-account.json");
		private static Account account;

		public static Account Linked
		{
			get {
				if (account == null) {
					try {
						account = File.Exists(AccountPath) ? JsonConvert.DeserializeObject<Account>(File.ReadAllText(AccountPath)) : null;
					}
					catch {
						account = null;
					}
					account ??= new Account();
				}
				return string.IsNullOrEmpty(account.Token) ? null : account;
			}
		}

		private static void SaveAccount(Account a)
		{
			account = a;
			Directory.CreateDirectory(Path.GetDirectoryName(AccountPath));
			File.WriteAllText(AccountPath, JsonConvert.SerializeObject(a));
		}

		/// <summary>Forgets the link on this computer (revoke it on the website to cut it off everywhere).</summary>
		public static void Unlink() => SaveAccount(new Account());

		// ------------------------------------------------------------------ plumbing

		public class Result
		{
			public HttpStatusCode Status;
			public JObject Body;
			public string Error;
			public bool Ok => Error == null && (int)Status >= 200 && (int)Status < 300;
		}

		private static void Send(HttpMethod method, string path, JObject body, bool auth, Action<Result> done, string idempotencyKey = null)
		{
			if (!Enabled) {
				MainThread.Enqueue(() => done(new Result { Error = Loc.T("Speedrun challenges are offline for now.") }));
				return;
			}
			string token = auth ? Linked?.Token : null;
			Task.Run(async () => {
				var result = new Result();
				try {
					using var req = new HttpRequestMessage(method, Base + path);
					req.Headers.UserAgent.ParseAdd("Terralayer/" + ModVersion);
					if (token != null)
						req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
					if (idempotencyKey != null)
						req.Headers.Add("Idempotency-Key", idempotencyKey);
					if (body != null)
						req.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
					using HttpResponseMessage res = await Http.SendAsync(req);
					result.Status = res.StatusCode;
					string text = await res.Content.ReadAsStringAsync();
					try {
						result.Body = string.IsNullOrWhiteSpace(text) ? new JObject() : JObject.Parse(text);
					}
					catch {
						result.Body = new JObject();
					}
					if (!res.IsSuccessStatusCode)
						result.Error = (string)result.Body["error"] ?? Loc.T("The wiki answered {0}.", (int)res.StatusCode);
				}
				catch (Exception e) {
					result.Error = e is TaskCanceledException ? Loc.T("The wiki didn't answer in time. Check your connection.") : Loc.T("Couldn't reach the wiki. Check your connection.");
				}
				MainThread.Enqueue(() => done(result));
			});
		}

		// ------------------------------------------------------------------ public challenge list

		public static void FetchChallenges(Action<List<ChallengeDef>, string> done) =>
			Send(HttpMethod.Get, "/api/challenges?status=active", null, false, r => {
				if (!r.Ok) {
					done(null, r.Error);
					return;
				}
				var list = (r.Body["challenges"] as JArray)?.OfType<JObject>().Select(ChallengeDef.FromJson).ToList() ?? new List<ChallengeDef>();
				done(list, null);
			});

		// ------------------------------------------------------------------ account linking (device code)

		public class LinkTicket
		{
			public string Code = "";
			public string Secret = "";
			public string Url = "";
			public DateTime Expires;
		}

		public static void StartLink(Action<LinkTicket, string> done) =>
			Send(HttpMethod.Post, "/api/link/start", new JObject { ["client"] = "terralayer-mod" }, false, r => {
				if (!r.Ok) {
					done(null, r.Error);
					return;
				}
				done(new LinkTicket {
					Code = (string)r.Body["code"], Secret = (string)r.Body["deviceSecret"], Url = (string)r.Body["verifyUrl"] ?? Base + "/link",
					Expires = DateTime.UtcNow.AddSeconds((int?)r.Body["expiresIn"] ?? 600),
				}, null);
			});

		/// <summary>Asks whether the code has been approved on the website. done(linked, error, stillWaiting).</summary>
		public static void PollLink(LinkTicket t, Action<bool, string, bool> done) =>
			Send(HttpMethod.Post, "/api/link/poll", new JObject { ["code"] = t.Code, ["deviceSecret"] = t.Secret }, false, r => {
				if (!r.Ok) {
					done(false, r.Error, false);
					return;
				}
				string status = (string)r.Body["status"];
				if (status == "linked") {
					SaveAccount(new Account { Token = (string)r.Body["token"], DisplayName = (string)r.Body["displayName"] ?? "", ProfileUrl = (string)r.Body["profileUrl"] ?? "" });
					done(true, null, false);
				}
				else
					done(false, null, status == "pending");
			});

		// ------------------------------------------------------------------ run registration and live checkpoints (opt-in)

		public static void RegisterIfConsented(RunState run)
		{
			if (!PendingLive || Linked == null)
				return;
			PendingLive = false;
			var body = new JObject {
				["contract"] = ChallengeGen.ContractVersion, ["challengeId"] = run.ChallengeId, ["clientRunId"] = run.ClientRunId,
				["modVersion"] = run.ModVersion, ["generationVersion"] = run.GenVersion, ["ruleset"] = run.Ruleset,
				["heir"] = new JObject { ["name"] = run.HeirName, ["kit"] = run.KitKey, ["path"] = run.Path, ["variant"] = run.Variant },
			};
			Send(HttpMethod.Post, "/api/runs/start", body, true, r => {
				if (r.Ok) {
					run.ServerRunId = (string)r.Body["runId"] ?? "";
					run.LiveCheckpoints = run.ServerRunId != "";
					Main.NewText(Loc.T("Attempt registered with the wiki: live checkpoints are on."), new Microsoft.Xna.Framework.Color(110, 230, 255));
					SendCheckpoints(run);
				}
				else {
					run.LiveCheckpoints = false;
					Main.NewText(Loc.T("Couldn't register the attempt online ({0}). Your run is still recorded and can be submitted at the end.", r.Error), Microsoft.Xna.Framework.Color.Orange);
				}
			}, idempotencyKey: "start-" + run.ClientRunId);
		}

		public static void SendCheckpoints(RunState run)
		{
			if (run == null || !run.LiveCheckpoints || run.ServerRunId == "" || sendingCheckpoints || Linked == null)
				return;
			var pending = run.PendingCheckpoints();
			if (pending.Count == 0)
				return;
			sendingCheckpoints = true;
			var events = new JArray(pending.Select(e => JObject.FromObject(e)));
			Send(HttpMethod.Post, $"/api/runs/{run.ServerRunId}/events", new JObject { ["events"] = events }, true, r => {
				sendingCheckpoints = false;
				if (r.Ok)
					run.CheckpointCursor = Math.Max(run.CheckpointCursor, pending[^1].Seq + 1);
				// On failure the cursor stays put; the next checkpoint (or the submission) retries.
			});
		}

		// ------------------------------------------------------------------ submission (only on the player's say-so)

		public static void Submit(RunState run, Action<SubmitState, string, string> done)
		{
			if (Linked == null) {
				done(SubmitState.Failed, Loc.T("Link your wiki account first."), null);
				return;
			}
			run.Submit = SubmitState.Sending;
			var body = new JObject {
				["contract"] = ChallengeGen.ContractVersion,
				["clientRunId"] = run.ClientRunId,
				["serverRunId"] = run.ServerRunId,
				["challengeId"] = run.ChallengeId,
				["seed"] = run.Seed,
				["ruleset"] = run.Ruleset,
				["modVersion"] = run.ModVersion,
				["generationVersion"] = run.GenVersion,
				["startedAt"] = run.StartedUtc.ToString("o"),
				["endedAt"] = run.EndedUtc?.ToString("o"),
				["result"] = run.Status switch { RunStatus.Completed => "completed", RunStatus.Failed => "died", _ => "abandoned" },
				["summary"] = new JObject {
					["elapsedMs"] = run.ElapsedMs, ["ticks"] = run.Ticks, ["deaths"] = run.Deaths, ["floorsCleared"] = run.FloorsCleared,
					["enemiesDefeated"] = run.Kills, ["guardiansDefeated"] = run.GuardiansDefeated, ["qualifying"] = run.Qualifying,
					["invalidReason"] = run.InvalidReason,
				},
				["heir"] = new JObject { ["name"] = run.HeirName, ["kit"] = run.KitKey, ["path"] = run.Path, ["variant"] = run.Variant },
				["events"] = JArray.FromObject(run.Events),
				["equipment"] = JArray.FromObject(run.Equipment),
			};
			// The client run id is the idempotency key: resending never creates a second entry.
			Send(HttpMethod.Post, "/api/runs/submit", body, true, r => {
				if (r.Ok) {
					string status = (string)r.Body["status"] ?? "pending";
					run.PublicRunId = (string)r.Body["runId"] ?? run.PublicRunId;
					run.Submit = status switch { "verified" => SubmitState.Accepted, "rejected" => SubmitState.Rejected, _ => SubmitState.Pending };
					run.SubmitMessage = (string)r.Body["message"] ?? "";
					done(run.Submit, run.SubmitMessage, (string)r.Body["url"]);
				}
				else if (r.Status == HttpStatusCode.Unauthorized) {
					run.Submit = SubmitState.Failed;
					done(SubmitState.Failed, Loc.T("The wiki didn't recognise this game's link (it may have been revoked). Link again and retry."), null);
				}
				else if (r.Status == HttpStatusCode.UnprocessableEntity) {
					run.Submit = SubmitState.Rejected;
					run.SubmitMessage = r.Error;
					done(SubmitState.Rejected, r.Error, null);
				}
				else {
					run.Submit = SubmitState.Failed;
					done(SubmitState.Failed, r.Error, null);
				}
			}, idempotencyKey: run.ClientRunId);
		}
	}
}
