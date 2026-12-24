extern alias adofai;
using UnityEngine;

namespace ElementChat.Updates;

// What UMM's window shows for this mod.
internal static class UpdatePanel
{
  public static void Draw(ModUpdates updates)
  {
    // Element follows the game's language, and the rest of this mod follows Element.
    bool korean = adofai::RDString.language == SystemLanguage.Korean;
    updates.Automatic = GUILayout.Toggle(updates.Automatic, korean ? " 자동 업데이트" : " Automatic updates");
    GUILayout.Label(UpdateStatusText.For(updates.Report, updates.Automatic, korean));
  }
}
