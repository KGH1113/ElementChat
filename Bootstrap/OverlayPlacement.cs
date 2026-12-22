using System;

namespace ElementChat.Bootstrap;

// Watch applied placements, independent of editor previews. A hidden HUD
// still has a placed element, so recording continues normally.
internal static class OverlayPlacement
{
  public static bool HasPlacedOverlay()
  {
    var layouts = ElementKit.Kit.Current?.Settings?.OverlayLayouts;
    if (layouts != null)
      for (int i = 0; i < layouts.Count; i++)
        if (layouts[i].Enabled && layouts[i].TemplateId == "ElementChat/youtube-chat")
          return true;
    return false;
  }

  public static IDisposable Watch(Action<bool> changed) =>
    ElementKit.Kit.Watch(_ => HasPlacedOverlay(), (_, placed) => changed(placed));
}
