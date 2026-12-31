// ChemLabSim v3 — burn lab controller (combustion on a watch glass)
// Owns the one BurnSession and publishes BurnUpdatedEvent; the panel and the burn bench only
// display it. Liquids run Acceleration × faster than real time (shown to the student); elements
// always run at 1×, because their burning time is only illustrative. Follows the speed bar
// (Time.timeScale). Using the main bench (mix, titration, heating, flame test) closes it.

using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using UnityEngine;

namespace ChemLabSimV3.Controllers
{
    public class BurnLabController : MonoBehaviour
    {
        public static readonly int[] Accelerations = { 1, 5, 20 };
        private const float PublishInterval = 0.1f;

        private BurnSession session = new BurnSession(BurnModel.Fuels[0]);
        private int accelerationIndex = 1;
        private float sinceLastPublish;

        public bool IsOpen { get; private set; }
        public bool CobaltGlass { get; private set; }
        public BurnSession Session => session;
        public int Acceleration => session.Fuel.IsLiquid ? Accelerations[accelerationIndex] : 1;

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
            IsOpen = open;
            // Leaving the bench puts the flame out, as in a real lab.
            if (!open) session = new BurnSession(session.Fuel);
            Publish();
        }

        public void ChooseFuel(BurnFuel fuel)
        {
            session = new BurnSession(fuel);
            Publish();
        }

        public void AddFuel(double amount) { session.TryAddFuel(amount, out string why); Publish(why); }
        public void AddSalt(string formula) { session.TryAddSalt(formula, out string why); Publish(why); }
        public void Light() { session.TryLight(out string why); Publish(why); }
        public void Cover() => Publish(session.Cover() ? string.Empty : "Nothing is burning.");
        public void Clean() => ChooseFuel(session.Fuel);
        public void ToggleCobaltGlass() { CobaltGlass = !CobaltGlass; Publish(); }
        public void NextAcceleration() { accelerationIndex = (accelerationIndex + 1) % Accelerations.Length; Publish(); }

        private void Update()
        {
            if (!IsOpen || session.Phase != BurnPhase.Burning) return;
            session.Step(Time.deltaTime * Acceleration);
            sinceLastPublish += Time.unscaledDeltaTime;
            if (sinceLastPublish < PublishInterval && session.Phase == BurnPhase.Burning) return;
            Publish();
        }

        private void Publish(string message = "")
        {
            sinceLastPublish = 0f;
            EventBus.Publish(new BurnUpdatedEvent
            {
                Open = IsOpen, State = session.State, Look = session.Look(CobaltGlass), CobaltGlass = CobaltGlass, Message = message
            });
        }
    }
}
