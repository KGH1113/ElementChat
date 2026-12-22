using System;
using System.Diagnostics;
using System.Linq;
using Element.Application.Input;
using Element.Application.Rendering;
using Element.Domain.KeyViewer;
using Element.Domain.Overlay.Values;
using Element.Presentation.Overlay.Canvas;
using Element.Presentation.Overlay.KeyViewer;
using Element.Presentation.Overlay.Mods;
using Element.Presentation.Overlay.Values;
using ElementChat.Chat;
using ElementChat.Session;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Element.Editor
{
  public static partial class SettingsPreview
  {
    private sealed class ChatVideoClock : IRenderVideo
    {
      public bool IsRendering => true;
      public int FramesPerSecond => 480;
    }

    // Drive the actual Element canvas and storage rules, a held note, keyboard
    // events and chat in the same loop. Build all synthetic inputs beforehand.
    private static void MeasureCombinedOverlay(OverlayCanvasHost host, ModOverlayElement chat)
    {
      var settings = KeyViewerFirstRun.Settings();
      host.ViewerSettings = () => settings;
      host.ViewerRainShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KeyViewerRain.shader");
      var viewer = (ViewerOverlayElement)
        host.Add(ViewerElementKind.NewSettings(settings.Find(KeyViewerFirstRun.HandTab)));
      host.SetVisible(true);
      host.SetLayoutPreview(false);
      host.Clock.Video = new ChatVideoClock();
      host.ApplyLayouts();
      Assert(
        viewer.Enabled && chat.Enabled && host.Storages.Count > 0,
        "Combined fixture includes the default rules, chat and viewer"
      );

      var publish = typeof(ChatSession).GetMethod(
        "Publish",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
      );
      var send = (Action<ChatLine[]>)publish.CreateDelegate(typeof(Action<ChatLine[]>), _session);
      var snapshots = new ChatLine[24][];
      var rows = Enumerable
        .Range(0, 30)
        .Select(i => new ChatLine { Name = "Tempo", Text = "같이 달려요 " + i })
        .ToArray();
      for (int i = 0; i < snapshots.Length; i++)
      {
        snapshots[i] = new ChatLine[6];
        Array.Copy(rows, i, snapshots[i], 0, 6);
      }
      int frame = 100;
      int index = 0;
      int combo = 0;
      var count = new System.Text.StringBuilder(16);
      void Draw()
      {
        _session.Tick();
        host.Tick(++frame);
        ElementUI.Runtime.Flush(1f / 480);
        Canvas.ForceUpdateCanvases();
      }
      void Step(int i, bool playing, bool messages)
      {
        if (playing && i % 24 == 0)
        {
          bool down = (i % 48) == 0;
          host.Keys.Accept(new OverlayKeyEvent("W", "W", down, host.Clock.Now));
          if (down)
          {
            combo++;
            host.Values.Set(OverlayValueId.Combo, count.Clear().AppendInt(combo), combo);
          }
        }
        if (messages && i % 96 == 0)
          send(snapshots[index++ % snapshots.Length]);
        Draw();
      }
      void Work(bool playing, bool messages)
      {
        for (int i = 0; i < 480; i++)
          Step(i, playing, messages);
      }
      void Measure(bool playing, bool messages)
      {
        Work(playing, messages);
        long allocations = AllocationCount(() => Work(playing, messages));
        long start = Stopwatch.GetTimestamp();
        Work(playing, messages);
        double us = (Stopwatch.GetTimestamp() - start) * (1e6 / Stopwatch.Frequency / 480);
        Debug.Log(
          $"ELEMENT_CHAT_COMBINED targets={host.LayoutTargets.Count} rules={host.Storages.Count} playing={playing} newChat={messages} {allocations} allocations / 480 frames, {us:F2} us/frame"
        );
        // Ten key presses + combo updates and five received messages.
        // An idle screen must remain free of GC.Alloc calls.
        int budget = (playing ? 10 * 4 : 0) + (messages ? 5 * 4 : 0);
        Assert(allocations >= 0 && allocations <= budget, "Combined overlay allocation budget exceeded");
      }

      ElementUI.Runtime.CheckPlacement = false;
      try
      {
        send(snapshots[index++]);
        Draw();
        host.Keys.Accept(new OverlayKeyEvent("TAB", "TAB", true, host.Clock.Now));
        // Let the initial KPS sample and its bounce settle.
        Work(false, false);
        Work(false, false);
        Measure(false, false);
        var notes = viewer.Rect.GetComponentInChildren<KeyViewerNotesGraphic>();
        Assert(
          notes != null && notes.Drawn > 0 && Words(Body(chat)).Any(t => t.Contains("같이 달려요")),
          "Held note and actual chat simultaneously visible"
        );
        Measure(true, false);
        Measure(true, true);
        Assert(Words(Body(chat)).Any(t => t.Contains(rows[index + 4].Text)), "Latest chat after the mixed workload");
        if (
          int.TryParse(Environment.GetEnvironmentVariable("ELEMENT_CHAT_STRESS_SECONDS"), out int seconds)
          && seconds > 0
        )
        {
          StressCombined(chat, Step, Math.Min(3600, seconds));
          var latest = snapshots[(index - 1) % snapshots.Length][5];
          Assert(Words(Body(chat)).Any(t => t.Contains(latest.Text)), "Chat continues after extended playback");
        }
      }
      finally
      {
        host.Keys.ReleaseAll(host.Clock.Now);
        host.Clock.Video = null;
        _session.Disconnect();
        ElementUI.Runtime.CheckPlacement = true;
      }
    }

    // Optional, accelerated playback. Alternate identical one-second input
    // sequences so the two distributions see the same rendering conditions.
    // Keep a fixed histogram and no per-frame log or allocation in the probe.
    private static void StressCombined(ModOverlayElement chat, Action<int, bool, bool> step, int seconds)
    {
      const int range = 20000;
      var bins = new[] { new int[range], new int[range], new int[range], new int[range] };
      var totals = new long[4];
      var maxima = new long[4];
      var labels = Body(chat).GetComponentsInChildren<TMPro.TMP_Text>(true);
      var frequency = Stopwatch.Frequency;
      long before = GC.GetTotalMemory(true);
      int collections = GC.CollectionCount(0);
      for (int second = 0; second < seconds * 2; second++)
      {
        bool show = (second & 1) == 1;
        for (int i = 0; i < 480; i++)
        {
          // Separate the exact matching press + combo frames. Comparing
          // a new message plus a hit to an idle frame would count the hit twice.
          int group = (show ? 2 : 0) + (i % 96 == 0 ? 1 : 0);
          long start = Stopwatch.GetTimestamp();
          step(i, true, show);
          long ticks = Stopwatch.GetTimestamp() - start;
          int slot = (int)Math.Min(range - 1, ticks * 1000000L / frequency);
          bins[group][slot]++;
          totals[group] += ticks;
          maxima[group] = Math.Max(maxima[group], ticks);
        }
      }
      int collected = GC.CollectionCount(0) - collections;
      long after = GC.GetTotalMemory(true);
      var remaining = Body(chat).GetComponentsInChildren<TMPro.TMP_Text>(true);
      Assert(
        labels.Length == remaining.Length && labels.All(remaining.Contains),
        "Existing row views survive the entire workload"
      );
      Debug.Log(
        $"ELEMENT_CHAT_STRESS {seconds * 960} frames, {labels.Length} labels retained, heap {before / 1024}/{after / 1024} KiB, {collected} collections"
      );
      double controlUs = (totals[0] + totals[1]) * 1e6 / frequency / (seconds * 480);
      double withUs = (totals[2] + totals[3]) * 1e6 / frequency / (seconds * 480);
      Debug.Log(
        $"ELEMENT_CHAT_STRESS input only {controlUs:F2} us/frame, with 5 messages/s {withUs:F2} us/frame, difference {withUs - controlUs:F2} us/frame"
      );
      var names = new[] { "control-between", "control-hit", "chat-between", "chat-hit" };
      foreach (int group in new[] { 0, 1, 2, 3 })
      {
        int size = bins[group].Sum();
        int Quantile(double q)
        {
          long left = (long)Math.Ceiling(size * q);
          for (int i = 0; i < range; i++)
            if ((left -= bins[group][i]) <= 0)
              return i;
          return range;
        }
        string name = names[group];
        Debug.Log(
          $"ELEMENT_CHAT_STRESS {name} n={size}, mean {totals[group] * 1e6 / frequency / size:F2} us, p50 {Quantile(.5)} us, p95 {Quantile(.95)} us, p99 {Quantile(.99)} us, max {maxima[group] * 1e6 / frequency:F0} us"
        );
      }
    }
  }
}
