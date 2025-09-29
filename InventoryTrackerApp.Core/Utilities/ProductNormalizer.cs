using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Humanizer;
using Humanizer.Inflections;
using Microsoft.Recognizers.Text;
using Microsoft.Recognizers.Text.DateTime;

namespace InventoryTrackerApp.Core.Utilities
{
    public static class ProductCoreNormalizer
    {
        private static readonly string[] NoiseWords =
        {
            "organic", "natural", "classic", "original", "family size", "no sugar added", "low fat",
            "fat free", "lite", "light", "reduced fat", "gluten free", "keto", "non gmo", "grass fed",
            "ultra pasteurized", "ultra-pasteurized", "pasteurized", "unsweetened", "zero sugar", "new", "premium"
        };

        private static readonly string[] KnownBrands =
        {
            "lactaid", "horizon", "hood", "fairlife", "chobani", "yoplait", "fage", "tillamook", "kirkland",
            "land o lakes", "daisy", "philadelphia", "heinz", "hellmann's", "best foods", "kikkoman", "benedicta"
        };

        private static readonly string[] ProductKeywords =
        {
            "milk", "yogurt", "greek", "cheese", "butter", "ketchup", "mustard", "mayonnaise", "mayo", "dressing",
            "soy", "sauce", "hummus", "cream", "sour", "juice", "orange", "pickle", "pickles"
        };

    public sealed record Result(string ProductCore, DateTime? ExpiresOn, string NormalizedRaw);

        public static Result Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new Result(string.Empty, null, string.Empty);
            }

            var text = raw.ToLowerInvariant().Trim();
            text = RemoveDiacritics(text);
            text = Regex.Replace(text, @"\s+", " ");

            var expires = TryExtractDate(raw);

            text = Regex.Replace(text, @"[^\p{L}\p{Nd}\s]", " ");
            text = Regex.Replace(text, @"\s+", " ").Trim();
            var normalizedRaw = text;

            text = Regex.Replace(text, @"\b\d+(?:\.\d+)?\s?(oz|ounce|ounces|ml|g|kg|lb|lbs|l|liter|liters|quart|qt|pint|pt)\b", " ");
            text = Regex.Replace(text, @"\b\d+\s?%\b", " ");
            text = Regex.Replace(text, @"\s+", " ").Trim();

            foreach (var noise in NoiseWords)
            {
                text = Regex.Replace(text, $@"\b{Regex.Escape(noise)}\b", " ");
            }

            foreach (var brand in KnownBrands)
            {
                text = Regex.Replace(text, $@"\b{Regex.Escape(brand)}\b", " ");
            }

            text = Regex.Replace(text, @"\s+", " ").Trim();

            var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                             .Select(t => t.Singularize(false))
                             .ToList();

            var keep = new List<string>();
            for (var i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                var isKeyword = ProductKeywords.Contains(token);
                var neighborIsKeyword =
                    (i > 0 && ProductKeywords.Contains(tokens[i - 1])) ||
                    (i + 1 < tokens.Count && ProductKeywords.Contains(tokens[i + 1]));

                if (isKeyword || neighborIsKeyword)
                {
                    keep.Add(token);
                }
            }

            var core = string.Join(" ", keep).Trim();

            core = Regex.Replace(core, @"\byogurt greek\b", "greek yogurt");
            core = Regex.Replace(core, @"\bcheese cream\b", "cream cheese");
            core = Regex.Replace(core, @"\bjuice orange\b", "orange juice");
            core = Regex.Replace(core, @"\s+", " ").Trim();

            if (string.IsNullOrEmpty(core))
            {
                foreach (var keyword in ProductKeywords)
                {
                    if (Regex.IsMatch(text, $@"\b{Regex.Escape(keyword)}\b"))
                    {
                        core = keyword;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(normalizedRaw))
            {
                normalizedRaw = core;
            }

            return new Result(core, expires, normalizedRaw);
        }

        private static DateTime? TryExtractDate(string raw)
        {
            var model = new DateTimeRecognizer(Culture.English).GetDateTimeModel(Culture.English);
            var results = model.Parse(raw);
            var first = results.FirstOrDefault();
            if (first?.Resolution is null)
            {
                return null;
            }

            if (first.Resolution.TryGetValue("values", out var valuesObj)
                && valuesObj is List<Dictionary<string, string>> values)
            {
                var dateValue = values.FirstOrDefault(v => v.TryGetValue("value", out _));
                if (dateValue != null && dateValue.TryGetValue("value", out var val)
                    && DateTime.TryParse(val, out var parsed))
                {
                    return parsed.Date;
                }
            }

            return null;
        }

        private static string RemoveDiacritics(string input)
        {
            var normalized = input.Normalize(NormalizationForm.FormD);
            var filtered = normalized.Where(c =>
                CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
            return new string(filtered.ToArray()).Normalize(NormalizationForm.FormC);
        }
    }
}