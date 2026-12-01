using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Events;

namespace Sts2Harness;

/// <summary>Observes the raw option task while the original synchronizer records the choice.</summary>
internal static class EventDecision
{
    private static EventOption _expected;
    private static Task _chosen;

    internal static void Begin(EventOption option) { _expected = option; _chosen = null; }
    internal static void Observe(EventOption option, Task task) { if (option == _expected) _chosen = task; }
    internal static Task End()
    {
        _expected = null;
        return _chosen ?? throw new InvalidOperationException("event option task was not observed");
    }
}
