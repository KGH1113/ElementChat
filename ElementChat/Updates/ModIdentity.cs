namespace Element.Updates;

// This mod, to the launcher and the updater it shares with Element. Their sources are in Element's repository and
// look for this class here, so it has their namespace instead of its folder's.
internal static class ModIdentity
{
  // UMM's ID, which also names the folder, the assemblies and the release packages.
  public const string Id = "ElementChat";

  // What the launcher starts once it has picked a version.
  public const string EntryMethod = "ElementChat.Main.Load";

  public const string Releases = "https://github.com/KGH1113/ElementChat/releases/";

  // The file in the latest release that says what to download.
  public const string Manifest = "ElementChat.update.json";

  // Before there was a launcher the folder held only the DLL, which the launcher clears away by itself.
  public static readonly string[] OldFiles = { };
  public static readonly string[] OldFolders = { };
}
