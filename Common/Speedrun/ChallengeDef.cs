using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Terraria.ModLoader.IO;

namespace Terralayer.Common.Speedrun
{
	/// <summary>
	/// A speedrun challenge as published on the wiki. The mod never invents these: they come from the wiki's API
	/// (GET /api/challenges) and are locked into the challenge world when the player begins.
	/// </summary>
	public class ChallengeDef
	{
		public string Id = "";
		public string Slug = "";
		public string Title = "";
		public string Description = "";
		public int Seed;
		public string Ruleset = "standard";
		public string ModVersion = "";
		public int GenVersion;
		public int ContractVersion;
		/// <summary>Path names allowed (e.g. "Guardian", "Arcane"); empty means any.</summary>
		public List<string> EligiblePaths = new();
		public DateTime StartsAt;
		public DateTime EndsAt;
		public bool FreshFamily = true;
		public bool FirstHeirOnly = true;
		public int DeathsAllowed;

		public bool PathAllowed(string pathName) => EligiblePaths.Count == 0 || EligiblePaths.Contains(pathName, StringComparer.OrdinalIgnoreCase);

		public static ChallengeDef FromJson(JObject o)
		{
			var rules = o["rules"] as JObject ?? new JObject();
			return new ChallengeDef {
				Id = (string)o["id"] ?? "",
				Slug = (string)o["slug"] ?? "",
				Title = (string)o["title"] ?? "",
				Description = (string)o["description"] ?? "",
				Seed = (int?)o["seed"] ?? 0,
				Ruleset = (string)o["ruleset"] ?? "standard",
				ModVersion = (string)o["modVersion"] ?? "",
				GenVersion = (int?)o["generationVersion"] ?? 0,
				ContractVersion = (int?)o["contractVersion"] ?? 0,
				EligiblePaths = (o["eligibleClasses"] as JArray)?.Select(t => (string)t).Where(s => !string.IsNullOrEmpty(s)).ToList() ?? new List<string>(),
				StartsAt = (DateTime?)o["startAt"] ?? DateTime.MinValue,
				EndsAt = (DateTime?)o["endAt"] ?? DateTime.MaxValue,
				FreshFamily = (bool?)rules["freshFamily"] ?? true,
				FirstHeirOnly = (bool?)rules["firstHeirOnly"] ?? true,
				DeathsAllowed = (int?)rules["deathsAllowed"] ?? 0,
			};
		}

		public TagCompound Save() => new() {
			["id"] = Id, ["slug"] = Slug, ["title"] = Title, ["desc"] = Description, ["seed"] = Seed, ["ruleset"] = Ruleset,
			["mod"] = ModVersion, ["gen"] = GenVersion, ["contract"] = ContractVersion, ["paths"] = EligiblePaths,
			["start"] = StartsAt.ToBinary(), ["end"] = EndsAt.ToBinary(),
			["fresh"] = FreshFamily, ["firstHeir"] = FirstHeirOnly, ["deaths"] = DeathsAllowed,
		};

		public static ChallengeDef Load(TagCompound t) => new() {
			Id = t.GetString("id"), Slug = t.GetString("slug"), Title = t.GetString("title"), Description = t.GetString("desc"),
			Seed = t.GetInt("seed"), Ruleset = t.GetString("ruleset"), ModVersion = t.GetString("mod"), GenVersion = t.GetInt("gen"),
			ContractVersion = t.GetInt("contract"), EligiblePaths = t.GetList<string>("paths").ToList(),
			StartsAt = DateTime.FromBinary(t.GetLong("start")), EndsAt = DateTime.FromBinary(t.GetLong("end")),
			FreshFamily = t.GetBool("fresh"), FirstHeirOnly = t.GetBool("firstHeir"), DeathsAllowed = t.GetInt("deaths"),
		};
	}
}
