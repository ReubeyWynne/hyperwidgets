using Hyper;

namespace Site.Pages;

/// <summary>Typed DOM events dispatched by DropHouse.js so Hyper keeps selection state in signals.</summary>
internal sealed class DropHouseEvent : DomEvent
{
    public static readonly EventName<DropHouseEvent> PartSelected = new("dh-selected");

    public int FloorId => throw new NotSupportedException();
    public int PartId => throw new NotSupportedException();
}
