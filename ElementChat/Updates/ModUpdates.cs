using System;
using Element.Updates;

namespace ElementChat.Updates;

// Automatic updates as the panel shows them: the switch the launcher reads at the next start, and what the
// launcher and the updater did at this one.
internal sealed class ModUpdates
{
  private readonly string _folder;
  private readonly Action<string> _warn;
  private bool _automatic;
  private string _json;
  private UpdateReport _report;

  public ModUpdates(string folder, Action<string> warn)
  {
    _folder = folder;
    _warn = warn;
    _automatic = UpdatePreferences.Load(folder).AutomaticUpdates;
  }

  public bool Automatic
  {
    get => _automatic;
    set
    {
      if (value == _automatic)
        return;
      try
      {
        // Read again: the file may also name a test server, which stays.
        var preferences = UpdatePreferences.Load(_folder);
        preferences.AutomaticUpdates = value;
        preferences.Save(_folder);
        _automatic = value;
      }
      catch (Exception error)
      {
        _warn("Could not save the automatic update setting. " + error.Message);
      }
    }
  }

  // Null when UMM started the mod without its launcher.
  public UpdateReport Report
  {
    get
    {
      // The panel asks every frame, and an unchanged report is the same string.
      string json = UpdateReport.CurrentJson();
      if (!ReferenceEquals(json, _json))
      {
        _json = json;
        _report = UpdateReport.Parse(json);
      }
      return _report;
    }
  }
}
