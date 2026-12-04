using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Terraria.Localization;

namespace Terralayer.Common.Utilities
{
	/// <summary>
	/// 1.3.4: translations for Terralayer's own text. The English stays in the code, written as a format template, and is
	/// both the fallback and the key: <c>Loc.T("Fee: {0}", amount)</c>. Its translation lives in
	/// <c>Localization/&lt;culture&gt;_Mods.Terralayer.Text.hjson</c> under a key made from a hash of the English
	/// (<see cref="KeyOf"/>), so changing the English simply falls back to English until it's translated again.
	///
	/// Plurals: <c>{^0:room;rooms}</c> picks a form by the number in argument 0, with each language's own rules
	/// (Russian and Polish have three forms, Chinese one).
	/// </summary>
	public static class Loc
	{
		public const string Prefix = "Mods.Terralayer.Text.";

		private static readonly Dictionary<string, string> cache = new();
		private static string cacheCulture;
		private static readonly Regex Plural = new(@"\{\^(\d+):([^{}]*)\}", RegexOptions.Compiled);

		/// <summary>
		/// Marks English in a data table (class names, upgrades, runes...) as translatable without translating it there:
		/// tables are built once, before the language is known. Whatever reads it translates it (Loc.T) at the time.
		/// </summary>
		public static string N(string english) => english;

		/// <summary>The translation of <paramref name="english"/> in the current language (the English if there is none).</summary>
		public static string T(string english)
		{
			if (string.IsNullOrEmpty(english))
				return english;
			string culture = Language.ActiveCulture?.Name ?? "";
			// English is the code's own text (tModLoader rewrites the English file in its own format, which can drop a
			// trailing line break).
			if (culture == "" || culture == "en-US")
				return english;
			if (culture != cacheCulture) {
				cache.Clear();
				cacheCulture = culture;
			}
			if (cache.TryGetValue(english, out string done))
				return done;
			string key = Prefix + KeyOf(english);
			string text = english;
			try {
				if (Language.Exists(key))
					text = Language.GetTextValue(key);
			}
			catch {
				// Localization isn't loaded yet (mod loading): English for now, and don't cache it.
				return english;
			}
			// While the mod loads, tModLoader has registered the keys but not filled them in yet: a lookup gives back the
			// key itself. English for now, and not cached (screens built at load used to keep showing the key).
			if (text == key || text.StartsWith(Prefix)) {
				return english;
			}
			cache[english] = text;
			return text;
		}

		/// <summary>The translation of the template <paramref name="english"/>, filled in with <paramref name="args"/>.</summary>
		public static string T(string english, params object[] args)
		{
			string template = T(english);
			if (args == null || args.Length == 0)
				return template;
			CultureInfo ci = Language.ActiveCulture?.CultureInfo ?? CultureInfo.InvariantCulture;
			try {
				template = Plural.Replace(template, m => {
					int i = int.Parse(m.Groups[1].Value);
					string[] forms = m.Groups[2].Value.Split(';');
					long n = i < args.Length ? Convert.ToInt64(args[i], CultureInfo.InvariantCulture) : 0;
					return forms[Math.Clamp(PluralForm(n), 0, forms.Length - 1)];
				});
				return string.Format(ci, template, args);
			}
			catch (FormatException) {
				// A broken translation: show the English rather than nothing.
				return english == template ? english : T2(english, args, ci);
			}
		}

		private static string T2(string english, object[] args, CultureInfo ci)
		{
			try {
				string t = Plural.Replace(english, m => {
					int i = int.Parse(m.Groups[1].Value);
					string[] forms = m.Groups[2].Value.Split(';');
					long n = i < args.Length ? Convert.ToInt64(args[i], CultureInfo.InvariantCulture) : 0;
					return forms[Math.Clamp(n == 1 ? 0 : 1, 0, forms.Length - 1)];
				});
				return string.Format(ci, t, args);
			}
			catch (FormatException) {
				return english;
			}
		}

		/// <summary>Which plural form a count takes in the current language.</summary>
		private static int PluralForm(long n)
		{
			n = Math.Abs(n);
			string lang = Language.ActiveCulture?.Name ?? "en-US";
			switch (lang) {
				case "zh-Hans":
					return 0;
				case "fr-FR":
					return n <= 1 ? 0 : 1;
				case "ru-RU":
					return n % 10 == 1 && n % 100 != 11 ? 0 : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? 1 : 2;
				case "pl-PL":
					return n == 1 ? 0 : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? 1 : 2;
				default:
					return n == 1 ? 0 : 1;
			}
		}

		/// <summary>The localization key for an English text: "T" and 12 hex digits of its FNV-1a hash.</summary>
		public static string KeyOf(string english)
		{
			ulong h = 14695981039346656037UL;
			foreach (byte b in Encoding.UTF8.GetBytes(english)) {
				h ^= b;
				h *= 1099511628211UL;
			}
			return "T" + (h & 0xFFFFFFFFFFFFUL).ToString("x12");
		}
	}
}
