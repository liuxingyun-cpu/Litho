using Prism.Events;
using Litho.Core.SecsGem;

namespace Litho.Core.Events;

public class GemControlStateChangedEvent : PubSubEvent<GemControlStateChangedEvent.Payload>
{
    public record Payload(GemControlState State);
}
