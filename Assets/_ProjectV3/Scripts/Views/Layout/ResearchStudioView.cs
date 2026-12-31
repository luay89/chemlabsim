// ChemLabSim Research Studio — free local discovery + clearly gated cloud research features.
// No API key is embedded here. Deep AI analysis and purchases remain disabled until the owner
// configures a secure backend and store billing. Local database discovery is always available.
using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Engine;
using ChemLabSimV3.Engine.Assistant;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public sealed class ResearchStudioView : MonoBehaviour
    {
        private const string NotebookKey = "ChemLabSim.ResearchNotebook.v1";
        private readonly List<ReactionDiscoveryResult> results = new List<ReactionDiscoveryResult>();
        private RectTransform content, discoverPanel, analysisPanel, notebookPanel, creditsPanel, resultsRoot, notebookRoot;
        private TMP_InputField queryField;
        private TextMeshProUGUI status, notebookText;
        private int activeSection;

        public static ResearchStudioView Create(RectTransform parent)
        {
            var root = UiKit.Panel(parent, "ResearchStudioPanel", "CHEMLABSIM RESEARCH STUDIO");
            var view = root.gameObject.AddComponent<ResearchStudioView>();
            view.content = root;
            view.Build();
            return view;
        }

        private void Build()
        {
            var intro = UiKit.Text(content, "ResearchIntro", 13, LabTheme.MutedText);
            intro.text = "Discover reactions from the verified local database. Cloud-powered research will be enabled after secure API setup.";
            var nav = UiKit.Row(content, "ResearchSections");
            UiKit.AddButton(nav, "DiscoverTab", "DISCOVER", LabTheme.Accent, () => ShowSection(0));
            UiKit.AddButton(nav, "AnalysisTab", "ANALYSIS", LabTheme.ControlColor, () => ShowSection(1));
            UiKit.AddButton(nav, "NotebookTab", "NOTEBOOK", LabTheme.ControlColor, () => ShowSection(2));
            UiKit.AddButton(nav, "CreditsTab", "CREDITS", LabTheme.ControlColor, () => ShowSection(3));
            discoverPanel = Section("DiscoverSection");
            BuildDiscover();
            analysisPanel = Section("AdvancedAnalysisSection");
            BuildAnalysis();
            notebookPanel = Section("NotebookSection");
            BuildNotebook();
            creditsPanel = Section("ResearchCreditsSection");
            BuildCredits();
            ShowSection(0);
        }

        private RectTransform Section(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = content.gameObject.layer;
            go.transform.SetParent(content, false);
            var r = (RectTransform)go.transform;
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8; layout.padding = new RectOffset(2, 2, 2, 4);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            return r;
        }

        private void BuildDiscover()
        {
            var label = UiKit.Text(discoverPanel, "DiscoveryPrompt", 14, LabTheme.TitleColor);
            label.text = "Describe the reaction you want to explore";
            queryField = Input(discoverPanel, "Example: reactions that produce heat and gas");
            var row = UiKit.Row(discoverPanel, "DiscoveryActions");
            UiKit.AddButton(row, "SearchReactions", "FIND REACTIONS", LabTheme.Accent, Search);
            UiKit.AddButton(row, "ClearSearch", "CLEAR", LabTheme.ControlColor, () => { queryField.text = string.Empty; ClearResults(); });
            status = UiKit.Text(discoverPanel, "DiscoveryStatus", 12, LabTheme.MutedText);
            status.text = "Local discovery is free. Search results are drawn from the installed reaction database.";
            resultsRoot = Section("DiscoveryResults");
            resultsRoot.SetParent(discoverPanel, false);
        }

        private void Search()
        {
            ClearResults();
            var db = AppManager.Instance != null ? AppManager.Instance.ReactionDatabase : null;
            if (db?.reactions == null || db.reactions.Count == 0)
            { status.text = "The reaction database is not ready. Return to the lab and try again."; return; }
            string query = queryField.text == null ? string.Empty : queryField.text.Trim();
            if (query.Length < 3) { status.text = "Enter a little more detail to search."; return; }
            var engine = new ReactionDiscoveryEngine(new ReactionRegistry(db));
            var found = engine.Search(query, 12);
            results.AddRange(found);
            status.text = found.Count == 0
                ? "No verified database matches were found. Try describing a measurable outcome such as gas, heat, precipitate or light."
                : $"{found.Count} matching database reaction(s). These are recorded reactions, not AI-generated discoveries.";
            foreach (var result in results) AddResult(result);
        }

        private void AddResult(ReactionDiscoveryResult result)
        {
            var card = UiKit.Panel(resultsRoot, "Reaction_" + (result.Reaction.id ?? results.Count.ToString()), result.Reaction.name_en ?? "Recorded reaction");
            var equation = UiKit.Text(card, "Equation", 16, LabTheme.TitleColor);
            equation.text = string.Join(" + ", result.Reaction.GetReactantFormulas()) + "  →  " + string.Join(" + ", result.Reaction.GetProductFormulas());
            var type = UiKit.Text(card, "Evidence", 11, LabTheme.MutedText);
            type.text = "DATABASE RECORD  •  " + result.MatchReason;
            if (!string.IsNullOrWhiteSpace(result.Reaction.observation_en))
            {
                var obs = UiKit.Text(card, "Observation", 13, LabTheme.TextColor);
                obs.text = result.Reaction.observation_en;
            }
            var actions = UiKit.Row(card, "ReactionActions");
            UiKit.AddButton(actions, "LoadExperiment", "LOAD IN LAB", LabTheme.Accent, () => LoadInLab(result.Reaction));
            UiKit.AddButton(actions, "SaveResearch", "SAVE TO NOTEBOOK", LabTheme.ControlColor, () => Save(result.Reaction));
        }

        private void LoadInLab(ReactionEntry reaction)
        {
            if (reaction == null) return;
            var input = FindObjectOfType<LabInputController>();
            if (input == null) { status.text = "Lab controls are not available in this scene."; return; }
            var formulas = reaction.GetReactantFormulas().Where(x => !string.IsNullOrWhiteSpace(x)).Take(4).ToList();
            if (formulas.Count < 2) { status.text = "This record does not have enough selectable reagents for the interactive lab."; return; }
            bool ok = true;
            for (int i = 0; i < formulas.Count; i++) ok &= input.SetReagent(i, formulas[i]);
            if (!ok) { status.text = "One or more reagents are not available in the current lab selection."; return; }
            input.RunCurrentMix();
            status.text = "Reagents loaded into the lab. The existing chemistry engine will evaluate the experiment.";
        }

        private void BuildNotebook()
        {
            var intro = UiKit.Text(notebookPanel, "NotebookIntro", 13, LabTheme.MutedText);
            intro.text = "Your saved reaction records are stored locally on this device.";
            var row = UiKit.Row(notebookPanel, "NotebookActions");
            UiKit.AddButton(row, "RefreshNotebook", "REFRESH", LabTheme.Accent, RefreshNotebook);
            UiKit.AddButton(row, "ClearNotebook", "CLEAR NOTEBOOK", LabTheme.ControlColor, ClearNotebook);
            notebookText = UiKit.Text(notebookPanel, "NotebookEntries", 13, LabTheme.TextColor);
            notebookRoot = Section("NotebookEntriesRoot");
            RefreshNotebook();
        }

        private void BuildAnalysis()
        {
            var title = UiKit.Text(analysisPanel, "AdvancedAnalysisTitle", 19, LabTheme.TitleColor);
            title.text = "ADVANCED SCIENTIFIC ANALYSIS";
            var free = UiKit.Panel(analysisPanel, "LocalAnalysis", "AVAILABLE LOCALLY");
            UiKit.Text(free, "LocalAnalysisText", 13, LabTheme.TextColor).text =
                "• Reaction equation and recorded products\n• Recorded observations and conditions\n• Existing safety notes\n• Interactive simulation through the verified chemistry engine";
            var cloud = UiKit.Panel(analysisPanel, "CloudAnalysis", "AI-POWERED RESEARCH");
            UiKit.Text(cloud, "CloudAnalysisText", 13, LabTheme.MutedText).text =
                "LOCKED UNTIL OWNER SETUP\nMolecular-level explanations, multi-reaction comparison, evidence-aware hypotheses and detailed reports will be provided by the secure cloud research agent. No API key is embedded in the app.";
        }

        private void BuildCredits()
        {
            var title = UiKit.Text(creditsPanel, "CreditsTitle", 19, LabTheme.TitleColor);
            title.text = "RESEARCH CREDITS & PLANS";
            var free = UiKit.Panel(creditsPanel, "FreePlan", "FREE LAB — ALWAYS AVAILABLE");
            UiKit.Text(free, "FreePlanText", 13, LabTheme.TextColor).text =
                "Unlimited local experiments, local reaction discovery, basic explanations and your on-device notebook. No cloud charge.";
            var credits = UiKit.Panel(creditsPanel, "CreditPlan", "RESEARCH CREDITS");
            UiKit.Text(credits, "CreditPlanText", 13, LabTheme.TextColor).text =
                "Pay only when you request an advanced cloud analysis. Credit cost will be shown before each request. Proposed packs: 20, 60 and 150 credits. Pricing and consumption rates are not activated until provider costs are measured.";
            var pro = UiKit.Panel(creditsPanel, "ProPlan", "RESEARCH PRO — OPTIONAL SUBSCRIPTION");
            UiKit.Text(pro, "ProPlanText", 13, LabTheme.TextColor).text =
                "For frequent researchers: monthly analysis allowance, expanded research tools, reports and priority processing. Planned only; no subscription is currently sold.";
            var state = UiKit.Text(creditsPanel, "BillingState", 12, LabTheme.Partial);
            state.text = "PURCHASES NOT YET ENABLED\nApple / Google billing products and server-side entitlement validation must be configured before any real purchase can be offered.";
        }

        private void Save(ReactionEntry reaction)
        {
            var saved = ReadNotebook();
            if (saved.Contains(reaction.id)) { status.text = "Already saved in your notebook."; return; }
            saved.Add(reaction.id);
            PlayerPrefs.SetString(NotebookKey, string.Join("|", saved));
            PlayerPrefs.Save();
            status.text = "Saved to your local Research Notebook.";
        }

        private List<string> ReadNotebook()
            => (PlayerPrefs.GetString(NotebookKey, string.Empty) ?? string.Empty).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();

        private void RefreshNotebook()
        {
            if (notebookRoot == null) return;
            for (int i = notebookRoot.childCount - 1; i >= 0; i--) Destroy(notebookRoot.GetChild(i).gameObject);
            var db = AppManager.Instance != null ? AppManager.Instance.ReactionDatabase : null;
            var ids = ReadNotebook();
            if (ids.Count == 0) { UiKit.Text(notebookRoot, "EmptyNotebook", 13, LabTheme.MutedText).text = "No saved reactions yet. Use SAVE TO NOTEBOOK from Discovery."; return; }
            foreach (var id in ids)
            {
                var r = db?.reactions?.FirstOrDefault(x => x != null && x.id == id);
                var line = UiKit.Text(notebookRoot, "Saved_" + id, 13, LabTheme.TextColor);
                line.text = r == null ? id + " (record unavailable)" : "• " + r.name_en + "\n  " + string.Join(" + ", r.GetReactantFormulas()) + " → " + string.Join(" + ", r.GetProductFormulas());
            }
        }

        private void ClearNotebook()
        {
            PlayerPrefs.DeleteKey(NotebookKey); PlayerPrefs.Save(); RefreshNotebook();
        }

        private void ClearResults()
        {
            results.Clear();
            if (resultsRoot != null)
                for (int i = resultsRoot.childCount - 1; i >= 0; i--) Destroy(resultsRoot.GetChild(i).gameObject);
        }

        private void ShowSection(int index)
        {
            activeSection = index;
            if (discoverPanel != null) discoverPanel.gameObject.SetActive(index == 0);
            if (analysisPanel != null) analysisPanel.gameObject.SetActive(index == 1);
            if (notebookPanel != null) notebookPanel.gameObject.SetActive(index == 2);
            if (creditsPanel != null) creditsPanel.gameObject.SetActive(index == 3);
            if (index == 2) RefreshNotebook();
        }

        private static TMP_InputField Input(RectTransform parent, string placeholderText)
        {
            var box = new GameObject("ResearchQueryInput", typeof(RectTransform), typeof(Image));
            box.layer = parent.gameObject.layer; box.transform.SetParent(parent, false);
            box.AddComponent<LayoutElement>().preferredHeight = 46;
            LabTheme.Round(box.GetComponent<Image>(), new Color(0.035f, 0.055f, 0.085f, 1f), 2.5f);
            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            var ar = (RectTransform)area.transform; ar.SetParent(box.transform, false);
            ar.anchorMin = Vector2.zero; ar.anchorMax = Vector2.one; ar.offsetMin = new Vector2(10, 4); ar.offsetMax = new Vector2(-10, -4);
            var p = UiKit.Text(ar, "Placeholder", 13, LabTheme.MutedText); p.text = placeholderText; p.fontStyle = FontStyles.Italic;
            p.rectTransform.anchorMin = Vector2.zero; p.rectTransform.anchorMax = Vector2.one; p.alignment = TextAlignmentOptions.MidlineLeft;
            var t = UiKit.Text(ar, "Text", 14, Color.white); t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.alignment = TextAlignmentOptions.MidlineLeft;
            var field = box.AddComponent<TMP_InputField>(); field.textViewport = ar; field.textComponent = t; field.placeholder = p; field.targetGraphic = box.GetComponent<Image>(); field.lineType = TMP_InputField.LineType.SingleLine; field.characterLimit = 180;
            return field;
        }
    }
}
