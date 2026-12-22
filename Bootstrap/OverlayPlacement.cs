using System;
using ElementChat.Overlay;

namespace ElementChat.Bootstrap;

// Watch applied placements, independent of editor previews. A hidden HUD
// still has a placed element, so recording continues normally.
internal static class OverlayPlacement
{
  // How ElementKit names a placement of the element: the mod's ID, then the element's key.
  internal const string TemplateId = "ElementChat/" + ChatElement.Key;

  public static bool HasPlacedOverlay()
  {
    var layouts = ElementKit.Kit.Current?.Settings?.OverlayLayouts;
    if (layouts != null)
      for (int i = 0; i < layouts.Count; i++)
        if (layouts[i].Enabled && layouts[i].TemplateId == TemplateId)
          return true;
    return false;
  }

  public static IDisposable Watch(Action<bool> changed) =>
    ElementKit.Kit.Watch(_ => HasPlacedOverlay(), (_, placed) => changed(placed));
}
