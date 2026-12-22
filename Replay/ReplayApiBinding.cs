using System;
using System.Reflection;

namespace ElementChat.Replay;

// TUFReplay is optional and may load after this mod. Reflection is confined to first bind.
// In particular, no MethodInfo.Invoke or boxed arguments on the recording or status paths.
internal sealed class ReplayApiBinding
{
  public const string Id = "ElementChat";
  public readonly Func<string, object, bool> Register;
  public readonly Action<string> Unregister;
  public readonly Func<string, bool> Registered;
  public readonly Func<bool> Recording;
  public readonly Func<object, bool> AddEvent;

  private ReplayApiBinding(Type api)
  {
    Register = (Func<string, object, bool>)api.GetMethod("Register").CreateDelegate(typeof(Func<string, object, bool>));
    Unregister = (Action<string>)api.GetMethod("Unregister").CreateDelegate(typeof(Action<string>));
    Registered = (Func<string, bool>)api.GetMethod("IsRegistered").CreateDelegate(typeof(Func<string, bool>));
    Recording = (Func<bool>)api.GetProperty("IsRecording").GetGetMethod().CreateDelegate(typeof(Func<bool>));
    var store = api.GetMethod("GetEventStore").Invoke(null, new object[] { Id });
    AddEvent =
      (Func<object, bool>)store.GetType().GetMethod("AddEvent").CreateDelegate(typeof(Func<object, bool>), store);
  }

  public static ReplayApiBinding Resolve()
  {
    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
    {
      if (assembly.IsDynamic || assembly.GetName().Name != "TUFReplay")
        continue;
      var api = assembly.GetType("TUFReplay.ReplayApi", false);
      if (api?.GetField("ApiVersion")?.GetValue(null) is int version && version >= 2)
        return new ReplayApiBinding(api);
    }
    return null;
  }
}
