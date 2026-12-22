using ElementChat.Session;
using ElementChat.Tests.Support;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Session;

internal static class RememberedChannelTests
{
  public static void Run()
  {
    var preferences = new MemoryPreferences();
    var channel = new RememberedChannel(preferences);
    Check(!channel.Exists && channel.Source == "" && channel.Path == "", "Nothing saved, nothing to follow");

    channel.Remember("@fixture");
    Check(preferences.Channel == "@fixture" && channel.Path == "@fixture", "Save the source before it resolves");
    channel.Pin(null);
    Check(preferences.Channel == "@fixture", "No ID yet");
    channel.Pin(FollowFixture.Channel);
    channel.Pin("UC0000000000000000000000");
    Check(preferences.Channel == "@fixture|" + FollowFixture.Channel, "Pin the first ID only");

    var restored = new RememberedChannel(preferences);
    Check(
      restored.Source == "@fixture" && restored.Path == "channel/" + FollowFixture.Channel,
      "Restore source and ID"
    );
    restored.Remember("@other");
    Check(restored.Path == "@other", "A new choice drops the old ID");
    restored.Forget();
    Check(!restored.Exists && preferences.Channel == "", "Forget");

    preferences.Channel = "@fixture|not-an-id";
    Check(new RememberedChannel(preferences).Path == "@fixture", "Ignore a damaged ID");
    foreach (var damaged in new[] { "not a channel|" + FollowFixture.Channel, "@" + new string('a', 300) })
    {
      preferences.Channel = damaged;
      var none = new RememberedChannel(preferences);
      none.Forget();
      Check(!none.Exists && preferences.Channel == damaged, "Leave unreadable text alone");
    }
  }
}
