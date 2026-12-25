// ChemLabSim v3 — air bench controller (substances left in air, without lighting them)
// Owns the one ExposureSession and publishes ExposureUpdatedEvent; the panel and the bench only
// display it. SetOpen(true) opens the mode from anywhere. Time runs at the chosen speed and follows
// the speed bar (Time.timeScale). Using the main bench or the burn bench closes it.

using System;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using UnityEngine;

namespace ChemLabSimV3.Controllers
{
    public class ExposureController : MonoBehaviour
    {
        private const float PublishInterval = 0.1f;

        private ExposureSession session = NewSession(AirExposureModel.Samples[0]);
        private float sinceLastPublish;

        public bool IsOpen { get; private set; }
        public ExposureSession Session => session;
        public int SpeedIndex { get; private set; } = AirExposureModel.Samples[0].BestSpeed;

        private static ExposureSession NewSession(ExposureSample sample) => new ExposureSession(sample, AirExposureModel.Air(sample.BestAir));

        private void Awake()
        {
            EventBus.Subscribe<StationOpeningEvent>(OnStation);
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnMix);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnMixNotFound);
            EventBus.Subscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Subscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Subscribe<FlameTestEvent>(OnFlameTest);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<StationOpeningEvent>(OnStation);
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnMix);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnMixNotFound);
            EventBus.Unsubscribe<TitrationUpdatedEvent>(OnTitration);
            EventBus.Unsubscribe<HeatingUpdatedEvent>(OnHeating);
            EventBus.Unsubscribe<FlameTestEvent>(OnFlameTest);
        }

        private void OnStation(StationOpeningEvent e) { if (!ReferenceEquals(e.Owner, this)) SetOpen(false); }
        private void OnMix(ReactionEvaluatedEvent e) => SetOpen(false);
        private void OnMixNotFound(ReactionNotFoundEvent e) => SetOpen(false);
        private void OnTitration(TitrationUpdatedEvent e) { if (e.Active && e.Supported) SetOpen(false); }
        private void OnHeating(HeatingUpdatedEvent e) { if (e.Active && e.HeaterOn) SetOpen(false); }
        private void OnFlameTest(FlameTestEvent e) => SetOpen(false);

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            if (open) EventBus.Publish(new StationOpeningEvent { Owner = this });
            else session.SetExposed(false);   // the jar is closed on leaving; the sample keeps its state
            IsOpen = open;
            Publish();
        }

        /// <summary>A fresh piece in its closed jar, with the air and the speed that show its change well.</summary>
        public void ChooseSample(ExposureSample sample)
        {
            session = NewSession(sample);
            SpeedIndex = sample.BestSpeed;
            Publish();
        }

        public void ChooseAir(AirKind air) { session.Air = air; Publish(); }
        public void ToggleExposed() { session.SetExposed(!session.Exposed); Publish(); }

        /// <summary>The same substance and air, cut or polished again.</summary>
        public void Renew() { session = new ExposureSession(session.Sample, session.Air); Publish(); }

        public void ChangeSpeed(int by)
        {
            SpeedIndex = Math.Max(0, Math.Min(AirExposureModel.Speeds.Length - 1, SpeedIndex + by));
            Publish();
        }

        private void Update()
        {
            if (!IsOpen || !session.Exposed) return;
            session.Step(Time.deltaTime * AirExposureModel.Speeds[SpeedIndex]);
            sinceLastPublish += Time.unscaledDeltaTime;
            if (sinceLastPublish >= PublishInterval || !session.Exposed) Publish();
        }

        private void Publish()
        {
            sinceLastPublish = 0f;
            EventBus.Publish(new ExposureUpdatedEvent { Open = IsOpen, State = session.State, Speed = AirExposureModel.Speeds[SpeedIndex] });
        }
    }
}
