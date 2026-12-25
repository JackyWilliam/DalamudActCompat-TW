using System.Reflection;

namespace DalamudActCompat.Audio;

/// <summary>
/// Tells whether another plugin has registered an IPC endpoint. API 15 has these properties on
/// ICallGateSubscriber; API 13 only has them on the internal class that implements it.
/// </summary>
internal static class CallGateState
{
    public static bool HasAction(object subscriber) => Read(subscriber, "HasAction");

    public static bool HasFunction(object subscriber) => Read(subscriber, "HasFunction");

    // A missing property means "not available": the caller then uses the next voice engine.
    private static bool Read(object subscriber, string property)
        => subscriber.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public)
            ?.GetValue(subscriber) is true;
}
