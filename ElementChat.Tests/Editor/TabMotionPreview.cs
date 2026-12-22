using System;
using System.IO;
using Element.Presentation.OverlayEditor.ModEditor;
using ElementUI.Ugui;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Element.Editor
{
  public static partial class SettingsPreview
  {
    // Drive the actual tabs at 60 Hz. Several selections interrupt an unfinished animation.
    private static void CheckChatMotion(ModEditorScreen screen, Camera camera, RenderTexture target, string name)
    {
      var layout = ByName<Pressable>(screen.Column.Root, "Option " + L("배치", "Layout"));
      var bar = (RectTransform)layout.transform.parent;
      var buttons = bar.GetComponentsInChildren<Pressable>();
      var labels = bar.GetComponentsInChildren<TextMeshProUGUI>();
      var pill = (RectTransform)bar.Find("Selection");
      Assert(buttons.Length == 4 && labels.Length == 4, "Four tab labels, each drawn once");

      Texture2D frame = null;
      string folder = Path.Combine(_output, name + "-motion");
      Rect crop = default;
      if (Environment.GetEnvironmentVariable("ELEMENT_CHAT_CAPTURE_MOTION") == "1")
      {
        Directory.CreateDirectory(folder);
        Vector3[] corners = new Vector3[4];
        bar.GetWorldCorners(corners);
        Vector3 min = camera.WorldToScreenPoint(corners[0]);
        Vector3 max = camera.WorldToScreenPoint(corners[2]);
        int width = Mathf.CeilToInt((max.x - min.x) / 2) * 2 + 32;
        int height = Mathf.CeilToInt((max.y - min.y) / 2) * 2 + 32;
        crop = new Rect(Mathf.Round(min.x) - 16, Mathf.Round(min.y) - 16, width, height);
        Assert(
          crop.xMin >= 0 && crop.yMin >= 0 && crop.xMax <= target.width && crop.yMax <= target.height,
          "Tab capture bounds"
        );
        frame = new Texture2D(width, height, TextureFormat.RGB24, false);
      }

      var previous = RenderTexture.active;
      int moving = 0,
        glyphs = 0,
        cuts = 0;
      try
      {
        for (int n = 0; n < 120; n++)
        {
          int next = n switch
          {
            12 => 3,
            38 => 0,
            43 => 2,
            67 => 1,
            87 => 3,
            100 => 0,
            _ => -1,
          };
          if (next >= 0)
            Press(buttons[next]);
          ElementUI.Runtime.Flush(1f / 60);
          Canvas.ForceUpdateCanvases();
          float left = pill.anchoredPosition.x,
            right = left + pill.rect.width;
          float slide = (left - 3) / pill.rect.width;
          if (Mathf.Abs(slide - Mathf.Round(slide)) > .0001f)
            moving++;
          foreach (var label in labels)
          {
            TMP_TextInfo info = label.textInfo;
            int pieces = 0;
            for (int i = 0; i < info.characterCount; i++)
            {
              var ch = info.characterInfo[i];
              if (!ch.isVisible)
                continue;
              var point = label.transform.TransformPoint((ch.bottomLeft + ch.topRight) * .5f);
              float x = bar.InverseTransformPoint(point).x;
              Color32 ink = info.meshInfo[ch.materialReferenceIndex].colors32[ch.vertexIndex];
              if (x >= left && x < right ? ink.r > 80 : ink.r < 180)
                throw new InvalidOperationException(
                  $"Wrong ink on {label.text} glyph {i} at frame {n} ({x}, {left}..{right}, {ink})"
                );
              glyphs++;
              pieces--;
            }
            for (int m = 0; m < info.materialCount; m++)
            {
              var mesh = info.meshInfo[m];
              for (int v = 0; v < mesh.vertexCount; v += 4)
              {
                pieces++;
                float x0 = bar.InverseTransformPoint(label.transform.TransformPoint(mesh.vertices[v])).x;
                float x1 = bar.InverseTransformPoint(label.transform.TransformPoint(mesh.vertices[v + 3])).x;
                if ((x0 < left - .02f && x1 > left + .02f) || (x0 < right - .02f && x1 > right + .02f))
                  throw new InvalidOperationException($"Pill crosses an unsplit glyph on {label.text} at frame {n}");
                float x = (x0 + x1) * .5f;
                if (x >= left && x < right ? mesh.colors32[v].r > 80 : mesh.colors32[v].r < 180)
                  throw new InvalidOperationException($"Wrong ink at the edge of {label.text} at frame {n}");
              }
            }
            cuts += pieces;
          }
          if (frame != null)
          {
            camera.Render();
            RenderTexture.active = target;
            frame.ReadPixels(crop, 0, 0, false);
            frame.Apply(false);
            File.WriteAllBytes(Path.Combine(folder, n.ToString("D3") + ".png"), frame.EncodeToPNG());
          }
        }
        Assert(moving > 20 && glyphs > 500, "Measured moving labels, including interrupted transitions");
        Assert(cuts > 0, "Pill crosses real glyphs");
        Assert(Mathf.Abs(pill.anchoredPosition.x - 3) < .01f, "Motion returns to the layout tab");
        Debug.Log($"ELEMENT_CHAT_MOTION {name} frames=120 moving={moving} glyphs={glyphs} cuts={cuts}");
      }
      finally
      {
        RenderTexture.active = previous;
        if (frame != null)
          Object.DestroyImmediate(frame);
      }
    }
  }
}
