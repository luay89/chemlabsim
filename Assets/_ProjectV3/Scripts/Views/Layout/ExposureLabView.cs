// ChemLabSim v3 — "Left in air" panel of the Tests tab (rust, tarnish, water and CO2 from the air)
// Closed: a title, one line and a button. Open: choose a substance and the air, take it out of its
// jar and let time run fast. Display/presenter only — the chemistry is in AirExposureModel, the
// experiment in ExposureController, the 3D view in ExposureBench3D.

using System;
using System.Collections;
using System.Globalization;
using System.Text;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ChemLabSimV3.Views.Layout.UiKit;

namespace ChemLabSimV3.Views.Layout
{
    public class ExposureLabView : MonoBehaviour
    {
        private const int FirstRow = 4;   // the sheets; the rest goes in the second row

        private ExposureController air;
        private GameObject body;
        private TextMeshProUGUI intro, openLabel, exposeLabel, speed, stage, readout, why;
        private readonly Image[] sampleImages = new Image[AirExposureModel.Samples.Length];
        private readonly Image[] airImages = new Image[AirExposureModel.Airs.Length];

        /// <summary>Everything the student reads here (screenshot checks).</summary>
        public string ShownText => body.activeSelf ? stage.text + "\n" + readout.text + "\n" + why.text : "closed";

        public static ExposureLabView Create(RectTransform parent)
        {
            var panel = Panel(parent, "ExposurePanel", "LEFT IN AIR");
            var view = panel.gameObject.AddComponent<ExposureLabView>();
            view.Build(panel);
            return view;
        }

        /// <summary>Opens or closes the air bench (home screen).</summary>
        public void SetOpen(bool open) => air.SetOpen(open);

        private void Build(RectTransform panel)
        {
            air = gameObject.AddComponent<ExposureController>();
            intro = Text(panel, "Intro", 13f, LabTheme.MutedText);
            intro.text = "Take a substance out of its jar and watch what air, water and salt do to it, with time sped up.";
            openLabel = Label(AddButton(Row(panel, "ExposureOpenRow"), "ExposureOpen", "Open the air bench", LabTheme.Accent, () => air.SetOpen(!air.IsOpen)));

            body = new GameObject("ExposureBody", typeof(RectTransform));
            body.layer = panel.gameObject.layer;
            body.transform.SetParent(panel, false);
            var layout = body.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var b = (RectTransform)body.transform;

            stage = Text(b, "Stage", 15f, LabTheme.Partial);
            // The main action comes first: on a phone only the top of the panel is in view.
            var actions = Row(b, "ExposureActions");
            exposeLabel = Label(AddButton(actions, "ExposureStart", string.Empty, new Color(0.10f, 0.52f, 0.36f), () => air.ToggleExposed()));
            AddButton(actions, "ExposureRenew", "Fresh piece", LabTheme.ControlColor, () => air.Renew());

            Text(b, "Heading", 13f, LabTheme.TitleColor).text = "1. Substance";
            var rows = new[] { Row(b, "ExposureSheets"), Row(b, "ExposureOthers") };
            for (int i = 0; i < sampleImages.Length; i++)
            {
                var sample = AirExposureModel.Samples[i];
                sampleImages[i] = (Image)AddButton(rows[i < FirstRow ? 0 : 1], "Expose_" + sample.Formula, ChemText.Formula(sample.Formula),
                                                   LabTheme.ControlColor, () => air.ChooseSample(sample)).targetGraphic;
            }

            Text(b, "Heading", 13f, LabTheme.TitleColor).text = "2. Air";
            var airs = Row(b, "ExposureAirs");
            for (int i = 0; i < airImages.Length; i++)
            {
                var kind = AirExposureModel.Airs[i];
                var button = AddButton(airs, "Air_" + kind.Id, kind.Name, LabTheme.ControlColor, () => air.ChooseAir(kind));
                Label(button).enableWordWrapping = false;   // smaller letters rather than a second line
                airImages[i] = (Image)button.targetGraphic;
            }

            speed = Text(b, "Speed", 13f, LabTheme.TitleColor);
            var speeds = Row(b, "ExposureSpeeds");
            AddButton(speeds, "ExposureSlower", "Slower", LabTheme.ControlColor, () => air.ChangeSpeed(-1));
            AddButton(speeds, "ExposureFaster", "Faster", LabTheme.ControlColor, () => air.ChangeSpeed(1));

            readout = Text(b, "Readout", 15f, LabTheme.TextColor);
            why = Text(b, "Why", 14f, LabTheme.TextColor);
            UiKit.Note(b, "Note").text = ChemText.Formula(AirExposureModel.Fidelity) + " Data: " + AirExposureModel.Source + ".";

            EventBus.Subscribe<ExposureUpdatedEvent>(Show);   // here, not in OnEnable: the tab is often hidden
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguage);
            Show(new ExposureUpdatedEvent { State = air.Session.State });
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ExposureUpdatedEvent>(Show);
            EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguage);
        }

        // The texts above take another height, which would push the title out of view.
        private void OnLanguage(LanguageChangedEvent e)
        {
            if (body.activeSelf && isActiveAndEnabled) StartCoroutine(ScrollHere());
        }

        private void Show(ExposureUpdatedEvent e)
        {
            var s = e.State;
            openLabel.text = e.Open ? "Back to the beaker" : "Open the air bench";
            intro.gameObject.SetActive(!e.Open);   // leaves its room to the buttons
            if (body.activeSelf != e.Open)
            {
                body.SetActive(e.Open);
                if (e.Open && isActiveAndEnabled) StartCoroutine(ScrollHere());
            }
            for (int i = 0; i < sampleImages.Length; i++)
                sampleImages[i].color = AirExposureModel.Samples[i] == s.Sample ? LabTheme.Accent : LabTheme.ControlColor;
            for (int i = 0; i < airImages.Length; i++)
                airImages[i].color = AirExposureModel.Airs[i] == s.Air ? LabTheme.Accent : LabTheme.ControlColor;
            exposeLabel.text = s.Exposed ? "Close the jar" : "Expose to air";
            speed.text = "3. Speed: " + AirExposureModel.SpeedNames[air.SpeedIndex];
            stage.text = s.Stage;
            readout.text = Readout(s);
            why.text = ChemText.Formula(s.Sample.Why + (s.Sample.Safety.Length > 0 ? " " + s.Sample.Safety : string.Empty));
        }

        /// <summary>Brings the top of this panel to the top of the list it stands in.</summary>
        private IEnumerator ScrollHere()
        {
            var scroll = GetComponentInParent<ScrollRect>();
            if (scroll == null) yield break;
            yield return null;   // the texts may turn Arabic first, and take another height
            yield return null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            var panel = (RectTransform)transform;
            float above = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(panel.TransformPoint(new Vector3(0f, panel.rect.yMax))).y;
            float hidden = scroll.content.rect.height - scroll.viewport.rect.height;
            if (hidden > 0f) scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(above / hidden);
        }

        public static string Readout(ExposureState s)
        {
            var sb = new StringBuilder();
            sb.Append($"<b>{s.Sample.Name}</b>\n");
            foreach (string line in s.Sample.Equation.Split('\n')) sb.Append(ChemText.Formula(line)).Append('\n');
            sb.Append($"Time in air: <b>{Span(s.TimeS)}</b>\n{s.Air.Note}");
            if (s.AtLimit) sb.Append("\nStopped after 50 years.");
            if (s.TimeS <= 0) return ChemText.Formula(sb.ToString());

            if (s.Sample.Kind == ExposureKind.Sheet && s.DepthUm <= 0)
            {
                sb.Append(s.Sample.Formula == "Al" ? "\nIts natural oxide layer stays a few nanometres thick." : "\nNo metal is lost.");
                return ChemText.Formula(sb.Append("\nThe balance shows no change.").ToString());
            }
            switch (s.Sample.Kind)
            {
                case ExposureKind.Sheet:
                    sb.Append($"\nMetal lost: about <b>{Length(s.DepthUm)}</b> deep\n{s.Sample.Product} formed: about <b>{Mass(s.ProductG)}</b>");
                    break;
                case ExposureKind.Lithium:
                    sb.Append($"\nMetal used up: about <b>{Length(s.DepthUm)}</b> deep\nHydrogen given off: about {Volume(s.HydrogenMl)}");
                    break;
                case ExposureKind.AlkaliMetal:
                    sb.Append(s.LeftFraction > 0 ? $"\nMetal left: about <b>{Percent(s.LeftFraction)}</b>" : "\nNo metal is left.");
                    sb.Append($"\nHydrogen given off: about {Volume(s.HydrogenMl)}\nWater held: about {Mass(s.WaterG)}, CO2 taken up: about {Mass(s.Co2G)}");
                    break;
                case ExposureKind.Hydroxide:
                    sb.Append($"\nWater held: about {Mass(s.WaterG)}, CO2 taken up: about {Mass(s.Co2G)}\nTurned into carbonate: about <b>{Percent(1 - s.LeftFraction)}</b>");
                    break;
                case ExposureKind.Hydrate:
                    sb.Append($"\nWater per CuSO4: <b>{N(s.WaterPerFormula, 1)}</b> of 5");
                    break;
            }
            sb.Append($"\nThe balance shows <b>{(s.MassChangeG < 0 ? "−" : "+")}{Mass(Math.Abs(s.MassChangeG))}</b>");
            return ChemText.Formula(sb.ToString());
        }

        /// <summary>A time in the unit people would use for it.</summary>
        public static string Span(double seconds)
        {
            // Whole words: a unit symbol counts as notation and would stay as it is in Arabic.
            if (seconds < 59.5) return Count(seconds, "second");
            if (seconds < 3570) return Count(seconds / 60, "minute");
            if (seconds < 2 * 86400) { string h = Short(seconds / 3600); return h + (h == "1" ? " hour" : " hours"); }
            if (seconds < 60 * 86400) return N(seconds / 86400, 0) + " days";
            if (seconds < 2 * AirExposureModel.Year) return N(seconds / AirExposureModel.Year * 12, 0) + " months";
            return Short(seconds / AirExposureModel.Year) + " years";
        }

        private static string Short(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        private static string Count(double v, string unit) => N(v, 0) == "1" ? "1 " + unit : N(v, 0) + " " + unit + "s";
        private static string Length(double um) => um < 0.1 ? N(um * 1000, um < 0.01 ? 1 : 0) + " nm" : um < 1000 ? N(um, um < 10 ? 2 : 0) + " µm" : N(um / 1000, 1) + " mm";
        private static string Mass(double g) => g < 0.0995 ? N(g * 1000, g < 0.01 ? 2 : 0) + " mg" : N(g, 2) + " g";
        private static string Volume(double ml) => N(ml, ml < 1 ? 2 : 0) + " mL";
        private static string Percent(double share) => N(share * 100, 0) + " %";
        private static string N(double v, int decimals) => v.ToString("F" + decimals, CultureInfo.InvariantCulture);
        private static TextMeshProUGUI Label(Button b) => b.GetComponentInChildren<TextMeshProUGUI>(true);
    }
}
