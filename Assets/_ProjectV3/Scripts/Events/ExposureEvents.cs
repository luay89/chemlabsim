// ChemLabSim v3 — events of the air bench (substances left in air) and of the benches in general

using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Events
{
    /// <summary>The air bench was opened or closed, or its experiment moved on.</summary>
    public struct ExposureUpdatedEvent : IGameEvent
    {
        public bool Open;
        public ExposureState State;
        public double Speed;        // simulated seconds per second
    }

    /// <summary>A bench away from the beaker is about to open; any other one closes first, so only one moves the camera.</summary>
    public struct StationOpeningEvent : IGameEvent
    {
        public object Owner;
    }
}
