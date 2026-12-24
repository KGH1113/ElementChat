using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Element.Updates;
using ElementChat.Updates;
using UnityModManagerNet;
using static ElementChat.Tests.Support.Asserts;

namespace ElementChat.Tests.Updates;

// The mod's own part in automatic updates. scripts/update-check tries the launcher and the updater themselves.
internal static class UpdateTests
{
  public static void Run()
  {
    NamesTheModInItsEntry();
    var folder = Directory.CreateTempSubdirectory("element-chat-updates-");
    try
    {
      KeepsTheSwitch(folder.FullName);
    }
    finally
    {
      folder.Delete(true);
    }
    SaysWhatHappened();
    Console.WriteLine("PASS  The mod behind its launcher: UMM's entry, the update switch and what it says");
  }

  private static void NamesTheModInItsEntry()
  {
    var entry = (UnityModManager.ModEntry)RuntimeHelpers.GetUninitializedObject(typeof(UnityModManager.ModEntry));
    var warnings = new List<string>();
    var mod = typeof(Main).Assembly;
    ModEntryAssembly.Use(entry, mod, warnings.Add);
    Check(entry.Assembly == mod && warnings.Count == 0, "Element finds the chat in the assembly UMM's entry names");
  }

  private static void KeepsTheSwitch(string folder)
  {
    var warnings = new List<string>();
    var updates = new ModUpdates(folder, warnings.Add);
    Check(updates.Automatic, "updates are on until the player turns them off");
    updates.Automatic = true;
    Check(!File.Exists(UpdatePreferences.PathFor(folder)), "drawing the panel writes nothing");
    new UpdatePreferences { Source = "http://127.0.0.1:8123/" }.Save(folder);
    updates.Automatic = false;
    var saved = UpdatePreferences.Load(folder);
    Check(!saved.AutomaticUpdates && saved.Source != null, "the launcher reads the switch, and a test server stays");
    Check(!new ModUpdates(folder, warnings.Add).Automatic, "the next start knows");
    Check(warnings.Count == 0, "saving needs no warning");
    new ModUpdates(Path.Combine(folder, "\0"), warnings.Add).Automatic = false;
    Check(warnings.Count == 1, "a switch that could not be saved says so");
  }

  private static void SaysWhatHappened()
  {
    var updates = new ModUpdates(Path.GetTempPath(), null);
    Check(updates.Report == null, "no launcher, no report");
    UpdateReport.Of(UpdateOutcomes.Ready, "0.2.0", "0.3.0").Publish();
    Check(updates.Report.Target == "0.3.0" && updates.Report == updates.Report, "a report is read once");
    foreach (bool korean in new[] { true, false })
    {
      string Line(string outcome, string error = null) =>
        UpdateStatusText.For(UpdateReport.Of(outcome, "0.2.0", "0.3.0", error), true, korean);
      var lines = Constants(typeof(UpdateOutcomes))
        .Where(outcome => outcome != UpdateOutcomes.Error)
        .Select(outcome => Line(outcome))
        .Concat(Constants(typeof(UpdateErrors)).Select(error => Line(UpdateOutcomes.Error, error)))
        .Append(UpdateStatusText.For(null, true, korean))
        .Append(UpdateStatusText.For(UpdateReport.Of(UpdateOutcomes.UpToDate, "0.2.0"), false, korean))
        .ToArray();
      Check(lines.Distinct().Count() == lines.Length, "every outcome has its own line: " + string.Join(" | ", lines));
      Check(Line(UpdateOutcomes.Ready).Contains("0.3.0"), "a version that waits is named");
    }
  }

  private static IEnumerable<string> Constants(Type type) =>
    type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (string)field.GetRawConstantValue());
}
