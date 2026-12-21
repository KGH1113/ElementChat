using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Element.Application.Mods;
using Element.Application.Settings;
using Element.Configuration;
using Element.Infrastructure.Storage;
using Element.Presentation.Overlay.Canvas;
using Element.Presentation.Overlay.Fonts;
using Element.Presentation.Overlay.Mods;
using Element.Presentation.OverlayEditor;
using Element.Presentation.OverlayEditor.Kinds;
using Element.Presentation.OverlayEditor.ModEditor;
using Element.Presentation.OverlayEditor.Parts.EditorFrame;
using Element.Presentation.Ui.Popovers;
using Element.Presentation.Ui.Theme;
using ElementChat;
using ElementUI;
using ElementUI.Ugui;
using TMPro;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Color = UnityEngine.Color;

namespace Element.Editor
{
  [Serializable]
  public sealed class ConnectionProbeSettings
  {
    public int Marker;
  }

  // Exercise the connection controls even when they live behind another editor tab.
  [ElementKit.Element("connection-probe", "연결", "Connection")]
  public sealed class ConnectionProbe : ElementKit.OverlayElement<ConnectionProbeSettings>
  {
    protected override ElementUI.View Body(ElementKit.ElementContext<ConnectionProbeSettings> e) =>
      ElementUI.UI.Text("YouTube");

    protected override ElementUI.View Editor(ElementKit.EditorViewModel<ConnectionProbeSettings> vm) =>
      ElementKit.EditorParts.StandardEditor(ConnectionPanel.Body(vm));
  }

  // Reuses Element's own settings/editor test harness in a disposable project.
  public static partial class SettingsPreview
  {
    public static void RenderChat()
    {
      _output = Environment.GetEnvironmentVariable("ELEMENT_CHAT_PREVIEW");
      _fonts = Path.Combine(_output, "Fonts");
      Directory.CreateDirectory(_fonts);
      PrepareImages();
      ElementUI.Runtime.CheckPlacement = true;
      ElementUI.Runtime.ErrorReported += RecordUiError;
      LoadReplayFixture();
      ChatSession.Start(Debug.LogWarning);
      try
      {
        ChatScreen(SystemLanguage.Korean, "source-ko", true);
        ChatScreen(SystemLanguage.English, "source-en", true);
        ChatScreen(SystemLanguage.Korean, "chat-ko");
        ChatScreen(SystemLanguage.English, "chat-en");
        ChatSession.Stop();
        ChatSession.Start(Debug.LogWarning);
        ChatScreen(SystemLanguage.Korean, "chat-ko-1080", height: 1080);
        ChatScreen(SystemLanguage.English, "chat-en-720", height: 720);
        Assert(_uiErrors.Count == 0, "ElementUI: " + string.Join(" | ", _uiErrors.Select(error => error.ToString())));
        Debug.Log("ELEMENT_CHAT_PREVIEW_OK " + _checks + " checks");
      }
      finally
      {
        ChatSession.Stop();
        ElementUI.Runtime.ErrorReported -= RecordUiError;
        ElementUI.Runtime.CheckPlacement = false;
      }
    }

    // GC.GetAllocatedBytesForCurrentThread returns zero even for known allocations on
    // some Unity versions. Count GC.Alloc markers and calibrate against known arrays.
    private static long AllocationCount(Action action)
    {
      const int capacity = 64000;
      using var recorder = ProfilerRecorder.StartNew(
        ProfilerCategory.Memory,
        "GC.Alloc",
        capacity,
        ProfilerRecorderOptions.CollectOnlyOnCurrentThread
      );
      action();
      recorder.Stop();
      if (!recorder.Valid || recorder.Count >= capacity)
        return -1;
      long total = 0;
      for (int i = 0; i < recorder.Count; i++)
        total += recorder.GetSample(i).Count;
      return total;
    }

    private static void ShowLiveChat(
      ModOverlayElement element,
      Camera camera,
      RenderTexture texture,
      Canvas[] canvases,
      string name
    )
    {
      var publish = typeof(ChatSession).GetMethod(
        "Publish",
        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic
      );
      void Frame()
      {
        ChatSession.Update();
        element.Refresh(default, false);
      }
      void Feed(params ChatLine[] lines)
      {
        publish.Invoke(null, new object[] { lines });
        for (int i = 0; i < 4; i++)
        {
          Frame();
          Settle();
        }
      }
      Feed();
      var size = Body(element).sizeDelta;
      bool ko = Korean(name);
      var line = new ChatLine { Name = "Lumi", Text = ko ? "이번엔 클리어!" : "This is the run!" };
      Feed(line);
      Assert(Words(Body(element)).Any(t => t.Contains(ko ? "이번엔" : "This is")), "Actual live row visible");
      var batch = new[]
      {
        new ChatLine { Name = "aster", Text = ko ? "오늘 선곡 좋다" : "Love the music today" },
        new ChatLine
        {
          Name = "Milo",
          Text = ko ? "여기부터 집중!" : "Focus time!",
          Role = ChatLine.Moderator,
        },
        new ChatLine
        {
          Name = "준",
          Text = ko
            ? "이 구간 진짜 많이 연습했는데 드디어 넘겼네요"
            : "What a clean transition through that last section!",
        },
        new ChatLine
        {
          Name = "sol",
          Text = ko ? "잘한다" : "So clean",
          Role = ChatLine.Member,
        },
        new ChatLine
        {
          Name = "taro",
          Text = ko ? "끝까지 가자" : "You got this",
          Amount = ko ? "₩5,000" : "$5",
          Role = ChatLine.Paid,
        },
        line,
      };
      var longPaid = Enumerable
        .Range(0, 6)
        .Select(i => new ChatLine
        {
          Name = "Viewer" + i,
          Role = ChatLine.Paid,
          Amount = ko ? "₩25,000" : "$20",
          Text = new string(ko ? '한' : 'W', 180),
        })
        .ToArray();
      Feed(longPaid);
      var tall = Body(element).sizeDelta;
      Assert((tall - size).sqrMagnitude < 1, "Paid backgrounds must fit without moving the element");
      Debug.Log($"ELEMENT_CHAT_BOUNDS {name} empty={size} paid={tall} drawn={element.Bounds}");
      Feed(batch);
      Assert(Mathf.Abs(Body(element).sizeDelta.x - size.x) < 1f, "Chat keeps its width");
      Rect bounds = element.Bounds;
      element.SetBounds(new Rect(16, Screen.height - bounds.height - 16, bounds.width, bounds.height));
      SaveFrame(camera, texture, canvases, name + "-game", false);
      for (int i = 0; i < 250; i++)
        Frame();
      long baseline = AllocationCount(() => { });
      long calibration = AllocationCount(() =>
      {
        for (int i = 0; i < 32; i++)
          GC.KeepAlive(new byte[4096]);
      });
      Debug.Log($"ELEMENT_CHAT_ALLOCATION_PROBE empty={baseline} allocated={calibration} expected=32");
      Assert(baseline == 0 && calibration == 32, "GC.Alloc recorder failed calibration");
      const int frames = 10000;
      long started = System.Diagnostics.Stopwatch.GetTimestamp();
      for (int i = 0; i < frames; i++)
        Frame();
      double micros =
        (System.Diagnostics.Stopwatch.GetTimestamp() - started)
        * (1e6 / System.Diagnostics.Stopwatch.Frequency / frames);
      long count = AllocationCount(() =>
      {
        for (int i = 0; i < frames; i++)
          Frame();
      });
      Assert(count == 0, "Steady game thread must not allocate");
      Debug.Log($"ELEMENT_CHAT_UPDATE {name} {frames} steady frames, {count} allocation calls, {micros:F2} us/frame");
      // A realistic steady stream appends one message and reuses five rows.
      // Measure a complete UI pass as well as the separate recording test in .NET.
      var deliver = (Action<ChatLine[]>)publish.CreateDelegate(typeof(Action<ChatLine[]>));
      var snapshots = new ChatLine[72][];
      var page = batch;
      for (int i = 0; i < snapshots.Length; i++)
      {
        var next = snapshots[i] = new ChatLine[6];
        Array.Copy(page, 1, next, 0, 5);
        next[5] = new ChatLine { Name = "viewer" + (i % 10), Text = (ko ? "오늘 선곡 좋아요 " : "Great music ") + i };
        page = next;
      }
      ElementUI.Runtime.CheckPlacement = false;
      try
      {
        void Draw()
        {
          Frame();
          ElementUI.Runtime.Flush(.016f);
          Canvas.ForceUpdateCanvases();
        }
        for (int i = 0; i < 12; i++)
        {
          deliver(snapshots[i]);
          Draw();
        }
        void Measure(bool changed)
        {
          long time = System.Diagnostics.Stopwatch.GetTimestamp();
          for (int i = 12; i < snapshots.Length; i++)
          {
            if (changed)
              deliver(snapshots[i]);
            Draw();
          }
          double us =
            (System.Diagnostics.Stopwatch.GetTimestamp() - time) * (1e6 / System.Diagnostics.Stopwatch.Frequency / 60);
          long allocated = AllocationCount(() =>
          {
            for (int i = 12; i < snapshots.Length; i++)
            {
              if (changed)
                deliver(snapshots[i]);
              Draw();
            }
          });
          // Allow four allocations for a new row plus the five rows that
          // differ when we rewind the fixture to its first page.
          long limit = changed ? (60 + 5) * 4 : 0;
          Assert(allocated >= 0 && allocated <= limit, "Chat rendering allocation budget exceeded");
          Debug.Log(
            $"ELEMENT_CHAT_CANVAS {name} changed={changed} {allocated} allocations in 60 passes, {us:F2} us/pass"
          );
        }
        Measure(false);
        Measure(true);
        Assert(Words(Body(element)).Any(text => text.EndsWith("71")), "Latest message after 72 updates");
        // The worker coalesces even a 200-message network page into 10 rows.
        // Exercise replacing the whole window, including the six visible rows.
        for (int i = 0; i < snapshots.Length; i++)
        {
          var burst = snapshots[i] = new ChatLine[ChatLine.Capacity];
          for (int row = 0; row < burst.Length; row++)
            burst[row] = new ChatLine { Name = "burst" + i + row, Text = (ko ? "한 번 더 " : "One more ") + i + row };
        }
        for (int i = 0; i < 12; i++)
        {
          deliver(snapshots[i]);
          Draw();
        }
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        for (int i = 12; i < snapshots.Length; i++)
        {
          deliver(snapshots[i]);
          Draw();
        }
        double burstUs =
          (System.Diagnostics.Stopwatch.GetTimestamp() - start) * (1e6 / System.Diagnostics.Stopwatch.Frequency / 60);
        long burstCalls = AllocationCount(() =>
        {
          for (int i = 12; i < snapshots.Length; i++)
          {
            deliver(snapshots[i]);
            Draw();
          }
        });
        Assert(burstCalls >= 0 && burstCalls <= 60 * (6 + 4), "Full-window rendering allocation budget exceeded");
        var burstWords = Words(Body(element));
        Assert(
          Enumerable.Range(4, 6).All(row => burstWords.Any(t => t.Contains("burst71" + row)))
            && Enumerable.Range(0, 4).All(row => !burstWords.Any(t => t.Contains("burst71" + row))),
          "Bursts show only the newest six"
        );
        Debug.Log(
          $"ELEMENT_CHAT_BURST {name} six visible rows replaced, {burstCalls} allocations in 60 passes, {burstUs:F2} us/pass"
        );
      }
      finally
      {
        ElementUI.Runtime.CheckPlacement = true;
      }
      Feed();
      Assert(!Words(Body(element)).Any(t => t.Contains("Lumi")), "Disconnect clears author");
    }

    private static void CheckOutline(Transform parent, OverlayFonts fonts)
    {
      var width = new ElementUI.State<float>(5);
      var ink = new ElementUI.State<ElementKit.Paint>(ElementKit.Paint.Solid(Color.black));
      var foreground = new ElementUI.State<ElementUI.UiColor>(Color.white);
      ElementUI.View Row() =>
        ElementKit.Painting.TextOutline(
          ElementUI.UI.Text("Sample 한글").Foreground(() => foreground.Value),
          () => ink.Value,
          () => width.Value
        );
      using var panel = new ModBodyPanel(parent, "Outline test", fonts);
      var error = panel.Show(() => ElementUI.UI.VStack(Row(), Row()));
      if (error != null)
        throw error;
      Settle();
      var labels = panel.Root.GetComponentsInChildren<TMP_Text>(true);
      Assert(labels.Length == 2, "Outline does not duplicate text");
      Material first = labels[0].fontSharedMaterial;
      Assert(
        first != null && first != fonts.DefaultMaterial && first == labels[1].fontSharedMaterial,
        "Shared edge material"
      );
      float thickness = first.GetFloat(ShaderUtilities.ID_UnderlayDilate);
      Assert(thickness > .9f && thickness < 1f, "A strong edge leaves SDF headroom");
      if (first.HasProperty("_Sharpness"))
        Assert(first.GetFloat("_Sharpness") >= .34f, "Strong outlines stay readable on a light scene");
      foreground.Value = Color.yellow;
      Settle();
      Assert(labels[0].fontSharedMaterial == first, "Foreground changes retain outline");
      ink.Value = ElementKit.Paint.Solid(Color.red);
      Settle();
      var second = labels[1].fontSharedMaterial;
      Assert(
        first == null && second != null && second == labels[0].fontSharedMaterial,
        "Last label releases old material"
      );
      Assert(second.GetColor(ShaderUtilities.ID_UnderlayColor).r > .9f, "Edge color updates");
      width.Value = 0;
      Settle();
      Assert(
        second == null && labels[0].fontSharedMaterial == fonts.DefaultMaterial,
        "Zero width restores original font"
      );
      // Repeated picker drags and pooled views must release both the last
      // temporary color and the component's old subscription on disable.
      width.Value = 5;
      Settle();
      var current = labels[0].fontSharedMaterial;
      for (int i = 0; i < 48; i++)
      {
        labels[0].gameObject.SetActive(false);
        Assert(current != null && current == labels[1].fontSharedMaterial, "Another label still owns the edge");
        ink.Value = ElementKit.Paint.Solid(new Color(.2f, i / 48f, .7f, 1f));
        Settle();
        Assert(current == null, "Inactive labels cannot retain an old outline");
        current = labels[1].fontSharedMaterial;
        labels[0].gameObject.SetActive(true);
        Settle();
        Assert(current != null && labels[0].fontSharedMaterial == current, "Re-enabled label shares current outline");
      }
      panel.Root.gameObject.SetActive(false);
      Assert(current == null, "Closing all labels releases the last outline");
      panel.Root.gameObject.SetActive(true);
      Settle();
      Assert(
        labels[0].fontSharedMaterial != fonts.DefaultMaterial
          && labels[0].fontSharedMaterial == labels[1].fontSharedMaterial,
        "Reopened labels restore the selected edge"
      );
      Debug.Log(
        "ELEMENT_CHAT_OUTLINE_OK two labels share and release one shader material across 48 color changes and view reuse"
      );
    }

    private static void ChatScreen(SystemLanguage language, string name, bool probe = false, int height = 0)
    {
      RDString.language = language;
      TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/MAPLESTORY_OTF_BOLD SDF.asset");
      var settings = new ElementSettings { ReduceUiMotion = true };
      SettingsMigrator.Migrate(settings);
      UiTheme.SetHighlight(settings.HighlightColor);
      var host = new OverlayCanvasHost();
      var catalog = new OverlayFontCatalog(
        _fonts,
        new PreviewFontPicker(VerdanaFile),
        Debug.LogWarning,
        (action, exception) => Debug.LogException(exception)
      );
      var localFonts = new OverlayFonts(font, font.material, catalog, catalog);
      host.SetFonts(localFonts);
      UseImages(host);
      host.ConfigureLayouts(settings.OverlayLayouts, settings.OverlayStorages);
      var editor = new OverlayEditorScreen(host, font, _ => { }, settings);
      var eventsRoot = new GameObject("Fixture events", typeof(EventSystem));
      Call(eventsRoot.GetComponent<EventSystem>(), "OnEnable");
      editor.Open();
      GameObject root = Session(editor).Root;
      root.SetActive(true);
      var cameraRoot = new GameObject("Chat preview camera", typeof(Camera));
      Camera camera = cameraRoot.GetComponent<Camera>();
      camera.orthographic = true;
      camera.clearFlags = CameraClearFlags.SolidColor;
      camera.backgroundColor = new Color(.04f, .05f, .07f);
      var texture =
        height == 0
          ? new RenderTexture(Screen.width, Screen.height, 24)
          : new RenderTexture(height * 16 / 9, height, 24);
      ChatViewport.Size = new Vector2Int(texture.width, texture.height);
      camera.targetTexture = texture;
      var canvases = new[] { host.Root.GetComponent<Canvas>(), root.GetComponent<Canvas>() };
      _refresh = () =>
      {
        Call(editor, "UpdateFrames");
        Settle();
      };
      editor.Resize(texture.width, texture.height);
      Canvas.ForceUpdateCanvases();
      var mods = new PreviewModAssemblies();
      var warnings = new List<string>();
      mods.Add(
        new ModAssembly("ElementChat", (probe ? typeof(ConnectionProbe) : typeof(ChatSession)).Assembly, () => true)
      );
      host.ModElements = new ModElements(mods, warnings.Add);
      try
      {
        if (name == "source-ko")
          CheckOutline(root.transform, localFonts);
        Call(editor, "ToggleAddMenu");
        Settle();
        var rows = Rows(AddMenu(editor));
        Assert(rows.Length == 4, "ElementKit registration: " + string.Join(" | ", warnings));
        Press(rows[3]);
        var list = Field<ListMenu>(Kind<ModKind>(editor), "_menu").Root;
        string key = probe ? "connection-probe" : "youtube-chat";
        Press(Rows(list).Single(row => row.name == "Add ElementChat/" + key));
        var element = host.LayoutTargets.OfType<ModOverlayElement>().Last();
        var screen = (ModEditorScreen)Kind<ModKind>(editor).Editor;
        Settle();
        Assert(
          screen.IsOpen && screen.Column != null && element.Drawn,
          "Chat editor mounted: " + string.Join(" | ", warnings) + string.Join(" | ", _uiErrors)
        );
        Call(screen, "ApplyPending");
        Settle();
        Call(screen, "FitVariants");
        SettlePreview(screen);
        var workspace = Field<EditorFramePanel>(screen, "_frame").Root;
        Pressable[] Buttons() => workspace.GetComponentsInChildren<Pressable>(false);
        Pressable ButtonWith(string label) =>
          Buttons().First(button => button.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t => t.text == label));
        void Apply()
        {
          // Mirror ModEditorScreen's render work, without invoking the game's
          // legacy keyboard API in this Input-System-only test project.
          Call(screen, "ApplyPending");
          Field<ElementKit.IEditorPolls>(screen, "_screenPolls").RunPolls();
          float scale = Field<EditorFramePanel>(screen, "_frame").Scale;
          Field<ModPreview>(screen, "_preview").Tick(scale);
          foreach (var variant in Field<System.Collections.IList>(screen, "_variants"))
            ((ModPreview)variant.GetType().GetField("Preview").GetValue(variant))?.Tick(scale);
          Call(screen, "FitVariants");
          Settle();
          SettlePreview(screen);
        }
        if (height != 0)
        {
          foreach (Canvas canvas in canvases)
          {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
          }
          canvases[0].planeDistance = 2;
          Settle();
          SettlePreview(screen);
          Call(screen, "FitVariants");
          Settle();
          var frame = Field<EditorFramePanel>(screen, "_frame");
          Assert(frame.ViewWidth == texture.width && frame.ViewHeight == height, "Native editor viewport");
          SaveFrame(camera, texture, texture.width, texture.height, name + "-editor");
          Assert(Words(PreviewBody(screen)).Any(word => word.Contains("RhythmFox")), "Widescreen preview at " + height);
          Assert(Field<System.Collections.IList>(screen, "_variants").Count == 6, "Widescreen mirror and five presets");
          CheckChannelEditor(
            workspace,
            Apply,
            label => Press(ButtonWith(label)),
            state => SaveFrame(camera, texture, texture.width, texture.height, name + "-" + state),
            Korean(name)
          );
          screen.Close(false, true);
          return;
        }
        SaveFrame(camera, texture, canvases, name + "-editor");
        if (probe)
        {
          CheckModColumn(screen, screen.Column, "Connection");
          CheckVisibleRows(screen, "Connection");
          var controls = Words(screen.Column.Root);
          Assert(
            controls.Contains(L("붙여넣기", "Paste")) && !controls.Any(x => x.Contains("API")),
            "Link-only connection"
          );
          screen.Close(false, true);
          return;
        }
        Assert(Words(PreviewBody(screen)).Length >= 3, "Sample messages visible in editor");
        Assert(Field<System.Collections.IList>(screen, "_variants").Count == 6, "Mirror and five preset previews");
        string Working() => Field<string>(screen, "_working");
        Pressable PlaySample()
        {
          Rect live = ScreenRectOf((RectTransform)ButtonWith(L("실시간", "Live")).transform);
          return Buttons()
            .Where(button => button.GetComponentsInChildren<TextMeshProUGUI>(false).Length == 0)
            .Select(button => (button, box: ScreenRectOf((RectTransform)button.transform)))
            .Where(p => p.box.xMin >= live.xMax - 1 && Mathf.Abs(p.box.center.y - live.center.y) < 3)
            .OrderBy(p => p.box.xMin)
            .First()
            .button;
        }
        Assert(
          ButtonWith(L("붙여넣기", "Paste")) != null && ButtonWith(L("연결", "Connect")) != null,
          "Source controls appear above the two previews"
        );
        CheckVisibleRows(screen, "Layout");
        void Tab(string label, string file)
        {
          Press(
            screen
              .Column.Root.GetComponentsInChildren<Pressable>(false)
              .First(button => button.name == "Option " + label)
          );
          Apply();
          Call(screen, "ApplyPending");
          Settle();
          Call(screen, "FitVariants");
          SettlePreview(screen);
          CheckVisibleRows(screen, label);
          SaveFrame(camera, texture, canvases, name + "-" + file);
        }
        CheckChannelEditor(
          workspace,
          Apply,
          label => Press(ButtonWith(label)),
          state => SaveFrame(camera, texture, canvases, name + "-" + state),
          Korean(name)
        );
        if (ChatSession.ReplayAvailable)
        {
          Press(ButtonWith(L("이름·채팅을 리플레이에 저장", "Save names and chat in replays")));
          Apply();
          Assert(!ChatSession.Record, "Opt out before connecting");
          Press(ButtonWith(L("이름·채팅을 리플레이에 저장", "Save names and chat in replays")));
          Apply();
          Assert(ChatSession.Record, "Re-enable recording");
        }
        Press(PlaySample());
        Apply();
        Assert(
          Words(PreviewBody(screen)).Any(word => word.Contains(ChatSamples.For(Korean(name))[0].Name))
            && !Words(PreviewBody(screen)).Any(word => word.Contains("RhythmFox")),
          "The first sample appears alone"
        );
        // Element saves a fresh placement's defaults as JSON on its first button press.
        Assert(
          (Working().Length == 0 || Working() == JsonUtility.ToJson(new ChatSettings()))
            && ChatSession.Display.Length == 0,
          "Sample only affects preview: " + Working()
        );
        Press(PlaySample());
        Apply();
        Assert(
          Words(PreviewBody(screen)).Any(word => word.Contains("RhythmFox")),
          "Stopping the sample restores the full preview"
        );
        var original = Working();
        Press(ButtonWith(L("밝게", "Light")));
        Apply();
        var bright = JsonUtility.FromJson<ChatSettings>(Working());
        Assert(
          Working() != original
            && bright.ShowBackground
            && bright.Background.Color.r > .9f
            && bright.Background.Color.a > .8f
            && bright.TextColor.r < .25f,
          "Light appearance applies"
        );
        SaveFrame(camera, texture, canvases, name + "-light");
        Call(screen, "Undo");
        Apply();
        Assert(Working() == original, "Preset is one undo step");
        Press(ButtonWith(L("목록", "List")));
        Apply();
        Assert(Working().Contains("\"Fill\":true"), "List fills rows");
        Press(ButtonWith(L("글자만", "Text only")));
        Apply();
        Assert(Working().Contains("\"ShowBackground\":false"), "Text preset hides backgrounds");
        Press(ButtonWith(L("기본값으로 되돌리기", "Reset to defaults")));
        Apply();
        Assert(Working() == JsonUtility.ToJson(new ChatSettings()), "Restore default settings: " + Working());
        Call(screen, "Undo");
        Apply();
        Assert(Working().Contains("\"ShowBackground\":false"), "Reset is one undo step");
        Call(screen, "Redo");
        Apply();
        Assert(Working() == JsonUtility.ToJson(new ChatSettings()), "Redo reset");
        Tab(L("배치", "Layout"), "layout");
        Press(ButtonWith(L("윗줄 흐리게", "Fade the top")));
        Apply();
        Assert(Working().Contains("\"FadeTop\":false"), "Top row fading toggles");
        Call(screen, "Undo");
        Apply();
        Tab(L("이름", "Names"), "names");
        Press(ButtonWith(L("이름 보이기", "Show names")));
        Apply();
        Assert(!Words(PreviewBody(screen)).Any(word => word.Contains("RhythmFox")), "Hide name reaches preview");
        Call(screen, "Undo");
        Apply();
        Assert(Words(PreviewBody(screen)).Any(word => word.Contains("RhythmFox")), "Undo returns name to preview");
        Press(ButtonWith(L("역할마다 다른 이름 색", "Color names by role")));
        Apply();
        Assert(Working().Contains("\"RoleColors\":false"), "Names can share a color");
        Call(screen, "Undo");
        Apply();
        Tab(L("배경", "Bubble"), "bubble");
        Press(ButtonWith(L("말풍선 보이기", "Show bubbles")));
        Apply();
        Assert(Working().Contains("\"ShowBackground\":true"), "Show bubbles");
        Press(ButtonWith(L("너비 채우기", "Fill the width")));
        Apply();
        Assert(Working().Contains("\"Fill\":true"), "Fill width");
        Call(screen, "Undo");
        Apply();
        Call(screen, "Undo");
        Apply();
        Tab(L("글자", "Text"), "text");
        Assert(
          Field<System.Collections.IList>(screen, "_variants").Count == 6,
          "All five preset previews and the mirror remain after changing tabs"
        );
        Assert(Working() == JsonUtility.ToJson(new ChatSettings()), "Visiting tabs keeps appearance");
        foreach (var fontSize in new[] { 14, 40 })
        {
          ByName<SliderDrag>(screen.Column.Root, "Slider " + L("크기", "Size")).Moved(fontSize == 14 ? 0 : 1, true);
          Apply();
          Assert(JsonUtility.FromJson<ChatSettings>(Working()).FontSize == fontSize, "Text size " + fontSize);
          Call(screen, "FitVariants");
          SettlePreview(screen);
          SaveFrame(camera, texture, canvases, name + "-presets-" + fontSize);
          var cards = workspace
            .GetComponentsInChildren<TextMeshProUGUI>(false)
            .Where(t => t.text.Contains(L("카에데", "Kaede")))
            .ToArray();
          Assert(
            cards.Length >= 5 && cards.Count(t => !t.isTextTruncated) >= 5,
            "Five readable thumbnails at " + fontSize + ", matches " + cards.Length
          );
          Call(screen, "Undo");
          Apply();
          Assert(Working() == JsonUtility.ToJson(new ChatSettings()), "Undo size " + fontSize);
        }
        screen.Close(true, true);
        Settle();
        Select(editor, IndexOf(editor, element));
        SaveFrame(camera, texture, canvases, name + "-placed");
        Assert(ElementBar(editor).Visible && ElementBar(editor).Model.Target == element, "Chat toolbar");
        Assert(Words(Body(element)).Length >= 3, "Sample messages visible while placing");
        Assert(ToolbarModel(editor).CommitScale("75"), "Scale to 75 percent");
        Call(editor, "UpdateFrames");
        Settle();
        Call(editor, "Undo");
        Call(editor, "UpdateFrames");
        Settle();
        Assert(Mathf.Abs(element.EffectiveScale - 1) < .01f, "Undo chat scale");
        _refresh = null;
        root.SetActive(false);
        element.SetPreview(false);
        ShowLiveChat(element, camera, texture, canvases, name);
        CheckLiveReplay(element, camera, texture, canvases, name);
        if (Korean(name))
          MeasureCombinedOverlay(host, element);
        root.SetActive(true);
        Assert(warnings.Count == 0, "Chat host: " + string.Join(" | ", warnings));
        Assert(_uiErrors.Count == 0, "ElementUI: " + string.Join(" | ", _uiErrors.Select(error => error.ToString())));
      }
      finally
      {
        ChatViewport.Size = null;
        _refresh = null;
        Cleanup(editor, root, eventsRoot, cameraRoot, texture, host);
      }
    }
  }
}
