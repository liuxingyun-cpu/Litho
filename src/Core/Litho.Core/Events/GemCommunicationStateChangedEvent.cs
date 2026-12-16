using Prism.Events;
using Litho.Core.SecsGem;

namespace Litho.Core.Events;

public class GemCommunicationStateChangedEvent : PubSubEvent<GemCommunicationStateChangedEvent.Payload>
{
    public record Payload(GemCommunicationState State);
}
