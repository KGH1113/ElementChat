using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Element.Presentation.Overlay.Mods;
using ElementChat;
using ElementChat.Tests;
using UnityEngine;

namespace Element.Editor
{
  public static partial class SettingsPreview
  {
    private static Assembly _chatReplayAssembly;

    private static void LoadReplayFixture()
    {
      var umm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("UNITY_MOD_MANAGER_DLL"));
      string path = Environment.GetEnvironmentVariable("ELEMENT_CHAT_REPLAY_DLL");
      if (!string.IsNullOrEmpty(path))
      {
        _chatReplayAssembly = Assembly.LoadFrom(path);
        ReplayFixture.SetLog(_chatReplayAssembly, Debug.Log);
      }
      CheckBuiltPlugin(umm);
    }

    // Also load the distributable binary against the player's real UMM and Kit.
    // The disposable Editor project has its own preferences and cannot overwrite game layouts.
    private static void CheckBuiltPlugin(Assembly umm)
    {
      var kit = Assembly.LoadFrom(Environment.GetEnvironmentVariable("ELEMENT_CHAT_KIT_DLL"));
      string folder = Environment.GetEnvironmentVariable("ELEMENT_CHAT_BIN");
      var plugin = Assembly.LoadFrom(Path.Combine(folder, "ElementChat.dll"));
      var infoType = umm.GetType("UnityModManagerNet.UnityModManager+ModInfo", true);
      var entryType = umm.GetType("UnityModManagerNet.UnityModManager+ModEntry", true);
      var info = Newtonsoft.Json.JsonConvert.DeserializeObject(
        File.ReadAllText(Path.Combine(folder, "Info.json")),
        infoType
      );
      object entry = Activator.CreateInstance(entryType, info, folder);
      var main = plugin.GetType("ElementChat.Main", true);
      var session = plugin.GetType("ElementChat.ChatSession", true);
      bool Registered() => (bool)session.GetProperty("ReplayAvailable").GetValue(null);
      Assert((bool)main.GetMethod("Load").Invoke(null, new[] { entry }), "UMM loads the built mod");
      try
      {
        Assert(Registered() == (_chatReplayAssembly != null), "Binary ReplayApi registration");
        Assert(
          !(bool)main.GetMethod("HasPlacedOverlay", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null),
          "Read an uninitialized installed kit safely"
        );
        var element = Activator.CreateInstance(plugin.GetType("ElementChat.ChatElement", true));
        var type = kit.GetType("ElementKit.OverlayElement", true);
        Assert(type.IsInstanceOfType(element), "Real Kit recognizes the built element");
        object Run(string method, params object[] args) =>
          type.GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(element, args);
        Run("RunShow", true, true);
        Assert(Run("RunBody") != null, "Real Kit builds the body");
        // The editing views require a live host. Check discovery here and mount
        // both using Element's full editor fixture in ChatScreen.
        bool Has(string method) =>
          (bool)
            type.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)
              .Invoke(null, new object[] { element.GetType() });
        Assert(Has("HasEditor") && Has("HasToolbar"), "Real Kit discovers the editor and toolbar");
        Run("RunPolls");
        Assert(((string)Run("RunSave")).Contains("FontSize"), "Settings serialize");
        var settingsProp = element
          .GetType()
          .BaseType.GetProperty("Settings", BindingFlags.NonPublic | BindingFlags.Instance);
        var settings = settingsProp.GetValue(element);
        T Setting<T>(string key)
        {
          var value = settingsProp.GetValue(element);
          return (T)value.GetType().GetField(key).GetValue(value);
        }
        string defaults = (string)Run("RunSave");
        Run("RunLoad", defaults);
        Assert(
          Setting<float>("Outline") > 0 && Setting<bool>("Badges") && !Setting<bool>("ShowBackground"),
          "New elements keep Outline across a real Kit copy"
        );
        Run("RunLoad", "{\"Width\":420,\"Rows\":4,\"ShowBackground\":true,\"FontSize\":18}");
        Assert(
          Setting<float>("Outline") == 0
            && !Setting<bool>("Badges")
            && !Setting<bool>("FadeTop")
            && Setting<int>("Rows") == 4
            && Setting<float>("Width") == 420
            && Setting<bool>("ShowBackground"),
          "Legacy placement keeps layout without gaining Outline"
        );
        Run("RunLoad", "");
        settings = settingsProp.GetValue(element);
        var presets = plugin.GetType("ElementChat.ChatPresets", true);
        presets
          .GetMethod("Light", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
          .Invoke(null, new[] { settings });
        string lightJson = (string)Run("RunSave");
        Run("RunLoad", lightJson);
        var copy = settingsProp.GetValue(element);
        var bg = copy.GetType().GetField("Background").GetValue(copy);
        Color color = bg is Color c ? c : (Color)bg.GetType().GetField("Color").GetValue(bg);
        Assert(
          color.r > .8f && color.g > .8f && color.b > .8f && color.a > .65f,
          "Light background survives serialization in actual DLL: " + color
        );
        Debug.Log("ELEMENT_CHAT_LIGHT_OK actual DLL restored bright background " + color);
        Run("RunLoad", "");
        var stream = Environment.GetEnvironmentVariable("ELEMENT_CHAT_UNITY_STREAM");
        if (!string.IsNullOrEmpty(stream))
        {
          var update = (Action)session.GetMethod("Update", Type.EmptyTypes).CreateDelegate(typeof(Action));
          var display = session.GetProperty("Display");
          Assert((bool)session.GetMethod("Connect").Invoke(null, new object[] { stream }), "Link-only connect");
          var wakes = session.GetProperty("Wakeups", BindingFlags.NonPublic | BindingFlags.Static);
          int count = 0;
          Array initial = null;
          long start = 0;
          bool refreshed = false;
          var timer = System.Diagnostics.Stopwatch.StartNew();
          while (timer.ElapsedMilliseconds < 45000)
          {
            update();
            var rows = (Array)display.GetValue(null);
            count = rows.Length;
            if (count > 0 && initial == null)
            {
              initial = rows;
              start = timer.ElapsedMilliseconds;
            }
            refreshed = count > 0 && rows != initial && (int)wakes.GetValue(null) > 0;
            if (refreshed || !(bool)session.GetProperty("Active").GetValue(null))
              break;
            Thread.Sleep(20);
          }
          Assert(count > 0 && count <= 10, "Unity online connection: " + session.GetProperty("Status").GetValue(null));
          Assert(refreshed, "Unity push refresh, wakeups " + wakes.GetValue(null));
          Debug.Log(
            "ELEMENT_CHAT_PUSH first snapshot to changed snapshot " + (timer.ElapsedMilliseconds - start) + " ms"
          );
          Run("RunShow", false, true);
          Run("RunPolls");
          session.GetMethod("Disconnect").Invoke(null, null);
          Assert(((Array)display.GetValue(null)).Length == 0, "Clear online messages");
          Debug.Log("ELEMENT_CHAT_ONLINE_OK built DLL received " + count + " rows on Unity Mono");
        }
      }
      finally
      {
        var unload = (Delegate)entryType.GetField("OnUnload").GetValue(entry);
        Assert((bool)unload.DynamicInvoke(entry) && !Registered(), "UMM unload releases the provider");
      }
      Debug.Log("ELEMENT_CHAT_BINARY_OK UMM load, Kit discovery and body, settings, optional ReplayApi and unload");
    }

    // The only substitute is the HTTP server. Both endpoints go through the production
    // request, decoding, moderation, dispatch, UI and replay paths.
    private sealed class StreamFixture : HttpMessageHandler
    {
      internal int Requests;
      internal string Payload;

      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
      {
        cancel.ThrowIfCancellationRequested();
        int index = Interlocked.Increment(ref Requests);
        string body = index == 1 ? WebFixture.Html : Payload;
        return Task.FromResult(
          new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
          }
        );
      }
    }

    private static void CheckLiveReplay(
      ModOverlayElement element,
      Camera camera,
      RenderTexture texture,
      Canvas[] canvases,
      string name
    )
    {
      bool korean = Korean(name);
      string message = korean ? "이 구간 진짜 좋다!" : "Love this section!";
      var http = new StreamFixture { Payload = WebFixture.Page(message) };
      Type Api(string key) => ReplayFixture.Api(_chatReplayAssembly, key);
      long timeUs = 0;
      object run = null;
      if (_chatReplayAssembly != null)
      {
        Assert(ChatSession.ReplayAvailable && ChatSession.Record, "Ready to capture the live chat");
        run = Api("Recording.RunStateCapture")
          .GetMethod("Begin")
          .Invoke(null, new object[] { "chat-preview", (Func<long>)(() => timeUs) });
      }
      void Paint()
      {
        for (int i = 0; i < 4; i++)
        {
          ChatSession.Update();
          element.Refresh(default, false);
          Settle();
        }
      }
      bool HasChat()
      {
        string[] words = Words(Body(element));
        bool Shows(string value) => words.Any(word => word.Contains(value));
        return Shows("Luna") && Shows(message) && Shows("₩5,000") && Shows("GG!") && !Shows("deleted");
      }
      timeUs = 500000;
      ChatSession.Begin("a_b-Cd12x3Z", () => new YouTubeApi(http));
      Assert(
        SpinWait.SpinUntil(
          () =>
          {
            ChatSession.Update();
            return ChatSession.Status == ConnectionState.Live && ChatSession.Display.Length == 2;
          },
          3000
        ),
        "Mock YouTube connection on Unity: " + ChatSession.Status
      );
      Paint();
      Assert(http.Requests == 2 && HasChat(), "Decoded YouTube messages reach Element's canvas");
      timeUs = 1200000;
      ChatSession.Disconnect();
      Paint();
      Assert(ChatSession.Display.Length == 0 && !HasChat(), "Disconnect clears in-game rows");
      if (run == null)
        return;
      object captured = run.GetType().GetMethod("Close").Invoke(run, null);
      object stored = ReplayFixture.Stored(_chatReplayAssembly, captured, 0, 2);
      var sessions = Api("Playback.ReplaySessions");
      var playback = sessions.GetMethod("Begin").Invoke(null, new[] { "chat-preview", null, stored });
      void Advance(long us, bool seek = false)
      {
        sessions.GetMethod("Clock").Invoke(null, new object[] { us * 10 });
        sessions
          .GetMethod(seek ? "SeekEvents" : "AdvanceEvents", new[] { typeof(long), typeof(long) })
          .Invoke(null, new object[] { us, us * 10 });
        Paint();
      }
      try
      {
        Advance(499999);
        Assert(ChatSession.Playing && !HasChat(), "No replay messages before the first event");
        Advance(500000);
        Assert(HasChat() && !ChatSession.Active, "Replay displays the same rows offline");
        SaveFrame(camera, texture, canvases, name + "-replay", false);
        Advance(1200000);
        Assert(!HasChat(), "Clear event in replay");
        Advance(600000, true);
        Assert(HasChat(), "Seek restores paid and regular messages");
        Assert(http.Requests == 2, "Replay made no HTTP request");
        Debug.Log("ELEMENT_CHAT_ROUNDTRIP " + name + " mock HTTP to Unity to installed TUFReplay to Unity");
      }
      finally
      {
        playback.GetType().GetMethod("End").Invoke(playback, null);
      }
      Paint();
      Assert(!ChatSession.Playing && !HasChat(), "End restores disconnected state");
    }
  }
}
