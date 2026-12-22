// ChemLabSim v3 — burn bench event (combustion on a watch glass)

using ChemLabSimV3.Engine.Chemistry;

namespace ChemLabSimV3.Events
{
    /// <summary>The burn bench was opened or closed, or its experiment moved on.</summary>
    public struct BurnUpdatedEvent : IGameEvent
    {
        public bool Open;
        public BurnState State;
        public FlameLook Look;
        public bool CobaltGlass;
        public string Message;      // why the last action was refused; empty otherwise
    }
}
