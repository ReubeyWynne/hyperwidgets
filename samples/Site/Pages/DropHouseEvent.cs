using Hyper;

namespace Site.Pages;

/// <summary>Typed DOM events dispatched by drophouse.js so Hyper keeps selection and drag actions declarative.</summary>
internal sealed class DropHouseEvent : DomEvent
{
    public static readonly EventName<DropHouseEvent> PartSelected = new("dh-selected");
    public static readonly EventName<DropHouseEvent> PartMoved = new("dh-moved");

    public int FloorId => throw new NotSupportedException();
    public int PartId => throw new NotSupportedException();
}
