namespace ElementChat.Overlay.Settings;

/// <summary>What <see cref="ChatSettings.Flow"/> holds: where a name stands.</summary>
internal static class ChatFlow
{
  /// <summary>The name and its message as one run of words.</summary>
  public const int Inline = 0;

  /// <summary>The name in a column of its own beside its message.</summary>
  public const int Beside = 1;
}
