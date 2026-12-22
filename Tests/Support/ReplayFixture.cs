using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace ElementChat.Tests.Support
{
  // Run the installed TUFReplay binary in memory. Only tests use the internal recording
  // boundaries. Production registers a provider through the public ReplayApi.
  internal static class ReplayFixture
  {
    public static Type Api(Assembly assembly, string name) => assembly.GetType("TUFReplay.ModApi." + name, true);

    public static void SetLog(Assembly assembly, Action<string> log) =>
      Api(assembly, "Diagnostics.ModApiLog")
        .GetField("Sink", BindingFlags.NonPublic | BindingFlags.Static)
        .SetValue(null, log);

    // Cross the same JSON boundary as storage without opening or writing the player's database.
    public static object Stored(Assembly assembly, object captured, int stateCount, int eventCount)
    {
      Array Rows(string field, string type)
      {
        var rows = ((IEnumerable)captured.GetType().GetField(field).GetValue(captured)).Cast<object>().ToArray();
        Type to = Api(assembly, "Models." + type);
        var result = Array.CreateInstance(to, rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
          object copy = Activator.CreateInstance(to);
          foreach (var member in to.GetFields(BindingFlags.Public | BindingFlags.Instance))
            member.SetValue(copy, rows[i].GetType().GetField(member.Name).GetValue(rows[i]));
          string json = (string)to.GetField("ValueJson").GetValue(copy);
          foreach (string forbidden in new[] { "private", "hidden", "ArrivedMs", "AIza", "channelId", "viewer-id" })
            if (json.Contains(forbidden))
              throw new InvalidOperationException("Unexpected field or private data in replay");
          result.SetValue(copy, i);
        }
        return result;
      }
      var states = Rows("States", "StoredRunState");
      var events = Rows("Events", "StoredRunEvent");
      if (states.Length != stateCount || events.Length != eventCount)
        throw new InvalidOperationException(
          $"Unexpected replay rows: {states.Length} start states, {events.Length} events"
        );
      return Activator.CreateInstance(Api(assembly, "Models.StoredRunStates"), states, events);
    }
  }
}
