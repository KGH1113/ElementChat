using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Bootstrap;

// The table of docs/architecture.md, held against the sources: what each folder may know, read from the
// using lines and qualified names. Change the two together.
internal static class ArchitectureTests
{
  // Folder → the folders it may know beside itself. A folder covers its subfolders.
  private static readonly Dictionary<string, string[]> Allowed = new()
  {
    ["Main.cs"] = new[] { "Bootstrap" },
    ["Bootstrap"] = new[] { "Chat", "Session", "YouTube", "Replay", "Overlay", "Editing" },
    ["Chat"] = new string[0],
    ["Session"] = new[] { "Chat", "YouTube" },
    ["YouTube/Web"] = new[] { "Chat" },
    ["YouTube/Channels"] = new[] { "Chat", "YouTube/Web" },
    ["YouTube/LiveChat"] = new[] { "Chat", "YouTube/Web", "YouTube/Channels" },
    ["Replay"] = new[] { "Chat", "Session" },
    ["Overlay"] = new[] { "Chat", "Session" },
    ["Editing"] = new[] { "Chat", "Session", "Overlay", "YouTube/Channels" },
  };

  // Where a folder may know only one type of another: (folder, other folder, that type).
  private static readonly (string From, string To, string Only)[] Narrow =
  {
    ("Replay", "Session", "IChatReplay"),
    ("Editing", "YouTube/Channels", "YouTubeInput"),
  };

  // The one file that reaches further: ElementKit asks the element for its editor and toolbar.
  private const string Element = "Overlay/ChatElement.cs";

  private static readonly Regex Literal = new(@"""(\\.|[^""\\])*""");

  private static readonly Regex Reference = new(@"\bElementChat((?:\.[A-Z]\w*)+)");

  public static void Run()
  {
    Catches();
    var root = Root();
    var sources = Sources(root);
    var found = sources.SelectMany(file => Violations(file, File.ReadAllText(Path.Combine(root, file)), sources));
    string broken = string.Join("\n", found);
    Check(broken.Length == 0, "docs/architecture.md is broken:\n" + broken);
    Console.WriteLine("PASS  Folders know only what docs/architecture.md allows");
  }

  // The check itself: a reference of each forbidden kind is reported.
  private static void Catches()
  {
    var sources = new[] { "Session/IChatReplay.cs", "Session/ChatSession.cs" };
    bool Reports(string file, string code) =>
      Violations(file, "namespace ElementChat." + Namespace(file) + ";\n" + code, sources).Any();
    Check(Reports("Chat/A.cs", "using ElementChat.Session;"), "a forbidden using");
    Check(!Reports("Chat/A.cs", "const string Key = \"ElementChat.Session\";"), "a saved name is no reference");
    Check(Reports("YouTube/Web/A.cs", "using ElementChat.YouTube.Channels;"), "a forbidden subfolder");
    Check(Reports("Overlay/Feed/A.cs", "var x = ElementChat.Editing.ChatEditor.Body;"), "a qualified name");
    Check(Reports("Replay/A.cs", "using ElementChat.Session;\nChatSession s;"), "a second type of a narrow folder");
    Check(!Reports("Replay/A.cs", "using ElementChat.Session;\nIChatReplay r;"), "the one type of a narrow folder");
    Check(!Reports(Element, "using ElementChat.Editing;"), "the element's editor");
    Check(Reports("Overlay/ChatElement2.cs", "using ElementChat.Editing;"), "only the element");
    Check(Violations("Chat/A.cs", "namespace ElementChat.Session;", sources).Any(), "a namespace off its folder");
  }

  private static IEnumerable<string> Violations(string file, string text, IReadOnlyList<string> sources)
  {
    string folder = Allowed.Keys.FirstOrDefault(key => file == key || file.StartsWith(key + "/"));
    if (folder == null)
    {
      yield return file + " is in a folder without a rule";
      yield break;
    }
    // Comments may name anything, and so may text such as a PlayerPrefs key.
    var code = text.Split('\n')
      .Where(line => !line.TrimStart().StartsWith("//"))
      .Select(line => Literal.Replace(line, "\"\""))
      .ToArray();
    foreach (string line in code)
    {
      foreach (Match match in Reference.Matches(line))
      {
        string name = match.Groups[1].Value.Substring(1).Replace('.', '/');
        if (line.StartsWith("namespace "))
        {
          if (name != Namespace(file).Replace('.', '/'))
            yield return file + " declares namespace " + name;
        }
        else if (!Knows(file, folder, name))
          yield return file + " may not know " + name;
      }
    }
    foreach (var (from, to, only) in Narrow)
      if (from == folder)
        foreach (string type in TypesIn(to, sources))
          if (type != only && code.Any(line => Regex.IsMatch(line, @"\b" + type + @"\b")))
            yield return file + " may know only " + only + " of " + to + ", not " + type;
  }

  private static bool Knows(string file, string folder, string name) =>
    Under(name, folder)
    || Allowed[folder].Any(allowed => Under(name, allowed))
    || (file == Element && Under(name, "Editing"));

  // A name is under a folder when it is the folder, or something in it.
  private static bool Under(string name, string folder) => name == folder || name.StartsWith(folder + "/");

  private static IEnumerable<string> TypesIn(string folder, IReadOnlyList<string> sources) =>
    sources.Where(file => file.StartsWith(folder + "/")).Select(Path.GetFileNameWithoutExtension);

  // The folder's namespace below ElementChat; empty for Main.cs.
  private static string Namespace(string file) =>
    file.Contains('/') ? file.Substring(0, file.LastIndexOf('/')).Replace('/', '.') : "";

  // The tests run from the repository's build output.
  private static string Root()
  {
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (folder != null && !File.Exists(Path.Combine(folder.FullName, "ElementChat.csproj")))
      folder = folder.Parent;
    Check(folder != null, "the sources are not above the tests");
    return folder.FullName;
  }

  // The mod's sources, as paths from the root with forward slashes.
  private static List<string> Sources(string root)
  {
    var ignored = new[] { "Tests", "bin", "obj", "build" };
    var folders = Directory
      .GetDirectories(root)
      .Where(folder => !ignored.Contains(Path.GetFileName(folder)) && !Path.GetFileName(folder).StartsWith("."));
    return folders
      .SelectMany(folder => Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
      .Concat(Directory.GetFiles(root, "*.cs"))
      .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
      .ToList();
  }
}
