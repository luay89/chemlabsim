// ChemLabSim AI Research Lab — deterministic reaction discovery over the verified local database.
// Natural-language intent is translated into transparent filters; the chemistry database remains
// the source of reaction definitions. This layer never invents products or claims novelty.
using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Engine.Assistant
{
    public enum DiscoveryEvidence { DatabaseReaction, DatabaseReactionWithIncompleteEvidence }

    public sealed class ReactionDiscoveryRequest
    {
        public string Query { get; set; }
        public bool? ProducesGas { get; set; }
        public bool? Exothermic { get; set; }
        public bool? Endothermic { get; set; }
        public bool? ProducesPrecipitate { get; set; }
        public bool? EmitsLight { get; set; }
        public string ReactionType { get; set; }
        public int MaximumResults { get; set; } = 50;
    }

    public sealed class ReactionDiscoveryResult
    {
        public ReactionEntry Reaction { get; set; }
        public int Score { get; set; }
        public DiscoveryEvidence Evidence { get; set; }
        public string MatchReason { get; set; }
    }

    /// <summary>Searches existing reaction records using explicit, explainable evidence.</summary>
    public sealed class ReactionDiscoveryEngine
    {
        private readonly ReactionRegistry registry;
        public ReactionDiscoveryEngine(ReactionRegistry registry) { this.registry = registry; }

        public ReactionDiscoveryRequest Parse(string query)
        {
            var request = new ReactionDiscoveryRequest { Query = query ?? string.Empty };
            string q = Normalize(query);
            if (HasAny(q, "gas", "gases", "bubble", "bubbles", "effervescence")) request.ProducesGas = true;
            if (HasAny(q, "precipitate", "precipitation", "solid forms", "insoluble solid")) request.ProducesPrecipitate = true;
            if (HasAny(q, "light", "glow", "glows", "luminescence", "spark", "sparks")) request.EmitsLight = true;
            if (HasAny(q, "exothermic", "releases heat", "release heat", "produces heat", "gives off heat", "warms", "warming")) request.Exothermic = true;
            if (HasAny(q, "endothermic", "absorbs heat", "absorbs energy", "takes in heat", "cools", "cooling")) request.Endothermic = true;
            if (HasAny(q, "combustion", "burning", "burns")) request.ReactionType = "Combustion";
            else if (HasAny(q, "neutralization", "neutralisation", "acid base")) request.ReactionType = "Neutralization";
            else if (HasAny(q, "redox", "oxidation", "reduction")) request.ReactionType = "Redox";
            else if (HasAny(q, "decomposition", "decomposes", "breakdown")) request.ReactionType = "Decomposition";
            return request;
        }

        public IReadOnlyList<ReactionDiscoveryResult> Search(string query, int maximumResults = 50)
            => Search(Parse(query), maximumResults);

        public IReadOnlyList<ReactionDiscoveryResult> Search(ReactionDiscoveryRequest request, int maximumResults = 50)
        {
            var results = new List<ReactionDiscoveryResult>();
            if (registry == null || request == null || registry.Count == 0) return results;
            string q = Normalize(request.Query);
            var terms = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length > 2 && !IsFiller(t)).Distinct().ToArray();

            foreach (var reaction in registry.All)
            {
                if (reaction == null || reaction.in_beaker) continue;
                var reasons = new List<string>();
                if (request.ProducesGas == true)
                {
                    if (!reaction.GetProducesGas() && !(reaction.products?.Any(p => p != null && p.state == "g") ?? false)) continue;
                    reasons.Add("Produces gas");
                }
                if (request.ProducesPrecipitate == true)
                {
                    if (!(reaction.visual_effects?.precipitate ?? false) && !(reaction.products?.Any(p => p != null && p.state == "s") ?? false)) continue;
                    reasons.Add("Forms a solid precipitate");
                }
                if (request.EmitsLight == true)
                {
                    if (!(reaction.visual_effects?.glow ?? false) && !(reaction.visual_effects?.sparks ?? false)) continue;
                    reasons.Add("Light or sparks recorded");
                }
                if (request.Exothermic == true)
                {
                    bool supported = (!string.IsNullOrWhiteSpace(reaction.enthalpySource) && reaction.enthalpyKJPerMol < 0f)
                        || (string.IsNullOrWhiteSpace(reaction.enthalpySource) && (reaction.visual_effects?.temperature_delta ?? 0f) > 0f);
                    if (!supported) continue;
                    reasons.Add("Exothermic evidence recorded");
                }
                if (request.Endothermic == true)
                {
                    bool supported = (!string.IsNullOrWhiteSpace(reaction.enthalpySource) && reaction.enthalpyKJPerMol > 0f)
                        || (string.IsNullOrWhiteSpace(reaction.enthalpySource) && (reaction.visual_effects?.temperature_delta ?? 0f) < 0f);
                    if (!supported) continue;
                    reasons.Add("Endothermic evidence recorded");
                }
                if (!string.IsNullOrWhiteSpace(request.ReactionType))
                {
                    if (!string.Equals(reaction.reactionType, request.ReactionType, StringComparison.OrdinalIgnoreCase)) continue;
                    reasons.Add(reaction.reactionType);
                }

                int score = reasons.Count * 10;
                string searchable = Normalize(string.Join(" ", reaction.name_en, reaction.reactionType,
                    reaction.explanation_en, reaction.observation_en, reaction.condition_notes,
                    string.Join(" ", reaction.GetReactantFormulas()), string.Join(" ", reaction.GetProductFormulas())));
                foreach (var term in terms)
                    if (searchable.Contains(term)) { score += 2; reasons.Add("Text: " + term); }

                // A free-text-only query must have a real text match. A feature-only query uses its filters.
                if (request.ProducesGas != true && request.ProducesPrecipitate != true && request.EmitsLight != true
                    && request.Exothermic != true && request.Endothermic != true && string.IsNullOrWhiteSpace(request.ReactionType)
                    && terms.Length > 0 && score == 0) continue;
                if (reasons.Count == 0) continue;
                results.Add(new ReactionDiscoveryResult
                {
                    Reaction = reaction, Score = score,
                    Evidence = DiscoveryEvidence.DatabaseReaction,
                    MatchReason = string.Join("; ", reasons.Distinct())
                });
            }

            int take = maximumResults > 0 ? maximumResults : (request.MaximumResults > 0 ? request.MaximumResults : 50);
            return results.OrderByDescending(x => x.Score)
                .ThenBy(x => x.Reaction.name_en, StringComparer.OrdinalIgnoreCase)
                .Take(take).ToList();
        }

        private static string Normalize(string value)
            => (value ?? string.Empty).ToLowerInvariant().Replace('-', ' ').Replace(',', ' ').Replace('.', ' ').Trim();
        private static bool HasAny(string value, params string[] terms) => terms.Any(value.Contains);
        private static bool IsFiller(string term) => term == "the" || term == "and" || term == "that" || term == "with" || term == "from" || term == "find" || term == "show" || term == "reaction" || term == "reactions" || term == "produces" || term == "produce" || term == "make" || term == "makes" || term == "that" || term == "which" || term == "can" || term == "for";
    }
}
