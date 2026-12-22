using ElementKit;
using UnityEngine;

namespace ElementChat.Overlay.Settings;

// What happens to the settings around a save. In a DLL loaded by UMM, Unity's
// JsonUtility omits nested Paint classes. Keep the editor's full Paint bindings
// and round-trip them through a primitive array instead (ChatPaletteCodec). Only
// run during settings saves, preview copies and loads.
public sealed partial class ChatSettings : ISerializationCallbackReceiver
{
  /// <summary>What <see cref="Format"/> is in an element this version saved.</summary>
  internal const int CurrentFormat = 2;

  [SerializeField]
  private float[] palette;

  // Only read, from an element saved before format 2: how many messages showed, and one line or two for each.
  [SerializeField]
  private int Rows = ChatMigration.OldRows;

  [SerializeField]
  private bool TwoLines = true;

  // The paints in the order the array holds them, gathered here while saving or loading.
  private Paint[] _paints;

  public void OnBeforeSerialize()
  {
    Saving();
    palette = ChatPaletteCodec.Write(GatherPaints(), palette);
  }

  public void OnAfterDeserialize()
  {
    if (ChatPaletteCodec.TryRead(palette, GatherPaints()))
      SpreadPaints();
    Loaded();
  }

  /// <summary>Before the settings are saved or copied: they are this version's.</summary>
  internal void Saving() => Format = CurrentFormat;

  /// <summary>
  /// After saved settings were read over fresh defaults, paints included. An
  /// element from before the Outline look keeps the look it had.
  /// </summary>
  internal void Loaded()
  {
    if (Format >= CurrentFormat)
      return;
    if (Format < 1)
      ChatMigration.Restore(this);
    ChatMigration.Measure(this, Rows, TwoLines);
    Format = CurrentFormat;
  }

  private Paint[] GatherPaints()
  {
    _paints ??= new Paint[ChatPaletteCodec.PaintCount];
    _paints[0] = NameColor;
    _paints[1] = MemberColor;
    _paints[2] = ModeratorColor;
    _paints[3] = OwnerColor;
    _paints[4] = PaidColor;
    _paints[5] = Background;
    _paints[6] = PaidBackground;
    _paints[7] = OutlineColor;
    return _paints;
  }

  private void SpreadPaints()
  {
    NameColor = _paints[0];
    MemberColor = _paints[1];
    ModeratorColor = _paints[2];
    OwnerColor = _paints[3];
    PaidColor = _paints[4];
    Background = _paints[5];
    PaidBackground = _paints[6];
    OutlineColor = _paints[7];
  }
}
